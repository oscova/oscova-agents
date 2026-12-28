using System.Security.Cryptography;
using System.Text;

namespace Oscova.Agents.Core.Cli;

/// <summary>Coordinates local startup and destructive lifecycle operations outside persistent user data.</summary>
public static class LocalLifecycleLease
{
    private const string LifecycleFile = "lifecycle.lock";
    private const string AvatarFile = "avatar.lock";

    /// <summary>Tells a user what to do while another process holds the lifecycle lease.</summary>
    public const string BusyMessage = "Oscova is starting, stopping or updating on this computer. Let that finish or cancel it, then try again.";

    /// <summary>Returns the private coordination directory shared by processes using one CLI root.</summary>
    public static string GetDirectory(string cliRoot)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(cliRoot));
        if (OperatingSystem.IsWindows()) { root = root.ToUpperInvariant(); }

        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(root)));
        var directory = Path.Combine(Path.GetTempPath(), "oscova-lifecycle-" + key);
        if (Directory.Exists(directory) && (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
        {
            throw new IOException($"Lifecycle coordination directory cannot be a link: '{directory}'.");
        }

        CliFileSecurity.EnsurePrivateDirectory(directory);
        return directory;
    }

    /// <summary>Waits briefly for another lifecycle owner using the existing file-lease policy.</summary>
    public static Task<FileStream> AcquireAsync(string cliRoot, CancellationToken cancellationToken) =>
        AcquireAsync(cliRoot, LifecycleFile, BusyMessage, cancellationToken);

    /// <summary>Coordinates Avatar Engine changes separately, so a long download never holds up starting or stopping Oscova.</summary>
    public static Task<FileStream> AcquireAvatarAsync(string cliRoot, CancellationToken cancellationToken) =>
        AcquireAsync(cliRoot, AvatarFile, "The Avatar Engine or Oscova is being installed, updated or removed on this computer. Let that finish or cancel it, then try again.", cancellationToken);

    /// <summary>Returns null immediately when startup or another lifecycle operation owns the gate.</summary>
    public static FileStream? TryAcquire(string cliRoot) =>
        AvatarFileLease.TryAcquire(Path.Combine(GetDirectory(cliRoot), LifecycleFile));

    /// <summary>Returns null immediately while the Avatar Engine is being installed or changed.</summary>
    public static FileStream? TryAcquireAvatar(string cliRoot) =>
        AvatarFileLease.TryAcquire(Path.Combine(GetDirectory(cliRoot), AvatarFile));

    // People read this message, so it says what is busy instead of naming the lock file.
    private static async Task<FileStream> AcquireAsync(string cliRoot, string file, string busyMessage, CancellationToken cancellationToken)
    {
        try
        {
            return await AvatarFileLease.AcquireAsync(Path.Combine(GetDirectory(cliRoot), file), cancellationToken).ConfigureAwait(false);
        }
        catch (IOException ex) when (FileContention.IsContention(ex))
        {
            throw new LifecycleBusyException(busyMessage, ex);
        }
    }
}

/// <summary>Reports in plain words that another process still holds a lifecycle lease.</summary>
public sealed class LifecycleBusyException(string message, Exception innerException) : IOException(message, innerException);
