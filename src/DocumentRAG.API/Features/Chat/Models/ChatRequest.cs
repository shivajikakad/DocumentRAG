
namespace DocumentRAG.API.Features.Chat.Models;

public sealed record ChatRequest(
    string Question,
    List<Guid>? DocumentIds = null);
