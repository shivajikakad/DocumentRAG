
using DocumentRAG.API.Features.Chat.Models;
using DocumentRAG.API.Features.Documents.Models;
using DocumentRAG.API.Features.Documents.Services;
using System.Text;

namespace DocumentRAG.API.Features.Chat.Services;

public sealed class RagService : IRagService
{
    private const int RetrievalLimit = 5;
    private const int MaxSelectedDocuments = 10;

    private readonly IDocumentService _documentService;
    private readonly IGeminiChatService _geminiChatService;

    public RagService(
        IDocumentService documentService,
        IGeminiChatService geminiChatService)
    {
        _documentService = documentService;
        _geminiChatService = geminiChatService;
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

        // Step 1: Retrieve relevant chunks.
        var searchResults = new List<DocumentSearchResult>();

        if (documentIds is { Count: > 0 })
        {
            // Search each selected document separately.
            foreach (var documentId in documentIds)
            {
                var results = await _documentService.SearchAsync(
                    request.Question,
                    RetrievalLimit,
                    documentId,
                    cancellationToken);

                searchResults.AddRange(results);
            }
        }
        else
        {
            // Search across all uploaded documents.
            var results = await _documentService.SearchAsync(
                request.Question,
                RetrievalLimit,
                cancellationToken: cancellationToken);

            searchResults.AddRange(results);
        }

        // Step 2: Select the best matching chunks.
        var selectedChunks = searchResults
            .OrderBy(x => x.Distance)
            .Take(RetrievalLimit)
            .ToList();

        if (selectedChunks.Count == 0)
        {
            return new ChatResponse(
                "I couldn't find the answer in the uploaded document.",
                []);
        }

        // Step 3: Build context for Gemini.
        var contextBuilder = new StringBuilder();

        for (int i = 0; i < selectedChunks.Count; i++)
        {
            var chunk = selectedChunks[i];

            contextBuilder.AppendLine(
                $"[Source {i + 1}]");

            contextBuilder.AppendLine(
                $"Document ID: {chunk.DocumentId}");

            contextBuilder.AppendLine(
                $"Chunk index: {chunk.ChunkIndex}");

            contextBuilder.AppendLine(
                chunk.Content);

            contextBuilder.AppendLine();
        }

        var context = contextBuilder.ToString();

        // Step 4: Generate a grounded answer.
        var answer = await _geminiChatService.GenerateAnswerAsync(
            request.Question,
            context,
            cancellationToken);

        // Step 5: Return answer and source references.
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
