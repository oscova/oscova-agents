using System.Text;
using System.Text.RegularExpressions;

namespace Oscova.Agents.Core.Conversation;

/// <summary>Produces the same display name for a draft upload and its stored attachment.</summary>
public static partial class ChatAttachmentName
{
    // Explicit set (not Path.GetInvalidFileNameChars) so the sanitizer behaves the same on every OS.
    private static readonly HashSet<char> InvalidFileNameChars = ['/', '\\', ':', '*', '?', '"', '<', '>', '|'];

    /// <summary>Reserves room for a duplicate suffix within the storage filename limit.</summary>
    public static string ForStorage(string originalFileName, string suffix = "")
    {
        var fileName = Path.GetFileName(originalFileName);
        var builder = new StringBuilder(fileName.Length);
        foreach (var ch in fileName)
        {
            if (char.IsControl(ch) || InvalidFileNameChars.Contains(ch))
            {
                continue;
            }

            builder.Append(ch);
        }

        var cleaned = WhitespaceRegex().Replace(builder.ToString().Normalize(NormalizationForm.FormC), " ").Trim();
        if (string.IsNullOrEmpty(cleaned))
        {
            cleaned = "attachment";
        }

        const int maxLength = 128;
        if (suffix.Length == 0 && cleaned.Length <= maxLength)
        {
            return cleaned;
        }

        var ext = Path.GetExtension(cleaned);
        var stem = Path.GetFileNameWithoutExtension(cleaned);
        var room = Math.Max(1, maxLength - ext.Length - suffix.Length);
        var length = Math.Min(stem.Length, room);
        // Keep a supplementary character intact when shortening a long display name.
        if (length < stem.Length && char.IsHighSurrogate(stem[length - 1])) { length--; }

        var prefix = stem[..length];
        return (suffix.Length == 0 ? prefix : prefix.TrimEnd()) + suffix + ext;
    }

    [GeneratedRegex(@"\s+", RegexOptions.None, 100)]
    private static partial Regex WhitespaceRegex();
}
