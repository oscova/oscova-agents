using Oscova.Agents.Core;
using Oscova.Agents.Core.Interfaces;
using Oscova.Agents.Utils;

namespace Oscova.Agents.Infrastructure.Users;

/// <summary>Decides structural actions on canonical Explorer paths. System writers use their owning services.</summary>
public static class FileExplorerPolicy
{
    public static bool CanCreateFolder(FileRoot root, string path) =>
        CanReceiveFiles(root, path) || root == FileRoot.Home && path.Equals(UserFileNames.WorkspaceDirectory, Comparison);

    public static bool CanReceiveFiles(FileRoot root, string path) =>
        root == FileRoot.Shared || root == FileRoot.Home && path.StartsWith(UserFileNames.WorkspaceDirectory + "/", Comparison);

    public static (bool CanTransfer, bool CanRenameAndDelete) GetActions(FileRoot root, string path, bool isDirectory)
    {
        if (path.Length == 0 || path == ".") { return default; }

        var parent = PathHelper.ToSlashSeparatedRelativePath(Path.GetDirectoryName(path) ?? "");
        if (CanReceiveFiles(root, parent)) { return (true, true); }

        // Custom workspaces can be renamed in place or deleted. Only their contents can be transferred.
        var customWorkspace = root == FileRoot.Home && isDirectory && parent.Equals(UserFileNames.WorkspaceDirectory, Comparison)
            && !UserFileNames.BuiltInWorkspacePaths.Contains(path);
        return (false, customWorkspace);
    }

    private static StringComparison Comparison => OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    // Personal archives and bulk-delete snapshots are hidden only at the root of Home.
    internal static bool IsHiddenHomeEntry(string name) =>
        name.Equals(UserFileNames.FileHistoryDirectory, StringComparison.OrdinalIgnoreCase) ||
        name.EndsWith(".bak", StringComparison.OrdinalIgnoreCase);

    public static string Resolve(FileRoot root, string rootPath, string relativePath)
    {
        if (!PathHelper.TryResolveContainedPath(rootPath, PathHelper.ToPlatformRelativePath(relativePath), out var fullPath))
        {
            throw new UnauthorizedAccessException("The path is outside this file location or contains a link.");
        }

        if (root == FileRoot.Home && IsHiddenHomeEntry(Relative(rootPath, fullPath).Split('/', 2)[0]))
        {
            throw new UnauthorizedAccessException("Access denied.");
        }

        return Path.TrimEndingDirectorySeparator(fullPath);
    }

    public static string Relative(string rootPath, string fullPath) =>
        PathHelper.ToSlashSeparatedRelativePath(Path.GetRelativePath(rootPath, fullPath));
}
