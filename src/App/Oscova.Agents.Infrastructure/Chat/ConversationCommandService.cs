using System.Globalization;
using Oscova.Agents.Conversations;
using Oscova.Agents.Core.ApiContracts.Chat;
using Oscova.Agents.Core.Conversation;
using Oscova.Agents.Core.Interfaces;
using Oscova.Agents.Infrastructure.Users;

namespace Oscova.Agents.Infrastructure.Chat;

/// <summary>Runs /permissions and /resume for the composer and text channels without a model call.</summary>
public sealed class ConversationCommandService(IUserPermissionService permissions, ChatSteeringRegistry steering)
{
    private const int ListSize = 10;

    /// <summary>
    /// Answers a query or applies a selection. A returned chat means the selection succeeded and names where a request
    /// below the command belongs. Callers open or route to that chat.
    /// </summary>
    public async Task<ChatCommandResult> ExecuteAsync(
        UserServiceScope scope,
        ConversationCommand command,
        ChatThread? current,
        ChatPermissionPreset draftPreset,
        Func<CancellationToken, Task<ChatThread>> createCurrent,
        Func<ChatPermissionPreset, string>? label,
        CancellationToken ct)
    {
        if (command.Error is { } error) { return new(error); }

        label ??= preset => ConversationCommand.Modes.First(mode => mode.Preset == preset).Label;
        var userId = scope.UserId;
        var choices = scope.ConversationChoices;
        if (command.Name == ConversationCommand.Resume)
        {
            var chats = (await scope.ChatThreadRepository.GetThreadsAsync(userId, ct).ConfigureAwait(false))
                .Where(chat => chat.ArchivedAt is null);
            if (command.Argument is not { } prefix)
            {
                var recent = await AccessibleAsync(scope, chats, ListSize, ct).ConfigureAwait(false);
                if (recent.Count == 0) { return new("You have no saved chats to resume."); }

                var rows = recent.Select(item => string.Join(" | ", new[]
                {
                    ChatThread.ShortId(item.Chat.Id), Title(item.Chat), item.Agent, item.Project,
                    item.Chat.UpdatedAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture),
                    string.Equals(item.Chat.Id, current?.Id, StringComparison.OrdinalIgnoreCase) ? "current" : null
                }.Where(part => !string.IsNullOrWhiteSpace(part))));
                return new($"Recent chats:\n{string.Join('\n', rows)}\nSend /resume and an ID to open one.");
            }

            // The typed prefix only narrows this account's own accessible chats, so a short ID can never grant access.
            var matches = await AccessibleAsync(scope,
                chats.Where(chat => chat.Id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)), 2, ct).ConfigureAwait(false);
            var selected = matches.Count == 1
                ? await scope.ChatThreadRepository.GetThreadAsync(userId, matches[0].Chat.Id, ct).ConfigureAwait(false) : null;
            if (selected is null)
            {
                return new(matches.Count > 1
                    ? $"Several chats have an ID starting with {prefix}. Send /resume with more characters of the ID."
                    : $"No saved chat has an ID starting with {prefix}. Send /resume to list recent chats.");
            }

            var mode = await choices.GetAsync(userId, selected, ct).ConfigureAwait(false);
            return new($"Opened \"{Title(selected)}\" ({ChatThread.ShortId(selected.Id)}). Approvals: {label(mode)}.", selected.Id);
        }

        if (command.Preset is not { } chosen)
        {
            var saved = current is null ? draftPreset : await choices.GetAsync(userId, current, ct).ConfigureAwait(false);
            var running = current is null ? null : steering.Find(userId, current.Id)?.RunContext.PermissionPreset;
            var spellings = ConversationCommand.Modes.Select(mode => $"{ConversationCommand.Permissions} {mode.Word} | {label(mode.Preset)}");
            return new($"Approvals: {label(saved)}." +
                (running is { } live && live != saved ? $" The running turn uses {label(live)}." : string.Empty) +
                $"\n{string.Join('\n', spellings)}");
        }

        // Operator authority is rechecked before a chat is created or a choice saved.
        try { await ConversationExecutionAccess.RequireAsync(permissions, userId, chosen, ct).ConfigureAwait(false); }
        catch (UnauthorizedAccessException ex) { return new(ex.Message); }

        var thread = current ?? await createCurrent(ct).ConfigureAwait(false);

        // Only this chat changes. The account default for new web chats belongs to the approval dropdown.
        await choices.SaveAsync(userId, thread, chosen, ct).ConfigureAwait(false);
        return new($"Approvals for this chat: {label(chosen)}." + (chosen == ChatPermissionPreset.FullAccess
            ? " An enabled shell runs unfiltered commands directly on the target machine, outside Docker. A disabled shell stays disabled."
            : string.Empty), thread.Id);
    }

    // Keeps the newest chats whose agent and project this account can still use, stopping at the limit.
    private static async Task<List<(ChatThread Chat, string Agent, string? Project)>> AccessibleAsync(
        UserServiceScope scope, IEnumerable<ChatThread> chats, int limit, CancellationToken ct)
    {
        await scope.AppService.ReloadAgentDefinitionsAsync().ConfigureAwait(false);
        var projects = new Dictionary<string, string?>(StringComparer.Ordinal);
        var accessible = new List<(ChatThread, string, string?)>();
        foreach (var chat in chats)
        {
            // A chat whose agent is gone is left out, so it never reopens under the main agent.
            var agent = scope.AppService.ResolveAgentDefinition(chat.AgentId);
            if (!string.IsNullOrWhiteSpace(chat.AgentId) && !string.Equals(agent.Id, chat.AgentId, StringComparison.Ordinal))
            {
                continue;
            }

            string? project = null;
            if (chat.ProjectId is { } projectId && !projects.TryGetValue(projectId, out project))
            {
                try { project = (await scope.ProjectAccess.AuthorizeAsync(projectId, ct).ConfigureAwait(false)).Name; }
                catch (Exception ex) when (ex is KeyNotFoundException or UnauthorizedAccessException or ArgumentException or IOException) { }

                projects[projectId] = project;
            }

            if (chat.ProjectId is not null && project is null) { continue; }

            accessible.Add((chat, agent.Name, project));
            if (accessible.Count == limit) { break; }
        }

        return accessible;
    }

    private static string Title(ChatThread chat) => string.IsNullOrWhiteSpace(chat.Title) ? "(untitled)" : chat.Title;
}
