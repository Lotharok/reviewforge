using CodeReview.Data;
using CodeReview.Models;
using CodeReview.Services;
using Microsoft.AspNetCore.Mvc;

namespace CodeReview.Controllers;

/// <summary>
/// Controller for managing code review requests.
/// Handles submission, status checking, and feedback for code reviews.
/// </summary>
[ApiController]
[Route("api/reviews")]
public class ReviewsController(
    IJobRepository jobRepository,
    IReviewService reviewService,
    IReportService reportService,
    IAcknowledgmentRepository acknowledgmentRepository,
    IAuthenticationService authService,
    ILogger<ReviewsController> logger) : ControllerBase
{

    /// <summary>Submit a new code review request. Returns 202 Accepted with the job ID.</summary>
    [HttpPost]
    [ProducesResponseType<ReviewJobResponse>(202)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    public async Task<IActionResult> CreateReview([FromBody] CreateReviewRequest request)
    {
        var developer = await authService.AuthenticateDeveloperAsync(HttpContext);
        if (developer is null)
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid or missing API key." });
        }

        if (!this.ModelState.IsValid)
        {
            return this.BadRequest(this.ModelState);
        }

        var result = await reviewService.CreateReviewAsync(request, developer);

        return result switch
        {
            ReviewResult<ReviewJob>.Success(var job) => this.Accepted(job.ToResponse()),
            ReviewResult<ReviewJob>.Failure(var title, var detail, var status) =>
                this.Problem(title: title, detail: detail, statusCode: status),
            _ => this.StatusCode(500)
        };
    }

    /// <summary>Retrieves the status and details of a specific review job.</summary>
    [HttpGet("{jobId}")]
    [ProducesResponseType<ReviewJobResponse>(200)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(404)]
    public async Task<IActionResult> GetStatus(string jobId)
    {
        var developer = await authService.AuthenticateDeveloperAsync(HttpContext);
        if (developer is null)
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid or missing API key." });
        }

        var job = await jobRepository.GetByIdAsync(jobId);
        if (job is null)
        {
            return this.NotFound(new ProblemDetails { Title = $"Job {jobId} not found." });
        }

        return this.Ok(job.ToResponse());
    }

    /// <summary>Get the full markdown report content for a completed job.</summary>
    [HttpGet("{jobId}/report")]
    [ProducesResponseType(200)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(404)]
    public async Task<IActionResult> GetReport(string jobId)
    {
        var developer = await authService.AuthenticateDeveloperAsync(HttpContext);
        if (developer is null)
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid or missing API key." });
        }

        var job = await jobRepository.GetByIdAsync(jobId);
        if (job is null || job.Status != JobStatus.Completed || job.ReportPath is null)
        {
            return this.NotFound(new ProblemDetails { Title = "Report not available." });
        }

        var content = reportService.ReadReport(job.ReportPath);
        if (content is null)
        {
            return this.NotFound(new ProblemDetails { Title = "Report file not found on disk." });
        }

        return this.Content(content, "text/markdown; charset=utf-8");
    }

    /// <summary>Lists recent review jobs for the authenticated developer.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResponse<ReviewJobResponse>>(200)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    public async Task<IActionResult> ListJobs([FromQuery] ReviewJobListRequest request)
    {
        var developer = await authService.AuthenticateDeveloperAsync(HttpContext);
        if (developer is null)
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid or missing API key." });
        }

        if (!this.ModelState.IsValid)
        {
            return this.BadRequest(this.ModelState);
        }

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var (jobs, total) = await jobRepository.GetByDeveloperAsync(
            developer.UserEmail,
            request.Repository,
            request.Branch,
            page,
            pageSize);

        var responses = jobs.Select(job => job.ToResponse()).ToList();

        return this.Ok(new PagedResponse<ReviewJobResponse>
        {
            Items = responses,
            Page = page,
            PageSize = pageSize,
            Total = total
        });
    }

    /// <summary>Retrieves statistics for the authenticated developer.</summary>
    [HttpGet("my/stats")]
    [ProducesResponseType<DeveloperStatsResponse>(200)]
    [ProducesResponseType<ProblemDetails>(401)]
    public async Task<IActionResult> GetMyStats()
    {
        var developer = await authService.AuthenticateDeveloperAsync(HttpContext);
        if (developer is null)
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid or missing API key." });
        }

        var stats = await jobRepository.GetDeveloperStatsAsync(developer.UserEmail);
        stats.UserName = developer.UserName;

        return this.Ok(stats);
    }

    /// <summary>Returns the active acknowledged findings for the branch associated with this job.</summary>
    [HttpGet("{jobId}/acknowledge")]
    [ProducesResponseType<BranchAcknowledgments>(200)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(404)]
    public async Task<IActionResult> GetAcknowledgments(string jobId)
    {
        var developer = await authService.AuthenticateDeveloperAsync(HttpContext);
        if (developer is null)
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid or missing API key." });
        }

        var job = await jobRepository.GetByIdAsync(jobId);
        if (job is null)
        {
            return this.NotFound(new ProblemDetails { Title = $"Job {jobId} not found." });
        }

        var items = await acknowledgmentRepository.GetActiveForBranchAsync(
            job.Project, job.Repository, job.Branch);

        return this.Ok(new BranchAcknowledgments { Items = items.ToList() });
    }

    /// <summary>
    /// Adds acknowledged findings to the branch. Existing acknowledgments are kept — this is an append operation.
    /// To remove one, use DELETE /{jobId}/acknowledge/{acknowledgmentId}.
    /// </summary>
    [HttpPost("{jobId}/acknowledge")]
    [ProducesResponseType(201)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(404)]
    public async Task<IActionResult> AddAcknowledgments(string jobId, [FromBody] AcknowledgeFindingsRequest request)
    {
        var developer = await authService.AuthenticateDeveloperAsync(HttpContext);
        if (developer is null)
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid or missing API key." });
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

        if (job.RequesterEmail != developer.UserEmail)
        {
            return this.BadRequest(new ProblemDetails { Title = "You can only acknowledge findings on your own reviews." });
        }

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
            AcknowledgedBy = developer.UserEmail,
            AcknowledgedAt = now
        }).ToList();

        await acknowledgmentRepository.AddAsync(jobId, job.Project, job.Repository, job.Branch, items);

        logger.LogInformation("Developer {Email} added {Count} acknowledgments for job {JobId}",
            developer.UserEmail, items.Count, jobId);

        return this.Created($"/api/reviews/{jobId}/acknowledge", new { count = items.Count });
    }

    /// <summary>
    /// Removes a specific acknowledged finding. Only the owner of the review can remove their own acknowledgments.
    /// Admin-approved acknowledgments cannot be removed by developers.
    /// </summary>
    [HttpDelete("{jobId}/acknowledge/{acknowledgmentId}")]
    [ProducesResponseType(204)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(404)]
    public async Task<IActionResult> RemoveAcknowledgment(string jobId, string acknowledgmentId)
    {
        var developer = await authService.AuthenticateDeveloperAsync(HttpContext);
        if (developer is null)
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid or missing API key." });
        }

        var job = await jobRepository.GetByIdAsync(jobId);
        if (job is null)
        {
            return this.NotFound(new ProblemDetails { Title = $"Job {jobId} not found." });
        }

        if (job.RequesterEmail != developer.UserEmail)
        {
            return this.BadRequest(new ProblemDetails { Title = "You can only remove acknowledgments on your own reviews." });
        }

        var removed = await acknowledgmentRepository.DeactivateAsync(acknowledgmentId, developer.UserEmail, allowAdminApproved: false);
        if (!removed)
        {
            return this.NotFound(new ProblemDetails
            {
                Title = "Acknowledgment not found.",
                Detail = "It may not exist, already be inactive, or be admin-approved (cannot be removed by developer)."
            });
        }

        logger.LogInformation("Developer {Email} removed acknowledgment {AckId} from job {JobId}",
            developer.UserEmail, acknowledgmentId, jobId);

        return this.NoContent();
    }

    /// <summary>Submits feedback (positive/negative) for a completed review.</summary>
    [HttpPost("{jobId}/feedback")]
    [ProducesResponseType(201)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(404)]
    [ProducesResponseType<ProblemDetails>(409)]
    public async Task<IActionResult> SubmitFeedback(string jobId, [FromBody] ReviewFeedbackRequest request)
    {
        var developer = await authService.AuthenticateDeveloperAsync(HttpContext);
        if (developer is null)
        {
            return this.Unauthorized(new ProblemDetails { Title = "Invalid or missing API key." });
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
            return this.BadRequest(new ProblemDetails { Title = "Cannot provide feedback for incomplete jobs." });
        }

        var rating = request.Rating.ToLower();
        if (rating is not "positive" and not "negative")
        {
            return this.BadRequest(new ProblemDetails
            {
                Title = "Invalid rating.",
                Detail = "Rating must be 'positive' or 'negative'."
            });
        }

        if (job.RequesterEmail != developer.UserEmail)
        {
            return this.BadRequest(new ProblemDetails
            { Title = "You can only leave feedback on your own reviews." });
        }

        var existing = await jobRepository.GetFeedbackAsync(jobId);
        if (existing is not null)
        {
            return this.Conflict(new ProblemDetails
            { Title = "Feedback already submitted for this review." });
        }

        var feedback = new ReviewFeedback
        {
            Id = Guid.NewGuid().ToString(),
            JobId = jobId,
            UserEmail = developer.UserEmail,
            Rating = rating,
            Comment = request.Comment?.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        await jobRepository.InsertFeedbackAsync(feedback);
        logger.LogInformation("Feedback received for {JobId}: {Rating}", jobId, feedback.Rating);

        return this.Created($"/api/reviews/{jobId}/feedback", new { success = true });
    }
}
