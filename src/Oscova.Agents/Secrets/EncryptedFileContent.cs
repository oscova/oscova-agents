using Oscova.Agents.Utils;
using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Oscova.Agents.Secrets;

/// <summary>Owns encrypted-file identification and authenticated content opening.</summary>
public static class EncryptedFileContent
{
    /// <summary>The suffix appended to encrypted file names.</summary>
    public const string FileExtension = ".enc";
    /// <summary>The protection purpose shared by encrypted-file readers and writers.</summary>
    public const string ProtectionPurpose = "encrypted-file";

    /// <summary>Returns whether the path uses the encrypted-file extension.</summary>
    public static bool IsEncryptedPath(string path) =>
        path.EndsWith(FileExtension, StringComparison.OrdinalIgnoreCase);

    /// <summary>Returns whether stored content starts with the encrypted envelope's version marker, such as <c>v1.</c>.</summary>
    public static bool HasEnvelopeMarker(ReadOnlySpan<byte> content)
    {
        var markerEnd = content.IndexOf((byte)'.');
        return markerEnd > 1 && content[0] == (byte)'v' &&
            int.TryParse(content[1..markerEnd], NumberStyles.None, CultureInfo.InvariantCulture, out var version) && version > 0;
    }

    /// <summary>Attempts to decrypt an encrypted-file payload, leaving raw content unchanged on failure.</summary>
    public static bool TryDecrypt(
        string userId,
        string path,
        string content,
        IContentProtector protector,
        out string plaintext,
        string purpose = ProtectionPurpose)
    {
        plaintext = content;
        if (!IsEncryptedPath(path))
        {
            return false;
        }

        var decrypted = protector.Unprotect(userId, purpose, content);
        if (decrypted is null)
        {
            return false;
        }

        plaintext = decrypted;
        return true;
    }

    /// <summary>Reads and decrypts a whole encrypted file, or returns null when it does not exist.</summary>
    public static async Task<string?> ReadAllTextAsync(
        string userId,
        string path,
        IContentProtector protector,
        CancellationToken ct = default,
        string purpose = ProtectionPurpose)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        var ciphertext = await FileUtil.ReadAllTextSharedAsync(path, ct).ConfigureAwait(false);
        return protector.Unprotect(userId, purpose, ciphertext)
            ?? throw new InvalidDataException("Encrypted file data could not be opened. The vault may be locked.");
    }

    /// <summary>Encrypts and atomically replaces a whole file as one envelope.</summary>
    public static Task WriteAllTextAsync(
        string userId,
        string path,
        string plaintext,
        IContentProtector protector,
        CancellationToken ct = default,
        string purpose = ProtectionPurpose) =>
        FileUtil.WriteAllTextAtomicAsync(
            path,
            protector.Protect(userId, purpose, plaintext),
            ct);

    /// <summary>Re-encrypts a file written under an earlier purpose with <see cref="ProtectionPurpose"/>; a file that does not open under it stays unchanged.</summary>
    public static async Task ReprotectAsync(
        string userId,
        string path,
        string earlierPurpose,
        IContentProtector protector,
        CancellationToken ct = default)
    {
        // A locked vault makes every file look foreign, so it must stop the caller instead of skipping files.
        if (!protector.IsAvailable(userId)) { throw new InvalidOperationException("Unlock your Vault Password before re-encrypting files."); }

        if (!File.Exists(path)) { return; }

        var ciphertext = await FileUtil.ReadAllTextSharedAsync(path, ct).ConfigureAwait(false);
        if (protector.Unprotect(userId, earlierPurpose, ciphertext) is { } plaintext)
        {
            await WriteAllTextAsync(userId, path, plaintext, protector, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Reads a complete encrypted file, or returns null when it is absent.</summary>
    public static string? ReadAllText(string userId, string path, IContentProtector protector)
    {
        if (!File.Exists(path)) { return null; }

        return protector.Unprotect(userId, ProtectionPurpose, FileUtil.ReadAllTextShared(path))
            ?? throw new InvalidDataException("Encrypted file data could not be opened. The vault may be locked.");
    }

    /// <summary>Encrypts and atomically replaces a whole file.</summary>
    public static void WriteAllText(string userId, string path, string plaintext, IContentProtector protector) =>
        FileUtil.WriteAllTextAtomic(path, protector.Protect(userId, ProtectionPurpose, plaintext));
}
