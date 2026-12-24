namespace DocumentRAG.API.Common.Configuration;

public class GeminiOptions
{
    public string ApiKey { get; set; } = string.Empty;

    public string EmbeddingModel { get; set; } = "gemini-embedding-2";


    public string ChatModel { get; set; } =
        "gemini-3.5-flash-lite";
}