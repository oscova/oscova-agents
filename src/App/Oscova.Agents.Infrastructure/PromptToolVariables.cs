using Oscova.Agents.Infrastructure.Toolsets;
using Oscova.Agents.Providers;

namespace Oscova.Agents.Infrastructure;

/// <summary>Supplies the tool names shared by prompt editors and their runtime providers.</summary>
public static class PromptToolVariables
{
    // Add common tools here. Saved templates use the key even when registration changes the value.
    public static IReadOnlyDictionary<string, string> Common { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["knowledge__find"] = ToolNaming.BuildToolsetQualifiedName<KnowledgeToolset>(nameof(KnowledgeToolset.FindAsync)),
        ["knowledge__save"] = ToolNaming.BuildToolsetQualifiedName<KnowledgeToolset>(nameof(KnowledgeToolset.SaveAsync)),
        ["agenttask__list"] = ToolNaming.BuildToolsetQualifiedName<AgentTaskToolset>(nameof(AgentTaskToolset.ListTasksAsync)),
        ["agenttask__inspect"] = ToolNaming.BuildToolsetQualifiedName<AgentTaskToolset>(nameof(AgentTaskToolset.InspectTaskAsync)),
        ["datetime__get_current"] = ToolNaming.BuildToolsetQualifiedName<DateTimeToolset>(nameof(DateTimeToolset.GetCurrentTime)),
        ["chathistory__list"] = ToolNaming.BuildToolsetQualifiedName<ChatHistoryToolset>(nameof(ChatHistoryToolset.ListChatsAsync)),
        ["chathistory__read"] = ToolNaming.BuildToolsetQualifiedName<ChatHistoryToolset>(nameof(ChatHistoryToolset.ReadChatAsync)),
        ["knowledge__read"] = ToolNaming.BuildToolsetQualifiedName<KnowledgeToolset>(nameof(KnowledgeToolset.ReadAsync)),
        ["notification__notify"] = ToolNaming.BuildToolsetQualifiedName<NotificationToolset>(nameof(NotificationToolset.NotifyUserAsync))
    };

    /// <summary>Stable names shared by every instruction editor.</summary>
    public static IReadOnlyDictionary<string, string> InstructionBindings { get; } =
        Common.Concat(EnvironmentContextProvider.ShellToolNames).ToDictionary(StringComparer.Ordinal);

    /// <summary>Resolves stable keys alongside the caller's registered tool names.</summary>
    public static IReadOnlyDictionary<string, string> ForRun(IEnumerable<string> registeredNames, IReadOnlyDictionary<string, string> bindings)
    {
        var values = new Dictionary<string, string>(bindings, StringComparer.Ordinal);
        foreach (var name in registeredNames)
        {
            values.TryAdd(name, name);
        }

        return values;
    }
}
