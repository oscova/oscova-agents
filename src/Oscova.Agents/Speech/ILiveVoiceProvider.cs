using System;
using System.Threading;
using System.Threading.Tasks;

namespace Oscova.Agents.Speech;

/// <summary>Opens the current user's local detector before requesting microphone access.</summary>
public interface ILiveVoiceProvider
{
    /// <summary>Reads saved preferences and opens a paired-audio session with the installed model.</summary>
    Task<LiveVoiceSession> OpenAsync(CancellationToken ct);
}

/// <summary>Processes 20 ms of synchronous 16 kHz mono PCM from the microphone and the browser's speaker output.</summary>
public abstract class LiveVoiceSession(string? wakePhrase, int continuationWaitMilliseconds) : IDisposable
{
    /// <summary>The configured activation phrase, or null when listening starts immediately.</summary>
    public string? WakePhrase { get; } = wakePhrase;

    /// <summary>Time to allow a continuation after final recognition.</summary>
    public int ContinuationWaitMilliseconds { get; } = continuationWaitMilliseconds;

    /// <summary>Receives 320 signed little-endian microphone samples followed by 320 speaker samples.</summary>
    public abstract LiveVoiceFrame Process(ReadOnlySpan<byte> pairedAudio);

    /// <summary>Clears the previous audio and resumes listening, waiting for the wake phrase only when one is configured.</summary>
    public abstract void ReturnToStandby();

    /// <summary>Releases the detector and its audio buffers.</summary>
    public abstract void Dispose();
}

/// <summary>
/// Possible speech lowers playback volume while the detector listens for words. Confirmed speech stops playback.
/// A completed utterance contains a PCM WAV or an empty array when confirmation ended without words.
/// </summary>
public readonly record struct LiveVoiceFrame(bool Wake = false, bool PossibleSpeech = false,
    bool ConfirmedSpeech = false, byte[]? Utterance = null);
