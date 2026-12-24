using UglyToad.PdfPig;
using DocumentRAG.API.Features.Documents.Data;
using DocumentRAG.API.Features.Documents.Models;

namespace DocumentRAG.API.Features.Documents.Services;

public class DocumentService : IDocumentService
{
    private const long MaxFileSize = 10 * 1024 * 1024;
    private readonly ITextChunker _textChunker;
    private readonly DocumentStore _store;
    private readonly string _storagePath;

    private readonly IEmbeddingService _embeddingService;
    private readonly IVectorStore _vectorStore;
    public DocumentService(
        DocumentStore store,
        IWebHostEnvironment environment,
        ITextChunker textChunker,
        IEmbeddingService embeddingService,
        IVectorStore vectorStore)
    {
        _store = store;
        _textChunker = textChunker;
        _embeddingService = embeddingService;
        _vectorStore = vectorStore;

        _storagePath = Path.Combine(
            environment.ContentRootPath,
            "App_Data",
            "uploads");

        Directory.CreateDirectory(_storagePath);
    }

    public async Task<DocumentDto> UploadAsync(
        Stream content,
        string fileName,
        long fileSize,
        CancellationToken cancellationToken)
    {
        if (fileSize <= 0 || fileSize > MaxFileSize)
            throw new ArgumentException("PDF must be between 1 byte and 10 MB.");

        if (!Path.GetExtension(fileName)
            .Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Only PDF files are allowed.");

        var header = new byte[5];
        var bytesRead = await content.ReadAsync(
            header.AsMemory(), cancellationToken);

        if (bytesRead != 5 ||
            System.Text.Encoding.ASCII.GetString(header) != "%PDF-")
            throw new ArgumentException("Invalid PDF file.");

        if (content.CanSeek)
            content.Position = 0;
        else
            throw new ArgumentException("The uploaded stream must be seekable.");

        var id = Guid.NewGuid();
        var storedFileName = $"{id:N}.pdf";
        var filePath = Path.Combine(_storagePath, storedFileName);

        try
        {
            await using (var fileStream = new FileStream(
                filePath, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 81920, useAsync: true))
            {
                await content.CopyToAsync(fileStream, cancellationToken);
            }

            string extractedText;

            using (var pdf = PdfDocument.Open(filePath))
            {
                extractedText = string.Join(
                    Environment.NewLine,
                    pdf.GetPages().Select(page => page.Text));
            }

            var document = new DocumentRecord(
                id,
                Path.GetFileName(fileName),
                storedFileName,
                fileSize,
                DateTimeOffset.UtcNow,
                extractedText);


            // Split extracted text into chunks.
            var chunkTexts = _textChunker.Split(extractedText);

            var chunks = new List<DocumentChunk>();

            // Generate embedding for every chunk.
            for (int i = 0; i < chunkTexts.Count; i++)
            {
                var embedding = await _embeddingService.GenerateEmbeddingAsync(
                    chunkTexts[i],
                    cancellationToken);

                chunks.Add(new DocumentChunk(
                    Guid.NewGuid(),
                    id,
                    i,
                    chunkTexts[i],
                    embedding));
            }

            // Save document metadata.
            await _store.AddAsync(document);

            // Save chunks and their embeddings.
            await _store.AddChunksAsync(id, chunks);

            // Save embeddings in sqlite-vec.
            foreach (var chunk in chunks)
            {
                if (chunk.Embedding is null)
                {
                    throw new InvalidOperationException(
                        $"Embedding missing for chunk {chunk.Id}.");
                }

                await _vectorStore.UpsertAsync(
                    chunk.Id,
                    chunk.DocumentId,
                    chunk.Embedding,
                    cancellationToken);
            }

            return ToDto(document);
        }

        catch
        {
            try
            {
                await _vectorStore.DeleteDocumentAsync(
                    id,
                    CancellationToken.None);
            }
            catch (Exception cleanupException)
            {
                // Add ILogger logging here in production.
            }

            try
            {
                await _store.DeleteAsync(id);
            }
            catch (Exception cleanupException)
            {
                // Add ILogger logging here in production.
            }

            try
            {
                if (File.Exists(filePath))
                    File.Delete(filePath);
            }
            catch (Exception cleanupException)
            {
                // Add ILogger logging here in production.
            }

            throw;
        }

    }

    public async Task<List<DocumentDto>> GetAllAsync()
    {
        var documents = await _store.GetAllAsync();
        return documents.Select(ToDto).ToList();
    }


    public async Task<bool> DeleteAsync(Guid id)
    {
        var document = await _store.GetByIdAsync(id);

        if (document is null)
            return false;

        var filePath = Path.Combine(
            _storagePath,
            document.StoredFileName);

        // Remove vector records first.
        await _vectorStore.DeleteDocumentAsync(id);

        // Then remove document metadata and chunks.
        await _store.DeleteAsync(id);

        // Finally remove the uploaded PDF.
        if (File.Exists(filePath))
            File.Delete(filePath);

        return true;
    }

    public async Task<(DocumentRecord Document, string FilePath)?> GetDownloadAsync(Guid id)
    {
        var document = await _store.GetByIdAsync(id);
        if (document is null)
            return null;

        var filePath = Path.Combine(
            _storagePath,
            document.StoredFileName);

        return File.Exists(filePath)
            ? (document, filePath)
            : null;
    }


    private static DocumentDto ToDto(DocumentRecord document)
        => new(
            document.Id,
            document.FileName,
            document.FileSize,
            document.UploadedAt);

    public Task<List<DocumentChunk>> GetChunksAsync(Guid id)
    {
        return _store.GetChunksAsync(id);
    }

    public async Task<List<DocumentSearchResult>> SearchAsync(
    string query,
    int limit,
    Guid? documentId = null,
    CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
            throw new ArgumentException("Search query is required.");

        if (query.Length > 2000)
            throw new ArgumentException(
                "Search query cannot exceed 2000 characters.");

        if (limit is < 1 or > 20)
            throw new ArgumentOutOfRangeException(
                nameof(limit),
                "Limit must be between 1 and 20.");

        // Step 1: Convert the user's question into an embedding.
        var queryEmbedding =
            await _embeddingService.GenerateEmbeddingAsync(
                query,
                cancellationToken);

        // Step 2: Find semantically similar vectors.
        var matches = await _vectorStore.SearchAsync(
            queryEmbedding,
            limit,
            documentId,
            cancellationToken);

        if (matches.Count == 0)
            return [];

        // Step 3: Retrieve the original text chunks.
        var chunkIds = matches
            .Select(x => x.ChunkId)
            .ToArray();

        var chunks = await _store.GetChunksByIdsAsync(
            chunkIds,
            cancellationToken);

        // Step 4: Restore vector search ranking.
        var chunkLookup = chunks.ToDictionary(x => x.Id);

        var results = new List<DocumentSearchResult>();

        foreach (var match in matches)
        {
            if (!chunkLookup.TryGetValue(match.ChunkId, out var chunk))
                continue;

            results.Add(new DocumentSearchResult(
                chunk.Id,
                chunk.DocumentId,
                chunk.ChunkIndex,
                chunk.Content,
                match.Distance));
        }

        return results;
    }
}