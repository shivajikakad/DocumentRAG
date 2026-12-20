
using Microsoft.Data.Sqlite;

namespace DocumentRAG.API.Infrastructure.Database;

public sealed class SqliteConnectionFactory
    : ISqliteConnectionFactory
{
    private readonly string _connectionString;
    private readonly string _extensionPath;

    public SqliteConnectionFactory(
        IConfiguration configuration)
        : this(
            configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException(
                    "SQLite connection string is missing."),
            Path.Combine(
                AppContext.BaseDirectory,
                "Native",
                "sqlite-vec",
                "vec0.dll"))
    {
    }

    public SqliteConnectionFactory(
        string connectionString,
        string? extensionPath = null)
    {
        _connectionString = connectionString;
        _extensionPath = extensionPath ?? Path.Combine(
            AppContext.BaseDirectory,
            "Native",
            "sqlite-vec",
            "vec0.dll");
    }

    public async Task<SqliteConnection> OpenConnectionAsync(
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_extensionPath))
        {
            throw new FileNotFoundException(
                "sqlite-vec extension not found.",
                _extensionPath);
        }

        var connection = new SqliteConnection(_connectionString);

        try
        {
            await connection.OpenAsync(cancellationToken);

            connection.EnableExtensions(true);

            try
            {
                connection.LoadExtension(
                    _extensionPath,
                    "sqlite3_vec_init");
            }
            finally
            {
                connection.EnableExtensions(false);
            }

            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
