namespace DocumentRAG.API.Features.Chat.Models;

public sealed class RagOptions
{
    public const string SectionName = "Rag";

    public int TopK { get; set; } = 4;

    public double MaxDistance { get; set; } = 0.4;
}