
using DocumentRAG.API.Features.Documents.Models;

namespace DocumentRAG.API.Features.Documents.Services;

public interface IVectorStore
{
    Task UpsertAsync(
        Guid chunkId,
        Guid documentId,
        float[] embedding,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VectorMatch>> SearchAsync(
        float[] queryVector,
        int limit,
        Guid? documentId = null,
        CancellationToken cancellationToken = default);

    Task DeleteDocumentAsync(
        Guid documentId,
        CancellationToken cancellationToken = default);
}
