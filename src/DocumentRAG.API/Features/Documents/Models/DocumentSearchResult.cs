namespace DocumentRAG.API.Features.Documents.Models;

public sealed record DocumentSearchResult(
    Guid ChunkId,
    Guid DocumentId,
    int ChunkIndex,
    string Content,
    double Distance);