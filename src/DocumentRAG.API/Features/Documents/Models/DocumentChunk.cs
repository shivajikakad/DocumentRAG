namespace DocumentRAG.API.Features.Documents.Models;

public record DocumentChunk(
    Guid Id,
    Guid DocumentId,
    int ChunkIndex,
    string Content,
    float[]? Embedding = null);