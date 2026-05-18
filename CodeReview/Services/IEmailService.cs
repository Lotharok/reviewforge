using CodeReview.Models;

namespace CodeReview.Services;

/// <summary>
/// Sends email notifications for code review events.
/// </summary>
public interface IEmailService
{
    /// <summary>
    /// Sends a code review report email to the developer and optionally to the owner.
    /// </summary>
    Task SendReviewReportAsync(ReviewJob job, string reportContent);

    /// <summary>
    /// Sends an error notification email to the owner when a review job fails.
    /// </summary>
    Task SendErrorNotificationAsync(ReviewJob job, string error);

    /// <summary>
    /// Sends a raw email with custom subject and body.
    /// </summary>
    Task SendRawAsync(IEnumerable<string> recipients, string subject, string body);
}
