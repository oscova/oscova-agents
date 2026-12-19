using Oscova.Agents.Core.Mcp;
using Oscova.Agents.Hooks;

namespace Oscova.Agents.Core.AgentPlugins;

/// <summary>One user's installed agent plugins and hook approvals, persisted encrypted in that user's settings.</summary>
public sealed class AgentPluginCatalog
{
    public IList<AgentPluginInstall> Installs { get; set; } = [];
    /// <summary>Approvals survive uninstall so a reinstall of identical code can reuse them with an explicit flag.</summary>
    public IList<AgentPluginGrant> Grants { get; set; } = [];
}

/// <summary>Records where an agent plugin came from, which revision is published and who it serves.</summary>
public sealed class AgentPluginInstall
{
    /// <summary>A new share after withdrawal starts fresh even for accounts that stayed locked.</summary>
    public Guid? PublicationId { get; set; }

    /// <summary>Identity in the form <c>name@marketplace</c>, or <c>name@local</c> for uploads.</summary>
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Marketplace { get; set; } = "";
    /// <summary>Canonical package origin, such as <c>https://github.com/owner/repo</c> or <c>local:name</c>.</summary>
    public string Origin { get; set; } = "";
    /// <summary>Catalog repository the name was resolved from, absent for local uploads.</summary>
    public string? CatalogUrl { get; set; }
    /// <summary>Package subdirectory inside its origin repository, empty for the repository root.</summary>
    public string SourcePath { get; set; } = "";
    /// <summary>Branch or tag an ordinary update follows.</summary>
    public string? SourceRef { get; set; }
    /// <summary>Commit the install is pinned to. Ordinary updates keep it.</summary>
    public string? PinnedRevision { get; set; }
    /// <summary>Commit currently published, absent for local uploads.</summary>
    public string? Revision { get; set; }
    /// <summary>SHA-256 over every published file path and byte, so changed scripts invalidate approvals.</summary>
    public string Digest { get; set; } = "";
    public string Version { get; set; } = "";
    /// <summary>Vendor profile selected at install time, <c>codex</c> or <c>claude</c>.</summary>
    public string Profile { get; set; } = "";
    /// <summary>Personal selections, including for shared agents. An empty set grants no agent access.</summary>
    public IList<string> AgentIds { get; set; } = [];
    public string? ProjectId { get; set; }
    public bool Enabled { get; set; } = true;
    public IList<string> DisabledSkills { get; set; } = [];
    public IList<string> DisabledHandlers { get; set; } = [];
}

/// <summary>A human web-session approval for one handler of one exact package revision in one scope.</summary>
public sealed class AgentPluginGrant
{
    /// <summary>The install identity, since plugins of one marketplace repository share its origin.</summary>
    public string PluginId { get; set; } = "";
    public string AgentId { get; set; } = "";
    public string? ProjectId { get; set; }
    public string Origin { get; set; } = "";
    public string Digest { get; set; } = "";
    public string HandlerId { get; set; } = "";
    /// <summary>True after uninstall: kept for an explicit reinstall reuse, never used while retained.</summary>
    public bool Retained { get; set; }

    /// <summary>Package removal and revocation cover every agent, including those since deselected.</summary>
    public bool SameScope(AgentPluginInstall install) =>
        PluginId == install.Id && Origin == install.Origin && ProjectId == install.ProjectId;

    /// <summary>A grant authorizes only its original agent, handler and revision.</summary>
    public bool Matches(AgentPluginInstall install, string agentId, string handlerId) =>
        SameScope(install) && AgentId == agentId && Digest == install.Digest && HandlerId == handlerId;
}

/// <summary>Package contents a vendor profile discovered in a published revision.</summary>
public sealed record AgentPluginPackage(
    string Name,
    string Version,
    string Description,
    string? Publisher,
    string? Website,
    string Profile,
    IReadOnlyList<AgentPluginSkill> Skills,
    IReadOnlyList<AgentPluginHandler> Handlers,
    IReadOnlyList<McpServerConfig> McpServers,
    IReadOnlyList<AgentPluginUnsupported> Unsupported)
{
    /// <summary>The component name an MCP server shares with hook handlers for approval and enabling.</summary>
    public static string McpComponentId(string name) => $"mcp:{name}";

    /// <summary>Distinguishes MCP approvals from command hooks before opening a package.</summary>
    public static bool IsMcpComponent(string id) => id.StartsWith(McpComponentId(""), StringComparison.Ordinal);
}

/// <summary>A skill folder bundled in a package, relative to the package root.</summary>
public sealed record AgentPluginSkill(string Name, string Description, string RelativePath);

/// <summary>One declared command hook with the profile values needed to run and disclose it.</summary>
public sealed record AgentPluginHandler(
    string Id,
    HookEventKind Event,
    string? Matcher,
    string Command,
    int TimeoutSeconds,
    string? StatusMessage);

/// <summary>A declared component the host does not run, with the reason shown in details.</summary>
public sealed record AgentPluginUnsupported(string Component, string Reason);
