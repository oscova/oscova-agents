using System.ComponentModel;
using Microsoft.Extensions.AI;
using Oscova.Agents.Conversations;
using Oscova.Agents.Core.AgentPlugins;
using Oscova.Agents.Core.ApiContracts.AgentPlugins;
using Oscova.Agents.Core.Conversation;
using Oscova.Agents.Harness;
using Oscova.Agents.Policies;
using Oscova.Agents.Runtime;

namespace Oscova.Agents.Infrastructure.Toolsets;

/// <summary>Lets the calling agent request one of the executing account's installed plugins.</summary>
public sealed class AgentPluginToolset(IAgentPluginService plugins, RunContextAccessor runs, IAgentCacheInvalidator cache) : IAgentToolset
{
    internal static readonly string AssignToolName = ToolNaming.BuildToolsetQualifiedName<AgentPluginToolset>(nameof(AssignAsync));

    // Resolve the account and target again at execution, including prompt-free approvals.
    private async Task<AgentPluginChoice> ResolveAsync(string plugin, CancellationToken ct)
    {
        var run = runs.Current ?? throw new ToolFailureException("An active agent is required.");
        var choices = await plugins.GetChoicesAsync(run.UserId, ct).ConfigureAwait(false);

        // Keep IDs exact and accept the capitalization used in chat for plugin names.
        return choices.FirstOrDefault(item => item.Id == plugin)
            ?? choices.SingleOrDefault(item => string.Equals(item.Name, plugin, StringComparison.OrdinalIgnoreCase))
            ?? throw new ToolFailureException("plugin must be the ID or name of an installed plugin.");
    }

    /// <summary>Shows the exact installation and scope before the user saves the selection.</summary>
    public async Task<ToolApprovalReview?> DescribeAsync(FunctionCallContent call, CancellationToken ct)
    {
        if (call.Name != AssignToolName) { return null; }

        var item = await ResolveAsync(ToolApprovalRequestBuilder.TryGetString(call.Arguments, "plugin") ?? "", ct).ConfigureAwait(false);
        runs.Current!.ReviewPackage(call.CallId, item.Id, item.Project);
        return new ToolApprovalReview
        {
            Kind = "package",
            Operation = "assign",
            PluginId = item.Id,
            ProjectName = item.Project,
            Description = $"Keep {item.Id} selected for this agent? When enabled, it grants access to /plugin-packages/{item.Id} and writable /plugin-data/{item.Id} in {item.Project ?? "all chats"}. Hook and MCP approvals are separate."
        };
    }

    /// <summary>Adds one installation through the same account selection used by the editor.</summary>
    [DisplayName("assign")]
    [AgentTool]
    [Description("Request persistent access to an installed plugin for this agent.\nOperator-managed plugins need no installation rights.\nPersonal local plugins require custom skill management.\nPersonal marketplace plugins require approved skill installation and approved catalog and package sources.\nProject plugins require access to that project.\nSelection takes effect next turn and does not enable components or approve execution.")]
    [ToolPolicy(ApprovalMode = ToolApprovalMode.RequireApproval)]
    public async Task<string> AssignAsync([Description("Exact installation ID or unique installed plugin name.")] string plugin,
        CancellationToken cancellationToken = default)
    {
        var item = await ResolveAsync(plugin, cancellationToken).ConfigureAwait(false);
        var run = runs.Current!;
        run.VerifyPackage(item.Id, item.Project);
        var agentId = run.CurrentAgentId ?? throw new ToolFailureException("An active agent is required.");
        var selected = item.AgentIds.Contains(agentId);
        if (!selected)
        {
            try
            {
                await plugins.SelectAsync(run.UserId, new(agentId, [item.Id], []), cancellationToken).ConfigureAwait(false);
            }
            catch (UnauthorizedAccessException)
            {
                throw new ToolFailureException("Plugin assignment was denied.",
                    "Ask the operator to check sharing and project access.\nPersonal uploads need custom skill management.\nPersonal marketplace plugins need approved installation and sources.");
            }

            cache.InvalidateAllAgents();
        }

        var state = !item.Enabled ? "Disabled." : item.Project is { } project ? $"Available only in {project}." : "Available next turn.";
        return $"{item.Id} {(selected ? "already selected" : "selected")}. {state}";
    }
}
