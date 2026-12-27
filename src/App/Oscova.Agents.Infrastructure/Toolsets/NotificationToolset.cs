using Oscova.Agents.Core.Conversation;
using Oscova.Agents.Infrastructure.Chat;
using Oscova.Agents.Infrastructure.Conversations;
using Oscova.Agents.Infrastructure.Notifications;
using Oscova.Agents.Harness;
using Oscova.Agents.Policies;
using Oscova.Agents.Tasks;
using Oscova.Agents.Toolsets;
using Oscova.Agents.Workspace;
using System.ComponentModel;
using System.Text.Json;

namespace Oscova.Agents.Infrastructure.Toolsets;

/// <summary>
/// Notifies the user from a chat thread, hands off an agent task's session, or sends the user a file.
/// </summary>
public sealed class NotificationToolset(
    RunContextAccessor runContextAccessor,
    IEnumerable<IChannelNotificationService> channelServices) : IAgentToolset
{
    // Intentionally omit ToolNetworkScope: it would hide notify in Offline mode, and each channel send records its own audit row.
    [DisplayName("notify")]
    [AgentTool]
    [Description("""
        Send the user a message from this conversation or agent task.
        Chat runs require a running messaging channel from notification_channels in Runtime Context.
        Chat notifications keep this thread. Task notifications create a handoff thread.
        title names a task's handoff thread.
        Channel replies use that thread and its agent for the configured resume window counted from notify.
        Each notification replaces the channel binding. A zero window disables binding.
        /new or a host restart ends the binding.
        """)]
    public async Task<string> NotifyUserAsync(
        [Description("Nonblank message for the user.")] string message,
        [Description("One of notification_channels in Runtime Context. Default: web.")] string channel = NotificationChannels.Web,
        [Description("Optional handoff thread title for task notifications. Maximum 120 characters, longer titles are cut.")] string? title = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ToolFailureException("A notification message is required.");
        }

        var run = runContextAccessor.Current
            ?? throw new ToolFailureException("Notifications require an active chat or agent task.");
        var task = run.Task;

        var service = channelServices.FirstOrDefault(
            candidate => candidate.Channel.Equals(channel, StringComparison.OrdinalIgnoreCase));
        if (service is null)
        {
            var available = string.Join(", ", channelServices.Select(candidate => candidate.Channel));
            throw new ToolFailureException($"channel '{channel}' is not available. Use one of: {available}.");
        }

        if (task is null)
        {
            if (service is not PluginChannelNotificationService chatService)
            {
                throw new ToolFailureException($"channel '{channel}' does not support notifications from a chat thread.");
            }

            await chatService.NotifyThreadAsync(run.UserId, run.ExecutionId, message, ct).ConfigureAwait(false);
            return $"User notified on {service.Channel}. Replies continue this conversation within the channel resume window.";
        }

        var result = $"User notified on {service.Channel}. The conversation was handed off to the user.";

        // The reflected run token must reach session capture and channel delivery.
        var session = await CaptureSessionAsync(task, result, ct).ConfigureAwait(false);
        await service.HandoffAsync(task.UserId, task.AgentId, session, message, title, ct).ConfigureAwait(false);
        return result;
    }

    /// <summary>Copies a task's live session, ending with the current tool call and its result. Call it from the tool's own async flow.</summary>
    internal static async Task<JsonElement> CaptureSessionAsync(AgentTaskContext task, string result, CancellationToken ct)
    {
        JsonElement? session = task.SerializeLiveSessionAsync is null ? null
            : await task.SerializeLiveSessionAsync(result, ct).ConfigureAwait(false);
        return session ?? task.SessionElement
            ?? throw new ToolFailureException("The current session cannot be handed off because no session data is available.");
    }

    /// <summary>Uploads one granted file into the current messaging conversation or to a named channel's configured recipient.</summary>
    [DisplayName("send_file")]
    [AgentTool]
    [Description("""
        Send the user one file as a downloadable attachment.
        path must be a readable file in this run's allowed directories.
        The file must not exceed 10 MiB (10,485,760 bytes).
        Omit destination to reply in the current messaging conversation.
        destination must be a messaging channel from notification_channels in Runtime Context, other than web.
        The destination channel must be running.
        Obtain user confirmation before disclosing sensitive files.
        """)]
    public async Task<string> SendFileAsync(
        [Description("Readable agent-facing file path.")][WorkspacePath(Access = WorkspacePathAccess.Read)] string path,
        [Description("Messaging channel from notification_channels. Omit to reply here.")] string? destination = null,
        CancellationToken ct = default)
    {
        var run = runContextAccessor.Current
            ?? throw new ToolFailureException("Sending a file requires an active chat or agent task.");

        string channelId;
        Func<string, Stream, CancellationToken, Task> upload;

        if (string.IsNullOrWhiteSpace(destination))
        {
            // Replies go only to the conversation that sent this run's message.
            var origin = (run.Elicitation?.ChannelMetadata as TextChannelElicitationMetadata)?.ChannelOriginator;
            upload = origin?.SendFileAsync ?? throw new ToolFailureException(
                "This conversation has no messaging reply for files.", "Set destination to a messaging channel from notification_channels in Runtime Context.");
            channelId = origin.Key.ChannelId;
        }
        else
        {
            var channels = channelServices.OfType<PluginChannelNotificationService>().ToArray();
            var service = channels.FirstOrDefault(candidate => candidate.Channel.Equals(destination, StringComparison.OrdinalIgnoreCase));

            if (service is null)
            {
                var available = string.Join(", ", channels.Select(candidate => candidate.Channel));
                throw new ToolFailureException($"destination '{destination}' cannot receive files. Use one of: {available}.");
            }

            upload = (name, content, token) => service.SendFileAsync(run.UserId, name, content, token);
            channelId = service.Channel;
        }

        // A device project grants no server /project alias, so a relative or /project path names a device file, never a server file.
        var devicePath = !Path.IsPathRooted(path) || path == "/project" || path.StartsWith("/project/", StringComparison.Ordinal);

        if (run.ProjectId is not null && devicePath && !run.StandardRunDirectories.Any(directory => directory.AgentPath == "/project"))
        {
            throw new ToolFailureException("Files on an enrolled device cannot be sent yet.",
                "Copy the file to a Server workspace folder listed under Workspace Access in Runtime Context, then pass its absolute path.");
        }

        // Authorization, sizing and the read share one held file handle.
        byte[] data;
        var input = new WorkspaceFileAccess(() => run.AllowedDirectories).OpenRead(path);

        await using (input.ConfigureAwait(false))
        {
            if (input.Length > ChatAttachmentLimits.MaxFileBytes)
            {
                throw new ToolFailureException($"The file is {input.Length} bytes, over the {ChatAttachmentLimits.MaxFileBytes}-byte limit.", "Send a smaller file.");
            }

            data = new byte[input.Length];
            await input.ReadExactlyAsync(data, ct).ConfigureAwait(false);
        }

        // Only transport attempts are audited, so local refusals above record nothing.
        var fileName = Path.GetFileName(path);
        var auditName = TextChannelRoute.FileAuditName(channelId);

        try
        {
            using var content = new MemoryStream(data, writable: false);
            await upload(fileName, content, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not ToolFailureException)
        {
            run.ToolInvocationLedger?.RecordFailed(auditName, NetworkScope.Egress);

            if (ex is OperationCanceledException) { throw; }

            // Plugins report vendor rejections with a safe message that names the correction.
            throw new ToolFailureException(ex.Message);
        }

        run.ToolInvocationLedger?.RecordCompleted(auditName, NetworkScope.Egress);
        return $"Sent {fileName} to the user on {channelId}.";
    }
}
