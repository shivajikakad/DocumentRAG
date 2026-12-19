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
    public DocumentService(
        DocumentStore store,
        IWebHostEnvironment environment,
        ITextChunker textChunker,
    IEmbeddingService embeddingService)
    {
        _store = store;
        _textChunker = textChunker;
        _embeddingService = embeddingService;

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

            //await _store.AddAsync(document);

            //// Split extracted text into chunks.
            //var chunkTexts = _textChunker.Split(extractedText);

            //// Create chunk records.
            //var chunks = chunkTexts
            //    .Select((content, index) => new DocumentChunk(
            //        Guid.NewGuid(),
            //        id,
            //        index,
            //        content))
            //    .ToList();

            //// Persist chunks.
            //await _store.AddChunksAsync(id, chunks);

            //   return ToDto(document);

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

            return ToDto(document);
        }
        catch
        {
            try
            {
                await _store.DeleteAsync(id);
            }
            catch
            {
                // Log cleanup failure in a production implementation.
            }

            if (File.Exists(filePath))
                File.Delete(filePath);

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

        var filePath = Path.Combine(_storagePath, document.StoredFileName);

        await _store.DeleteAsync(id);

        if (File.Exists(filePath))
            File.Delete(filePath);

        return true;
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
}