using System.Security.Cryptography;
using System.Text;
using CodeReview.Data;
using CodeReview.Models;

namespace CodeReview.Services;

/// <summary>
/// Manages API key lifecycle including creation, validation, and deactivation.
/// Handles SHA-256 hashing for secure storage of API keys.
/// </summary>
public class ApiKeyService(IApiKeyRepository repository, ILogger<ApiKeyService> logger)
{
    /// <summary>
    /// Generates a new API key, stores the hash, returns the plain key (shown only once).
    /// </summary>
    /// <summary>
    /// Creates a new API key for a developer.
    /// Generates a unique key, hashes it, and stores the hash in the database.
    /// </summary>
    /// <param name="userName">The display name of the developer.</param>
    /// <param name="userEmail">The email address that will be associated with the key.</param>
    /// <param name="chatHandle">Optional chat handle for notifications.</param>
    /// <returns>A tuple containing the stored API key record and the plain text key (shown only once).</returns>
    public async Task<(ApiKey stored, string plainKey)> CreateAsync(
        string userName, string userEmail, string? chatHandle = null)
    {
        var plainKey = GeneratePlainKey();
        var hash = HashKey(plainKey);

        var key = new ApiKey
        {
            Id = Guid.NewGuid().ToString(),
            UserName = userName,
            UserEmail = userEmail,
            KeyHash = hash,
            ChatHandle = chatHandle?.Trim(),
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };

        await repository.InsertAsync(key);
        logger.LogInformation("API key created for {UserName} <{UserEmail}>", userName, userEmail);

        return (key, plainKey);
    }

    /// <summary>
    /// Validates an incoming API key header and returns the associated developer, or null if invalid.
    /// </summary>
    /// <param name="plainKey">The plain text API key to validate.</param>
    /// <returns>The API key record if valid and active, null otherwise.</returns>
    public async Task<ApiKey?> ValidateAsync(string plainKey)
    {
        if (string.IsNullOrWhiteSpace(plainKey))
        {
            return null;
        }

        var hash = HashKey(plainKey);
        return await repository.FindByHashAsync(hash);
    }

    /// <summary>
    /// Deactivates an API key, preventing further use.
    /// Soft delete - the key remains in the database but is marked as inactive.
    /// </summary>
    /// <param name="keyId">The unique identifier of the API key to deactivate.</param>
    public async Task DeactivateAsync(string keyId) =>
        await repository.DeactivateAsync(keyId);

    public async Task<IEnumerable<ApiKey>> GetAllActiveAsync() =>
        await repository.GetAllActiveAsync();

    private static string GeneratePlainKey()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return "cr_" + Convert.ToBase64String(bytes)
            .Replace("+", "")
            .Replace("/", "")
            .Replace("=", "")
            [..40];
    }

    private static string HashKey(string key)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        return Convert.ToHexString(bytes).ToLower();
    }
}
