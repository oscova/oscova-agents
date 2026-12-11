using Oscova.Agents.Core.Interfaces;
using Oscova.Agents.Utils;
using Oscova.Agents.Workspace;

namespace Oscova.Agents.Infrastructure.Chat;

/// <summary>Places generated images beside the thread's other durable or ephemeral chat files.</summary>
public static class ChatGeneratedImageFiles
{
    public const string DirectoryLabel = "generated images for this thread";

    /// <summary>Uses the attachment service's validated user and thread roots for generated image storage.</summary>
    public static string ResolveGeneratedImageFolderPath(this IChatAttachmentService attachments,
        string userId, string threadId, bool incognito)
    {
        var output = attachments.ResolveToolOutputFolderPath(userId, threadId, incognito);
        return Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(output))!, "generated-images", Path.GetFileName(output));
    }

    /// <summary>Grants the thread's generated images to runs, the shell and the artifact viewer at one stable alias.</summary>
    public static AllowedDirectory CreateDirectory(string folder, WorkspaceAccessMode access) =>
        new(folder, DirectoryLabel, DirectorySourceKind.LocalPath, access, PathHelper.ToExtraMountAgentPath(DirectoryLabel));
}
