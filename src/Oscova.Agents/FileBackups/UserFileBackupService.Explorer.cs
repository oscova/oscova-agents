using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Oscova.Agents.Secrets;

namespace Oscova.Agents.FileBackups;

/// <summary>A filename with saved versions in the selected folder.</summary>
public sealed record FileHistoryItem(string Name, bool IsMissing);

/// <summary>Immediate children of one personal archive folder.</summary>
public sealed record FileHistoryDirectory(IReadOnlyList<string> Folders, IReadOnlyList<FileHistoryItem> Files, bool LiveFolderExists);

public sealed partial class UserFileBackupService
{
    /// <summary>Lists one archive folder without opening saved documents or walking its children.</summary>
    public FileHistoryDirectory ListDirectory(string userId, string? relativePath, CancellationToken ct)
    {
        var target = ResolveUserFilePath(userId, string.IsNullOrWhiteSpace(relativePath) ? "." : relativePath!);
        if (IsHistoryPath(target.RelativePath)) { throw new UnauthorizedAccessException("Access denied."); }

        var directory = Path.Combine(target.UserRoot, HistoryDirectory, target.RelativePath);
        EnsureHistoryDirectorySafe(target.UserRoot, directory);
        var liveFolderExists = Directory.Exists(target.FullPath);
        if (!Directory.Exists(directory)) { return new([], [], liveFolderExists); }

        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var live = liveFolderExists
            ? Directory.EnumerateFiles(target.FullPath).Select(Path.GetFileName).ToHashSet(comparer)
            : [];
        var folders = new List<string>();
        var names = new HashSet<string>(comparer);
        foreach (var entry in new DirectoryInfo(directory).EnumerateFileSystemInfos())
        {
            ct.ThrowIfCancellationRequested();
            if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint)) { continue; }

            if (entry is DirectoryInfo) { folders.Add(entry.Name); continue; }

            var stem = Path.GetFileNameWithoutExtension(entry.Name);
            var split = stem.LastIndexOf('.');
            if (split > 0 && TryParseBackupFileName(entry.Name, stem[..(split + 1)], out _, out _) && _isSupportedFile(stem[..split]))
            {
                names.Add(stem[..split]);
            }
        }

        folders.Sort(comparer);
        return new(folders, names.Order(comparer).Select(name => new FileHistoryItem(name, !live.Contains(name))).ToArray(), liveFolderExists);
    }

    /// <summary>Validates the live destination under the save gate before writing the selected immutable version.</summary>
    public Task<(UserFileBackupEntry Entry, bool Archived)> RestoreToAsync(string userId, string path, string id, string destination, bool replace, CancellationToken ct) =>
        VersionedFileWrite.ForUserAsync(userId, async () =>
        {
            var backup = await ReadBackupAsync(userId, path, id, ct).ConfigureAwait(false);
            var target = ResolveUserFilePath(userId, destination);
            if (IsHistoryPath(target.RelativePath) || !_isSupportedFile(target.RelativePath) ||
                EncryptedFileContent.IsEncryptedPath(path) != EncryptedFileContent.IsEncryptedPath(destination))
            {
                throw new InvalidOperationException("Choose a supported filename that preserves the file's encryption.");
            }

            if (Directory.Exists(target.FullPath) || !replace && File.Exists(target.FullPath))
            {
                throw new IOException("An item already exists at the restore destination.");
            }

            var archived = await VersionedFileWrite.SaveCoreAsync(this, userId,
                [(target.RelativePath, backup.Content, () => WriteRestoredContentAsync(userId, target.RelativePath, backup.Content))], ct).ConfigureAwait(false);
            return (backup.Entry, archived);
        }, ct);

    /// <summary>Clears only the current user's archive, ordered with versioned saves and restores.</summary>
    public Task ClearAsync(string userId, CancellationToken ct) =>
        VersionedFileWrite.ForUserAsync(userId, () =>
        {
            var userRoot = Path.GetFullPath(_userRootResolver(userId));
            var archive = Path.Combine(userRoot, HistoryDirectory);
            EnsureHistoryDirectorySafe(userRoot, archive);
            if (Directory.Exists(archive)) { Directory.Delete(archive, recursive: true); }
            else if (File.Exists(archive)) { throw new IOException("The file history directory is unavailable."); }

            return Task.FromResult(true);
        }, ct);
}
