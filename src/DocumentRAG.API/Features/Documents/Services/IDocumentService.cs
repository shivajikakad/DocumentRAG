using DocumentRAG.API.Features.Documents.Models;

namespace DocumentRAG.API.Features.Documents.Services;

public interface IDocumentService
{
    Task<DocumentDto> UploadAsync(
        Stream content,
        string fileName,
        long fileSize,
        CancellationToken cancellationToken);

    Task<List<DocumentDto>> GetAllAsync();

    Task<bool> DeleteAsync(Guid id);

    Task<(DocumentRecord Document, string FilePath)?> GetDownloadAsync(Guid id);

    Task<List<DocumentChunk>> GetChunksAsync(Guid id);

    Task<List<DocumentSearchResult>> SearchAsync(
    string query,
    int limit,
    Guid? documentId = null,
    CancellationToken cancellationToken = default);
}