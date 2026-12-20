
namespace DocumentRAG.API.Features.Documents.Models;

public sealed record VectorMatch(
    Guid ChunkId,
    Guid DocumentId,
    double Distance);
