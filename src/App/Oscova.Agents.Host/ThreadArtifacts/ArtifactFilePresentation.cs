namespace Oscova.Agents.Host.Artifacts;

/// <summary>
/// Identifies the package-free preview surface used for a thread artifact.
/// </summary>
public enum ArtifactPreviewKind
{
    Markdown,
    Text,
    Image,
    Pdf,
    DownloadOnly
}

/// <summary>
/// Owns the explicit inline-preview allowlist and safe response content types.
/// </summary>
public static class ArtifactFilePresentation
{
    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".log", ".json", ".jsonl", ".yaml", ".yml", ".toml", ".ini", ".xml", ".csv",
        ".cs", ".razor", ".cshtml", ".js", ".jsx", ".ts", ".tsx", ".css", ".scss", ".html", ".htm",
        ".sql", ".py", ".java", ".go", ".rs", ".sh", ".ps1", ".enc"
    };

    /// <summary>
    /// Selects the renderer for a file without executing active content.
    /// </summary>
    public static ArtifactPreviewKind GetPreviewKind(string fileName) => Resolve(fileName).Kind;

    /// <summary>
    /// Returns whether a plain browser tab can show the file safely without an in-app viewer.
    /// </summary>
    public static bool OpensInBrowserTab(string fileName) =>
        GetPreviewKind(fileName) is ArtifactPreviewKind.Image or ArtifactPreviewKind.Text or ArtifactPreviewKind.Markdown;

    /// <summary>
    /// Returns the safe inline response content type for a supported preview.
    /// </summary>
    public static string GetInlineContentType(string fileName) => Resolve(fileName).ContentType;

    // Files and Artifacts select their viewer and response type from the same registration.
    private static (ArtifactPreviewKind Kind, string ContentType) Resolve(string fileName)
    {
        const string plainText = "text/plain; charset=utf-8";
        var extension = Path.GetExtension(fileName).ToLowerInvariant();

        return extension switch
        {
            ".jpg" or ".jpeg" => (ArtifactPreviewKind.Image, "image/jpeg"),
            ".png" => (ArtifactPreviewKind.Image, "image/png"),
            ".gif" => (ArtifactPreviewKind.Image, "image/gif"),
            ".webp" => (ArtifactPreviewKind.Image, "image/webp"),
            ".pdf" => (ArtifactPreviewKind.Pdf, "application/pdf"),
            ".md" or ".markdown" => (ArtifactPreviewKind.Markdown, plainText),
            _ when TextExtensions.Contains(extension) => (ArtifactPreviewKind.Text, plainText),
            _ => (ArtifactPreviewKind.DownloadOnly, plainText)
        };
    }
}
