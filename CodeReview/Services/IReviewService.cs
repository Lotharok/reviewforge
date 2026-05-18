using CodeReview.Models;

namespace CodeReview.Services;

/// <summary>
/// Service interface for creating and managing code review jobs.
/// </summary>
public interface IReviewService
{
    /// <summary>
    /// Creates a new code review job for a developer.
    /// </summary>
    /// <param name="request">The review creation request.</param>
    /// <param name="requester">The API key of the requesting developer.</param>
    /// <returns>A result indicating success with the created job, or failure with error details.</returns>
    Task<ReviewResult<ReviewJob>> CreateReviewAsync(CreateReviewRequest request, ApiKey requester);

    /// <summary>
    /// Creates a new code review job on behalf of a developer (admin operation).
    /// </summary>
    /// <param name="request">The admin review creation request.</param>
    /// <returns>A result indicating success with the created job, or failure with error details.</returns>
    Task<ReviewResult<ReviewJob>> CreateReviewOnBehalfAsync(AdminReviewRequest request);
}
