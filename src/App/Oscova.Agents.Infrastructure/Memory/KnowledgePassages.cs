using System.Text.RegularExpressions;
using ICU4N.Text;
using Microsoft.SemanticKernel.Text;
using Oscova.Agents.Utils;

namespace Oscova.Agents.Infrastructure.Memory;

/// <summary>Splits Markdown for embedding and selects a separately bounded verbatim quote for the answer model.</summary>
internal static partial class KnowledgePassages
{
    internal sealed record Passage(int Offset, string Text, string Excerpt);

    [GeneratedRegex(@"^#{1,6}[ \t]+[^\r\n]*\r?$|(?:\r?\n[ \t]*){2,}|\r?\n(?=[ \t]*(?:[-*+] |\d+[.)] ))", RegexOptions.Multiline, 1000)]
    private static partial Regex UnitBreak();

    public static IEnumerable<Passage> Split(string body)
    {
        var start = 0;
        foreach (var boundary in UnitBreak().Matches(body).Cast<Match>().Select(match => (match.Index, match.Length))
                     .Append((body.Length, 0)))
        {
            var text = body[start..boundary.Item1];
            var unit = text.Trim();

            if (unit.Length > 0)
            {
                var offset = start + text.IndexOf(unit, StringComparison.Ordinal);
                foreach (var passage in SplitUnit(unit, offset)) { yield return passage; }
            }

            start = boundary.Item1 + boundary.Item2;
        }
    }

    private static IEnumerable<Passage> SplitUnit(string unit, int offset)
    {
        var sentences = BreakIterator.GetSentenceInstance();
        sentences.SetText(unit);
        if (AgentTokenCounter.CountTokens(unit) <= 400)
        {
            yield return new(offset, unit, Quote(unit, 0, unit.Length, sentences));
            yield break;
        }

        // Only oversized paragraphs use the Library line target and up to 80 tokens of overlap.
#pragma warning disable SKEXP0050
        var lines = TextChunker.SplitPlainTextLines(unit, 100, tokenCounter: AgentTokenCounter.CountTokens);
#pragma warning restore SKEXP0050
        var offsets = new List<int>();
        var cursor = 0;
        foreach (var line in lines)
        {
            var text = line.Trim();
            if (text.Length == 0) { continue; }

            var position = unit.IndexOf(text, cursor, StringComparison.Ordinal);
            if (position < 0) { continue; }

            offsets.Add(position);
            cursor = position + text.Length;
        }

        offsets.Add(unit.Length);
        for (var first = 0; first + 1 < offsets.Count;)
        {
            var end = first + 1;
            while (end + 1 < offsets.Count && AgentTokenCounter.CountTokens(unit[offsets[first]..offsets[end + 1]]) <= 400) { end++; }

            yield return new(offset + offsets[first], unit[offsets[first]..offsets[end]].TrimEnd(),
                Quote(unit, offsets[first], offsets[end], sentences));

            var next = end;
            while (next - 1 > first && AgentTokenCounter.CountTokens(unit[offsets[next - 1]..offsets[end]]) <= 80) { next--; }

            first = next;
        }
    }

    // ICU sees the complete unit, so an overlap beginning mid-sentence cannot produce a partial quote.
    private static string Quote(string unit, int start, int end, BreakIterator sentences)
    {
        if (start != 0 && !sentences.IsBoundary(start)) { start = sentences.Following(start); }

        if (start == BreakIterator.Done || start >= end) { return string.Empty; }

        var quote = string.Empty;
        var boundary = sentences.Following(start);
        for (var count = 0; count < 2 && boundary != BreakIterator.Done && boundary <= end; count++)
        {
            var candidate = unit[start..boundary].Trim();
            if (AgentTokenCounter.CountTokens(candidate) > 40) { break; }

            quote = candidate;
            boundary = sentences.Next();
        }

        return quote;
    }
}
