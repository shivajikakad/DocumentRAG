using DocumentRAG.API.Features.Documents.Models;
using Microsoft.Data.Sqlite;

namespace DocumentRAG.API.Features.Documents.Data;

public class DocumentStore
{
    private readonly string _connectionString;
    private readonly string _vecExtensionPath;

    public string ConnectionString => _connectionString;

    public DocumentStore(IWebHostEnvironment environment)
    {
        var folder = Path.Combine(
            environment.ContentRootPath, "App_Data");

        Directory.CreateDirectory(folder);

        var dbPath = Path.Combine(folder, "documentrag.db");

        _connectionString = $"Data Source={dbPath}";

        _vecExtensionPath = Path.Combine(
            AppContext.BaseDirectory,
            "Native",
            "sqlite-vec",
            "vec0.dll");
    }

    private SqliteConnection CreateConnection()
        => new(_connectionString);

    public async Task InitializeAsync()
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        // Load the vec0 extension
        connection.EnableExtensions(true);
        try
        {
            connection.LoadExtension(
                _vecExtensionPath,
                "sqlite3_vec_init");
        }
        finally
        {
            connection.EnableExtensions(false);
        }

        var command = connection.CreateCommand();

        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Documents (
                Id TEXT PRIMARY KEY,
                FileName TEXT NOT NULL,
                StoredFileName TEXT NOT NULL,
                FileSize INTEGER NOT NULL,
                UploadedAt TEXT NOT NULL,
                ExtractedText TEXT NOT NULL
            );

                     CREATE TABLE IF NOT EXISTS DocumentChunks (
                Id TEXT PRIMARY KEY,
                DocumentId TEXT NOT NULL,
                ChunkIndex INTEGER NOT NULL,
                Content TEXT NOT NULL,
                FOREIGN KEY (DocumentId)
                    REFERENCES Documents(Id) ON DELETE CASCADE,
                UNIQUE(DocumentId, ChunkIndex)
            );

            CREATE INDEX IF NOT EXISTS IX_DocumentChunks_DocumentId
            ON DocumentChunks(DocumentId);


            CREATE TABLE IF NOT EXISTS VectorChunkMap
            (
                VectorRowId INTEGER PRIMARY KEY AUTOINCREMENT,
                ChunkId TEXT NOT NULL UNIQUE,
                DocumentId TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS IX_VectorChunkMap_DocumentId
            ON VectorChunkMap(DocumentId);

            CREATE VIRTUAL TABLE IF NOT EXISTS vec_document_chunks
            USING vec0
            (
                embedding FLOAT[768] distance_metric=cosine,
                document_id TEXT
            );
            """;

        await command.ExecuteNonQueryAsync();

        var checkCommand = connection.CreateCommand();
        checkCommand.CommandText = "PRAGMA table_info(DocumentChunks);";

        var hasEmbeddingColumn = false;

        await using (var reader = await checkCommand.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                if (reader.GetString(1) == "EmbeddingJson")
                {
                    hasEmbeddingColumn = true;
                    break;
                }
            }
        }

        if (!hasEmbeddingColumn)
        {
            var alterCommand = connection.CreateCommand();
            alterCommand.CommandText =
                "ALTER TABLE DocumentChunks ADD COLUMN EmbeddingJson TEXT NULL;";

            await alterCommand.ExecuteNonQueryAsync();
        }
    }

    public async Task AddAsync(DocumentRecord document)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();

        command.CommandText = """
            INSERT INTO Documents
            (Id, FileName, StoredFileName, FileSize,
             UploadedAt, ExtractedText)
            VALUES
            ($id, $name, $stored, $size, $uploaded, $text);
            """;

        command.Parameters.AddWithValue("$id", document.Id.ToString());
        command.Parameters.AddWithValue("$name", document.FileName);
        command.Parameters.AddWithValue("$stored", document.StoredFileName);
        command.Parameters.AddWithValue("$size", document.FileSize);
        command.Parameters.AddWithValue("$uploaded", document.UploadedAt.ToString("O"));
        command.Parameters.AddWithValue("$text", document.ExtractedText);

        await command.ExecuteNonQueryAsync();
    }

    public async Task<List<DocumentRecord>> GetAllAsync()
    {
        var documents = new List<DocumentRecord>();

        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, FileName, StoredFileName, FileSize,
                   UploadedAt, ExtractedText
            FROM Documents
            ORDER BY UploadedAt DESC;
            """;

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            documents.Add(new DocumentRecord(
                Guid.Parse(reader.GetString(0)),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetInt64(3),
                DateTimeOffset.Parse(reader.GetString(4)),
                reader.GetString(5)));
        }

        return documents;
    }

    public async Task<DocumentRecord?> GetByIdAsync(Guid id)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, FileName, StoredFileName, FileSize,
                   UploadedAt, ExtractedText
            FROM Documents WHERE Id = $id;
            """;

        command.Parameters.AddWithValue("$id", id.ToString());

        await using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
            return null;

        return new DocumentRecord(
            Guid.Parse(reader.GetString(0)),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetInt64(3),
            DateTimeOffset.Parse(reader.GetString(4)),
            reader.GetString(5));
    }

    public async Task DeleteAsync(Guid id)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        using var transaction = connection.BeginTransaction();

        try
        {
            var chunksCommand = connection.CreateCommand();
            chunksCommand.Transaction = transaction;
            chunksCommand.CommandText =
                "DELETE FROM DocumentChunks WHERE DocumentId = $id";
            chunksCommand.Parameters.AddWithValue("$id", id.ToString());

            await chunksCommand.ExecuteNonQueryAsync();

            var documentCommand = connection.CreateCommand();
            documentCommand.Transaction = transaction;
            documentCommand.CommandText =
                "DELETE FROM Documents WHERE Id = $id";
            documentCommand.Parameters.AddWithValue("$id", id.ToString());

            await documentCommand.ExecuteNonQueryAsync();

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public async Task AddChunksAsync(
        Guid documentId,
        List<DocumentChunk> chunks)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        using var transaction = connection.BeginTransaction();

        try
        {
            foreach (var chunk in chunks)
            {
                var command = connection.CreateCommand();
                command.Transaction = transaction;

                command.CommandText = """
                INSERT INTO DocumentChunks
                (Id, DocumentId, ChunkIndex, Content)
                VALUES
                ($id, $documentId, $index, $content);
                """;

                command.Parameters.AddWithValue(
                    "$id", chunk.Id.ToString());

                command.Parameters.AddWithValue(
                    "$documentId", chunk.DocumentId.ToString());

                command.Parameters.AddWithValue(
                    "$index", chunk.ChunkIndex);

                command.Parameters.AddWithValue(
                    "$content", chunk.Content);

                await command.ExecuteNonQueryAsync();
            }

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public async Task<List<DocumentChunk>> GetChunksAsync(
    Guid documentId)
    {
        var chunks = new List<DocumentChunk>();

        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();

        command.CommandText = """
        SELECT Id, DocumentId, ChunkIndex, Content
        FROM DocumentChunks
        WHERE DocumentId = $documentId
        ORDER BY ChunkIndex;
        """;

        command.Parameters.AddWithValue(
            "$documentId", documentId.ToString());

        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            chunks.Add(new DocumentChunk(
                Guid.Parse(reader.GetString(0)),
                Guid.Parse(reader.GetString(1)),
                reader.GetInt32(2),
                reader.GetString(3)));
        }

        return chunks;
    }


    public async Task<List<DocumentChunk>> GetChunksByIdsAsync(
        IReadOnlyCollection<Guid> chunkIds,
        CancellationToken cancellationToken = default)
    {
        if (chunkIds.Count == 0)
            return [];

        var chunks = new List<DocumentChunk>();

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();

        var parameters = chunkIds
            .Select((id, index) => new
            {
                Id = id,
                Parameter = $"$id{index}"
            })
            .ToList();

        var placeholders = string.Join(
            ", ",
            parameters.Select(x => x.Parameter));

        command.CommandText = $"""
        SELECT Id, DocumentId, ChunkIndex, Content
        FROM DocumentChunks
        WHERE Id IN ({placeholders});
        """;

        foreach (var item in parameters)
        {
            command.Parameters.AddWithValue(
                item.Parameter,
                item.Id.ToString());
        }

        await using var reader =
            await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            chunks.Add(new DocumentChunk(
                Guid.Parse(reader.GetString(0)),
                Guid.Parse(reader.GetString(1)),
                reader.GetInt32(2),
                reader.GetString(3)));
        }

        return chunks;
    }
}