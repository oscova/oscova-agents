using System.Text.Json;
using Microsoft.Extensions.Logging;
using Oscova.Agents.Core.Notifications;
using Oscova.Agents.Core.Settings;
using Oscova.Agents.Infrastructure.Utils;
using Oscova.Agents.Notifications;
using Oscova.Agents.Secrets;
using Oscova.Agents.Settings;
using Oscova.Agents.Utils;

namespace Oscova.Agents.Infrastructure.Notifications;

/// <summary>
/// Maintains the small JSONL-backed notification inbox used by the web shell bell.
/// </summary>
public sealed class NotificationInbox : INotificationInbox, IDisposable
{
    private const string InboxPurpose = "notifications\0inbox";
    private const int MaxEntriesPerScope = 50;
    private static readonly TimeSpan DedupeWindow = TimeSpan.FromSeconds(60);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IContentProtector _protector;
    private readonly IAppSettingsRepository _settingsRepository;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<NotificationInbox> _logger;
    private readonly IDisposable _subscription;
    private readonly Dictionary<string, List<NotificationEntry>> _mirror = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _writeGate = new();

    public NotificationInbox(
        NotificationHub<NotificationMessage> hub,
        IAppSettingsRepository settingsRepository,
        IContentProtector protector,
        ILoggerFactory loggerFactory)
    {
        _protector = protector;
        _settingsRepository = settingsRepository;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<NotificationInbox>();
        _subscription = hub.SubscribeAll(OnNotificationAsync);
    }

    public Task<IReadOnlyList<NotificationEntry>> GetForUserAsync(string userId, CancellationToken ct = default)
    {
        TryLoad(Inbox.ForUser(userId), out var entries);
        return Task.FromResult(entries);
    }

    public Task<IReadOnlyList<NotificationEntry>> GetSystemAsync(CancellationToken ct = default)
    {
        TryLoad(Inbox.System, out var entries);
        return Task.FromResult(entries);
    }

    public async Task<IReadOnlyList<NotificationEntry>> GetSystemForUserAsync(string userId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        TryLoad(Inbox.System, out var entries);
        return await FilterVisibleForUserAsync(userId, entries).ConfigureAwait(false);
    }

    public async Task<bool> ShouldDeliverToUserAsync(string userId, NotificationKind kind, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        return !await ShouldDropNotificationAsync(userId, kind, forLiveDelivery: true).ConfigureAwait(false);
    }

    public async Task MarkAllReadAsync(string userId, bool includeSystem, CancellationToken ct = default)
    {
        Mutate(Inbox.ForUser(userId), entries => entries.Select(entry => entry with { IsRead = true }).ToList());
        if (includeSystem)
        {
            var settings = await LoadPreferencesAsync(userId).ConfigureAwait(false);
            // Bulk actions affect only system notices visible to this user.
            Mutate(Inbox.System, entries => entries.Select(entry =>
                settings is not null && ShouldDropNotification(settings, entry.Kind)
                    ? entry : entry with { IsRead = true }).ToList());
        }
    }

    public Task MarkReadAsync(string userId, string entryId, bool isSystemEntry, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(entryId);

        Mutate(isSystemEntry ? Inbox.System : Inbox.ForUser(userId), entries => entries
            .Select(entry => string.Equals(entry.Id, entryId, StringComparison.OrdinalIgnoreCase)
                ? entry with { IsRead = true }
                : entry)
            .ToList());

        return Task.CompletedTask;
    }

    public async Task ClearAsync(string userId, bool includeSystem, CancellationToken ct = default)
    {
        Mutate(Inbox.ForUser(userId), _ => []);
        if (includeSystem)
        {
            var settings = await LoadPreferencesAsync(userId).ConfigureAwait(false);
            // Hidden notices remain available when their category is shown again.
            Mutate(Inbox.System, entries => entries.Where(entry =>
                settings is not null && ShouldDropNotification(settings, entry.Kind)).ToList());
        }
    }

    public Task RemoveSystemAsync(NotificationKind kind, CancellationToken ct = default)
    {
        RewritePlaintextLines(Inbox.System.FilePath, entry => entry.Kind == kind ? null : entry);
        return Task.CompletedTask;
    }

    public Task RewriteForUserAsync(string userId, Func<NotificationEntry, NotificationEntry> rewrite, CancellationToken ct = default)
    {
        RewritePlaintextLines(Inbox.ForUser(userId).FilePath, rewrite);
        return Task.CompletedTask;
    }

    public void EncryptForUser(string userId)
    {
        lock (_writeGate)
        {
            var inbox = Inbox.ForUser(userId);
            var path = inbox.FilePath;
            if (!File.Exists(path)) { return; }

            // A retry after the atomic replacement must leave the encrypted lines intact.
            var lines = File.ReadAllLines(path);
            if (lines.Length == 0 || lines[0].StartsWith("v1.", StringComparison.Ordinal)) { return; }

            WriteLines(inbox, lines.Where(line => !string.IsNullOrWhiteSpace(line)));
            _mirror.Remove(path);
        }
    }

    public void Dispose()
    {
        _subscription.Dispose();
    }

    private async Task OnNotificationAsync(string? userId, NotificationMessage message)
    {
        var targetUserId = string.IsNullOrWhiteSpace(userId) ? message.UserId : userId;
        var inbox = string.IsNullOrWhiteSpace(targetUserId) ? Inbox.System : Inbox.ForUser(targetUserId);

        if (inbox is Inbox.Personal user && await ShouldDropNotificationAsync(user.UserId, message.Kind).ConfigureAwait(false))
        {
            return;
        }

        var entry = new NotificationEntry(
            Guid.NewGuid().ToString("N"),
            message.Title,
            message.Body,
            message.Kind,
            DateTimeOffset.UtcNow,
            IsRead: false,
            message.AgentId,
            message.TaskId,
            message.RunId,
            message.ThreadId,
            IsSystem: inbox == Inbox.System,
            PluginId: message.PluginId);

        Append(inbox, entry);
    }

    private async Task<List<NotificationEntry>> FilterVisibleForUserAsync(string userId, IReadOnlyList<NotificationEntry> entries)
    {
        if (await LoadPreferencesAsync(userId).ConfigureAwait(false) is not { } settings)
        {
            return entries.ToList();
        }

        return entries
            .Where(entry => !ShouldDropNotification(settings, entry.Kind))
            .ToList();
    }

    private async Task<bool> ShouldDropNotificationAsync(string userId, NotificationKind kind, bool forLiveDelivery = false)
    {
        if (!_protector.IsAvailable(userId)) { return true; }

        if (await LoadPreferencesAsync(userId).ConfigureAwait(false) is not { } settings)
        {
            return false;
        }

        // Mute applies to live alerts, while the inbox still stores allowed notices.
        return (forLiveDelivery && settings.AreNotificationsMuted) || ShouldDropNotification(settings, kind);
    }

    /// <summary>Loads a user's notification preferences, or null when they cannot be read, such as while the vault is locked.</summary>
    private async Task<AssistantUiSettings?> LoadPreferencesAsync(string userId)
    {
        // Read failures stay in the log only: as notifications they would re-read the same unreadable preferences.
        using (_logger.BeginScope(new Dictionary<string, object?> { ["notificationHandled"] = true }))
        {
            try
            {
                var settings = new AssistantUiSettings(_settingsRepository, userId, _loggerFactory);
                await settings.LoadAsync().ConfigureAwait(false);
                return settings;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to read notification preferences for user '{UserId}'.", userId);
                return null;
            }
        }
    }

    private static bool ShouldDropNotification(AssistantUiSettings settings, NotificationKind kind)
    {
        if (kind is NotificationKind.SystemWarning && !settings.ShowLogWarningNotifications)
        {
            return true;
        }

        if (kind is NotificationKind.SystemError && !settings.ShowSystemErrorNotifications)
        {
            return true;
        }

        return false;
    }

    private void Append(Inbox inbox, NotificationEntry entry)
    {
        Mutate(inbox, entries =>
        {
            var mutable = entries.ToList();
            var last = mutable.Count == 0 ? null : mutable[^1];
            if (last is not null && IsDuplicate(last, entry))
            {
                mutable[^1] = entry with { Id = last.Id };
            }
            else
            {
                mutable.Add(entry);
            }

            return LatestEntries(mutable);
        });
    }

    private static bool IsDuplicate(NotificationEntry last, NotificationEntry next)
    {
        // Release discovery owns durable suppression, so distinct release notices must remain distinct here.
        if (next.Kind is NotificationKind.HarnessUpdate or NotificationKind.AvatarUpdate) { return false; }
        // Distinct task runs keep distinct inbox entries even when their stock titles match.
        return last.Kind == next.Kind
            && string.Equals(last.TaskId, next.TaskId, StringComparison.Ordinal)
            && string.Equals(last.RunId, next.RunId, StringComparison.Ordinal)
            && string.Equals(last.Title, next.Title, StringComparison.Ordinal)
            && string.Equals(last.ThreadId, next.ThreadId, StringComparison.Ordinal)
            && next.CreatedAt - last.CreatedAt <= DedupeWindow;
    }

    private void Mutate(Inbox inbox, Func<IReadOnlyList<NotificationEntry>, List<NotificationEntry>> update)
    {
        lock (_writeGate)
        {
            // An unavailable inbox still owns its history. Only a successful load permits a write.
            if (!TryLoad(inbox, out var current)) { return; }

            var next = update(current);
            WriteLines(inbox, next.Select(entry => JsonSerializer.Serialize(entry, JsonOptions)));
            _mirror[inbox.FilePath] = next;
        }
    }

    // Copies malformed lines verbatim, unlike Mutate, so a one-time rewrite never loses a stored line.
    private void RewritePlaintextLines(string path, Func<NotificationEntry, NotificationEntry?> rewrite)
    {
        lock (_writeGate)
        {
            if (!File.Exists(path)) { return; }

            var lines = new List<string>();
            foreach (var line in File.ReadLines(path).Where(line => !string.IsNullOrWhiteSpace(line)))
            {
                NotificationEntry? entry;
                try
                {
                    entry = JsonSerializer.Deserialize<NotificationEntry>(line, JsonOptions);
                }
                catch (JsonException)
                {
                    entry = null;
                }

                if (entry is null)
                {
                    lines.Add(line);
                }
                else if (rewrite(entry) is { } next)
                {
                    lines.Add(JsonSerializer.Serialize(next, JsonOptions));
                }
            }

            WriteRawLines(path, lines);
            _mirror.Remove(path);
        }
    }

    private bool TryLoad(Inbox inbox, out IReadOnlyList<NotificationEntry> entries)
    {
        lock (_writeGate)
        {
            // Check the vault before exposing cached personal titles.
            entries = [];
            if (inbox is Inbox.Personal user && !_protector.IsAvailable(user.UserId)) { return false; }

            var path = inbox.FilePath;
            if (!_mirror.TryGetValue(path, out var saved))
            {
                var loaded = new List<NotificationEntry>();
                if (File.Exists(path) && !TryRead(inbox, loaded)) { return false; }

                saved = LatestEntries(loaded);
                _mirror[path] = saved;
            }

            entries = saved;
            return true;
        }
    }

    private bool TryRead(Inbox inbox, List<NotificationEntry> entries)
    {
        var path = inbox.FilePath;
        foreach (var line in File.ReadLines(path))
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            // Never replace history with a partial inbox while conversion is pending.
            var json = inbox is Inbox.Personal user ? _protector.Unprotect(user.UserId, InboxPurpose, line) : line;
            if (json is null) { return false; }

            try
            {
                var entry = JsonSerializer.Deserialize<NotificationEntry>(json, JsonOptions);
                if (entry is not null)
                {
                    entries.Add(entry with { IsSystem = inbox == Inbox.System });
                }
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "Skipped malformed notification inbox line from '{Path}'.", path);
            }
        }

        return true;
    }

    private static List<NotificationEntry> LatestEntries(List<NotificationEntry> entries) =>
        entries.OrderByDescending(entry => entry.CreatedAt)
            .Take(MaxEntriesPerScope)
            .OrderBy(entry => entry.CreatedAt)
            .ToList();

    private void WriteLines(Inbox inbox, IEnumerable<string> lines)
    {
        if (inbox is Inbox.Personal user)
        {
            lines = lines.Select(line => _protector.Protect(user.UserId, InboxPurpose, line));
        }

        WriteRawLines(inbox.FilePath, lines);
    }

    // An interrupted write leaves the previous inbox intact.
    private static void WriteRawLines(string path, IEnumerable<string> lines) =>
        FileUtil.WriteAllTextAtomic(path, string.Concat(lines.Select(line => line + Environment.NewLine)));

    /// <summary>Keeps the file location and its vault owner together.</summary>
    private record Inbox
    {
        private Inbox() { }

        public static Inbox System { get; } = new();
        public sealed record Personal(string UserId) : Inbox;

        public static Inbox ForUser(string userId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(userId);
            return new Personal(userId);
        }

        public string FilePath => this is Personal user
            ? Path.Combine(PathUtil.AppDataPath, "users", user.UserId, "notifications", "inbox.jsonl")
            : Path.Combine(PathUtil.AppDataPath, "notifications", "system-inbox.jsonl");
    }
}
