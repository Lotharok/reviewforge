using CodeReview.Models;

namespace CodeReview.Services;

public class AuthenticationService(
    ApiKeyService apiKeyService,
    IConfiguration configuration) : IAuthenticationService
{
    public async Task<ApiKey?> AuthenticateDeveloperAsync(HttpContext context)
    {
        if (!context.Request.Headers.TryGetValue("X-API-Key", out var apiKeyHeader))
        {
            return null;
        }

        return await apiKeyService.ValidateAsync(apiKeyHeader!);
    }

    public bool AuthenticateAdmin(HttpContext context)
    {
        var masterKey = configuration["Admin:MasterKey"];
        if (string.IsNullOrWhiteSpace(masterKey))
        {
            return false;
        }

        context.Request.Headers.TryGetValue("X-Admin-Key", out var incoming);
        return incoming.ToString() == masterKey;
    }
}
