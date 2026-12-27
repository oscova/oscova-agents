using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

namespace Oscova.Agents.Persistence;

/// <summary>Serializes process-local updates to session index files that are rewritten atomically.</summary>
public sealed class FileSessionIndexCoordinator
{
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _gates = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Runs an update while excluding concurrent updates for the same user.</summary>
    public Task RunForUserAsync(
        string userId,
        Func<CancellationToken, Task> updateAsync,
        CancellationToken ct = default)
    {
        return RunAsync($"chat:{userId}", updateAsync, ct);
    }

    /// <summary>Runs an update while excluding concurrent updates for the same task.</summary>
    public Task RunForTaskAsync(
        string userId,
        string taskId,
        Func<CancellationToken, Task> updateAsync,
        CancellationToken ct = default)
    {
        // The user-id length makes the component boundary unambiguous when either id contains ':'.
        return RunAsync($"task:{userId.Length}:{userId}:{taskId}", updateAsync, ct);
    }

    /// <summary>Serializes admission and archive changes for one owned conversation.</summary>
    public Task RunForThreadAsync(string userId, string threadId, Func<CancellationToken, Task> operation, CancellationToken ct = default)
        => RunAsync(ThreadKey(userId, threadId), operation, ct);

    /// <summary>Holds a thread's write lock until its caller commits a multi-chat archive.</summary>
    public Task<IDisposable> AcquireThreadAsync(string userId, string threadId, CancellationToken ct) =>
        EnterAsync(ThreadKey(userId, threadId), ct);

    private static string ThreadKey(string userId, string threadId) => $"thread:{userId.Length}:{userId}:{threadId}";

    private async Task RunAsync(string key, Func<CancellationToken, Task> updateAsync, CancellationToken ct)
    {
        using var lease = await EnterAsync(key, ct).ConfigureAwait(false);
        await updateAsync(ct).ConfigureAwait(false);
    }

    private async Task<IDisposable> EnterAsync(string key, CancellationToken ct)
    {
        var gate = _gates.GetOrAdd(key, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct).ConfigureAwait(false);
        return new Lease(gate);
    }

    private sealed class Lease(SemaphoreSlim gate) : IDisposable
    {
        public void Dispose() => gate.Release();
    }
}
