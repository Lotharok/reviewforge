using CodeReview.Data;
using CodeReview.Models;
using CodeReview.Services;
using Hangfire;
using Microsoft.AspNetCore.Mvc;

namespace CodeReview.Controllers;

/// <summary>
/// Controller for administrative operations.
/// Manages API keys, submits reviews on behalf of developers, and provides admin oversight.
/// </summary>
[ApiController]
[Route("api/admin")]
public class AdminController(
    ApiKeyService apiKeyService,
    IApiKeyRepository apiKeyRepository,
    IJobRepository jobRepository,
    IAcknowledgmentRepository acknowledgmentRepository,
    IReviewService reviewService,
    IAuthenticationService authService,
    IBackgroundJobClient backgroundJobClient,
    IHostApplicationLifetime lifetime,
    IConfiguration configuration) : ControllerBase
{
    /// <summary>
    /// Creates a new developer API key.
    /// Protected by a master key defined in configuration (Admin:MasterKey).
    /// </summary>
    [HttpPost("keys")]
    [ProducesResponseType<CreateApiKeyResponse>(201)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(400)]
    public async Task<IActionResult> CreateKey([FromBody] CreateApiKeyRequest request)
    {
        if (!authService.AuthenticateAdmin(HttpContext))
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid admin key." });
        }

        if (!this.ModelState.IsValid)
        {
            return this.BadRequest(this.ModelState);
        }

        var (stored, plainKey) = await apiKeyService.CreateAsync(
            request.UserName,
            request.UserEmail,
            request.ChatHandle);

        return this.CreatedAtAction(nameof(this.GetKeys), new CreateApiKeyResponse
        {
            KeyId = stored.Id,
            ApiKey = plainKey,
            UserName = stored.UserName,
            UserEmail = stored.UserEmail
        });
    }

    /// <summary>List all active API keys (without the key hash).</summary>
    [HttpGet("keys")]
    [ProducesResponseType<IEnumerable<object>>(200)]
    [ProducesResponseType<ProblemDetails>(401)]
    public async Task<IActionResult> GetKeys()
    {
        if (!authService.AuthenticateAdmin(HttpContext))
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid admin key." });
        }

        var keys = await apiKeyRepository.GetAllActiveAsync();
        return this.Ok(keys.Select(k => new
        {
            k.Id,
            k.UserName,
            k.UserEmail,
            k.ChatHandle,
            CreatedAt = k.CreatedAt.ToString("O"),
            k.IsActive
        }));
    }

    /// <summary>Deactivate an API key.</summary>
    [HttpDelete("keys/{keyId}")]
    [ProducesResponseType(204)]
    [ProducesResponseType<ProblemDetails>(401)]
    public async Task<IActionResult> DeactivateKey(string keyId)
    {
        if (!authService.AuthenticateAdmin(HttpContext))
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid admin key." });
        }

        await apiKeyService.DeactivateAsync(keyId);
        return this.NoContent();
    }

    /// <summary>Submit a code review on behalf of a developer. The review counts towards the developer's evaluation.</summary>
    [HttpPost("reviews")]
    [ProducesResponseType<ReviewJobResponse>(202)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(404)]
    public async Task<IActionResult> CreateReviewOnBehalf([FromBody] AdminReviewRequest request)
    {
        if (!authService.AuthenticateAdmin(HttpContext))
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid admin key." });
        }

        if (!this.ModelState.IsValid)
        {
            return this.BadRequest(this.ModelState);
        }

        var result = await reviewService.CreateReviewOnBehalfAsync(request);

        return result switch
        {
            ReviewResult<ReviewJob>.Success(var job) => this.Accepted(job.ToAdminResponse()),
            ReviewResult<ReviewJob>.Failure(var title, var detail, var status) =>
                this.Problem(title: title, detail: detail, statusCode: status),
            _ => this.StatusCode(500)
        };
    }

    /// <summary>Gets a review job by id for admin support and auditing.</summary>
    [HttpGet("reviews/{jobId}")]
    [ProducesResponseType<AdminReviewJobResponse>(200)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(404)]
    public async Task<IActionResult> GetReviewById(string jobId)
    {
        if (!authService.AuthenticateAdmin(HttpContext))
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid admin key." });
        }

        var job = await jobRepository.GetByIdAsync(jobId);
        if (job is null)
        {
            return this.NotFound(new ProblemDetails { Title = $"Job {jobId} not found." });
        }

        return this.Ok(job.ToAdminResponse());
    }

    /// <summary>Gets review jobs with basic pagination and filters for admin.</summary>
    [HttpGet("reviews")]
    [ProducesResponseType<PagedResponse<AdminReviewJobResponse>>(200)]
    [ProducesResponseType<ProblemDetails>(401)]
    public async Task<IActionResult> GetReviews([FromQuery] AdminReviewJobListRequest request)
    {
        if (!authService.AuthenticateAdmin(HttpContext))
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid admin key." });
        }

        if (!this.ModelState.IsValid)
        {
            return this.BadRequest(this.ModelState);
        }

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var (jobs, total) = await jobRepository.GetAdminReviewsAsync(
            request.Repository,
            request.Branch,
            request.RequesterEmail,
            request.ChatHandle,
            page,
            pageSize);

        return this.Ok(new PagedResponse<AdminReviewJobResponse>
        {
            Items = jobs.Select(job => job.ToAdminResponse()).ToList(),
            Page = page,
            PageSize = pageSize,
            Total = total
        });
    }

    /// <summary>
    /// Returns all acknowledgments for the branch associated with a job —
    /// active, superseded (history), and admin-approved. Includes full audit metadata.
    /// </summary>
    [HttpGet("reviews/{jobId}/acknowledge")]
    [ProducesResponseType<IReadOnlyList<FindingAcknowledgment>>(200)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(404)]
    public async Task<IActionResult> GetAcknowledgments(string jobId)
    {
        if (!authService.AuthenticateAdmin(HttpContext))
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid admin key." });
        }

        var job = await jobRepository.GetByIdAsync(jobId);
        if (job is null)
        {
            return this.NotFound(new ProblemDetails { Title = $"Job {jobId} not found." });
        }

        var items = await acknowledgmentRepository.GetAllForBranchAsync(
            job.Project, job.Repository, job.Branch);

        return this.Ok(items);
    }

    /// <summary>
    /// Approves findings for a branch as admin. These acknowledgments are permanent, bypass LLM justification
    /// evaluation, and are never overwritten by developer submissions.
    /// </summary>
    [HttpPost("reviews/{jobId}/acknowledge")]
    [ProducesResponseType(201)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(404)]
    public async Task<IActionResult> AdminAcknowledge(string jobId, [FromBody] AcknowledgeFindingsRequest request)
    {
        if (!authService.AuthenticateAdmin(HttpContext))
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid admin key." });
        }

        if (!this.ModelState.IsValid)
        {
            return this.BadRequest(this.ModelState);
        }

        var job = await jobRepository.GetByIdAsync(jobId);
        if (job is null)
        {
            return this.NotFound(new ProblemDetails { Title = $"Job {jobId} not found." });
        }

        if (job.Status != JobStatus.Completed)
        {
            return this.BadRequest(new ProblemDetails { Title = "Cannot acknowledge findings for incomplete jobs." });
        }

        var adminEmail = configuration["Admin:AdminEmail"] ?? "admin";
        var now = DateTime.UtcNow;

        var items = request.Findings.Select(f => new FindingAcknowledgment
        {
            JobId = jobId,
            Project = job.Project,
            Repository = job.Repository,
            Branch = job.Branch,
            FindingTitle = f.FindingTitle.Trim(),
            Reason = f.Reason.Trim(),
            Category = f.Category?.Trim(),
            AcknowledgedBy = adminEmail,
            AcknowledgedAt = now
        }).ToList();

        await acknowledgmentRepository.AddAdminApprovedAsync(
            jobId, job.Project, job.Repository, job.Branch, items, adminEmail);

        return this.Created($"/api/reviews/{jobId}/acknowledge", new { count = items.Count, adminApproved = true });
    }

    /// <summary>
    /// Removes an acknowledgment (including admin-approved ones). Only admins can remove admin-approved records.
    /// </summary>
    [HttpDelete("reviews/{jobId}/acknowledge/{acknowledgmentId}")]
    [ProducesResponseType(204)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(404)]
    public async Task<IActionResult> RemoveAcknowledgment(string jobId, string acknowledgmentId)
    {
        if (!authService.AuthenticateAdmin(HttpContext))
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid admin key." });
        }

        var removed = await acknowledgmentRepository.DeactivateAsync(acknowledgmentId, string.Empty, allowAdminApproved: true);
        if (!removed)
        {
            return this.NotFound(new ProblemDetails { Title = "Acknowledgment not found or already inactive." });
        }

        return this.NoContent();
    }

    /// <summary>Generate code review insights (team-wide or per developer). Enqueues as a background job.</summary>
    [HttpPost("insights")]
    [ProducesResponseType(202)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    public IActionResult GenerateInsights([FromBody] InsightsRequest request)
    {
        if (!authService.AuthenticateAdmin(HttpContext))
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid admin key." });
        }

        if (!this.ModelState.IsValid)
        {
            return this.BadRequest(this.ModelState);
        }

        var scope = request.Scope?.ToLower() ?? "team";
        if (scope != "team" && scope != "developer")
        {
            return this.BadRequest(new ProblemDetails { Title = "Scope must be 'team' or 'developer'." });
        }

        if (scope == "developer" && string.IsNullOrWhiteSpace(request.Email))
        {
            return this.BadRequest(new ProblemDetails { Title = "Email is required when scope is 'developer'." });
        }

        var from = request.FromDate ?? DateTime.UtcNow.AddDays(-30);
        var to = request.ToDate ?? DateTime.UtcNow;

        backgroundJobClient.Enqueue<InsightsService>(s =>
            s.GenerateAndSendAsync(scope, request.Email, from, to, CancellationToken.None));

        return this.Accepted(new { message = "Insights generation queued.", scope, from, to });
    }

    /// <summary>Initiates a graceful shutdown of the application. Rejects new requests and waits for running jobs to complete.</summary>
    [HttpPost("shutdown")]
    [ProducesResponseType(202)]
    [ProducesResponseType<ProblemDetails>(401)]
    public IActionResult Shutdown()
    {
        if (!authService.AuthenticateAdmin(HttpContext))
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid admin key." });
        }

        _ = Task.Run(async () =>
        {
            await Task.Delay(500); // Wait for response to be transmitted before stopping
            lifetime.StopApplication();
        });

        return this.Accepted(new { message = "Graceful shutdown initiated. New requests will be rejected immediately." });
    }
}
