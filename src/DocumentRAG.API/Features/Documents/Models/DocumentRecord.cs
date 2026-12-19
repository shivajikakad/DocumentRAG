namespace DocumentRAG.API.Features.Documents.Models
{
    public record DocumentRecord(
    Guid Id,
    string FileName,
    string StoredFileName,
    long FileSize,
    DateTimeOffset UploadedAt,
    string ExtractedText);
}
