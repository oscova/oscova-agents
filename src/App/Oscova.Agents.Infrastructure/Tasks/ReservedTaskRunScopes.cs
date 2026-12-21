using Oscova.Agents.Core;
using Oscova.Agents.Core.Tasks;
using Oscova.Agents.Tasks;
using Oscova.Agents.Infrastructure.Toolsets;
using Oscova.Agents.Toolsets;

namespace Oscova.Agents.Infrastructure.Tasks;

/// <summary>
/// Builds the app-owned task run scopes used by reserved maintenance tasks.
/// </summary>
internal static class ReservedTaskRunScopes
{
    // Learning tasks read chats since task_since, which their instruction receives already filled in.
    private static readonly string[] ChatReaders =
    [
        ToolNaming.BuildToolsetQualifiedName<ChatHistoryToolset>(nameof(ChatHistoryToolset.ListChatsAsync)),
        ToolNaming.BuildToolsetQualifiedName<ChatHistoryToolset>(nameof(ChatHistoryToolset.ReadChatAsync))
    ];

    /// <summary>
    /// Returns the run condition a reserved task is seeded with, or null for a task that always runs.
    /// New installs and the one-time upgrade step read the same value.
    /// </summary>
    public static string? RunCondition(string? instructionSource) => instructionSource switch
    {
        // Both learn from chats, so a period without a new user message needs no model request.
        WellKnownTasks.DailyMemory or WellKnownTasks.Dreaming => "has_new_messages(since: task_since)",
        // Night Shift works only the open items the user gave the agent.
        WellKnownTasks.NightShift => "knowledge_exists(\"/workspace/knowledge/backlog\", {state: \"open\", assignee: \"agent\"})",
        _ => null
    };

    public static TaskRunScope DailyMemory() => Create(
        [.. ChatReaders, ToolNaming.BuildToolsetQualifiedName<KnowledgeToolset>(nameof(KnowledgeToolset.SaveAsync))],
        [UserFileNames.KnowledgeWorkspaceDirectory]);

    public static TaskRunScope Dreaming() => Create(
    [
        .. ChatReaders,
        // Dreaming finds its own agent id through the task tools.
        ToolNaming.BuildToolsetQualifiedName<AgentTaskToolset>(nameof(AgentTaskToolset.ListTasksAsync)),
        ToolNaming.BuildToolsetQualifiedName<AgentTaskToolset>(nameof(AgentTaskToolset.InspectTaskAsync)),
        ToolNaming.BuildToolsetQualifiedName<KnowledgeToolset>(nameof(KnowledgeToolset.FindAsync)),
        ToolNaming.BuildToolsetQualifiedName<KnowledgeToolset>(nameof(KnowledgeToolset.ReadAsync)),
        ToolNaming.BuildToolsetQualifiedName<KnowledgeToolset>(nameof(KnowledgeToolset.SaveAsync))
    ], [UserFileNames.KnowledgeWorkspaceDirectory]);

    public static TaskRunScope NightShift() => Create(
    [
        ToolNaming.BuildToolsetQualifiedName<KnowledgeToolset>(nameof(KnowledgeToolset.FindAsync)),
        ToolNaming.BuildToolsetQualifiedName<KnowledgeToolset>(nameof(KnowledgeToolset.ReadAsync)),
        ToolNaming.BuildToolsetQualifiedName<KnowledgeToolset>(nameof(KnowledgeToolset.SaveAsync)),
        ToolNaming.BuildToolsetQualifiedName<KnowledgeToolset>(nameof(KnowledgeToolset.DeleteAsync)),
        ToolNaming.BuildToolsetQualifiedName<CodingToolset>(nameof(CodingToolset.ReadFile)),
        ToolNaming.BuildToolsetQualifiedName<CodingToolset>(nameof(CodingToolset.WriteFile)),
        ToolNaming.BuildToolsetQualifiedName<CodingToolset>(nameof(CodingToolset.EditFile)),
        ToolNaming.BuildToolsetQualifiedName<CodingToolset>(nameof(CodingToolset.ApplyPatch)),
        ToolNaming.BuildToolsetQualifiedName<CodingToolset>(nameof(CodingToolset.Grep)),
        ToolNaming.BuildToolsetQualifiedName<CodingToolset>(nameof(CodingToolset.Glob)),
        ToolNaming.BuildToolsetQualifiedName<DirectoryToolset>(nameof(DirectoryToolset.ListDirectory)),
        ToolNaming.BuildToolsetQualifiedName<ShellToolset>(nameof(ShellToolset.ExecCommandAsync)),
        ToolNaming.BuildToolsetQualifiedName<ShellToolset>(nameof(ShellToolset.StartCommandAsync)),
        ToolNaming.BuildToolsetQualifiedName<ShellToolset>(nameof(ShellToolset.ReadCommandOutputAsync)),
        ToolNaming.BuildToolsetQualifiedName<ShellToolset>(nameof(ShellToolset.KillCommandAsync))
    ], [UserFileNames.DefaultWorkspaceDirectory, UserFileNames.ToolsWorkspaceDirectory, UserFileNames.KnowledgeWorkspaceDirectory]);

    public static TaskRunScope MorningBrief() => Create(
    [
        ToolNaming.BuildToolsetQualifiedName<KnowledgeToolset>(nameof(KnowledgeToolset.FindAsync)),
        ToolNaming.BuildToolsetQualifiedName<KnowledgeToolset>(nameof(KnowledgeToolset.ReadAsync)),
        ToolNaming.BuildToolsetQualifiedName<NotificationToolset>(nameof(NotificationToolset.NotifyUserAsync)),
        ToolNaming.BuildToolsetQualifiedName<AgentTaskToolset>(nameof(AgentTaskToolset.ListTasksAsync)),
        ToolNaming.BuildToolsetQualifiedName<AgentTaskToolset>(nameof(AgentTaskToolset.InspectTaskAsync)),
        ToolNaming.BuildToolsetQualifiedName<AgentTaskToolset>(nameof(AgentTaskToolset.ReadRunAsync)),
        ToolNaming.BuildToolsetQualifiedName<DateTimeToolset>(nameof(DateTimeToolset.GetCurrentTime))
    ], [UserFileNames.KnowledgeWorkspaceDirectory]);

    private static TaskRunScope Create(IReadOnlyList<string> tools, IReadOnlyList<string> workspaces)
    {
        return new TaskRunScope
        {
            AllowedToolNames = [.. tools],
            ToolPolicies = [],
            IsToolSearchEnabled = false,
            PinnedToolNames = [],
            IsCompactionEnabled = false,
            IsMemoryEnabled = false,
            IsTodoEnabled = false,
            IsSubagentDelegationEnabled = false,
            IsLocalOnly = false,
            AgentToolIds = [],
            AllowedSkillNames = [],
            AllowedWorkspaces = [.. workspaces],
            AllowedDirectories = []
        };
    }
}
