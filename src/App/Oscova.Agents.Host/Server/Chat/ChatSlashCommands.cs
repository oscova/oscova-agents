using Microsoft.Extensions.Localization;
using Oscova.Agents.Core.ApiContracts.Chat;
using Oscova.Agents.Host.Localization;
using Oscova.Agents.Infrastructure.Chat;
using Oscova.Agents.Skills;

namespace Oscova.Agents.Host.Server.Chat;

/// <summary>Names the commands shown by the composer and maps skill commands to the names accepted by load_skill.</summary>
internal static class ChatSlashCommands
{
    internal const string ResearchCommand = "/research";

    internal static readonly (string Name, string Icon, string DescriptionKey, string Fallback)[] SlashCommands =
    [
        ("/goal", "lucide:target", ChatTextKeys.SlashGoalDescription, "Keep working toward a goal"),
        (ResearchCommand, "lucide:telescope", ChatTextKeys.SlashResearchDescription, "Research a topic and save a sourced report"),
        ("/compact", "lucide:shrink", ChatTextKeys.SlashCompactDescription, "Summarize older context now"),
        ("/context", "lucide:gauge", ChatTextKeys.SlashContextDescription, "Show estimated context usage"),
        ("/new", "lucide:plus", ChatTextKeys.SlashNewDescription, "Start a new chat"),
        ("/rename", "lucide:pencil", ChatTextKeys.SlashRenameDescription, "Rename this chat"),
        (ConversationCommand.Permissions, "lucide:shield", ChatTextKeys.SlashPermissionsDescription, "Show or set tool approvals"),
        (ConversationCommand.Resume, "lucide:history", ChatTextKeys.SlashResumeDescription, "List or open a recent chat")
    ];

    /// <summary>Names a permission preset as the approval selector and the /permissions replies show it.</summary>
    internal static string PermissionLabel(IStringLocalizer<ChatText> loc, ChatPermissionPreset preset) => preset switch
    {
        ChatPermissionPreset.AutoApprove => loc.GetOrDefault(ChatTextKeys.ApprovalModeAutoApprove, "Auto-approve"),
        ChatPermissionPreset.AutoReject => loc.GetOrDefault(ChatTextKeys.ApprovalModeAutoReject, "Auto-reject"),
        ChatPermissionPreset.FullAccess => loc[ChatTextKeys.FullAccess],
        _ => loc.GetOrDefault(ChatTextKeys.ApprovalModeUsePolicy, "Use agent policy"),
    };

    internal static string? LeadingCommand(string text)
    {
        if (!text.StartsWith('/')) { return null; }

        var end = text.AsSpan().IndexOfAny(" \t\r\n");
        return end < 0 ? text : text[..end];
    }

    internal static IReadOnlyDictionary<string, DiscoveredSkill> ForSkills(IReadOnlyList<DiscoveredSkill> skills)
    {
        var commands = new Dictionary<string, DiscoveredSkill>(StringComparer.OrdinalIgnoreCase);

        foreach (var group in skills.GroupBy(skill => "/" + skill.Name.Split(':')[^1], StringComparer.OrdinalIgnoreCase))
        {
            var qualified = group.Count() > 1 || IsBuiltIn(group.Key);

            foreach (var skill in group)
            {
                var command = qualified ? "/" + skill.Name : group.Key;
                if (!IsBuiltIn(command)) { commands.TryAdd(command, skill); }
            }
        }

        return commands;
    }

    internal static bool IsBuiltIn(string name) =>
        SlashCommands.Any(command => command.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
}
