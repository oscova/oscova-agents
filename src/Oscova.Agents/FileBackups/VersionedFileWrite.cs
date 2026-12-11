using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Oscova.Agents.FileBackups;

/// <summary>Orders personal versioned writes, restores and history clears for each user.</summary>
public static class VersionedFileWrite
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new(StringComparer.Ordinal);

    /// <summary>Preserves the live version, performs the write and archives the committed contents.</summary>
    public static Task<bool> SaveAsync(IUserFileBackupService history, string userId, string relativePath,
        string committedContent, Func<Task> write, CancellationToken ct = default) =>
        SaveBatchAsync(history, userId, [(relativePath, committedContent, write)], ct);

    internal static Task<bool> SaveBatchAsync(IUserFileBackupService history, string userId,
        IReadOnlyList<(string Path, string Content, Func<Task> Write)> files, CancellationToken ct, bool reconcile = false) =>
        ForUserAsync(userId, () => SaveCoreAsync(history, userId, files, ct, reconcile), ct);

    internal static async Task<bool> SaveCoreAsync(IUserFileBackupService history, string userId,
        IReadOnlyList<(string Path, string Content, Func<Task> Write)> files, CancellationToken ct, bool reconcile = false)
    {
        var archived = true;

        // Preserve every displaced version before a concept or any of its indexes changes.
        foreach (var file in files)
        {
            try
            {
                var prior = await history.CaptureBeforeMutationAsync(userId, file.Path, ct).ConfigureAwait(false);
                if (prior.Status is not (UserFileBackupCaptureStatus.Captured or UserFileBackupCaptureStatus.SkippedDuplicate or UserFileBackupCaptureStatus.SkippedMissing))
                {
                    throw new InvalidOperationException("The existing file cannot be preserved in history. Choose a new name.");
                }
            }
            catch (Exception ex) when (reconcile && ex is (IOException or UnauthorizedAccessException or InvalidOperationException))
            {
                // A completed deletion needs an accurate live index even when its history is unavailable.
                archived = false;
            }
        }

        // Once admitted, finish the indexes even when a committed file's snapshot fails.
        foreach (var file in files)
        {
            await file.Write().ConfigureAwait(false);
            archived &= await history.CaptureCommittedAsync(userId, file.Path, file.Content, CancellationToken.None).ConfigureAwait(false);
        }

        return archived;
    }

    internal static async Task<T> ForUserAsync<T>(string userId, Func<Task<T>> action, CancellationToken ct)
    {
        var gate = Gates.GetOrAdd(userId, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try { return await action().ConfigureAwait(false); }
        finally { gate.Release(); }
    }
}
