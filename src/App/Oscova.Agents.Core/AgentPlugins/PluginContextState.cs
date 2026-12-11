using System.Text.Json;
using Microsoft.Agents.AI;
using Oscova.Agents.Core.Hooks;
using Oscova.Agents.Hooks;

namespace Oscova.Agents.Core.AgentPlugins;

/// <summary>Keeps approved hook context in the session's encrypted state bag, its only stored copy, so chat history never replays a revoked entry.</summary>
public static class PluginContextState
{
    private const string StateKey = "Oscova.Plugins.Context";

    // shortcut: the oldest entries drop past this count, raise it if a real package needs more history.
    private const int MaxEntries = 32;

    /// <summary>Reads the stored entries in delivery order.</summary>
    public static IReadOnlyList<HookContextEntry> Get(AgentSession session) =>
        session.StateBag.TryGetValue<List<HookContextEntry>>(StateKey, out var entries) && entries is not null ? entries : [];

    /// <summary>Whether any lifecycle event has stored state for this session, used to tell startup from an existing session.</summary>
    public static bool Exists(AgentSession session) => session.StateBag.TryGetValue<List<HookContextEntry>>(StateKey, out var entries) && entries is not null;

    /// <summary>Appends a dispatch's entries after earlier ones. An empty result still marks the session as started.</summary>
    public static void Append(AgentSession session, IReadOnlyList<HookContextEntry> entries) =>
        Replace(session, [.. Get(session), .. entries]);

    /// <summary>Retains the original startup result when a corrected first prompt rewinds the session.</summary>
    public static void RestoreStartup(AgentSession session, JsonElement? saved)
    {
        if (Exists(session) || saved is not { } value || !value.TryGetProperty("stateBag", out var bag)) { return; }

        // Keep startup context and its empty marker. Prompt hook entries belong to the discarded wording.
        if (AgentSessionStateBag.Deserialize(bag).TryGetValue<List<HookContextEntry>>(StateKey, out var entries) && entries is not null)
        {
            Replace(session, entries.Where(entry => entry.Event == HookEventKind.SessionStart).ToArray());
        }
    }

    /// <summary>Initializes package state before the prompt hook on a first turn or explicit Resume.</summary>
    public static async Task StartSessionAsync(IAgentRuntimeHookService hooks, SessionHookContext context, AgentSession session, bool resume, CancellationToken ct)
    {
        var source = !Exists(session) ? "startup" : resume ? "resume" : null;

        if (source is not null)
        {
            var started = await hooks.DispatchLifecycleAsync(new LifecycleHookContext
            {
                Event = HookEventKind.SessionStart,
                UserId = context.UserId,
                AgentId = context.AgentId,
                ChatThreadId = context.ChatThreadId,
                Source = source
            }, ct).ConfigureAwait(false);

            // A resumed start supersedes the earlier start's rules instead of repeating them.
            Replace(session, [.. Get(session).Where(entry => entry.Event != HookEventKind.SessionStart), .. started.Context]);
        }
    }

    /// <summary>Replaces the stored set, as compaction does with freshly restored context.</summary>
    public static void Replace(AgentSession session, IReadOnlyList<HookContextEntry> entries) =>
        session.StateBag.SetValue(StateKey, entries.Skip(Math.Max(0, entries.Count - MaxEntries)).ToList());
}
