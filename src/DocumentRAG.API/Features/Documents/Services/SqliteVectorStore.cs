
using System.Text.Json;
using DocumentRAG.API.Features.Documents.Models;
using DocumentRAG.API.Infrastructure.Database;

namespace DocumentRAG.API.Features.Documents.Services;

public sealed class SqliteVectorStore : IVectorStore
{
    private const int VectorSize = 768;

    private readonly ISqliteConnectionFactory _connectionFactory;

    public SqliteVectorStore(
        ISqliteConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task UpsertAsync(
        Guid chunkId,
        Guid documentId,
        float[] embedding,
        CancellationToken cancellationToken = default)
    {
        ValidateEmbedding(embedding);

        await using var connection =
            await _connectionFactory.OpenConnectionAsync(
                cancellationToken);

        using var transaction = connection.BeginTransaction();

        try
        {
            // Create or update the GUID-to-integer mapping.
            await using var mapCommand = connection.CreateCommand();
            mapCommand.Transaction = transaction;

            mapCommand.CommandText = """
                INSERT INTO VectorChunkMap (ChunkId, DocumentId)
                VALUES ($chunkId, $documentId)
                ON CONFLICT(ChunkId)
                DO UPDATE SET DocumentId = excluded.DocumentId;
                """;

            mapCommand.Parameters.AddWithValue(
                "$chunkId", chunkId.ToString());

            mapCommand.Parameters.AddWithValue(
                "$documentId", documentId.ToString());

            await mapCommand.ExecuteNonQueryAsync(cancellationToken);

            // Get the stable integer vector row ID.
            await using var idCommand = connection.CreateCommand();
            idCommand.Transaction = transaction;

            idCommand.CommandText = """
                SELECT VectorRowId
                FROM VectorChunkMap
                WHERE ChunkId = $chunkId;
                """;

            idCommand.Parameters.AddWithValue(
                "$chunkId", chunkId.ToString());

            var vectorRowId = Convert.ToInt64(
                await idCommand.ExecuteScalarAsync(cancellationToken));

            // Remove an existing vector before inserting its replacement.
            await using var deleteCommand = connection.CreateCommand();
            deleteCommand.Transaction = transaction;

            deleteCommand.CommandText = """
                DELETE FROM vec_document_chunks
                WHERE rowid = $rowId;
                """;

            deleteCommand.Parameters.AddWithValue(
                "$rowId", vectorRowId);

            await deleteCommand.ExecuteNonQueryAsync(cancellationToken);

            // sqlite-vec accepts vectors as JSON arrays.
            await using var insertCommand = connection.CreateCommand();
            insertCommand.Transaction = transaction;

            insertCommand.CommandText = """
                INSERT INTO vec_document_chunks
                    (rowid, embedding, document_id)
                VALUES
                    ($rowId, $embedding, $documentId);
                """;

            insertCommand.Parameters.AddWithValue(
                "$rowId", vectorRowId);

            insertCommand.Parameters.AddWithValue(
                "$embedding", JsonSerializer.Serialize(embedding));

            insertCommand.Parameters.AddWithValue(
                "$documentId", documentId.ToString());

            await insertCommand.ExecuteNonQueryAsync(cancellationToken);

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public async Task<IReadOnlyList<VectorMatch>> SearchAsync(
        float[] queryVector,
        int limit,
        Guid? documentId = null,
        CancellationToken cancellationToken = default)
    {
        ValidateEmbedding(queryVector);

        if (limit is < 1 or > 100)
            throw new ArgumentOutOfRangeException(
                nameof(limit), "Limit must be between 1 and 100.");

        await using var connection =
            await _connectionFactory.OpenConnectionAsync(
                cancellationToken);

        await using var command = connection.CreateCommand();

        var filter = documentId.HasValue
            ? "AND document_id = $documentId"
            : string.Empty;

        command.CommandText = $"""
            WITH knn AS
            (
                SELECT rowid, distance
                FROM vec_document_chunks
                WHERE embedding MATCH $query
                  AND k = $limit
                  {filter}
            )
            SELECT
                m.ChunkId,
                m.DocumentId,
                knn.distance
            FROM knn
            INNER JOIN VectorChunkMap m
                ON m.VectorRowId = knn.rowid
            ORDER BY knn.distance;
            """;

        command.Parameters.AddWithValue(
            "$query", JsonSerializer.Serialize(queryVector));

        command.Parameters.AddWithValue("$limit", limit);

        if (documentId.HasValue)
        {
            command.Parameters.AddWithValue(
                "$documentId", documentId.Value.ToString());
        }

        var results = new List<VectorMatch>();

        await using var reader =
            await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new VectorMatch(
                Guid.Parse(reader.GetString(0)),
                Guid.Parse(reader.GetString(1)),
                reader.GetDouble(2)));
        }

        return results;
    }

    public async Task DeleteDocumentAsync(
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        await using var connection =
            await _connectionFactory.OpenConnectionAsync(
                cancellationToken);

        using var transaction = connection.BeginTransaction();

        try
        {
            // Delete vectors belonging to this document.
            await using var vectorCommand = connection.CreateCommand();
            vectorCommand.Transaction = transaction;

            vectorCommand.CommandText = """
                DELETE FROM vec_document_chunks
                WHERE document_id = $documentId;
                """;

            vectorCommand.Parameters.AddWithValue(
                "$documentId", documentId.ToString());

            await vectorCommand.ExecuteNonQueryAsync(cancellationToken);

            // Delete their GUID-to-row-ID mappings.
            await using var mapCommand = connection.CreateCommand();
            mapCommand.Transaction = transaction;

            mapCommand.CommandText = """
                DELETE FROM VectorChunkMap
                WHERE DocumentId = $documentId;
                """;

            mapCommand.Parameters.AddWithValue(
                "$documentId", documentId.ToString());

            await mapCommand.ExecuteNonQueryAsync(cancellationToken);

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static void ValidateEmbedding(float[] embedding)
    {
        if (embedding is null || embedding.Length != VectorSize)
        {
            throw new ArgumentException(
                $"Embedding must contain exactly {VectorSize} dimensions.",
                nameof(embedding));
        }

        if (embedding.Any(x => !float.IsFinite(x)))
        {
            throw new ArgumentException(
                "Embedding contains invalid numeric values.",
                nameof(embedding));
        }
    }
}
