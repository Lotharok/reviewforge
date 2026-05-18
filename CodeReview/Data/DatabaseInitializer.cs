using System.Reflection;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CodeReview.Data;

/// <summary>
/// Initializes the SQLite database by executing migration scripts in order.
/// Tracks applied migrations to support incremental updates.
/// </summary>
public class DatabaseInitializer(IDbConnectionFactory connectionFactory, ILogger<DatabaseInitializer> logger)
{
    private const string MigrationsTableName = "__MigrationsHistory";
    private const string MigrationsResourcePrefix = "CodeReview.Data.Migrations.";

    /// <summary>
    /// Initializes the database by applying all pending migrations.
    /// </summary>
    public async Task InitializeAsync()
    {
        logger.LogInformation("Initializing database...");

        await using var connection = connectionFactory.Create();
        await connection.OpenAsync();

        // Enable WAL mode for better durability and concurrent access
        await connection.ExecuteAsync("PRAGMA journal_mode=WAL;");
        logger.LogInformation("WAL mode enabled.");

        // Ensure migrations tracking table exists
        await EnsureMigrationsTableAsync(connection);

        // Get list of applied migrations
        var appliedMigrations = await GetAppliedMigrationsAsync(connection);

        // Find and apply pending migrations
        var assembly = Assembly.GetExecutingAssembly();
        var migrationResources = assembly.GetManifestResourceNames()
            .Where(r => r.StartsWith(MigrationsResourcePrefix) && r.EndsWith(".sql"))
            .OrderBy(r => r)
            .ToArray();

        foreach (var resource in migrationResources)
        {
            var migrationName = ExtractMigrationName(resource);

            if (appliedMigrations.Contains(migrationName))
            {
                logger.LogDebug("Migration {Migration} already applied. Skipping.", migrationName);
                continue;
            }

            logger.LogInformation("Applying migration {Migration}...", migrationName);

            await using var stream = assembly.GetManifestResourceStream(resource);
            if (stream is null)
            {
                throw new InvalidOperationException($"Could not find migration resource: {resource}");
            }

            using var reader = new StreamReader(stream);
            var sql = await reader.ReadToEndAsync();

            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();
            try
            {
                await connection.ExecuteAsync(sql, null, transaction);
                await RecordMigrationAsync(connection, transaction, migrationName);
                await transaction.CommitAsync();

                logger.LogInformation("Migration {Migration} applied successfully.", migrationName);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                logger.LogError(ex, "Failed to apply migration {Migration}. Rolling back.", migrationName);
                throw;
            }
        }

        logger.LogInformation("Database initialized successfully. Total migrations applied: {Count}",
            migrationResources.Length);
    }

    private async Task EnsureMigrationsTableAsync(SqliteConnection connection)
    {
        await connection.ExecuteAsync($$"""
            CREATE TABLE IF NOT EXISTS {{MigrationsTableName}} (
                MigrationId    TEXT PRIMARY KEY,
                AppliedAt      TEXT NOT NULL DEFAULT (datetime('now'))
            );
            """);
    }

    private async Task<List<string>> GetAppliedMigrationsAsync(SqliteConnection connection)
    {
        var migrations = await connection.QueryAsync<string>(
            $"SELECT MigrationId FROM {MigrationsTableName} ORDER BY MigrationId");
        return migrations.ToList();
    }

    private async Task RecordMigrationAsync(SqliteConnection connection, SqliteTransaction transaction, string migrationId)
    {
        await connection.ExecuteAsync(
            $"INSERT INTO {MigrationsTableName} (MigrationId, AppliedAt) VALUES (@MigrationId, datetime('now'))",
            new { MigrationId = migrationId },
            transaction);
    }

    private static string ExtractMigrationName(string resourcePath)
    {
        // Extract migration name from resource path
        // e.g., "CodeReview.Data.Migrations.001_Initial_Schema.sql" -> "001_Initial_Schema"
        return resourcePath[MigrationsResourcePrefix.Length..^4]; // Remove prefix and ".sql" extension
    }
}
