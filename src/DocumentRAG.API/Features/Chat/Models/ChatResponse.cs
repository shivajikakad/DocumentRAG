
namespace DocumentRAG.API.Features.Chat.Models;

public sealed record ChatResponse(
    string Answer,
    List<ChatSource> Sources);
