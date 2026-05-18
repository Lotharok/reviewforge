using CodeReview.Models;
using Dapper;

namespace CodeReview.Data;

/// <summary>
/// Repository interface for managing API keys in the database.
/// Provides methods for finding, storing, and deactivating developer API keys.
/// </summary>
public interface IApiKeyRepository
{
    /// <summary>Finds an API key by its SHA-256 hash.</summary>
    Task<ApiKey?> FindByHashAsync(string keyHash);

    /// <summary>Retrieves an API key by its unique identifier.</summary>
    Task<ApiKey?> GetByIdAsync(string id);

    /// <summary>Finds an active API key associated with a specific email address.</summary>
    Task<ApiKey?> FindByEmailAsync(string email);

    /// <summary>Finds an active API key associated with a specific chat handle.</summary>
    Task<ApiKey?> FindByChatHandleAsync(string chatHandle);

    /// <summary>Inserts a new API key into the database.</summary>
    Task InsertAsync(ApiKey key);

    /// <summary>Deactivates an API key to prevent further use.</summary>
    Task DeactivateAsync(string id);

    /// <summary>Gets all currently active API keys.</summary>
    Task<IEnumerable<ApiKey>> GetAllActiveAsync();
}

/// <summary>
/// Concrete implementation of IApiKeyRepository using Dapper with SQLite.
/// Handles secure storage and retrieval of hashed API keys.
/// </summary>
public class ApiKeyRepository(IDbConnectionFactory connectionFactory) : IApiKeyRepository
{
    public async Task<ApiKey?> FindByHashAsync(string keyHash)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();
        return await conn.QueryFirstOrDefaultAsync<ApiKey>(
            "SELECT * FROM ApiKeys WHERE KeyHash = @KeyHash AND IsActive = 1",
            new { KeyHash = keyHash });
    }

    public async Task<ApiKey?> GetByIdAsync(string id)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();
        return await conn.QueryFirstOrDefaultAsync<ApiKey>(
            "SELECT * FROM ApiKeys WHERE Id = @Id",
            new { Id = id });
    }

    public async Task<ApiKey?> FindByEmailAsync(string email)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();
        return await conn.QueryFirstOrDefaultAsync<ApiKey>(
            "SELECT * FROM ApiKeys WHERE UserEmail = @Email AND IsActive = 1",
            new { Email = email });
    }

    public async Task<ApiKey?> FindByChatHandleAsync(string chatHandle)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();
        return await conn.QueryFirstOrDefaultAsync<ApiKey>(
            "SELECT * FROM ApiKeys WHERE ChatHandle = @ChatHandle AND IsActive = 1",
            new { ChatHandle = chatHandle });
    }

    public async Task InsertAsync(ApiKey key)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();
        await conn.ExecuteAsync("""
            INSERT INTO ApiKeys (Id, UserName, UserEmail, KeyHash, ChatHandle, CreatedAt, IsActive)
            VALUES (@Id, @UserName, @UserEmail, @KeyHash, @ChatHandle, @CreatedAt, @IsActive)
        """, new
        {
            key.Id,
            key.UserName,
            key.UserEmail,
            key.KeyHash,
            key.ChatHandle,
            CreatedAt = key.CreatedAt.ToString("O"),
            IsActive = key.IsActive ? 1 : 0
        });
    }

    public async Task DeactivateAsync(string id)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();
        await conn.ExecuteAsync(
            "UPDATE ApiKeys SET IsActive = 0 WHERE Id = @Id",
            new { Id = id });
    }

    public async Task<IEnumerable<ApiKey>> GetAllActiveAsync()
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();
        return await conn.QueryAsync<ApiKey>(
            "SELECT * FROM ApiKeys WHERE IsActive = 1 ORDER BY CreatedAt DESC");
    }
}
