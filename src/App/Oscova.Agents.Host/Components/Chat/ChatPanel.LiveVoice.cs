using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.JSInterop;
using Oscova.Agents.Conversations;
using Oscova.Agents.Core.Speech;
using Oscova.Agents.Host.Localization;
using Oscova.Agents.Host.Services;
using Oscova.Agents.Host.Services.UI;
using Oscova.Agents.Speech;

namespace Oscova.Agents.Host.Components.Chat;

public partial class ChatPanel
{
    [Inject] private IMemoryCache VoiceConnections { get; set; } = default!;

    private LiveVoiceCapture? _capture;
    private CancellationTokenSource? _continuationTimer, _voiceIdleTimer;
    private string? _pendingVoiceText;
    private Task _transcription = Task.CompletedTask;
    private int _transcribing;
    private bool _hearingSpeech, _awaitingRepeat;
    private bool _interruptedVoiceRun;
    private ProvisionalVoiceTurn? _provisionalVoiceTurn;
    private string? _interruptedPlaybackRun, _spokenFollowUpId;

    // The voice placeholder hides the draft from the moment permission is requested, so Send must wait too.
    private bool ShowLiveVoiceStatus => _isStartingVoiceMode || IsVoiceModeActive;
    private string LiveVoiceControl => ShowLiveVoiceStatus
        ? Loc.GetOrDefault(ChatTextKeys.StopVoiceModeLabel, "Stop Live Voice")
        : Loc.GetOrDefault(ChatTextKeys.StartVoiceModeLabel, "Start Live Voice");

    private async Task ToggleVoiceModeAsync()
    {
        if (_isStartingVoiceMode || IsVoiceModeActive) { await StopVoiceModeAsync(); return; }

        // Dictation owns the microphone until its recording has finished transcribing.
        if (IsPushToTalkActive || UserScope.LiveVoice is not { } provider) { return; }

        if (!_isAsrAvailable || !_isTtsAvailable || !SpeechOutputPolicy.IncludesBrowser(CurrentSpeechOutputTargets))
        {
            ToastService.Show(Loc.GetOrDefault(ChatTextKeys.LiveVoiceSetup, "Select recognition, synthesis and browser output in Speech settings."), ToastType.Warning);
            return;
        }

        long generation = ++_speechCaptureGeneration;
        var thread = ChatThread;
        _isStartingVoiceMode = true;
        InputPlaceholder = Loc.GetOrDefault(ChatTextKeys.LiveVoiceStarting, "Starting microphone…");
        try
        {
            var detector = await provider.OpenAsync(CancellationToken.None);
            if (!Current()) { detector.Dispose(); return; }

            var capture = new LiveVoiceCapture(UserScope.UserId, thread.Id,
                await UserScope.ChatThreadRepository.ThreadExistsAsync(UserScope.UserId, thread.Id),
                detector, frame => InvokeAsync(() => HandleVoiceFrameAsync(generation, frame)));
            if (!Current()) { capture.Dispose(); return; }

            _capture = capture;
            VoiceConnections.Set((typeof(LiveVoiceCapture), capture.Id), capture);

            if (!_isSpeechSynthesisEnabled && !await EnsureSpeechSynthesisStateAsync(true)) { await StopVoiceModeAsync(); return; }

            await InitializeAudioQueueAsync();
            _voiceModeModule ??= await JS.InvokeAsync<IJSObjectReference>("import", "/js/voiceMode.js");
            if (!Current()) { return; }

            var started = await _voiceModeModule.InvokeAsync<bool>("start", _dotNetRef, capture.Id);
            if (!Current()) { return; }

            if (!started) { await StopVoiceModeAsync(); return; }

            ResetVoiceModeTurnState();
            SetLiveListening(capture.WakePhrase);
            if (capture.WakePhrase is null) { ArmVoiceIdle(); }
        }
        catch (Exception ex) when (Current())
        {
            Logger.LogWarning(ex, "Live Voice could not start.");
            await StopVoiceModeAsync();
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

    [JSInvokable]
    public async Task OnLiveVoiceDisconnected(string id)
    {
        if (_capture?.Id.ToString() != id) { return; }

        await StopVoiceModeAsync();
        ToastService.Show(Loc.GetOrDefault(ChatTextKeys.LiveVoiceEnded, "Live Voice disconnected. Start again to listen."), ToastType.Warning);
        StateHasChanged();
    }

    private async Task StopVoiceModeAsync()
    {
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
        if (IsVoiceModeActive) { _interruptedPlaybackRun = _locallyStartedEffectRunId ?? _observedRunId; }

        _spokenFollowUpId = null;
        ResetVoiceModeTurnState();
        _voiceModeState = VoiceModeState.Inactive;
        InputPlaceholder = GetDefaultInputPlaceholder();

        if (_voiceModeModule is not null) { await _voiceModeModule.InvokeVoidAsync("stop"); }

        await DiscardQueuedSpeechAsync();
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
