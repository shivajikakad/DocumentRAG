
using DocumentRAG.API.Features.Chat.Models;

namespace DocumentRAG.API.Features.Chat.Services;

public interface IRagService
{
    Task<ChatResponse> AskAsync(
        ChatRequest request,
        CancellationToken cancellationToken = default);
}
