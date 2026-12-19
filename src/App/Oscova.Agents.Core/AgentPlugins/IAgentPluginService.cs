using Oscova.Agents.Core.Conversation;
using Oscova.Agents.Core.ApiContracts.AgentPlugins;
using Oscova.Agents.Hooks;

namespace Oscova.Agents.Core.AgentPlugins;

/// <summary>Owns each user's agent plugins: acquisition, revisions, hook approvals and the contributions runs resolve, for the CLI and Settings alike.</summary>
public interface IAgentPluginService
{
    /// <summary>Publishes or withdraws the operator's current package for all accounts.</summary>
    Task ShareAsync(string userId, string pluginId, bool enabled, bool confirmed, CancellationToken ct = default);

    /// <summary>Protects managed packages from file editor changes.</summary>
    Task RequireEditableAsync(string userId, string path, CancellationToken ct);

    /// <summary>Installs or reinstalls a named plugin from an operator-approved HTTPS Git marketplace.</summary>
    Task<AgentPluginSummary> InstallAsync(string userId, InstallAgentPluginRequest request, CancellationToken ct = default);

    /// <summary>Installs or replaces a plugin from an uploaded ZIP of its directory.</summary>
    Task<AgentPluginSummary> InstallLocalAsync(string userId, Stream archive, string? projectId, bool acceptHooks, CancellationToken ct = default);

    /// <summary>Reads the account selection once for all agent editors.</summary>
    Task<IReadOnlyList<AgentPluginChoice>> GetChoicesAsync(string userId, CancellationToken ct = default);

    /// <summary>Applies one agent editor's changes to the caller's catalog.</summary>
    Task SelectAsync(string userId, AgentPluginSelection selection, CancellationToken ct = default);

    /// <summary>Lists the user's installed agent plugins with their components and review state.</summary>
    Task<IReadOnlyList<AgentPluginSummary>> ListAsync(string userId, CancellationToken ct = default);

    /// <summary>Describes one installed plugin, or throws when it is not installed.</summary>
    Task<AgentPluginSummary> InspectAsync(string userId, string pluginId, CancellationToken ct = default);

    /// <summary>Compares the recorded source with the installed revision, and publishes the candidate when <paramref name="apply"/> is set.</summary>
    Task<AgentPluginUpdateResult> UpdateAsync(string userId, string pluginId, bool apply, CancellationToken ct = default);

    /// <summary>Turns the whole plugin on or off from the next turn, keeping its approvals.</summary>
    Task<AgentPluginSummary> SetEnabledAsync(string userId, string pluginId, bool enabled, CancellationToken ct = default);

    /// <summary>Turns one bundled skill (by name) or hook handler (by handler ID) on or off.</summary>
    Task<AgentPluginSummary> SetComponentEnabledAsync(string userId, string pluginId, string component, bool enabled, CancellationToken ct = default);

    /// <summary>Removes the package and its contributions, keeping user plugin data and retained approvals.</summary>
    Task UninstallAsync(string userId, string pluginId, CancellationToken ct = default);

    /// <summary>Lists handlers awaiting review for an agent and optional project.</summary>
    Task<IReadOnlyList<AgentPluginHookSummary>> GetPendingHooksAsync(string userId, string agentId, string? projectId, CancellationToken ct = default);

    /// <summary>Records approvals from a signed-in web session after revalidating each key against the current revision.</summary>
    Task ApproveHooksAsync(string userId, IReadOnlyList<string> keys, CancellationToken ct = default);

    /// <summary>Removes the plugin's approvals and stops its running hook processes.</summary>
    Task RevokeHooksAsync(string userId, string pluginId, CancellationToken ct = default);

    /// <summary>Resolves approved, enabled handlers for an event in the given scope.</summary>
    Task<IReadOnlyList<AgentPluginRunnableHandler>> ResolveHandlersAsync(string userId, string agentId, string? projectId, HookEventKind hookEvent, CancellationToken ct = default);

    /// <summary>Resolves selected package and data directories with enabled bundled skills for one agent and project.</summary>
    Task<AgentPackages> ResolvePackagesAsync(string userId, string agentId, string? projectId, CancellationToken ct = default);

    /// <summary>Refreshes the account's runnable plugin MCP servers and returns the IDs of those scoped to this agent and project.</summary>
    Task<IReadOnlyList<string>> ResolveMcpServersAsync(string userId, string agentId, string? projectId, CancellationToken ct = default);

    /// <summary>Keeps only context whose package, handler and approval still allow it in future requests.</summary>
    Task<IReadOnlyList<HookContextEntry>> FilterEligibleAsync(string userId, string agentId, string? projectId, IReadOnlyList<HookContextEntry> entries, string? parentAgentId = null, CancellationToken ct = default);
}

/// <summary>A handler ready to launch, with the package facts its profile needs. <c>Cancellation</c> fires when the user revokes the plugin's approvals.</summary>
public sealed record AgentPluginRunnableHandler(
    AgentPluginInstall Install,
    AgentPluginHandler Handler,
    string Profile,
    string PackageRoot,
    string DataDirectory,
    CancellationToken Cancellation);
