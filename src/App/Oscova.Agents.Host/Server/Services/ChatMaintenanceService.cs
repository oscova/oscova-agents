using System.Collections.Concurrent;
using Oscova.Agents.Conversations;
using Oscova.Agents.Core.Notifications;
using Oscova.Agents.Host.Server.Chat;
using Oscova.Agents.Notifications;
using Oscova.Agents.Persistence;
using Oscova.Agents.Secrets;
using Oscova.Agents.Infrastructure.Chat;
using Oscova.Agents.Infrastructure.Users;

namespace Oscova.Agents.Host.Server.Services;

/// <summary>
/// Expires incognito chats and archives inactive saved chats on each account's schedule.
/// </summary>
public sealed class ChatMaintenanceService(
    UserServiceManager userServiceManager,
    ChatSessionService chatSessionService,
    ThreadRunGuard threadRunGuard,
    ChatRunHost runHost,
    ChannelConversationBindings bindings,
    FileSessionIndexCoordinator coordinator,
    IContentProtector protector,
    NotificationHub<ChatThreadChanged> notifications,
    TimeProvider clock,
    ILogger<ChatMaintenanceService> logger) : BackgroundService
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan IdleWindow = TimeSpan.FromMinutes(30);

    // Only successfully prepared vaults have a schedule. Process restart naturally makes the next unlock due.
    private readonly ConcurrentDictionary<string, ArchiveSchedule> _schedules = new(StringComparer.Ordinal);
    private sealed record ArchiveSchedule(int Days, DateTimeOffset Due);

    internal void VaultPrepared(UserServiceScope scope) =>
        _schedules[scope.UserId] = new(scope.UiSettings.AutoArchiveDays, DateTimeOffset.MinValue);

    internal Task ApplySavedPolicyAsync(UserServiceScope scope, CancellationToken ct)
    {
        var days = scope.UiSettings.AutoArchiveDays;
        while (_schedules.TryGetValue(scope.UserId, out var prior) && prior.Days != days)
        {
            var due = prior.Days == 0 || days < prior.Days ? DateTimeOffset.MinValue : prior.Due;
            if (_schedules.TryUpdate(scope.UserId, new(days, due), prior))
            {
                // Finish an admitted index write before acknowledging the new policy. Queued scans will recheck it.
                return coordinator.RunForUserAsync(scope.UserId, _ => Task.CompletedTask, ct);
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Clears abandoned private attachments at startup, then runs chat maintenance every five minutes.
    /// </summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogDebug("Chat maintenance started.");

        // A crash or a kill never runs the discard path, so clear whatever the last process staged.
        try
        {
            ChatAttachmentService.WipeIncognitoRoot();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to wipe the incognito attachment root at startup.");
        }

        using var timer = new PeriodicTimer(TickInterval, clock);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                try
                {
                    await RunMaintenanceAsync(stoppingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Chat maintenance failed.");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            logger.LogDebug("Chat maintenance stopped.");
        }
    }

    /// <summary>Runs both maintenance jobs for existing scopes without opening a locked vault.</summary>
    internal async Task RunMaintenanceAsync(CancellationToken ct)
    {
        foreach (var userId in userServiceManager.ActiveUserIds)
        {
            if (!userServiceManager.TryGetExistingScope(userId, out var scope)) { continue; }

            try
            {
                var cutoff = clock.GetUtcNow() - IdleWindow;
                var threads = await scope.ChatThreadRepository.GetIncognitoThreadsAsync(userId, ct).ConfigureAwait(false);
                foreach (var thread in threads)
                {
                    // An active response could recreate a discarded private thread as a saved chat.
                    if (thread.UpdatedAt <= cutoff && threadRunGuard.GetActiveRunId(userId, thread.Id) is null)
                    {
                        await chatSessionService.DeleteThreadAsync(userId, thread.Id, ct).ConfigureAwait(false);
                    }
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Incognito expiry failed for user {UserId}.", userId);
            }

            try
            {
                if (!_schedules.TryGetValue(userId, out var policy) || policy.Days == 0 ||
                    policy.Due > clock.GetUtcNow() || !protector.IsAvailable(userId)) { continue; }

                await ArchiveInactiveAsync(scope, policy, ct).ConfigureAwait(false);
                _schedules.TryUpdate(userId, policy with { Due = clock.GetUtcNow().AddDays(1) }, policy);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Automatic chat archiving failed for user {UserId}.", userId);
            }
        }
    }

    private async Task ArchiveInactiveAsync(UserServiceScope scope, ArchiveSchedule policy, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if ((now - DateTimeOffset.MinValue).Days < policy.Days) { return; }

        var cutoff = now.AddDays(-policy.Days);
        var userId = scope.UserId;
        var repository = scope.ChatThreadRepository;
        var threads = await repository.GetThreadsAsync(userId, ct).ConfigureAwait(false);
        var candidates = threads.Where(thread => thread.ArchivedAt is null && thread.UpdatedAt <= cutoff &&
            (thread.LastRestoredAt is null || thread.LastRestoredAt <= cutoff)).ToArray();
        var eligible = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var leases = new Stack<IDisposable>();
        IReadOnlyList<string> changed;
        try
        {
            // A branch can hold a thread lock while bulk deletion drains run leases. Take every thread lock before reserving runs.
            foreach (var thread in candidates)
            {
                leases.Push(await coordinator.AcquireThreadAsync(userId, thread.Id, ct).ConfigureAwait(false));
            }

            foreach (var thread in candidates)
            {
                var lease = threadRunGuard.Acquire(userId, thread.Id, Guid.NewGuid().ToString("N"));
                if (lease is null) { continue; }

                leases.Push(lease);
                if (await runHost.GetArchiveConflictAsync(scope, thread, ct).ConfigureAwait(false) is null)
                {
                    eligible.Add(thread.Id);
                }
            }

            eligible.RemoveWhere(id => bindings.HasLiveBinding(userId, id));
            if (eligible.Count == 0 || !protector.IsAvailable(userId)) { return; }

            changed = await repository.ArchiveInactiveAsync(userId, eligible, cutoff, now,
                () => _schedules.TryGetValue(userId, out var current) && current == policy, ct).ConfigureAwait(false);
        }
        finally
        {
            foreach (var lease in leases) { lease.Dispose(); }
        }

        if (changed.Count > 0)
        {
            await notifications.NotifyAsync(userId, new ChatThreadChanged(ArchivedThreadIds: changed)).ConfigureAwait(false);
        }
    }
}
