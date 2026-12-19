using System.ComponentModel;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Oscova.Agents.Core.Conversation;
using Oscova.Agents.Core.Speech;
using Oscova.Agents.Core.Utils;
using Oscova.Agents.Harness;
using Oscova.Agents.Infrastructure.Speech;
using Oscova.Agents.Infrastructure.Users;
using Oscova.Agents.Speech;
using Oscova.Agents.Toolsets;
using Oscova.Agents.Workspace;

namespace Oscova.Agents.Infrastructure.Toolsets;

/// <summary>Lets an agent speak through the user's chat output and transcribe WAV files.</summary>
[DisplayName("Speech")]
public sealed class SpeechToolset(UserServiceManager users, RunContextAccessor runs,
    SpeechSynthesisRouter router, SpeechClipSynthesizer synthesizer, SpeechRecognitionRouter recognizer,
    IToolOutputStore outputStore, IWorkspaceFileAccess files, ILogger<SpeechToolset> logger) : IAgentToolset
{
    /// <summary>Prepares speech for the active web conversation without enabling automatic read-aloud.</summary>
    [DisplayName("speak")]
    [AgentTool]
    [Description("""
        Speak the supplied text using the user's selected speech provider, voice, and output destination.
        Text must contain nonblank speakable content.
        Requires an authenticated active web conversation.
        Requires the directly selected chat agent, delegated agents cannot deliver speech.
        Requires an available provider configured in Speech settings.
        Local-only execution requires a local provider endpoint.
        Works independently of the composer's Read aloud button.
        Success means audio prepared for delivery, not confirmed audible playback.
        """)]
    public async Task<string> SpeakAsync(
        [Description("Text to speak. Must contain nonblank speakable content.")] string text,
        CancellationToken cancellationToken = default)
    {
        var message = SpeechOutputPolicy.SanitizeMarkdownForSpeech(text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ToolFailureException("text must contain nonblank speakable content. Supply the words to say.");
        }

        var run = runs.Current;
        if (run is null || run.ExecutionKind != RunExecutionKind.WebChat ||
            string.IsNullOrWhiteSpace(run.UserId) || string.IsNullOrWhiteSpace(run.ExecutionId) ||
            run.Elicitation?.Channel != ElicitationChannel.WebUI)
        {
            throw new ToolFailureException("Speech requires an authenticated active web conversation. Run this tool from the web chat.");
        }

        if (run.DelegationAgentIds.Count > 0)
        {
            throw new ToolFailureException("Delegated agents cannot deliver speech to the web chat. Invoke Speech from the directly selected chat agent.");
        }

        try
        {
            var scope = await users.GetOrCreateScopeAsync(run.UserId, cancellationToken).ConfigureAwait(false);
            var config = scope.SpeechSettings.SelectedSynthesisProvider?.Clone()
                ?? throw new ToolFailureException("No speech synthesis provider is selected. Select one in Speech settings.");
            var voice = scope.SpeechSettings.SelectedVoiceId;
            var targets = SpeechOutputPolicy.ResolveTargets(scope.IsInRole("Admin"), scope.SpeechSettings.AssistantSpeechOutputMode);
            var localOnly = AgentRunScopeFactory.RequiresLocalExecution(run.AirGapped, scope.PrivacySettings.IsLocalOnly, false);
            var apiKey = string.IsNullOrWhiteSpace(config.CredentialKey) ? null
                : await scope.CredentialService.ResolveFieldAsync(config.CredentialKey, cancellationToken).ConfigureAwait(false);
            if (!await router.IsAvailableAsync(config, apiKey, localOnly, cancellationToken).ConfigureAwait(false))
            {
                throw new ToolFailureException("The selected speech provider is unavailable. Check its model and credential in Speech settings.");
            }

            var audio = await synthesizer.SynthesizeAsync(run.UserId, config, apiKey, voice, message, localOnly, cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(audio.FileUrl))
            {
                throw new ToolFailureException("No playable speech clip was prepared. Check the selected provider and audio cache permissions.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            // The matching live panel consumes this compact receipt, audio bytes stay out of the transcript.
            return JsonSerializer.Serialize(new SpeechPlaybackReceipt(run.ExecutionId, message, audio.FileUrl,
                SpeechOutputPolicy.GetClipDurationMs(audio), targets));
        }
        catch (Exception ex) when (ex is not ToolFailureException and not OperationCanceledException)
        {
            logger.LogError(ex, "Explicit speech preparation failed for user {UserId}", run.UserId);
            throw new ToolFailureException("Speech preparation failed. Check the selected provider, its credential, and local-only restrictions in Speech settings.");
        }
    }

    /// <summary>Transcribes a WAV file through the user's speech recognition provider.</summary>
    [DisplayName("transcribe")]
    [AgentTool]
    [Description("""
        Transcribe the speech in a WAV audio file to text using the user's speech recognition provider.
        The file must end in .wav.
        The audio must be uncompressed PCM or float.
        The audio must be mono or stereo.
        The recording must be at 8 kHz or higher.
        The file must be at most 20 MB.
        Requires an available recognition provider configured in Speech settings.
        Local-only execution requires a local provider.
        A long transcription shows the start and saves the full text to a file you can read or search.
        """)]
    public async Task<string> TranscribeAsync(
        [Description("File path: relative to your working directory, or an absolute path within a listed granted folder")]
        [WorkspacePath(Access = WorkspacePathAccess.Read)]
        string path,
        CancellationToken cancellationToken = default)
    {
        if (!string.Equals(Path.GetExtension(path), ".wav", StringComparison.OrdinalIgnoreCase))
        {
            throw new ToolFailureException("The requested file is not a WAV file.", "Choose a file ending in .wav.");
        }

        var run = runs.Current;
        if (run is null || string.IsNullOrWhiteSpace(run.UserId))
        {
            throw new ToolFailureException("Transcription requires an authenticated run.");
        }

        var audio = await ReadWavAsync(path, cancellationToken).ConfigureAwait(false);
        try
        {
            var scope = await users.GetOrCreateScopeAsync(run.UserId, cancellationToken).ConfigureAwait(false);
            var config = scope.SpeechSettings.ActiveRecognitionProvider?.Clone()
                ?? throw new ToolFailureException("No speech recognition provider is configured. Set one up in Speech settings.");
            var localOnly = AgentRunScopeFactory.RequiresLocalExecution(run.AirGapped, scope.PrivacySettings.IsLocalOnly, false);
            var apiKey = string.IsNullOrWhiteSpace(config.CredentialKey) ? null
                : await scope.CredentialService.ResolveFieldAsync(config.CredentialKey, cancellationToken).ConfigureAwait(false);
            if (!await recognizer.IsAvailableAsync(config, apiKey, localOnly, cancellationToken).ConfigureAwait(false))
            {
                throw new ToolFailureException("The speech recognition provider is unavailable. Check its model and credential in Speech settings.");
            }

            var transcription = await recognizer.TranscribeAsync(config, apiKey, audio, localOnly, ct: cancellationToken).ConfigureAwait(false);
            var text = transcription.Text.Trim();
            if (text.Length == 0)
            {
                throw new ToolFailureException("No speech was recognized in the audio.");
            }

            return ToolOutput.LimitText(outputStore, "transcript", text);
        }
        catch (ArgumentException ex) when (ex.ParamName == "wavBytes")
        {
            logger.LogWarning(ex, "Transcription rejected unreadable audio for user {UserId}", run.UserId);
            throw new ToolFailureException("The audio could not be read.", "Use a mono or stereo uncompressed PCM WAV file recorded at 8 kHz or higher.");
        }
        catch (Exception ex) when (ex is not ToolFailureException and not OperationCanceledException)
        {
            logger.LogError(ex, "Transcription failed for user {UserId}", run.UserId);
            throw new ToolFailureException("Transcription failed. Check the selected provider, its credential, and local-only restrictions in Speech settings.");
        }
    }

    private async Task<byte[]> ReadWavAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            var stream = files.OpenRead(path);
            await using (stream.ConfigureAwait(false))
            {
                // Workspace WAVs never pass attachment staging, so its size limit is checked before reading.
                var limit = ChatAttachmentLimits.MaxFileBytesFor(".wav");
                if (stream.Length > limit)
                {
                    throw new ToolFailureException($"The WAV file is larger than {ByteSize.Format(limit)}.", "Use a shorter recording.");
                }

                var bytes = new byte[stream.Length];
                await stream.ReadExactlyAsync(bytes, cancellationToken).ConfigureAwait(false);
                return bytes;
            }
        }
        catch (FileNotFoundException)
        {
            throw new ToolFailureException("The requested WAV file was not found.", "Check the path and try again.");
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException)
        {
            throw new ToolFailureException("The WAV path could not be accessed.", "Check the path and workspace access, then try again.");
        }
    }
}
