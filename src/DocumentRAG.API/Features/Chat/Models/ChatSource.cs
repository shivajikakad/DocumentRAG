
namespace DocumentRAG.API.Features.Chat.Models;

public sealed record ChatSource(
    Guid DocumentId,
    Guid ChunkId,
    int ChunkIndex,
    string Content,
    double Distance);
