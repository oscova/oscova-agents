using Oscova.Agents.Core.AgentPlugins;

namespace Oscova.Agents.Core.ApiContracts.AgentPlugins;

/// <summary>Installs a named plugin from an HTTPS Git marketplace for the account, optionally limited to a project.</summary>
public sealed class InstallAgentPluginRequest
{
    public string Name { get; set; } = "";
    /// <summary>Marketplace repository URL, for example <c>https://github.com/owner/repo</c>.</summary>
    public string Marketplace { get; set; } = "";
    /// <summary>Commit to pin, overriding the catalog's ref.</summary>
    public string? Revision { get; set; }
    public string? ProjectId { get; set; }
    /// <summary>Reuses a retained web approval for the exact same code and scope.</summary>
    public bool AcceptHooks { get; set; }
}

/// <summary>Lists only the installation facts needed by the agent editors.</summary>
public sealed record AgentPluginChoice(string Id, string Name, string? Project, bool Enabled, ISet<string> AgentIds);

/// <summary>Changes only the choices edited for one agent in the signed-in account.</summary>
public sealed record AgentPluginSelection(string AgentId, IReadOnlyList<string> Added, IReadOnlyList<string> Removed);

/// <summary>Approves reviewed hook handlers by the keys the review list returned.</summary>
public sealed class ApproveAgentPluginHooksRequest
{
    public IReadOnlyList<string> Keys { get; set; } = [];
}

/// <summary>Turns one bundled skill or hook handler on or off without removing its package.</summary>
public sealed class SetAgentPluginComponentRequest
{
    public string Component { get; set; } = "";
    public bool Enabled { get; set; }
}

/// <summary>Describes an installed agent plugin in lists, receipts and details.</summary>
public sealed class AgentPluginSummary
{
    public bool IsShared { get; set; }
    public bool IsManaged { get; set; }
    public bool HasConflict { get; set; }
    // The operator can still withdraw a snapshot after uninstalling its source.
    public bool PublicationOnly { get; set; }
    public bool SyncFailed { get; set; }

    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Version { get; set; } = "";
    public string Description { get; set; } = "";
    public string? Publisher { get; set; }
    public string? Website { get; set; }
    public string Profile { get; set; } = "";
    public string Origin { get; set; } = "";
    public string? CatalogUrl { get; set; }
    public string? Revision { get; set; }
    public string? PinnedRevision { get; set; }
    public IReadOnlyList<string> AgentIds { get; set; } = [];
    public string? ProjectId { get; set; }
    /// <summary>The selected agent names, and the project name when the plugin is project-scoped, for display.</summary>
    public string Scope { get; set; } = "";
    public string? ProjectName { get; set; }
    public bool Enabled { get; set; }
    public IReadOnlyList<AgentPluginSkillSummary> Skills { get; set; } = [];
    /// <summary>One switch per component, with separate approval rows for the selected agents.</summary>
    public IReadOnlyList<AgentPluginHookSummary> Reviews { get; set; } = [];
    public IReadOnlyList<AgentPluginHookSummary> Hooks { get; set; } = [];
    public IReadOnlyList<AgentPluginUnsupported> Unsupported { get; set; } = [];
    public string UninstallCommand { get; set; } = "";

    /// <summary>Use the same eligibility for review counts, the composer and approval at save time.</summary>
    public IEnumerable<AgentPluginHookSummary> PendingReviews() =>
        Enabled ? Reviews.Where(row => row.IsPending()) : [];

    /// <summary>Keep the project limit visible beside the localized unassigned label.</summary>
    public string DisplayScope(string unassigned) =>
        AgentIds.Count > 0 ? Scope : ProjectName is null ? unassigned : $"{unassigned} · {ProjectName}";
}

/// <summary>One bundled skill and whether it is on.</summary>
public sealed record AgentPluginSkillSummary(string Name, string Description, bool Enabled);

/// <summary>One hook handler as disclosed for review, with the key used to approve it.</summary>
public sealed record AgentPluginHookSummary
{
    public string AgentId { get; set; } = "";
    /// <summary>Opaque approval key binding the agent, project, installation, source, digest and handler.</summary>
    public string Key { get; set; } = "";
    public string PluginId { get; set; } = "";
    /// <summary>The handler's component name for enabling or disabling it, such as <c>SessionStart-1</c>.</summary>
    public string HandlerId { get; set; } = "";
    public string PluginName { get; set; } = "";
    public string Source { get; set; } = "";
    public string Event { get; set; } = "";
    public string? Matcher { get; set; }
    public string Command { get; set; } = "";
    public int TimeoutSeconds { get; set; }
    public string? StatusMessage { get; set; }
    public string Scope { get; set; } = "";
    public string Device { get; set; } = "";
    /// <summary>Components are enabled or disabled. Reviews distinguish pending and approved grants.</summary>
    public string State { get; set; } = "";
    /// <summary><c>New</c> when never approved in this scope, <c>Changed</c> when an earlier revision was.</summary>
    public string? Change { get; set; }
    /// <summary>True for prompt handlers, which receive the message the user submits.</summary>
    public bool ReceivesPrompt { get; set; }
    /// <summary>Why the handler cannot run here, such as a project bound to a node.</summary>
    public string? UnavailableReason { get; set; }

    /// <summary>Only an available handler that lacks approval can be reviewed.</summary>
    public bool IsPending() => State == "Pending" && UnavailableReason is null;
}

/// <summary>Compares the installed revision with the one an update would publish.</summary>
public sealed class AgentPluginUpdateResult
{
    public string Id { get; set; } = "";
    public string InstalledVersion { get; set; } = "";
    public string CandidateVersion { get; set; } = "";
    public string? InstalledRevision { get; set; }
    public string? CandidateRevision { get; set; }
    public bool IsCurrent { get; set; }
    public bool Applied { get; set; }
    /// <summary>Command hooks and MCP servers that need approval for the candidate revision.</summary>
    public IReadOnlyList<string> Hooks { get; set; } = [];
}
