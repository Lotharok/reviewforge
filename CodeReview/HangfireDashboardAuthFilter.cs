using Hangfire.Dashboard;
using Hangfire.States;
using Hangfire.Storage;

namespace CodeReview;

/// <summary>
/// Dashboard authorization filter that allows all requests.
/// Used when Hangfire dashboard is behind other authentication mechanisms.
/// </summary>
public class HangfireAllowAllFilter : IDashboardAuthorizationFilter
{
    /// <summary>Authorizes the dashboard request. Always returns true.</summary>
    public bool Authorize(DashboardContext context) => true;
}

/// <summary>
/// Helper class for managing Hangfire dashboard authentication.
/// Supports multi-method authentication via query string, headers, or cookies.
/// </summary>
public static class HangfireAuthHelper
{
    private const string CookieName = "hf_admin";

    /// <summary>
    /// Checks if the request has admin access via:
    /// 1. Query string (?key=...) — sets a session cookie on match
    /// 2. Header (X-Master-Key)
    /// 3. Previously set session cookie
    /// This solves the problem of Hangfire's internal navigation dropping the query string.
    /// </summary>
    public static bool HasMasterKey(DashboardContext context, string masterKey)
    {
        if (string.IsNullOrWhiteSpace(masterKey))
        {
            return false;
        }

        var httpContext = context.GetHttpContext();

        // 1. Query string — validate and set cookie for subsequent requests
        if (httpContext.Request.Query.TryGetValue("key", out var queryKey) && queryKey == masterKey)
        {
            httpContext.Response.Cookies.Append(CookieName, GenerateToken(masterKey), new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                IsEssential = true
                // No Expires = session cookie (browser close clears it)
            });
            return true;
        }

        // 2. Header — useful for API/scripted access
        if (httpContext.Request.Headers.TryGetValue("X-Master-Key", out var headerKey) && headerKey == masterKey)
        {
            return true;
        }

        // 3. Session cookie — set by a previous query string auth
        if (httpContext.Request.Cookies.TryGetValue(CookieName, out var cookie) && cookie == GenerateToken(masterKey))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Generates a simple HMAC-like token from the master key so we don't store the raw key in the cookie.
    /// Uses SHA-256 hashing for security.
    /// </summary>
    /// <param name="masterKey">The master key to hash into a token.</param>
    /// <returns>A hex-encoded token derived from the master key.</returns>
    private static string GenerateToken(string masterKey)
    {
        var key = System.Text.Encoding.UTF8.GetBytes(masterKey);
        var data = System.Text.Encoding.UTF8.GetBytes("hf_dashboard_auth");
        var bytes = System.Security.Cryptography.HMACSHA256.HashData(key, data);
        return Convert.ToHexStringLower(bytes);
    }
}

/// <summary>
/// Apply state filter that sets expiration on succeeded jobs.
/// Succeeded jobs expire after 7 days; failed jobs are kept indefinitely for investigation.
/// Implements IApplyStateFilter to hook into Hangfire's state application process.
/// </summary>
public class HangfireJobRetentionFilter : IApplyStateFilter
{
    private static readonly TimeSpan SucceededExpiration = TimeSpan.FromDays(7);

    /// <summary>
    /// Called when a new state is being applied to a job.
    /// Sets expiration timeout for succeeded jobs to enable automatic cleanup.
    /// </summary>
    /// <param name="context">The apply state context containing job information.</param>
    /// <param name="transaction">The transaction for atomic operations.</param>
    public void OnStateApplied(ApplyStateContext context, IWriteOnlyTransaction transaction)
    {
        if (context.NewState is SucceededState)
        {
            // Use transaction.ExpireJob directly — context.JobExpirationTimeout
            // is not handled correctly by Hangfire.Storage.SQLite, resulting in
            // DateTime.MinValue (displayed as "2025 years ago" in the dashboard).
            context.JobExpirationTimeout = SucceededExpiration;
            transaction.ExpireJob(context.BackgroundJob.Id, SucceededExpiration);
        }
    }

    /// <summary>
    /// Called when a state is being unapplied from a job.
    /// Currently not implemented as no action is needed on state removal.
    /// </summary>
    /// <param name="context">The apply state context containing job information.</param>
    /// <param name="transaction">The transaction for atomic operations.</param>
    public void OnStateUnapplied(ApplyStateContext context, IWriteOnlyTransaction transaction)
    {
    }
}
