namespace DocumentRAG.API.Features.Documents.Services;

public interface ITextChunker
{
    List<string> Split(string text);
}