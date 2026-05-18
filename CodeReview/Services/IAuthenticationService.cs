using CodeReview.Models;

namespace CodeReview.Services;

/// <summary>
/// Service interface for authentication and authorization operations.
/// </summary>
public interface IAuthenticationService
{
    /// <summary>
    /// Authenticates a developer based on the API key in the request headers.
    /// </summary>
    /// <param name="context">The HTTP context containing request headers.</param>
    /// <returns>The authenticated developer's API key, or null if authentication fails.</returns>
    Task<ApiKey?> AuthenticateDeveloperAsync(HttpContext context);

    /// <summary>
    /// Checks if the request is authorized as an admin.
    /// </summary>
    /// <param name="context">The HTTP context containing request headers and configuration.</param>
    /// <returns>True if the admin key is valid, false otherwise.</returns>
    bool AuthenticateAdmin(HttpContext context);
}
