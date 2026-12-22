using Oscova.Agents.Conversations;
using Oscova.Agents.Speech;
using System.Text.Json;

namespace Oscova.Agents.Host.Services;

/// <summary>Retains the point before a spoken question until the agent shows text or starts a tool.</summary>
internal sealed record ProvisionalVoiceTurn(string RunId, string MessageId, string Text, JsonElement? PreviousSession)
{
    internal static object Key(string userId, string threadId, string runId) => (typeof(ProvisionalVoiceTurn), userId, threadId, runId);

    internal bool CanReplace(ChatThread thread) =>
        thread.ArchivedAt is null && thread.DisplayMessages.LastOrDefault(item => item.From == MessageOwner.User)?.MessageId == MessageId &&
        !thread.DisplayMessages.Reverse().TakeWhile(item => item.MessageId != MessageId).Any(item =>
            !string.IsNullOrWhiteSpace(item.Text) || item.ToolApproval is not null ||
            item.Segments.Any(segment => segment.Type == ChatSegmentType.ToolCall || segment.Type == ChatSegmentType.Text && !string.IsNullOrWhiteSpace(segment.Text)));
}

/// <summary>Connects a chat circuit to its single authenticated microphone socket.</summary>
internal sealed class LiveVoiceCapture(string userId, string threadId, bool savedThread, LiveVoiceSession processor,
    Func<LiveVoiceFrame, Task> onSpeech) : IDisposable
{
    private readonly Lock _lock = new();
    private readonly CancellationTokenSource _ended = new();
    private bool _attached;
    private bool _disposed;

    internal Guid Id { get; } = Guid.NewGuid();
    internal string UserId { get; } = userId;
    internal string ThreadId { get; } = threadId;
    internal bool SavedThread { get; set; } = savedThread;
    internal CancellationToken Stopping
    {
        get { lock (_lock) { return _disposed ? new CancellationToken(true) : _ended.Token; } }
    }
    internal string? WakePhrase => processor.WakePhrase;

    /// <summary>Gets the phrase the detector is still waiting for, or null while it listens to everything.</summary>
    internal string? PendingWakePhrase { get; private set; } = processor.WakePhrase;
    internal int WaitMilliseconds => processor.ContinuationWaitMilliseconds;

    internal CancellationToken? Attach()
    {
        lock (_lock)
        {
            if (_attached || _disposed) { return null; }

            _attached = true;
            return _ended.Token;
        }
    }

    internal LiveVoiceFrame Process(ReadOnlySpan<byte> bytes)
    {
        lock (_lock)
        {
            // Navigation can release the detector after the socket has received its last frame.
            var frame = _disposed ? default : processor.Process(bytes);
            if (frame.Wake) { PendingWakePhrase = null; }

            return frame;
        }
    }

    internal Task NotifyAsync(LiveVoiceFrame frame) => onSpeech(frame);

    internal void Standby()
    {
        lock (_lock)
        {
            if (_disposed) { return; }

            processor.ReturnToStandby();
            PendingWakePhrase = WakePhrase;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) { return; }

            _disposed = true;
            processor.Dispose();
        }

        _ended.Cancel();
        _ended.Dispose();
    }
}
