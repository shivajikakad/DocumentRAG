using System.Text.RegularExpressions;

namespace DocumentRAG.API.Features.Documents.Services;

public class TextChunker : ITextChunker
{
    private const int ChunkSize = 1000;
    private const int Overlap = 150;

    public List<string> Split(string text)
    {
        var chunks = new List<string>();

        if (string.IsNullOrWhiteSpace(text))
            return chunks;

        text = Regex.Replace(text, @"[ \t]+", " ").Trim();

        int start = 0;

        while (start < text.Length)
        {
            int end = Math.Min(start + ChunkSize, text.Length);

            if (end < text.Length)
            {
                int minimumEnd = start + (ChunkSize * 65 / 100);

                // Prefer a paragraph boundary.
                int boundary = text.LastIndexOf(
                    "\n", end - 1, end - start);

                // Otherwise prefer a sentence boundary.
                if (boundary < minimumEnd)
                {
                    boundary = text.LastIndexOf(
                        ". ", end - 1, end - start);

                    if (boundary >= minimumEnd)
                        boundary++;
                }

                if (boundary >= minimumEnd)
                    end = boundary + 1;
            }

            var chunk = text[start..end].Trim();

            if (!string.IsNullOrWhiteSpace(chunk))
                chunks.Add(chunk);

            if (end >= text.Length)
                break;

            start = Math.Max(end - Overlap, start + 1);
        }

        return chunks;
    }
}