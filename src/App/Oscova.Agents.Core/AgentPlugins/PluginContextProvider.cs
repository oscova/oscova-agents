using Microsoft.Agents.AI;

namespace Oscova.Agents.Core.AgentPlugins;

/// <summary>Adds the session's stored plugin context to every model call as instructions below host policy, never to chat history.</summary>
public sealed class PluginContextProvider(IAgentPluginService plugins, string userId) : AIContextProvider
{
    /// <inheritdoc />
    protected override async ValueTask<AIContext> ProvideAIContextAsync(InvokingContext context, CancellationToken cancellationToken = default)
    {
        if (context.Session is not { } session || PluginContextState.Get(session) is not { Count: > 0 } stored) { return new(); }

        var eligible = await plugins.FilterEligibleAsync(userId, stored, cancellationToken).ConfigureAwait(false);
        if (eligible.Count == 0) { return new(); }

        return new() { Instructions = string.Join("\n\n", eligible.Select(entry => $"Context from the {entry.PackageId} plugin ({entry.Event}):\n{entry.Text}")) };
    }
}
