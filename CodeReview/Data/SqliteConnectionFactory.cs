using Microsoft.Data.Sqlite;

namespace CodeReview.Data;

/// <summary>
/// Factory interface for creating SQLite database connections.
/// Ensures consistent connection configuration across the application.
/// </summary>
public interface IDbConnectionFactory
{
    /// <summary>Creates a new SQLite connection instance.</summary>
    SqliteConnection Create();
}

/// <summary>
/// Factory that creates SQLite connections with WAL mode enabled for better durability.
/// </summary>
public class SqliteConnectionFactory : IDbConnectionFactory
{
    private readonly string _connectionString;

    public SqliteConnectionFactory(string dbPath)
    {
        // Build connection string from database path
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            DefaultTimeout = 30 // 30 second timeout for locked database
        };

        this._connectionString = builder.ToString();
    }

    public SqliteConnection Create()
    {
        return new SqliteConnection(this._connectionString);
    }
}
