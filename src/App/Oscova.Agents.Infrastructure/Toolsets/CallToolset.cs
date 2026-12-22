using System.ComponentModel;
using Microsoft.Extensions.Logging;
using Oscova.Agents.Conversations;
using Oscova.Agents.Core.Conversation;
using Oscova.Agents.Harness;
using Oscova.Agents.Infrastructure.Calls;
using Oscova.Agents.Infrastructure.Notifications;
using Oscova.Agents.Infrastructure.Users;
using Oscova.Agents.Speech;
using Oscova.Agents.Tasks;

namespace Oscova.Agents.Infrastructure.Toolsets;

/// <summary>Lets an agent call the user by voice and hang up.</summary>
public sealed class CallToolset(UserServiceManager users, RunContextAccessor runs, WebNotificationService webNotifications,
    SpeechSynthesisRouter synthesizer, SpeechRecognitionRouter recognizer, ILogger<CallToolset> logger) : IAgentToolset
{
    /// <summary>Calls the user and waits until the call connects or ends.</summary>
    [DisplayName("start")]
    [AgentTool]
    [Description("""
        Call the user by voice and wait for the result.
        Use it when the user asks for a call or a task says to call them.
        Returns connected, declined, unanswered, busy or failed with the cause.
        busy means another call is pending or active.
        Never retry a declined or unanswered call unless the user asks.
        """)]
    public async Task<string> StartAsync(
        [Description("web, or a channel ID from notification_channels in Runtime Context. Default: web.")] string channel = NotificationChannels.Web,
        CancellationToken ct = default)
    {
        var run = CurrentRun();
        var user = await users.GetOrCreateScopeAsync(run.UserId, ct).ConfigureAwait(false);
        var destination = user.CallDestinations.FirstOrDefault(candidate => candidate.Channel.Equals(channel, StringComparison.OrdinalIgnoreCase));
        if (destination is null)
        {
            var available = string.Join(", ", user.CallDestinations.Select(candidate => candidate.Channel));
            throw new ToolFailureException($"channel '{channel}' cannot receive calls. Use one of: {available}.");
        }

        // Checked again when the call starts. Asking here first avoids loading the voice model during another call.
        if (user.Calls.Current is not null) { return VoiceCall.BusyResult; }

        if (await FindMissingPrerequisiteAsync(user, run, ct).ConfigureAwait(false) is { } missing)
        {
            return $"{VoiceCall.FailedResult}: {missing}";
        }

        // A task has no chat yet. Its thread is saved only after the call connects.
        // An invited agent can call from another agent's chat, so the caller's name comes from the run.
        var task = run.Task;
        var agentName = run.CurrentAgentName ?? "Assistant";
        var thread = task is null
            ? await webNotifications.GetOwnedThreadAsync(run.UserId, run.ExecutionId, ct).ConfigureAwait(false)
            : new ChatThread { AgentId = task.AgentId, AgentName = agentName, IsUnread = true };
        var agentId = thread.AgentId ?? user.AppService.MainAgentDefinition.Id;

        // The chat that asked for this call takes it without a prompt while it is open. Every other run has to reach the user first.
        var call = new VoiceCall(destination.Channel, thread.Id, agentId, agentName, run.ExecutionKind != RunExecutionKind.WebChat);
        var result = await user.Calls.StartAsync(destination, user, call, ct).ConfigureAwait(false);
        if (result != VoiceCall.ConnectedResult) { return result; }

        // Only a web chat run speaks its next reply. Every other run hands over to an opening turn on the call.
        result = $"{result}. {(call.NeedsOpening ? $"The conversation continues with the user on the {call.Channel} call." : call.ConnectedMessage)}";
        if (task is not null)
        {
            try
            {
                thread.Title = $"Call from {agentName}";
                thread.UpdatedAt = DateTimeOffset.UtcNow;
                thread.SessionElement = await NotificationToolset.CaptureSessionAsync(task, result, ct).ConfigureAwait(false);
                await webNotifications.CreateThreadAsync(run.UserId, thread, ct).ConfigureAwait(false);
            }
            catch
            {
                // Without a saved thread nobody can answer the user, so the microphone must not stay open.
                call.End();
                throw;
            }
        }

        // The opening turn needs the thread saved above.
        if (call.NeedsOpening) { call.AllowOpening(); }

        return result;
    }

    /// <summary>Hangs up the active call on the current conversation.</summary>
    [DisplayName("end")]
    [AgentTool]
    [Description("""
        Hang up the active voice call on this conversation. Speech still playing stops at once.
        Use it when the user asks to stop or hang up, or when the call is finished.
        """)]
    public async Task<string> EndAsync(CancellationToken ct = default)
    {
        var run = CurrentRun();
        var user = await users.GetOrCreateScopeAsync(run.UserId, ct).ConfigureAwait(false);
        if (user.Calls.Current is not { } call || call.ThreadId != run.ExecutionId)
        {
            return "There is no active call on this conversation.";
        }

        call.End();
        return "The call ended. The user no longer hears your replies.";
    }

    private RunContext CurrentRun() => runs.Current
        ?? throw new ToolFailureException("Calls require an active chat or agent task.");

    // Checks everything a call needs before the user is disturbed or asked for a microphone.
    private async Task<string?> FindMissingPrerequisiteAsync(UserServiceScope user, RunContext run, CancellationToken ct)
    {
        if (user.LiveVoice is not { } liveVoice)
        {
            return "Live Voice is not enabled. Ask the user to enable the Live Voice plugin.";
        }

        if (!await IsReadyAsync(async () =>
            {
                // Opening the detector is the only check that proves its model is installed and loads.
                using var detector = await liveVoice.OpenAsync(ct).ConfigureAwait(false);
                return true;
            }).ConfigureAwait(false))
        {
            return "the Live Voice model is not ready. Ask the user to download it in Live Voice settings.";
        }

        var localOnly = AgentRunScopeFactory.RequiresLocalExecution(run.AirGapped, user.PrivacySettings.IsLocalOnly, false);
        if (user.SpeechSettings.ActiveRecognitionProvider?.Clone() is not { } recognition ||
            !await IsReadyAsync(async () => await recognizer.IsAvailableAsync(recognition,
                await ResolveKeyAsync(recognition.CredentialKey).ConfigureAwait(false), localOnly, ct).ConfigureAwait(false)).ConfigureAwait(false))
        {
            return "speech recognition is not available. Ask the user to check the recognition provider in Speech settings.";
        }

        if (user.SpeechSettings.SelectedSynthesisProvider?.Clone() is not { } synthesis ||
            !await IsReadyAsync(async () => await synthesizer.IsAvailableAsync(synthesis,
                await ResolveKeyAsync(synthesis.CredentialKey).ConfigureAwait(false), localOnly, ct).ConfigureAwait(false)).ConfigureAwait(false))
        {
            return "speech synthesis is not available. Ask the user to check the synthesis provider in Speech settings.";
        }

        return null;

        // Offline mode and a missing model throw instead of returning false. The agent gets the same correction for both.
        async Task<bool> IsReadyAsync(Func<Task<bool>> check)
        {
            try { return await check().ConfigureAwait(false); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "A voice call prerequisite is not ready for user {UserId}", run.UserId);
                return false;
            }
        }

        async Task<string?> ResolveKeyAsync(string? credential) => string.IsNullOrWhiteSpace(credential) ? null
            : await user.CredentialService.ResolveFieldAsync(credential, ct).ConfigureAwait(false);
    }
}
