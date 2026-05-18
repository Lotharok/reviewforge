namespace CodeReview.Models;

/// <summary>
/// Represents the status of a code review job in the processing pipeline.
/// </summary>
public enum JobStatus
{
    /// <summary>The job has been queued and is waiting to be processed.</summary>
    Queued,

    /// <summary>The job is currently being processed by a worker.</summary>
    Processing,

    /// <summary>The job has completed successfully.</summary>
    Completed,

    /// <summary>The job failed during processing.</summary>
    Failed
}

/// <summary>
/// Represents a code review job submitted for processing.
/// Contains all metadata needed to perform and track a code review.
/// </summary>
public class ReviewJob
{
    /// <summary>Gets or sets the unique identifier for this review job.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>Gets or sets the project name containing the repository.</summary>
    public string Project { get; set; } = string.Empty;

    /// <summary>Gets or sets the repository name within the project.</summary>
    public string Repository { get; set; } = string.Empty;

    /// <summary>Gets or sets the feature branch to be reviewed.</summary>
    public string Branch { get; set; } = string.Empty;

    /// <summary>Gets or sets the target branch to compare against (default: "develop").</summary>
    public string TargetBranch { get; set; } = "develop";

    /// <summary>Gets or sets the review profile that defines criteria and rules.</summary>
    public string Profile { get; set; } = string.Empty;

    /// <summary>Gets or sets the current processing status of the job.</summary>
    public JobStatus Status { get; set; } = JobStatus.Queued;

    /// <summary>Gets or sets the ID of the developer who requested the review.</summary>
    public string RequestedById { get; set; } = string.Empty;

    /// <summary>Gets or sets the email address of the requesting developer.</summary>
    public string RequesterEmail { get; set; } = string.Empty;

    /// <summary>Gets or sets the display name of the requesting developer.</summary>
    public string RequesterName { get; set; } = string.Empty;

    /// <summary>Gets or sets the chat handle for sending notifications (e.g., Rocket.Chat username).</summary>
    public string? ChatHandle { get; set; }

    /// <summary>Gets or sets the timestamp when the review was requested.</summary>
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Gets or sets the timestamp when the review completed.</summary>
    public DateTime? CompletedAt { get; set; }

    /// <summary>Gets or sets the error message if the job failed.</summary>
    public string? ErrorMessage { get; set; }

    /// <summary>Gets or sets the file path to the generated report on disk.</summary>
    public string? ReportPath { get; set; }

    /// <summary>Gets or sets the count of blocker-level issues found.</summary>
    public int? BlockerCount { get; set; }

    /// <summary>Gets or sets the count of improvement-level issues found.</summary>
    public int? ImprovementCount { get; set; }

    /// <summary>Gets or sets the count of minor-level issues found.</summary>
    public int? MinorCount { get; set; }

    /// <summary>Gets or sets the final review decision (Approved, Requires Changes, Requires Discussion).</summary>
    public string? Decision { get; set; }

    /// <summary>Gets or sets the iteration number for this branch review (max 3 for developers).</summary>
    public int Iteration { get; set; } = 1;

    /// <summary>
    /// Gets or sets whether this review counts towards the developer's iteration limit and evaluation metrics.
    /// Set to false for informal/progress checks that should not affect the developer's record.
    /// </summary>
    public bool IsFormal { get; set; } = true;

    /// <summary>LLM provider to use (e.g. "Claude", "OpenCode", "Qwen", "Gemini"). When null, uses "Claude".</summary>
    public string? Provider { get; set; }

    /// <summary>Model actually used during execution. Resolved from provider config based on iteration.</summary>
    public string? Model { get; set; }
}

/// <summary>
/// Represents feedback provided by a developer for a completed review.
/// Used to collect quality metrics and improve the review process.
/// </summary>
public class ReviewFeedback
{
    /// <summary>Gets or sets the unique identifier for this feedback.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>Gets or sets the ID of the review job this feedback relates to.</summary>
    public string JobId { get; set; } = string.Empty;

    /// <summary>Gets or sets the email address of the developer providing feedback.</summary>
    public string UserEmail { get; set; } = string.Empty;

    /// <summary>Gets or sets the rating: "positive" or "negative".</summary>
    public string Rating { get; set; } = string.Empty;

    /// <summary>Gets or sets an optional comment with additional details about the feedback.</summary>
    public string? Comment { get; set; }

    /// <summary>Gets or sets the timestamp when the feedback was submitted.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Represents a finding that a developer or admin has acknowledged will not be fixed.
/// Developer acknowledgments (AdminApproved = false) can be replaced by a new submission.
/// Admin acknowledgments (AdminApproved = true) are permanent and bypass LLM evaluation.
/// </summary>
public class FindingAcknowledgment
{
    /// <summary>Gets or sets the unique identifier.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>Gets or sets the job that originated this acknowledgment.</summary>
    public string JobId { get; set; } = string.Empty;

    /// <summary>Gets or sets the project name.</summary>
    public string Project { get; set; } = string.Empty;

    /// <summary>Gets or sets the repository name.</summary>
    public string Repository { get; set; } = string.Empty;

    /// <summary>Gets or sets the branch name.</summary>
    public string Branch { get; set; } = string.Empty;

    /// <summary>Gets or sets the finding title as it appears in the review report.</summary>
    public string FindingTitle { get; set; } = string.Empty;

    /// <summary>Gets or sets the reason this finding will not be corrected.</summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>Gets or sets an optional category hint (e.g., "Mejoras Recomendadas").</summary>
    public string? Category { get; set; }

    /// <summary>Gets or sets the email of the developer who submitted the acknowledgment.</summary>
    public string AcknowledgedBy { get; set; } = string.Empty;

    /// <summary>Gets or sets when this acknowledgment was submitted.</summary>
    public DateTime AcknowledgedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Gets or sets whether this acknowledgment is still active.
    /// Developer acknowledgments are deactivated when a new submission replaces them.
    /// Admin acknowledgments are always considered active regardless of this flag.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Gets or sets whether an admin has approved this acknowledgment, bypassing LLM evaluation.</summary>
    public bool AdminApproved { get; set; }

    /// <summary>Gets or sets the email of the admin who approved this acknowledgment.</summary>
    public string? ApprovedBy { get; set; }

    /// <summary>Gets or sets when the admin approved this acknowledgment.</summary>
    public DateTime? ApprovedAt { get; set; }
}

/// <summary>
/// Response wrapper for the active acknowledgments of a branch.
/// </summary>
public class BranchAcknowledgments
{
    /// <summary>Gets or sets the list of active acknowledged findings.</summary>
    public List<FindingAcknowledgment> Items { get; set; } = [];
}
