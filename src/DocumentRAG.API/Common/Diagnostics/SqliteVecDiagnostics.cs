
using DocumentRAG.API.Infrastructure.Database;

public static class SqliteVecDiagnostics
{
    public static Task<string> GetVersionAsync(
        string connectionString,
        string extensionPath,
        CancellationToken cancellationToken = default)
    {
        var factory = new SqliteConnectionFactory(
            connectionString,
            extensionPath);

        return GetVersionAsync(factory, cancellationToken);
    }

    public static async Task<string> GetVersionAsync(
        ISqliteConnectionFactory connectionFactory,
        CancellationToken cancellationToken = default)
    {
        await using var connection =
            await connectionFactory.OpenConnectionAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = @"SELECT vec_version();";

        var result = await command.ExecuteScalarAsync(
            cancellationToken);

        return Convert.ToString(result)
            ?? throw new InvalidOperationException(
                "sqlite-vec returned no version.");
    }

    public static Task<bool> HasDocumentChunksTableAsync(
        string connectionString,
        CancellationToken cancellationToken = default)
    {
        var factory = new SqliteConnectionFactory(connectionString);

        return HasDocumentChunksTableAsync(factory, cancellationToken);
    }

    public static async Task<bool> HasDocumentChunksTableAsync(
        ISqliteConnectionFactory connectionFactory,
        CancellationToken cancellationToken = default)
    {
        await using var connection =
            await connectionFactory.OpenConnectionAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = @"SELECT EXISTS (
    SELECT 1
    FROM sqlite_master
    WHERE type = 'table'
      AND name = 'vec_document_chunks'
)";

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(result) == 1;
    }
}
