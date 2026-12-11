using Oscova.Agents.Conversations;
using Oscova.Agents.Core.Utils;

namespace Oscova.Agents.Core.Conversation;

/// <summary>
/// Central allowlist and size limits for chat attachments.
/// </summary>
public static class ChatAttachmentLimits
{
    public const long MaxFileBytes = 10 * ByteSize.OneMegabyte;

    // WAV recordings get the common 20 MB audio cap, which also fits cloud transcription uploads.
    private const long MaxAudioFileBytes = 20 * ByteSize.OneMegabyte;

    public const long MaxRequestSizeBytes = 200 * ByteSize.OneMegabyte;
    public const int MaxFilesPerMessage = 50;

    /// <summary>Validates reference metadata only. File tools enforce access when the agent reads the original.</summary>
    public static bool AreWorkspaceFilesValid(IReadOnlyList<WorkspaceFileReference>? files) =>
        files?.Count <= MaxFilesPerMessage && files.All(file =>
            file is not null && !string.IsNullOrWhiteSpace(file.Name) &&
            !string.IsNullOrWhiteSpace(file.AgentPath) && !string.IsNullOrWhiteSpace(file.Source));

    public static readonly IReadOnlyDictionary<string, string[]> AllowedExtensions =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            [".png"] = ["image/png"],
            [".jpg"] = ["image/jpeg"],
            [".jpeg"] = ["image/jpeg"],
            [".gif"] = ["image/gif"],
            [".webp"] = ["image/webp"],
            [".txt"] = ["text/plain"],
            [".md"] = ["text/markdown", "text/plain"],
            [".json"] = ["application/json", "text/plain"],
            [".csv"] = ["text/csv", "text/plain"],
            [".log"] = ["text/plain"],
            [".xml"] = ["application/xml", "text/xml"],
            [".yaml"] = ["application/yaml", "text/yaml", "text/plain"],
            [".yml"] = ["application/yaml", "text/yaml", "text/plain"],
            [".pdf"] = ["application/pdf"],
            [".wav"] = ["audio/wav", "audio/x-wav", "audio/wave"]
        };

    /// <summary>Uses the first registered extension when the clipboard supplies only a media type.</summary>
    public static string? ExtensionForContentType(string contentType) =>
        AllowedExtensions.FirstOrDefault(pair => pair.Value.Contains(contentType, StringComparer.OrdinalIgnoreCase)).Key;

    /// <summary>Returns the size limit for a file with the given extension.</summary>
    public static long MaxFileBytesFor(string extension) =>
        KindFor(extension) == AttachmentKind.Audio ? MaxAudioFileBytes : MaxFileBytes;

    public static AttachmentKind KindFor(string extension) =>
        extension.ToLowerInvariant() switch
        {
            _ when AllowedExtensions.TryGetValue(extension, out var types) && types[0].StartsWith("image/", StringComparison.OrdinalIgnoreCase) => AttachmentKind.Image,
            ".pdf" => AttachmentKind.Pdf,
            ".wav" => AttachmentKind.Audio,
            _ => AttachmentKind.Text
        };
}
