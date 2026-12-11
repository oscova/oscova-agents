using Oscova.Agents.Core.Interfaces;
using Oscova.Agents.Core.Users;
using Oscova.Agents.FileBackups;
using Oscova.Agents.Persistence;
using Oscova.Agents.Secrets;
using Oscova.Agents.Utils;

namespace Oscova.Agents.Infrastructure.Memory;

/// <summary>Recognizes personal OKF edits at save time and preserves their exact encrypted contents.</summary>
public sealed class PersonalKnowledgeFiles(IUserDirectoryService directories, IUserFileBackupService history, IContentProtector protector)
{
    public static bool IsIndex(string path) => Path.GetFileName(path).Equals("index.md.enc", StringComparison.OrdinalIgnoreCase);

    internal static bool HasBundleHeader(string? text) =>
        text is not null && MarkdownFrontmatter.Split(text).Yaml is { } yaml &&
        yaml.Split('\n').Any(line => line.StartsWith("okf_version:", StringComparison.Ordinal));

    public async Task<bool> ContainsAsync(string userId, string path, string? newText, CancellationToken ct)
    {
        var root = directories.GetUserDirectoryPath(userId);
        if (!path.EndsWith(".md.enc", StringComparison.OrdinalIgnoreCase) || !PathHelper.IsPathWithinDirectory(path, root))
        {
            return false;
        }

        if (IsIndex(path) && HasBundleHeader(newText))
        {
            return true;
        }

        // OKF subdirectory indexes point into the bundle. Only its root index carries the format marker.
        for (var parent = Path.GetDirectoryName(path); parent is not null && !PathHelper.ArePathsEqual(parent, root); parent = Path.GetDirectoryName(parent))
        {
            var index = Path.Combine(parent, "index.md.enc");
            var info = new FileInfo(index);
            if (!info.Exists || info.Length > UserFileLimits.MaxEncryptedEditSizeBytes || PathHelper.HasSymlinkInPath(index, root)) { continue; }

            var stored = await FileUtil.ReadAllTextSharedAsync(index, ct).ConfigureAwait(false);
            EncryptedFileContent.TryDecrypt(userId, index, stored, protector, out var text);
            if (HasBundleHeader(text)) { return true; }
        }

        return false;
    }

    public async Task<bool> SaveAsync(string userId, string path, string text, Func<string, Task> commit, CancellationToken ct)
    {
        if (File.Exists(path))
        {
            var stored = await FileUtil.ReadAllTextSharedAsync(path, ct).ConfigureAwait(false);
            if (EncryptedFileContent.TryDecrypt(userId, path, stored, protector, out var current) && current == text) { return true; }
        }

        var ciphertext = protector.Protect(userId, EncryptedFileContent.ProtectionPurpose, text);
        return await RecordAsync(userId, path, ciphertext, () => commit(ciphertext), ct).ConfigureAwait(false);
    }

    public Task<bool> RecordAsync(string userId, string path, string ciphertext, Func<Task> commit, CancellationToken ct)
    {
        var relative = PathHelper.ToSlashSeparatedRelativePath(Path.GetRelativePath(directories.GetUserDirectoryPath(userId), path));
        return VersionedFileWrite.SaveAsync(history, userId, relative, ciphertext, commit, ct);
    }
}
