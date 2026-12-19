using System.Text.Json;
using Microsoft.Extensions.Options;
using DocumentRAG.API.Common.Configuration;

namespace DocumentRAG.API.Features.Documents.Services;

public class GeminiEmbeddingService : IEmbeddingService
{
    private readonly HttpClient _httpClient;
    private readonly GeminiOptions _options;

    public GeminiEmbeddingService(
        HttpClient httpClient,
        IOptions<GeminiOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<float[]> GenerateEmbeddingAsync(
        string text,
        CancellationToken cancellationToken = default)
    {
        var model = _options.EmbeddingModel;

        var url =
            $"https://generativelanguage.googleapis.com/v1beta/models/{model}:embedContent";

        var requestBody = new
        {
            content = new
            {
                parts = new[]
                {
                    new
                    {
                        text = $"title: none | text: {text}"
                    }
                }
            },
            output_dimensionality = 768
        };

        using var request = new HttpRequestMessage(
            HttpMethod.Post, url);

        request.Headers.Add(
            "x-goog-api-key", _options.ApiKey);

        request.Content = JsonContent.Create(requestBody);

        using var response = await _httpClient.SendAsync(
            request, cancellationToken);

        var responseContent =
            await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Gemini embedding API error: {(int)response.StatusCode} - {responseContent}");
        }

        using var json = JsonDocument.Parse(responseContent);

        var values = json.RootElement
            .GetProperty("embedding")
            .GetProperty("values");

        return values.EnumerateArray()
            .Select(x => x.GetSingle())
            .ToArray();
    }
}