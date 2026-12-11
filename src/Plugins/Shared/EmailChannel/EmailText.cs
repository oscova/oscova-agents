using System.Text.RegularExpressions;

#if GOOGLEWORKSPACE_PLUGIN
namespace Oscova.Agents.Plugins.GoogleWorkspace;
#elif MICROSOFTGRAPH_PLUGIN
namespace Oscova.Agents.Plugins.MicrosoftGraph;
#endif

/// <summary>Reads the sender authentication and the sender's own words from an incoming email.</summary>
public static partial class EmailText
{
    /// <summary>Returns whether the receiving provider's topmost Authentication-Results header vouches for the From domain.</summary>
    /// <param name="authenticationResults">The topmost Authentication-Results value, added by the receiving provider above any the sender supplied.</param>
    /// <param name="fromAddress">The plain From address, such as name@example.com.</param>
    public static bool IsAuthenticated(string? authenticationResults, string fromAddress)
    {
        var domain = fromAddress[(fromAddress.LastIndexOf('@') + 1)..];
        foreach (var result in (authenticationResults ?? string.Empty).Split(';', StringSplitOptions.TrimEntries))
        {
            if (result.StartsWith("dmarc=pass", StringComparison.OrdinalIgnoreCase) ||
                (result.StartsWith("dkim=pass", StringComparison.OrdinalIgnoreCase) &&
                 DkimDomain().Match(result).Groups["domain"].Value.Equals(domain, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the text above the quoted mail and any recognizable signature.</summary>
    public static string ExtractReply(string text)
    {
        text = text.ReplaceLineEndings("\n");
        var quote = QuoteStart().Match(text);
        var lines = (quote.Success ? text[..quote.Index] : text).TrimEnd().Split('\n').ToList();

        // Mail apps introduce the quote with "On <date>, <sender> wrote:", sometimes wrapped onto a second line.
        if (lines[^1].TrimEnd().EndsWith("wrote:", StringComparison.Ordinal))
        {
            var wrapped = !lines[^1].TrimStart().StartsWith("On ", StringComparison.Ordinal);
            lines.RemoveAt(lines.Count - 1);
            if (wrapped && lines.Count > 0 && lines[^1].TrimStart().StartsWith("On ", StringComparison.Ordinal)) { lines.RemoveAt(lines.Count - 1); }
        }

        return string.Join('\n', lines).Trim();
    }

    [GeneratedRegex(@"header\.d=(?<domain>[^\s;]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, 100)]
    private static partial Regex DkimDomain();

    // Quoted lines, the signature delimiter, mobile app signatures and the forwarded-header block of Outlook replies.
    [GeneratedRegex(@"^(?:>|--\s*$|_{10,}|-{3,}\s*Original Message|Sent from |Get Outlook for |From:\s.*\n(?:Sent|Date):\s)",
        RegexOptions.Multiline | RegexOptions.CultureInvariant, 100)]
    private static partial Regex QuoteStart();
}
