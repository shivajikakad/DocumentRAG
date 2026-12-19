namespace DocumentRAG.API.Features.Documents.Models
{
    public record DocumentDto(
    Guid Id,
    string FileName,
    long FileSize,
    DateTimeOffset UploadedAt);
}
