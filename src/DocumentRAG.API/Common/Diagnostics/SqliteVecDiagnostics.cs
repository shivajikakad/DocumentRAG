
using Microsoft.Data.Sqlite;

public static class SqliteVecDiagnostics
{
    public static async Task<string> GetVersionAsync(
        string connectionString,
        string extensionPath,
        CancellationToken cancellationToken = default)
    {
        var fullPath = Path.GetFullPath(extensionPath);

        if (!File.Exists(fullPath))
            throw new FileNotFoundException(
                "sqlite-vec DLL not found.", fullPath);

        await using var connection =
            new SqliteConnection(connectionString);

        await connection.OpenAsync(cancellationToken);

        // Enable extension loading only while loading the trusted DLL.
        connection.EnableExtensions(true);

        try
        {
            connection.LoadExtension(
                fullPath,
                "sqlite3_vec_init");
        }
        finally
        {
            connection.EnableExtensions(false);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = @"SELECT vec_version();";

        var result = await command.ExecuteScalarAsync(
            cancellationToken);

        return Convert.ToString(result)
            ?? throw new InvalidOperationException(
                "sqlite-vec returned no version.");
    }

    public static async Task<bool> HasDocumentChunksTableAsync(
        string connectionString,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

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
