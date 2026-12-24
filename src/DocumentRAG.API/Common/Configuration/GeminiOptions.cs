namespace DocumentRAG.API.Common.Configuration;

public class GeminiOptions
{
    public string ApiKey { get; set; } = string.Empty;

    public string EmbeddingModel { get; set; } = "gemini-embedding-2";


    public string ChatModel { get; set; } =
        "gemini-3.8-flash";
}