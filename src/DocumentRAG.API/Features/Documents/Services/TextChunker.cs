
using System.Text.RegularExpressions;

namespace DocumentRAG.API.Features.Documents.Services;

public class TextChunker : ITextChunker
{
    private const int ChunkSize = 1000;
    private const int Overlap = 150;

    // Detect numbered entries such as:
    // 151) Which event is played on grass? Wimbledon
    // 152) Who discovered penicillin? Alexander Fleming
    private static Regex NumberedEntryRegex = new(
        @"(?<!\S)(?<number>\d{1,4})\s*[\)\.]\s*",
        RegexOptions.Compiled);

    public List<string> Split(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];

        text = NormalizeText(text);

        // First try question-answer-aware chunking.
        var qaChunks = TrySplitNumberedEntries(text);

        if (qaChunks.Count > 0)
            return qaChunks;

        // Otherwise use general-purpose text chunking.
        return SplitGeneralText(text);
    }

    private static string NormalizeText(string text)
    {
        text = text.Replace("\r\n", "\n")
                   .Replace('\r', '\n');

        // Normalize spaces and tabs without removing line breaks.
        text = Regex.Replace(text, @"[ \t]+", " ");

        // Normalize excessive blank lines.
        text = Regex.Replace(text, @"\n{3,}", "\n\n");

        return text.Trim();
    }

    private static List<string> TrySplitNumberedEntries(string text)
    {
        var matches = NumberedEntryRegex.Matches(text);

        // Require enough numbered entries to identify a question bank.
        if (matches.Count < 5)
            return [];

        int sequentialMatches = 0;

        for (int i = 0; i < matches.Count - 1; i++)
        {
            int current = int.Parse(
                matches[i].Groups["number"].Value);

            int next = int.Parse(
                matches[i + 1].Groups["number"].Value);

            if (next == current + 1)
                sequentialMatches++;
        }

        double sequentialRatio =
            (double)sequentialMatches / (matches.Count - 1);

        // Avoid treating ordinary numbered text as a question bank.
        if (sequentialRatio < 0.65)
            return [];

        var entries = new List<string>();

        for (int i = 0; i < matches.Count; i++)
        {
            int start = matches[i].Index;

            int end = i + 1 < matches.Count
                ? matches[i + 1].Index
                : text.Length;

            string entry = text[start..end].Trim();

            if (!string.IsNullOrWhiteSpace(entry))
                entries.Add(entry);
        }

        return GroupEntries(entries);
    }

    private static List<string> GroupEntries(
        List<string> entries)
    {
        var chunks = new List<string>();
        var currentEntries = new List<string>();
        int currentLength = 0;

        foreach (var entry in entries)
        {
            int additionalLength =
                entry.Length + (currentEntries.Count > 0 ? 1 : 0);

            if (currentEntries.Count > 0 &&
                currentLength + additionalLength > ChunkSize)
            {
                chunks.Add(string.Join(" ", currentEntries));

                currentEntries.Clear();
                currentLength = 0;
            }

            // Keep an individual question-answer pair intact,
            // even if it exceeds ChunkSize.
            currentEntries.Add(entry);
            currentLength += entry.Length + 1;
        }

        if (currentEntries.Count > 0)
            chunks.Add(string.Join(" ", currentEntries));

        return chunks;
    }

    private static List<string> SplitGeneralText(string text)
    {
        var chunks = new List<string>();

        int start = 0;

        while (start < text.Length)
        {
            int end = Math.Min(
                start + ChunkSize,
                text.Length);

            if (end < text.Length)
            {
                int minimumEnd =
                    start + (ChunkSize * 65 / 100);

                int boundary = FindBoundary(
                    text,
                    start,
                    end,
                    minimumEnd);

                if (boundary > start)
                    end = boundary;
            }

            string chunk = text[start..end].Trim();

            if (!string.IsNullOrWhiteSpace(chunk))
                chunks.Add(chunk);

            if (end >= text.Length)
                break;

            // Preserve approximate overlap but never start
            // the next chunk in the middle of a word.
            int proposedStart = Math.Max(
                end - Overlap,
                start + 1);

            int nextBoundary = FindNextWordBoundary(
                text,
                proposedStart);

            start = nextBoundary > proposedStart
                ? nextBoundary
                : end;
        }

        return chunks;
    }

    private static int FindBoundary(
        string text,
        int start,
        int end,
        int minimumEnd)
    {
        int newline = text.LastIndexOf(
            '\n',
            end - 1,
            end - start);

        int sentence = Math.Max(
            text.LastIndexOf(". ", end - 1, end - start),
            Math.Max(
                text.LastIndexOf("? ", end - 1, end - start),
                text.LastIndexOf("! ", end - 1, end - start)));

        if (newline >= minimumEnd)
            return newline + 1;

        if (sentence >= minimumEnd)
            return sentence + 1;

        int whitespace = text.LastIndexOf(
            ' ',
            end - 1,
            end - start);

        if (whitespace >= minimumEnd)
            return whitespace + 1;

        return end;
    }

    private static int FindNextWordBoundary(
        string text,
        int start)
    {
        int whitespace = text.IndexOfAny(
            [' ', '\n', '\t'],
            start);

        return whitespace >= 0
            ? whitespace + 1
            : text.Length;
    }
}
