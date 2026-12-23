namespace DocumentRAG.API.Features.Documents.Models;

public sealed record DocumentSearchRequest(
    string Query,
    int Limit = 5,
    Guid? DocumentId = null);