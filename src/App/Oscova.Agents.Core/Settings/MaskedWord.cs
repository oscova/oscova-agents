using System.Text.Json;

namespace Oscova.Agents.Core.Settings;

/// <summary>One text an account keeps away from a model, with the text the file tools show in its place.</summary>
public sealed record MaskedWord
{
    /// <summary>The real text as it appears in files.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>The text an agent reads and writes instead.</summary>
    public string Replacement { get; set; } = string.Empty;

    /// <summary>Shows each replacement in place of its text in a tool result. The longest text is replaced first.</summary>
    public static object? Mask(IEnumerable<MaskedWord> words, object? value) =>
        Swap(value, [.. words.OrderByDescending(word => word.Text.Length).Select(word => (word.Text, word.Replacement))]);

    /// <summary>Puts each real text back in a tool argument. The longest replacement is restored first.</summary>
    public static object? Restore(IEnumerable<MaskedWord> words, object? value) =>
        Swap(value, [.. words.OrderByDescending(word => word.Replacement.Length).Select(word => (word.Replacement, word.Text))]);

    // A tool argument or result is text, either plain or as a JSON string. Numbers, flags and images pass through.
    private static object? Swap(object? value, (string From, string To)[] pairs) => value switch
    {
        string text => Replace(text, pairs),
        JsonElement { ValueKind: JsonValueKind.String } json => Replace(json.GetString()!, pairs),
        _ => value
    };

    // Matching is ordinal and case-sensitive, anywhere in the text.
    private static string Replace(string text, (string From, string To)[] pairs) =>
        pairs.Aggregate(text, (current, pair) => current.Replace(pair.From, pair.To, StringComparison.Ordinal));
}
