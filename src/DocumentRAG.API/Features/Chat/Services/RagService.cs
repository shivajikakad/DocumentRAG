using DocumentRAG.API.Features.Chat.Models;
using DocumentRAG.API.Features.Documents.Models;
using DocumentRAG.API.Features.Documents.Services;
using Microsoft.Extensions.Options;
using System.Text;

namespace DocumentRAG.API.Features.Chat.Services;

public sealed class RagService : IRagService
{
    private const int MaxSelectedDocuments = 10;

    private const string NotFoundMessage =
        "I couldn't find relevant information in the uploaded documents to answer your question.";

    private readonly IDocumentService _documentService;
    private readonly IGeminiChatService _geminiChatService;
    private readonly RagOptions _options;

    public RagService(
        IDocumentService documentService,
        IGeminiChatService geminiChatService,
        IOptions<RagOptions> options)
    {
        _documentService = documentService;
        _geminiChatService = geminiChatService;
        _options = options.Value;
    }

    public async Task<ChatResponse> AskAsync(
        ChatRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Question))
            throw new ArgumentException("Question is required.");

        if (request.Question.Length > 2000)
            throw new ArgumentException(
                "Question cannot exceed 2000 characters.");

        var documentIds = request.DocumentIds?
            .Distinct()
            .ToList();

        if (documentIds?.Any(id => id == Guid.Empty) == true)
            throw new ArgumentException("Invalid document ID.");

        if (documentIds?.Count > MaxSelectedDocuments)
            throw new ArgumentException(
                $"Select no more than {MaxSelectedDocuments} documents.");

        // Step 1: Retrieve candidate chunks.
        var searchResults = new List<DocumentSearchResult>();

        if (documentIds is { Count: > 0 })
        {
            foreach (var documentId in documentIds)
            {
                var results = await _documentService.SearchAsync(
                    request.Question,
                    _options.TopK,
                    documentId,
                    cancellationToken);

                searchResults.AddRange(results);
            }
        }
        else
        {
            var results = await _documentService.SearchAsync(
                request.Question,
                _options.TopK,
                cancellationToken: cancellationToken);

            searchResults.AddRange(results);
        }

        // Step 2: Filter weak matches and select the best chunks.
        var selectedChunks = searchResults
            .Where(x => x.Distance <= _options.MaxDistance)
            .OrderBy(x => x.Distance)
            .Take(_options.TopK)
            .ToList();

        // Step 3: Stop if no sufficiently relevant chunks exist.
        if (selectedChunks.Count == 0)
        {
            return new ChatResponse(
                NotFoundMessage,
                []);
        }

        // Step 4: Build context for Gemini.
        var contextBuilder = new StringBuilder();

        for (int i = 0; i < selectedChunks.Count; i++)
        {
            var chunk = selectedChunks[i];

            contextBuilder.AppendLine($"[Source {i + 1}]");
            contextBuilder.AppendLine($"Document ID: {chunk.DocumentId}");
            contextBuilder.AppendLine($"Chunk index: {chunk.ChunkIndex}");
            contextBuilder.AppendLine(chunk.Content);
            contextBuilder.AppendLine();
        }

        var context = contextBuilder.ToString();

        // Step 5: Generate a grounded answer.
        var answer = await _geminiChatService.GenerateAnswerAsync(
            request.Question,
            context,
            cancellationToken);

        // Step 6: Return answer and source references.
        var sources = selectedChunks
            .Select(chunk => new ChatSource(
                chunk.DocumentId,
                chunk.ChunkId,
                chunk.ChunkIndex,
                chunk.Content,
                chunk.Distance))
            .ToList();

        return new ChatResponse(answer, sources);
    }
}