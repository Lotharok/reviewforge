using CodeReview.Models;

namespace CodeReview.Services;

/// <summary>
/// Sends notifications to chat platforms (Rocket.Chat or similar).
/// </summary>
public interface IChatNotificationService
{
    /// <summary>
    /// Gets whether the chat notification service is properly configured.
    /// </summary>
    bool IsConfigured { get; }

    /// <summary>
    /// Sends a notification to the developer when their code review completes.
    /// Delivers to the developer's chat handle (if any) and all configured channels.
    /// </summary>
    Task NotifyReviewCompletedAsync(ReviewJob job);

    /// <summary>
    /// Sends an alert to the owner when a code review job fails.
    /// </summary>
    Task NotifyReviewFailedAsync(ReviewJob job, string error);
}
