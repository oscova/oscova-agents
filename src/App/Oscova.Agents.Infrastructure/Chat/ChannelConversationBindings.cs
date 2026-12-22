using Oscova.Agents.Core.Settings;

namespace Oscova.Agents.Infrastructure.Chat;

/// <summary>Keeps notification reply destinations separate from web selection for this host's lifetime.</summary>
public sealed class ChannelConversationBindings(TimeProvider clock)
{
    private readonly Lock _lock = new();
    private readonly Dictionary<(string UserId, string ChannelId), (string ThreadId, DateTimeOffset ExpiresAt, int RenewMinutes)> _bindings = [];

    /// <summary>Replaces a channel's destination and starts its window when the notification is sent.</summary>
    public void Bind(string userId, string channelId, string threadId, int windowMinutes) =>
        Set(userId, channelId, threadId, windowMinutes, renew: false);

    /// <summary>Routes a channel to the chat its user selected. The window starts now and each later message renews it.</summary>
    public void Select(string userId, string channelId, string threadId, int windowMinutes) =>
        Set(userId, channelId, threadId, windowMinutes, renew: true);

    private void Set(string userId, string channelId, string threadId, int windowMinutes, bool renew)
    {
        lock (_lock)
        {
            var key = (userId, channelId);
            var minutes = AssistantUiSettings.NormalizeChatResumeWindowMinutes(windowMinutes);
            if (minutes == 0) { _bindings.Remove(key); }
            else { _bindings[key] = (threadId, clock.GetUtcNow().AddMinutes(minutes), renew ? minutes : 0); }
        }
    }

    /// <summary>Returns the unexpired destination. Only a user's own selection renews here, a notification window never extends.</summary>
    public string? GetThreadId(string userId, string channelId)
    {
        lock (_lock)
        {
            var key = (userId, channelId);
            if (!_bindings.TryGetValue(key, out var binding)) { return null; }

            var now = clock.GetUtcNow();
            if (now < binding.ExpiresAt)
            {
                if (binding.RenewMinutes > 0) { _bindings[key] = binding with { ExpiresAt = now.AddMinutes(binding.RenewMinutes) }; }

                return binding.ThreadId;
            }

            _bindings.Remove(key);
            return null;
        }
    }

    /// <summary>Whether a notification can still route a reply to this chat.</summary>
    public bool HasLiveBinding(string userId, string threadId)
    {
        lock (_lock)
        {
            var now = clock.GetUtcNow();
            return _bindings.Any(pair => pair.Key.UserId == userId && pair.Value.ExpiresAt > now &&
                string.Equals(pair.Value.ThreadId, threadId, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>Ends a channel binding when the user starts a new conversation.</summary>
    public void Clear(string userId, string channelId)
    {
        lock (_lock) { _bindings.Remove((userId, channelId)); }
    }
}
