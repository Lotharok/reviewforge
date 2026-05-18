using System.ComponentModel.DataAnnotations;

namespace CodeReview.Models;

/// <summary>
/// Represents a paginated response containing a collection of items.
/// Used for API endpoints that return lists with pagination metadata.
/// </summary>
/// <typeparam name="T">The type of items contained in the response.</typeparam>
public class PagedResponse<T>
{
    /// <summary>Gets or sets the collection of items in this page.</summary>
    public IReadOnlyList<T> Items { get; set; } = [];

    /// <summary>Gets or sets the current page number (1-based).</summary>
    public int Page { get; set; }

    /// <summary>Gets or sets the number of items per page.</summary>
    public int PageSize { get; set; }

    /// <summary>Gets or sets the total number of items across all pages.</summary>
    public int Total { get; set; }
}

/// <summary>
/// Request model for submitting a new code review job.
/// </summary>
public class CreateReviewRequest
{
    /// <summary>Project name (e.g. "MyProject" for Azure DevOps, organization/repo for GitHub).</summary>
    [Required]
    [RegularExpression(@"^[a-zA-Z0-9_\-\.\/]+$", ErrorMessage = "Invalid characters in Project.")]
    public string Project { get; set; } = string.Empty;

    /// <summary>Repository name within the project</summary>
    [Required]
    [RegularExpression(@"^[a-zA-Z0-9_\-\.\/]+$", ErrorMessage = "Invalid characters in Repository.")]
    public string Repository { get; set; } = string.Empty;

    /// <summary>Branch to review (will be compared against target branch)</summary>
    [Required]
    [RegularExpression(@"^[a-zA-Z0-9_\-\.\/]+$", ErrorMessage = "Invalid characters in Branch.")]
    public string Branch { get; set; } = string.Empty;

    /// <summary>Target branch to compare against (default: "develop").</summary>
    [RegularExpression(@"^[a-zA-Z0-9_\-\.\/]+$", ErrorMessage = "Invalid characters in TargetBranch.")]
    public string? TargetBranch { get; set; }

    /// <summary>Review profile (optional): multitenant | api-netcore | shared-library | legacy | vue-frontend | vue-library | vue-webcomponent. If omitted, Claude infers it from the diff.</summary>
    public string? Profile { get; set; }

    /// <summary>LLM provider to use (e.g. "Claude", "OpenCode", "Qwen", "Gemini"). If omitted, uses "Claude".</summary>
    [RegularExpression(@"(?i)^(Claude|OpenCode|Qwen|Gemini)$", ErrorMessage = "Invalid Provider. Must be one of: Claude, OpenCode, Qwen, Gemini.")]
    public string? Provider { get; set; }

    /// <summary>Model to use with the selected provider. If omitted, uses the provider's default.</summary>
    [RegularExpression(@"^[a-zA-Z0-9_\-\.\/]+$", ErrorMessage = "Invalid characters in Model.")]
    public string? Model { get; set; }
}

/// <summary>
/// Request model for creating a new developer API key.
/// Requires admin authorization via master key.
/// </summary>
public class CreateApiKeyRequest
{
    /// <summary>Gets or sets the display name of the developer.</summary>
    [Required]
    public string UserName { get; set; } = string.Empty;

    /// <summary>Gets or sets the email address of the developer (used as unique identifier).</summary>
    [Required]
    [EmailAddress]
    public string UserEmail { get; set; } = string.Empty;

    /// <summary>Chat handle for DM notifications (optional, e.g. "juan.perez" for Rocket.Chat).</summary>
    public string? ChatHandle { get; set; }
}

/// <summary>
/// Response model containing review job details returned to API consumers.
/// </summary>
public class ReviewJobResponse
{
    /// <summary>Gets or sets the unique identifier of the review job.</summary>
    public string JobId { get; set; } = string.Empty;

    /// <summary>Gets or sets the current status of the job (Queued, Processing, Completed, Failed).</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>Gets or sets the project name containing the repository.</summary>
    public string Project { get; set; } = string.Empty;

    /// <summary>Gets or sets the repository name within the project.</summary>
    public string Repository { get; set; } = string.Empty;

    /// <summary>Gets or sets the feature branch that was reviewed.</summary>
    public string Branch { get; set; } = string.Empty;

    /// <summary>Gets or sets the target branch used for comparison.</summary>
    public string TargetBranch { get; set; } = "develop";

    /// <summary>Gets or sets the review profile that was applied.</summary>
    public string Profile { get; set; } = string.Empty;

    /// <summary>Gets or sets the timestamp when the review was requested.</summary>
    public DateTime RequestedAt { get; set; }

    /// <summary>Gets or sets the timestamp when the review completed.</summary>
    public DateTime? CompletedAt { get; set; }

    /// <summary>Gets or sets the error message if the job failed.</summary>
    public string? ErrorMessage { get; set; }

    /// <summary>Gets or sets the count of blocker-level issues found.</summary>
    public int? BlockerCount { get; set; }

    /// <summary>Gets or sets the count of improvement-level issues found.</summary>
    public int? ImprovementCount { get; set; }

    /// <summary>Gets or sets the count of minor-level issues found.</summary>
    public int? MinorCount { get; set; }

    /// <summary>Gets or sets the final review decision.</summary>
    public string? Decision { get; set; }

    /// <summary>Gets or sets the iteration number for this branch review.</summary>
    public int Iteration { get; set; }

    /// <summary>Gets or sets whether this review counts towards the developer's evaluation metrics.</summary>
    public bool IsFormal { get; set; } = true;
    public string? Provider { get; set; }
    public string? Model { get; set; }
}

/// <summary>
/// Extended review job response for admin users with additional metadata.
/// </summary>
public class AdminReviewJobResponse : ReviewJobResponse
{
    /// <summary>Gets or sets the ID of the developer who requested the review.</summary>
    public string RequestedById { get; set; } = string.Empty;

    /// <summary>Gets or sets the email address of the requesting developer.</summary>
    public string RequesterEmail { get; set; } = string.Empty;

    /// <summary>Gets or sets the display name of the requesting developer.</summary>
    public string RequesterName { get; set; } = string.Empty;

    /// <summary>Gets or sets the chat handle for notifications.</summary>
    public string? ChatHandle { get; set; }

    /// <summary>Gets or sets the file path to the generated report on disk.</summary>
    public string? ReportPath { get; set; }
}

/// <summary>
/// Request model for listing review jobs with pagination and filters.
/// </summary>
public class ReviewJobListRequest
{
    /// <summary>Gets or sets the page number to retrieve (default: 1).</summary>
    public int Page { get; set; } = 1;

    /// <summary>Gets or sets the number of items per page (default: 20, max: 100).</summary>
    public int PageSize { get; set; } = 20;

    /// <summary>Gets or sets an optional repository filter.</summary>
    public string? Repository { get; set; }

    /// <summary>Gets or sets an optional branch filter.</summary>
    public string? Branch { get; set; }
}

/// <summary>
/// Extended review job list request for admin users with additional filters.
/// </summary>
public class AdminReviewJobListRequest : ReviewJobListRequest
{
    /// <summary>Gets or sets an optional developer email filter.</summary>
    [EmailAddress]
    public string? RequesterEmail { get; set; }

    /// <summary>Gets or sets an optional chat handle filter.</summary>
    public string? ChatHandle { get; set; }
}

/// <summary>
/// Request model for admin users to submit reviews on behalf of developers.
/// </summary>
public class AdminReviewRequest
{
    /// <summary>Project name.</summary>
    [Required]
    [RegularExpression(@"^[a-zA-Z0-9_\-\.\/]+$", ErrorMessage = "Invalid characters in Project.")]
    public string Project { get; set; } = string.Empty;

    /// <summary>Repository name within the project.</summary>
    [Required]
    [RegularExpression(@"^[a-zA-Z0-9_\-\.\/]+$", ErrorMessage = "Invalid characters in Repository.")]
    public string Repository { get; set; } = string.Empty;

    /// <summary>Branch to review.</summary>
    [Required]
    [RegularExpression(@"^[a-zA-Z0-9_\-\.\/]+$", ErrorMessage = "Invalid characters in Branch.")]
    public string Branch { get; set; } = string.Empty;

    /// <summary>Target branch to compare against (default: "develop").</summary>
    [RegularExpression(@"^[a-zA-Z0-9_\-\.\/]+$", ErrorMessage = "Invalid characters in TargetBranch.")]
    public string? TargetBranch { get; set; }

    /// <summary>Review profile (optional).</summary>
    public string? Profile { get; set; }

    /// <summary>LLM provider to use (e.g. "Claude", "OpenCode", "Qwen", "Gemini"). If omitted, uses "Claude".</summary>
    [RegularExpression(@"(?i)^(Claude|OpenCode|Qwen|Gemini)$", ErrorMessage = "Invalid Provider. Must be one of: Claude, OpenCode, Qwen, Gemini.")]
    public string? Provider { get; set; }

    /// <summary>Model to use with the selected provider. If omitted, uses the provider's default.</summary>
    [RegularExpression(@"^[a-zA-Z0-9_\-\.\/]+$", ErrorMessage = "Invalid characters in Model.")]
    public string? Model { get; set; }

    /// <summary>Developer chat handle to attribute this review to.</summary>
    public string? ChatHandle { get; set; }

    /// <summary>Developer email to attribute this review to. Optional fallback for backward compatibility.</summary>
    [EmailAddress]
    public string? DeveloperEmail { get; set; }

    /// <summary>
    /// If true (default), the review counts towards the developer's iteration limit and evaluation metrics.
    /// Set to false for informal/progress checks that should not affect the developer's record.
    /// </summary>
    public bool Formal { get; set; } = true;
}

/// <summary>
/// Request model for generating code review insights reports.
/// Can generate team-wide or per-developer insights.
/// </summary>
public class InsightsRequest
{
    /// <summary>Gets or sets the scope: "team" for team-wide insights, "developer" for specific developer.</summary>
    [Required]
    public string Scope { get; set; } = "team";

    /// <summary>Required when scope is "developer".</summary>
    [EmailAddress]
    public string? Email { get; set; }

    /// <summary>Start date (default: 30 days ago).</summary>
    public DateTime? FromDate { get; set; }

    /// <summary>End date (default: today).</summary>
    public DateTime? ToDate { get; set; }
}

/// <summary>
/// A single finding that the developer is acknowledging will not be fixed.
/// </summary>
public class AcknowledgedFindingRequest
{
    /// <summary>Gets or sets the finding title as it appears in the review report (or a unique substring).</summary>
    [Required, MaxLength(300)]
    public string FindingTitle { get; set; } = string.Empty;

    /// <summary>Gets or sets the reason this finding will not be corrected (business decision, team convention, effort, etc.).</summary>
    [Required, MaxLength(1000)]
    public string Reason { get; set; } = string.Empty;

    /// <summary>Gets or sets an optional category hint to help the LLM locate the finding (e.g., "Mejoras Recomendadas").</summary>
    public string? Category { get; set; }
}

/// <summary>
/// Request model for adding new acknowledged findings.
/// This is an append operation — existing acknowledgments are not modified.
/// To remove a specific acknowledgment, use DELETE /{jobId}/acknowledge/{ackId}.
/// </summary>
public class AcknowledgeFindingsRequest
{
    /// <summary>Gets or sets the list of findings to acknowledge. An empty list is a no-op.</summary>
    public List<AcknowledgedFindingRequest> Findings { get; set; } = [];
}

/// <summary>
/// Request model for submitting feedback on a completed review.
/// </summary>
public class ReviewFeedbackRequest
{
    /// <summary>Gets or sets the rating: "positive" or "negative".</summary>
    [Required]
    public string Rating { get; set; } = string.Empty;

    /// <summary>Optional comment about the review quality.</summary>
    public string? Comment { get; set; }
}

/// <summary>
/// Response model containing developer statistics and performance metrics.
/// </summary>
public class DeveloperStatsResponse
{
    /// <summary>Gets or sets the display name of the developer.</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>Gets or sets the email address of the developer.</summary>
    public string UserEmail { get; set; } = string.Empty;

    /// <summary>Gets or sets the total number of reviews submitted by this developer.</summary>
    public int TotalReviews { get; set; }

    /// <summary>Gets or sets the number of reviews that were approved.</summary>
    public int Approved { get; set; }

    /// <summary>Gets or sets the number of reviews that required changes.</summary>
    public int RequiresChanges { get; set; }

    /// <summary>Gets or sets the number of reviews that required discussion.</summary>
    public int RequiresDiscussion { get; set; }

    /// <summary>Gets or sets the approval rate as a percentage.</summary>
    public double ApprovalRate { get; set; }

    /// <summary>Gets or sets the average number of blockers per review.</summary>
    public double AvgBlockers { get; set; }

    /// <summary>Gets or sets the average number of improvements per review.</summary>
    public double AvgImprovements { get; set; }

    /// <summary>Gets or sets the average number of minor issues per review.</summary>
    public double AvgMinor { get; set; }

    /// <summary>Gets or sets the number of branches that reached the maximum iteration limit.</summary>
    public int BranchesAtIterationLimit { get; set; }

    /// <summary>Gets or sets the total number of feedback submissions provided by this developer.</summary>
    public int TotalFeedbackGiven { get; set; }

    /// <summary>Gets or sets the number of positive feedback submissions.</summary>
    public int PositiveFeedback { get; set; }

    /// <summary>Gets or sets the number of negative feedback submissions.</summary>
    public int NegativeFeedback { get; set; }
}

/// <summary>
/// Response model returned when creating a new API key.
/// Contains the plain text API key that is shown only once.
/// </summary>
public class CreateApiKeyResponse
{
    /// <summary>Gets or sets the unique identifier of the created key.</summary>
    public string KeyId { get; set; } = string.Empty;

    /// <summary>Gets or sets the plain text API key value (shown only once).</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Gets or sets the display name of the developer.</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>Gets or sets the email address of the developer.</summary>
    public string UserEmail { get; set; } = string.Empty;
    public string Message { get; set; } = "Save this API key, it cannot be retrieved later.";
}
