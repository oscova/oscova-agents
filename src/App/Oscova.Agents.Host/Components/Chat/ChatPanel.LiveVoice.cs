using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.JSInterop;
using Oscova.Agents.Conversations;
using Oscova.Agents.Core.Speech;
using Oscova.Agents.Host.Localization;
using Oscova.Agents.Host.Services;
using Oscova.Agents.Host.Services.UI;
using Oscova.Agents.Infrastructure.Calls;
using Oscova.Agents.Speech;
using Oscova.Agents.Tasks;
using System.Globalization;

namespace Oscova.Agents.Host.Components.Chat;

public partial class ChatPanel
{
    [Inject] private IMemoryCache VoiceConnections { get; set; } = default!;

    private LiveVoiceCapture? _capture;
    private VoiceCall? _call;
    private readonly CultureInfo _voiceCulture = CultureInfo.CurrentUICulture;
    private readonly HashSet<string> _sentFollowUpIds = new(StringComparer.Ordinal);
    private CancellationTokenSource? _continuationTimer, _voiceIdleTimer;
    private string? _pendingVoiceText;
    private Task _transcription = Task.CompletedTask;
    private int _transcribing;
    private bool _hearingSpeech, _awaitingRepeat;
    private bool _interruptedVoiceRun;
    private ProvisionalVoiceTurn? _provisionalVoiceTurn;
    private string? _interruptedPlaybackRun, _spokenFollowUpId;

    // Set while an agent's call is connecting with speech it turned on itself. Stopping then turns it off again.
    private bool _callEnabledSpeech;

    // The voice placeholder hides the draft from the moment permission is requested, so Send must wait too.
    private bool ShowLiveVoiceStatus => _isStartingVoiceMode || IsVoiceModeActive;
    private string LiveVoiceControl => ShowLiveVoiceStatus
        ? Loc.GetOrDefault(ChatTextKeys.StopVoiceModeLabel, "Stop Live Voice")
        : Loc.GetOrDefault(ChatTextKeys.StartVoiceModeLabel, "Start Live Voice");

    private async Task ToggleVoiceModeAsync()
    {
        if (_isStartingVoiceMode || IsVoiceModeActive) { await StopVoiceModeAsync(); return; }

        // Dictation owns the microphone until its recording has finished transcribing.
        if (IsPushToTalkActive || UserScope.LiveVoice is null) { return; }

        if (!_isAsrAvailable || !_isTtsAvailable || !SpeechOutputPolicy.IncludesBrowser(CurrentSpeechOutputTargets))
        {
            ToastService.Show(Loc.GetOrDefault(ChatTextKeys.LiveVoiceSetup, "Select recognition, synthesis and browser output in Speech settings."), ToastType.Warning);
            return;
        }

        // The agent can hang up a button session too, so it is the same call an agent would have started.
        var call = new VoiceCall(NotificationChannels.Web, ChatThread.Id, ActiveAgentDefinition.Id, ActiveAgentDefinition.Name, needsOpening: false);

        // The panel itself is the owner here. Agent calls belong to Drafts, which SyncCallAsync looks for,
        // so it never starts this microphone a second time and no other tab can claim the call.
        UserScope.Calls.Begin(call);
        UserScope.Calls.Answer(call, this);
        await StartVoiceModeAsync(call, byAgent: false);
    }

    private void OnCallChanged(object? sender, EventArgs args) => _ = InvokeAsync(async () =>
    {
        // The agent's run raises this under its own culture.
        CultureInfo.CurrentUICulture = _voiceCulture;
        await SyncCallAsync();
    });

    // Follows the user's call: hangs up when it ended, and starts it when this tab is the one that should talk.
    private async Task SyncCallAsync()
    {
        if (_isDisposed) { return; }

        // A closed microphone socket also ends the call, then reports the disconnect itself with a message.
        if (_call is { Result: not null } && _capture?.Stopping.IsCancellationRequested != true)
        {
            await StopVoiceModeAsync();
            StateHasChanged();
        }

        if (_call is not null || IsConversationLoading ||
            UserScope.Calls.Current is not { Channel: NotificationChannels.Web } call || call.ThreadId != ChatThread.Id)
        {
            return;
        }

        // A call from web chat belongs to the tab that sent the message. Other tabs may show the same chat.
        // Once it rings, only Answer may open the microphone, even if the user returns to this chat.
        RunProjections.TryGetSnapshot(UserScope.UserId, call.ThreadId, out var run);
        if (!call.IsRinging && HasLiveRun &&
            (_activeOperationId == _locallyStartedEffectRunId || run is not null && _sentFollowUpIds.Contains(run.UserMessageId)))
        {
            UserScope.Calls.Answer(call, Drafts);
        }

        // Answering above runs this method again, which may already have started the microphone.
        if (call.Owner != Drafts || _call is not null) { return; }

        if (IsPushToTalkActive)
        {
            call.End($"{VoiceCall.FailedResult}: the microphone is recording a dictation. Try again when the user finishes it.");
            return;
        }

        // The answering tab speaks the rest of the run, even when a queued message or another visit to this chat started it.
        if (!call.NeedsOpening) { _locallyStartedEffectRunId = run?.RunId; }

        await StartVoiceModeAsync(call, byAgent: true);
        StateHasChanged();
    }

    private async Task StartVoiceModeAsync(VoiceCall call, bool byAgent)
    {
        _call = call;
        long generation = ++_speechCaptureGeneration;
        var thread = ChatThread;
        _isStartingVoiceMode = true;
        InputPlaceholder = Loc.GetOrDefault(ChatTextKeys.LiveVoiceStarting, "Starting microphone…");
        try
        {
            var detector = await UserScope.LiveVoice!.OpenAsync(CancellationToken.None);
            if (!Current()) { detector.Dispose(); return; }

            var capture = new LiveVoiceCapture(UserScope.UserId, thread.Id,
                await UserScope.ChatThreadRepository.ThreadExistsAsync(UserScope.UserId, thread.Id),
                detector, frame => InvokeAsync(() => HandleVoiceFrameAsync(generation, frame)));
            if (!Current()) { capture.Dispose(); return; }

            _capture = capture;
            VoiceConnections.Set((typeof(LiveVoiceCapture), capture.Id), capture);

            // The call lasts exactly as long as its microphone, so a closed tab or a locked vault ends it too.
            capture.Stopping.Register(() => call.End());

            if (!_isSpeechSynthesisEnabled)
            {
                if (byAgent) { await SkipWrittenSpeechAsync(); }

                _callEnabledSpeech = byAgent;
                if (!await EnsureSpeechSynthesisStateAsync(true))
                {
                    await StopVoiceModeAsync($"{VoiceCall.FailedResult}: speech playback could not start. Ask the user to check Speech settings.");
                    return;
                }
            }

            await InitializeAudioQueueAsync();
            _voiceModeModule ??= await JS.InvokeAsync<IJSObjectReference>("import", "/js/voiceMode.js");
            if (!Current()) { return; }

            var started = await _voiceModeModule.InvokeAsync<bool>("start", _dotNetRef, capture.Id);
            if (!Current()) { return; }

            if (!started) { await StopVoiceModeAsync(); return; }

            ResetVoiceModeTurnState();
            if (byAgent)
            {
                // The agent speaks next, even in a run whose earlier speech was stopped.
                // Listening and the idle timer start after its reply.
                _interruptedPlaybackRun = null;
                _voiceModeState = VoiceModeState.Processing;
                InputPlaceholder = Loc.GetOrDefault(ChatTextKeys.ProcessingPlaceholder, "Processing…");
                if (call.NeedsOpening) { _ = SendOpeningAsync(call, capture); }
            }
            else
            {
                SetLiveListening(capture.WakePhrase);
                if (capture.WakePhrase is null) { ArmVoiceIdle(); }
            }

            _callEnabledSpeech = false;
            _ = Sound.PlayAsync(SoundCue.Connect);
            call.Connect();
        }
        catch (Exception ex) when (Current())
        {
            Logger.LogWarning(ex, "Live Voice could not start.");
            await StopVoiceModeAsync(ex is JSException
                ? $"{VoiceCall.FailedResult}: the browser could not open the microphone. Ask the user to allow microphone access."
                : $"{VoiceCall.FailedResult}: Live Voice could not start.");
            var message = ex is JSException
                ? Loc.GetOrDefault(ChatTextKeys.MicrophoneStartFailed, "Unable to start the microphone. Open Oscova over HTTPS, or use localhost on the computer running Oscova, then allow microphone access.")
                : ex.Message;
            ToastService.Show(message, ToastType.Error);
        }
        finally
        {
            if (generation == _speechCaptureGeneration) { _isStartingVoiceMode = false; }
        }

        bool Current() => !_isDisposed && generation == _speechCaptureGeneration && thread.Id == ChatThread.Id;
    }

    // A call from a task or a messaging channel has no web turn to speak, so the agent opens with one.
    private async Task SendOpeningAsync(VoiceCall call, LiveVoiceCapture capture)
    {
        var ct = capture.Stopping;
        try
        {
            await call.OpeningReady.WaitAsync(ct);

            // The chat exists from now on, so deleting or archiving it closes the microphone.
            capture.SavedThread = true;

            // The saved chat has its own approval choice. Its draft showed the account default until now.
            await RefreshPermissionsAsync();

            // Holding its session keeps a later message from saving this tab's empty draft over the task's history.
            ChatThread.SessionElement ??= (await UserScope.ChatThreadRepository.GetThreadAsync(UserScope.UserId, call.ThreadId, ct))?.SessionElement;

            // The messaging run that placed the call finishes its own reply first.
            using (await RunGuard.AcquireAsync(UserScope.UserId, call.ThreadId, Guid.NewGuid().ToString("N"), ct)) { }

            await ApplyLatestProjectionAsync(call.ThreadId, hydration: true);

            // The user may already have spoken. Their question then opens the conversation.
            if (_capture != capture || HasLiveRun) { return; }

            // The dashboard may have another agent selected. The one that called has to speak.
            await ProcessPendingSendAsync(CreateContinuation(null) with { AgentId = call.AgentId });
            if (_capture == capture && _voiceModeState == VoiceModeState.Processing && !HasLiveRun) { await ResumeVoiceModeListeningAsync(); }

            StateHasChanged();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex) { Logger.LogError(ex, "The call opening could not start."); }
    }

    [JSInvokable]
    public async Task OnLiveVoiceDisconnected(string id)
    {
        if (_capture?.Id.ToString() != id) { return; }

        await StopVoiceModeAsync();
        ToastService.Show(Loc.GetOrDefault(ChatTextKeys.LiveVoiceEnded, "Live Voice disconnected. Start again to listen."), ToastType.Warning);
        StateHasChanged();
    }

    private async Task StopVoiceModeAsync(string result = VoiceCall.DeclinedResult)
    {
        // Clear the field first, because ending the call runs the change handler before this method continues.
        // The agent reads the result only while the call is still connecting, so an ordinary hangup needs none.
        var call = _call;
        _call = null;
        call?.End(result);

        ++_speechCaptureGeneration;
        _isStartingVoiceMode = false;
        if (_capture is { } capture)
        {
            VoiceConnections.Remove((typeof(LiveVoiceCapture), capture.Id));
            _capture = null;
            capture.Dispose();
        }

        CancelTimer(ref _continuationTimer);
        CancelTimer(ref _voiceIdleTimer);
        _pendingVoiceText = null;
        _provisionalVoiceTurn = null;
        _transcription = Task.CompletedTask;
        _transcribing = 0;
        _awaitingRepeat = false;
        _hearingSpeech = false;
        _interruptedVoiceRun = false;

        // Stop also silences sentences the agent is still generating for this run.
        if (IsVoiceModeActive)
        {
            _interruptedPlaybackRun = _locallyStartedEffectRunId ?? _observedRunId;

            // Only a call that connected ends with a sound. A failed start already shows its error.
            _ = Sound.PlayAsync(SoundCue.Hangup);
        }

        _spokenFollowUpId = null;
        ResetVoiceModeTurnState();
        _voiceModeState = VoiceModeState.Inactive;
        InputPlaceholder = GetDefaultInputPlaceholder();

        if (_voiceModeModule is not null) { await _voiceModeModule.InvokeVoidAsync("stop"); }

        await DiscardQueuedSpeechAsync();

        // An agent's call that never connected must not read its written reply aloud. This cannot wait for the
        // microphone request, because the user may never answer it.
        if (_callEnabledSpeech)
        {
            _callEnabledSpeech = false;
            await EnsureSpeechSynthesisStateAsync(false);
        }
    }

    private void SetLiveListening(string? wakePhrase = null)
    {
        _voiceModeState = wakePhrase is null ? VoiceModeState.Listening : VoiceModeState.Standby;
        InputPlaceholder = wakePhrase is null ? GetListeningPlaceholder() :
            string.Format(Loc.GetOrDefault(ChatTextKeys.LiveVoiceWaiting, "Waiting for ‘{0}’"), wakePhrase);
    }

    private async Task HandleVoiceFrameAsync(long generation, LiveVoiceFrame frame)
    {
        if (_capture is not { } capture || generation != _speechCaptureGeneration || _isDisposed) { return; }

        CancelTimer(ref _voiceIdleTimer);
        if (frame.Wake) { SetLiveListening(); ArmVoiceIdle(); }

        if (frame.ConfirmedSpeech)
        {
            _hearingSpeech = true;
            CancelTimer(ref _continuationTimer);
            _voiceModeState = VoiceModeState.Listening;
            InputPlaceholder = Loc.GetOrDefault(ChatTextKeys.LiveVoiceHearing, "Hearing speech…");
            _interruptedPlaybackRun = _locallyStartedEffectRunId ?? _observedRunId;
            _spokenFollowUpId = null;
            await DiscardQueuedSpeechAsync();
            if (HasLiveRun && !CurrentTurnHasTool())
            {
                _interruptedVoiceRun = _provisionalVoiceTurn?.RunId == _activeOperationId;
                await CancelResponse();
            }
        }

        StateHasChanged();
        if (frame.Utterance is null) { return; }

        _hearingSpeech = false;
        if (frame.Utterance.Length == 0) { WaitForContinuation(capture); return; }

        _voiceModeState = VoiceModeState.Transcribing;
        InputPlaceholder = GetTranscribingPlaceholder();
        _transcribing++;
        _transcription = TranscribeVoiceAsync(capture, frame.Utterance, _transcription);
        StateHasChanged();
    }

    // Accept new speech immediately while final recognition finishes in microphone order.
    private async Task TranscribeVoiceAsync(LiveVoiceCapture capture, byte[] recording, Task previous)
    {
        var ct = capture.Stopping;
        try
        {
            await previous;
            ct.ThrowIfCancellationRequested();
            var result = await SpeechService.TranscribeAsync(Convert.ToBase64String(recording), "auto", ct);
            if (_capture != capture) { return; }

            // A failed continuation leaves the earlier words pending until the speaker repeats it.
            if (result is null)
            {
                _awaitingRepeat = true;
                ToastService.Show(Loc.GetOrDefault(ChatTextKeys.UnableToTranscribeAudio, "Unable to transcribe audio."), ToastType.Error);
            }
            else if (result.Text?.Trim() is { Length: > 0 } words)
            {
                _awaitingRepeat = false;
                _pendingVoiceText = _pendingVoiceText is null ? words : _pendingVoiceText + " " + words;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Live Voice transcription failed.");
            if (_capture == capture) { _awaitingRepeat = true; ToastService.Show(ex.Message, ToastType.Error); }
        }
        finally
        {
            if (_capture == capture)
            {
                _transcribing--;
                WaitForContinuation(capture);
                StateHasChanged();
            }
        }
    }

    private void WaitForContinuation(LiveVoiceCapture capture)
    {
        if (_hearingSpeech || _transcribing != 0) { return; }

        SetLiveListening();
        if (_awaitingRepeat || _pendingVoiceText is null) { ArmVoiceIdle(); return; }

        CancelTimer(ref _continuationTimer);
        _continuationTimer = new();
        _ = AfterVoiceDelayAsync(capture.WaitMilliseconds, _continuationTimer.Token, () => DispatchVoiceAsync(capture));
    }

    private bool CurrentTurnHasTool()
    {
        var replies = ChatThread.DisplayMessages.Reverse().TakeWhile(message => message.From != MessageOwner.User);
        return replies.Any(message => message.Segments.Any(segment => segment.Type == ChatSegmentType.ToolCall) || message.ToolApproval is not null);
    }

    private async Task DispatchVoiceAsync(LiveVoiceCapture capture)
    {
        if (_capture != capture || capture.Stopping.IsCancellationRequested || _pendingVoiceText is not { } text) { return; }

        _pendingVoiceText = null;
        ProvisionalVoiceTurn? replaces = null;
        string? originalRecipient = null;
        if (_interruptedVoiceRun && _provisionalVoiceTurn is { } prior && !CurrentTurnHasTool())
        {
            // Wait for the stopped run to save any visible text or tool call before deciding whether to combine.
            using var lease = await RunGuard.AcquireAsync(UserScope.UserId, capture.ThreadId, Guid.NewGuid().ToString("N"), capture.Stopping);
            if (_capture != capture) { return; }

            await ApplyLatestProjectionAsync(capture.ThreadId, hydration: true);
            if (_capture != capture) { return; }

            var thread = await UserScope.ChatThreadRepository.GetThreadAsync(UserScope.UserId, capture.ThreadId);
            if (_capture != capture) { return; }

            // Keep the original question in history until the combined question passes admission.
            if (thread is not null && prior.CanReplace(thread) &&
                RunProjections.TryGetSnapshot(UserScope.UserId, capture.ThreadId, out var snapshot) && snapshot?.RunId == prior.RunId)
            {
                // Corrections stay addressed to the guest who received the original question.
                originalRecipient = thread.DisplayMessages.Last(item => item.MessageId == prior.MessageId).RecipientAgentId;
                replaces = prior;
                text = prior.Text + " " + text;
            }
        }

        _provisionalVoiceTurn = null;
        _interruptedVoiceRun = false;

        // A playback gap in the next response must not inherit the previous response's finished state.
        ResetVoiceModeTurnState();
        _voiceModeState = VoiceModeState.Processing;
        InputPlaceholder = Loc.GetOrDefault(ChatTextKeys.ProcessingPlaceholder, "Processing…");
        if (HasLiveRun) { await SendFollowUpAsync(UserScope.UiSettings.ChatFollowUpMode, text); }
        else
        {
            var draft = CapturePendingSend();
            var send = draft with
            {
                UserText = text,
                Attachments = [],
                Files = [],
                ClearComposer = false,
                Spoken = true,
                RecipientAgentId = replaces is null ? draft.RecipientAgentId : originalRecipient,
                Replaces = replaces
            };
            await ProcessPendingSendAsync(send);
        }

        // A declined send has no completion event to restart listening and its idle timer.
        if (_capture == capture && _voiceModeState == VoiceModeState.Processing && !HasLiveRun) { await ResumeVoiceModeListeningAsync(); }

        StateHasChanged();
    }

    private void ArmVoiceIdle()
    {
        CancelTimer(ref _voiceIdleTimer);
        if (_capture is not { } capture) { return; }

        _voiceIdleTimer = new();
        _ = AfterVoiceDelayAsync(30000, _voiceIdleTimer.Token, async () =>
        {
            if (_capture != capture || HasLiveRun) { return; }

            // A new wake starts a fresh request even when recognition failed on the previous one.
            _provisionalVoiceTurn = null;
            _interruptedVoiceRun = false;
            _pendingVoiceText = null;
            _awaitingRepeat = false;
            if (capture.WakePhrase is null) { await StopVoiceModeAsync(); }
            else { capture.Standby(); SetLiveListening(capture.WakePhrase); }

            StateHasChanged();
        });
    }

    private async Task AfterVoiceDelayAsync(int milliseconds, CancellationToken ct, Func<Task> action)
    {
        try
        {
            await Task.Delay(milliseconds, ct);
            await InvokeAsync(async () => { if (!ct.IsCancellationRequested && !_isDisposed) { await action(); } });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Live Voice turn failed.");
            if (!_isDisposed) { await InvokeAsync(() => ToastService.Show(ex.Message, ToastType.Error)); }
        }
    }

    private static void CancelTimer(ref CancellationTokenSource? timer)
    {
        timer?.Cancel();
        timer?.Dispose();
        timer = null;
    }
}
