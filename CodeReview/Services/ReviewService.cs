using CodeReview.Data;
using CodeReview.Models;
using Hangfire;

namespace CodeReview.Services;

public class ReviewService(
    IJobRepository jobRepository,
    IApiKeyRepository apiKeyRepository,
    IReportService reportService,
    IEmailService emailService,
    IBackgroundJobClient backgroundJobClient,
    IConfiguration configuration,
    ILogger<ReviewService> logger) : IReviewService
{
    public async Task<ReviewResult<ReviewJob>> CreateReviewAsync(CreateReviewRequest request, ApiKey requester)
    {
        if (!string.IsNullOrWhiteSpace(request.Profile) && !ReviewProfiles.Valid.Contains(request.Profile))
        {
            return new ReviewResult<ReviewJob>.Failure(
                "Invalid profile.",
                $"Valid profiles: {string.Join(", ", ReviewProfiles.Valid)}");
        }

        var targetBranch = string.IsNullOrWhiteSpace(request.TargetBranch) ? "develop" : request.TargetBranch.Trim();

        if (string.IsNullOrWhiteSpace(request.Branch) || request.Branch.Equals(targetBranch, StringComparison.OrdinalIgnoreCase))
        {
            return new ReviewResult<ReviewJob>.Failure($"Branch cannot be empty or '{targetBranch}'.");
        }

        var existingIterations = await jobRepository.CountIterationsAsync(
            request.Project.Trim(), request.Repository.Trim(), request.Branch.Trim());

        if (existingIterations >= 3)
        {
            return new ReviewResult<ReviewJob>.Failure(
                "Iteration limit reached.",
                $"Branch '{request.Branch}' has reached the maximum of 3 iterations. Contact your admin if further review is needed.");
        }

        var iteration = reportService.GetNextIteration(request.Project, request.Repository, request.Branch);

        var job = await EnqueueJobAsync(
            request.Project.Trim(),
            request.Repository.Trim(),
            request.Branch.Trim(),
            targetBranch,
            request.Profile?.ToLower() ?? "auto",
            request.Provider,
            request.Model,
            requester,
            iteration);

        logger.LogInformation("Review queued: {JobId} for {Repo}/{Branch} by {Developer}",
            job.Id, job.Repository, job.Branch, requester.UserName);

        if (iteration >= 3)
        {
            var ownerEmail = configuration["Email:OwnerEmail"];
            if (!string.IsNullOrWhiteSpace(ownerEmail))
            {
                try
                {
                    await emailService.SendRawAsync(
                        [ownerEmail],
                        $"[Code Review] Alert: {job.Repository}/{job.Branch} has reached {iteration} iterations",
                        $"""
                        <html><body style="font-family: Arial, sans-serif;">
                          <h2 style="color: #dc3545;">Iteration Alert</h2>
                          <p>The branch <strong>{job.Branch}</strong> of repository <strong>{job.Repository}</strong>
                             has reached {iteration} iterations without definitive approval.</p>
                          <p><strong>Developer:</strong> {job.RequesterName}</p>
                          <p>Review the review history to identify recurring patterns or blockers.</p>
                        </body></html>
                        """);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Could not send iteration alert for {JobId}", job.Id);
                }
            }
        }

        return new ReviewResult<ReviewJob>.Success(job);
    }

    public async Task<ReviewResult<ReviewJob>> CreateReviewOnBehalfAsync(AdminReviewRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ChatHandle) && string.IsNullOrWhiteSpace(request.DeveloperEmail))
        {
            return new ReviewResult<ReviewJob>.Failure(
                "Missing developer identifier.",
                "Provide chatHandle or developerEmail.");
        }

        var developer = !string.IsNullOrWhiteSpace(request.ChatHandle)
            ? await apiKeyRepository.FindByChatHandleAsync(request.ChatHandle.Trim())
            : await apiKeyRepository.FindByEmailAsync(request.DeveloperEmail!.Trim());

        if (developer is null)
        {
            var identifier = !string.IsNullOrWhiteSpace(request.ChatHandle)
                ? $"chat handle '{request.ChatHandle}'"
                : $"'{request.DeveloperEmail}'";
            return new ReviewResult<ReviewJob>.Failure(
                "Developer not found.",
                $"No active API key found for {identifier}.",
                StatusCode: 404);
        }

        if (!string.IsNullOrWhiteSpace(request.Profile) && !ReviewProfiles.Valid.Contains(request.Profile))
        {
            return new ReviewResult<ReviewJob>.Failure(
                "Invalid profile.",
                $"Valid profiles: {string.Join(", ", ReviewProfiles.Valid)}");
        }

        var targetBranch = string.IsNullOrWhiteSpace(request.TargetBranch) ? "develop" : request.TargetBranch.Trim();

        if (string.IsNullOrWhiteSpace(request.Branch) || request.Branch.Equals(targetBranch, StringComparison.OrdinalIgnoreCase))
        {
            return new ReviewResult<ReviewJob>.Failure($"Branch cannot be empty or '{targetBranch}'.");
        }

        var iteration = reportService.GetNextIteration(request.Project, request.Repository, request.Branch);

        var job = await EnqueueJobAsync(
            request.Project.Trim(),
            request.Repository.Trim(),
            request.Branch.Trim(),
            targetBranch,
            request.Profile?.ToLower() ?? "auto",
            request.Provider,
            request.Model,
            developer,
            iteration,
            request.Formal);

        return new ReviewResult<ReviewJob>.Success(job);
    }

    private async Task<ReviewJob> EnqueueJobAsync(
        string project,
        string repository,
        string branch,
        string targetBranch,
        string profile,
        string? provider,
        string? model,
        ApiKey requester,
        int iteration,
        bool isFormal = false)
    {
        var job = new ReviewJob
        {
            Id = Guid.NewGuid().ToString(),
            Project = project.Trim(),
            Repository = repository.Trim(),
            Branch = branch.Trim(),
            TargetBranch = targetBranch,
            Profile = profile,
            Provider = provider,
            Model = model,
            Status = JobStatus.Queued,
            RequestedById = requester.Id,
            RequesterEmail = requester.UserEmail,
            RequesterName = requester.UserName,
            ChatHandle = requester.ChatHandle,
            RequestedAt = DateTime.UtcNow,
            Iteration = iteration,
            IsFormal = isFormal
        };

        await jobRepository.InsertAsync(job);
        backgroundJobClient.Enqueue<ReviewProcessor>(p => p.ProcessJobAsync(job.Id, null, CancellationToken.None));

        return job;
    }
}
