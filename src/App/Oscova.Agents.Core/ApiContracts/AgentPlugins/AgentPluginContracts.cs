using Oscova.Agents.Core.AgentPlugins;

namespace Oscova.Agents.Core.ApiContracts.AgentPlugins;

/// <summary>Installs a named plugin from an HTTPS Git marketplace for one agent and optional project.</summary>
public sealed class InstallAgentPluginRequest
{
    public string Name { get; set; } = "";
    /// <summary>Marketplace repository URL, for example <c>https://github.com/owner/repo</c>.</summary>
    public string Marketplace { get; set; } = "";
    /// <summary>Commit to pin, overriding the catalog's ref.</summary>
    public string? Revision { get; set; }
    public string AgentId { get; set; } = "";
    public string? ProjectId { get; set; }
    /// <summary>Reuses a retained web approval for the exact same code and scope.</summary>
    public bool AcceptHooks { get; set; }
}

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
    public string AgentId { get; set; } = "";
    public string? ProjectId { get; set; }
    /// <summary>The agent name, and the project name when the plugin is project-scoped, for display.</summary>
    public string Scope { get; set; } = "";
    public bool Enabled { get; set; }
    public IReadOnlyList<AgentPluginSkillSummary> Skills { get; set; } = [];
    public IReadOnlyList<AgentPluginHookSummary> Hooks { get; set; } = [];
    public IReadOnlyList<AgentPluginUnsupported> Unsupported { get; set; } = [];
    public string UninstallCommand { get; set; } = "";
}

/// <summary>One bundled skill and whether it is on.</summary>
public sealed record AgentPluginSkillSummary(string Name, string Description, bool Enabled);

/// <summary>One hook handler as disclosed for review, with the key used to approve it.</summary>
public sealed class AgentPluginHookSummary
{
    /// <summary>Opaque approval key binding the plugin, revision digest and handler.</summary>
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
    /// <summary><c>Approved</c>, <c>Pending</c> or <c>Disabled</c>.</summary>
    public string State { get; set; } = "";
    /// <summary><c>New</c> when never approved in this scope, <c>Changed</c> when an earlier revision was.</summary>
    public string? Change { get; set; }
    /// <summary>True for prompt handlers, which receive the message the user submits.</summary>
    public bool ReceivesPrompt { get; set; }
    /// <summary>Why the handler cannot run here, such as a project bound to a node.</summary>
    public string? UnavailableReason { get; set; }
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
