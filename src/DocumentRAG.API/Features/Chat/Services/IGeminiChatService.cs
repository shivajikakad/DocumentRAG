
namespace DocumentRAG.API.Features.Chat.Services;

public interface IGeminiChatService
{
    Task<string> GenerateAnswerAsync(
        string question,
        string context,
        CancellationToken cancellationToken = default);
}
