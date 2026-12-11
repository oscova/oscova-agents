using Oscova.Agents.Core.Interfaces;
using Oscova.Agents.Secrets;
using Oscova.Agents.Utils;

namespace Oscova.Agents.Infrastructure.Users;

/// <summary>Preflights the whole selection before applying structural changes to the live filesystem.</summary>
public static class FileTransferService
{
    public static IReadOnlyList<(string Source, string Target)> Transfer(string rootPath, FileRoot root,
        IReadOnlyList<string> paths, string destination, bool move, bool replace = false, string? newName = null,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var folder = FileExplorerPolicy.Resolve(root, rootPath, destination);
        if (newName is null && !FileExplorerPolicy.CanReceiveFiles(root, FileExplorerPolicy.Relative(rootPath, folder)))
        {
            throw new UnauthorizedAccessException("Choose a writable destination folder.");
        }

        if (!Directory.Exists(folder)) { throw new DirectoryNotFoundException("The destination folder no longer exists."); }

        if (newName is not null)
        {
            FileNameValidator.ThrowIfInvalid(newName);
            if (!move || paths.Count != 1) { throw new ArgumentException("Select one item to rename."); }
        }

        var targets = new HashSet<string>(StringComparer.Ordinal);
        var transfers = new List<(string Source, string Target)>();
        foreach (var source in SelectSources(rootPath, root, paths, forTransfer: newName is null))
        {
            var name = newName ?? Path.GetFileName(source);
            var directory = Directory.Exists(source);
            if (newName is not null && !directory)
            {
                if (EncryptedFileContent.IsEncryptedPath(source) && !EncryptedFileContent.IsEncryptedPath(name))
                {
                    name += EncryptedFileContent.FileExtension;
                }
                else if (!EncryptedFileContent.IsEncryptedPath(source) && EncryptedFileContent.IsEncryptedPath(name))
                {
                    throw new ArgumentException("An unencrypted file cannot be renamed as an encrypted file.");
                }
            }

            var target = FileExplorerPolicy.Resolve(root, rootPath, Path.Combine(folder, name));

            // A rename stays in its parent and cannot claim a protected workspace name.
            if (newName is not null && (!PathHelper.ArePathsEqual(folder, Path.GetDirectoryName(source)!) ||
                !FileExplorerPolicy.GetActions(root, FileExplorerPolicy.Relative(rootPath, target), directory).CanRenameAndDelete))
            {
                throw new UnauthorizedAccessException("Choose an available name in the same folder.");
            }

            // A capitalization-only rename can resolve to the source on a case-insensitive filesystem.
            var samePath = PathHelper.ArePathsEqual(source, target);
            var changesCase = newName is not null && samePath && !source.Equals(target, StringComparison.Ordinal);
            if (samePath && !changesCase || directory && PathHelper.IsPathWithinDirectory(folder, source))
            {
                throw new InvalidOperationException("Choose a different destination outside the selected folder.");
            }

            if (!targets.Add(PathHelper.GetPathComparisonKey(target)) || !changesCase &&
                (Directory.Exists(target) || File.Exists(target) && (directory || !replace || newName is not null)))
            {
                throw new IOException($"An item named '{name}' already exists at the destination.");
            }

            transfers.Add((source, target));
        }

        ct.ThrowIfCancellationRequested();
        foreach (var (source, target) in transfers)
        {
            if (!move) { Copy(source, target, replace); }
            else if (Directory.Exists(source)) { Directory.Move(source, target); }
            else { File.Move(source, target, overwrite: replace && newName is null); }
        }

        return transfers;
    }

    public static IReadOnlyList<string> SelectSources(string rootPath, FileRoot root, IReadOnlyList<string> paths, bool forTransfer)
    {
        if (paths.Count == 0) { throw new ArgumentException("Select at least one item."); }

        var sources = paths.Select(path => FileExplorerPolicy.Resolve(root, rootPath, path)).ToArray();
        var keys = sources.Select(PathHelper.GetPathComparisonKey).ToHashSet(StringComparer.Ordinal);
        if (keys.Count != sources.Length) { throw new ArgumentException("Each selected item must be unique."); }

        foreach (var source in sources)
        {
            var actions = FileExplorerPolicy.GetActions(root, FileExplorerPolicy.Relative(rootPath, source), !forTransfer && Directory.Exists(source));
            if (!(forTransfer ? actions.CanTransfer : actions.CanRenameAndDelete))
            {
                throw new UnauthorizedAccessException("This item has a fixed location.");
            }

            if (!Path.Exists(source)) { throw new FileNotFoundException("The selected item no longer exists.", source); }

            for (var parent = Path.GetDirectoryName(source); parent is not null; parent = Path.GetDirectoryName(parent))
            {
                if (keys.Contains(PathHelper.GetPathComparisonKey(parent)))
                {
                    throw new ArgumentException("Select the folder or its children once.");
                }
            }
        }

        return sources;
    }

    private static void Copy(string source, string target, bool replace)
    {
        // Publish only a complete copy so a failed read cannot truncate the destination.
        var staging = FileUtil.CreateSiblingTempPath(target);
        try
        {
            if (Directory.Exists(source))
            {
                CopyDirectory(new DirectoryInfo(source), staging);
                Directory.Move(staging, target);
            }
            else
            {
                File.Copy(source, staging);
                File.Move(staging, target, overwrite: replace);
            }
        }
        finally
        {
            if (Directory.Exists(staging)) { Directory.Delete(staging, recursive: true); }
            else { File.Delete(staging); }
        }
    }

    private static void CopyDirectory(DirectoryInfo source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var entry in source.EnumerateFileSystemInfos())
        {
            if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                throw new IOException($"The folder contains a link named '{entry.Name}'.");
            }

            var target = Path.Combine(destination, entry.Name);
            if (entry is DirectoryInfo child) { CopyDirectory(child, target); }
            else { File.Copy(entry.FullName, target); }
        }
    }
}
