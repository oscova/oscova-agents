namespace Oscova.Agents.Infrastructure.Calls;

/// <summary>Tracks one voice call from its start until either side hangs up.</summary>
public sealed class VoiceCall(string channel, string threadId, string agentId, string agentName, bool needsOpening)
{
    public const string ConnectedResult = "connected", DeclinedResult = "declined", UnansweredResult = "unanswered",
        BusyResult = "busy", FailedResult = "failed";

    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _ended = new();
    private readonly TaskCompletionSource _answered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _connected = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _opening = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public string Channel { get; } = channel;
    public string ThreadId { get; } = threadId;
    public string AgentId { get; } = agentId;
    public string AgentName { get; } = agentName;

    /// <summary>Gets whether the agent must speak first with a new turn, because the run that called has no web reply to speak.</summary>
    public bool NeedsOpening { get; } = needsOpening;

    /// <summary>Gets whether open pages ask the user to answer. A web chat call starts to ring only when its chat is not open.</summary>
    public bool IsRinging { get; private set; } = needsOpening;

    /// <summary>Gets the browser session that answered, so no other open tab starts the microphone.</summary>
    public object? Owner { get; private set; }

    /// <summary>Gets why the call ended, or null while it is pending or active.</summary>
    public string? Result { get; private set; }

    /// <summary>Gets a token cancelled when the call ends from either side.</summary>
    public CancellationToken Ended => _ended.Token;

    public Task Answered => _answered.Task;
    public Task Connected => _connected.Task;

    /// <summary>Completes when the thread of a call that needs an opening is saved and its agent may speak first.</summary>
    public Task OpeningReady => _opening.Task;

    /// <summary>Gets whether the agent may still speak first.</summary>
    public bool AwaitsOpening { get; private set; }

    /// <summary>Gets what the agent is told once audio works.</summary>
    public string ConnectedMessage => $"The {Channel} call is connected. The user hears your replies.";

    internal bool Answer(object owner)
    {
        lock (_gate)
        {
            if (Result is not null || Owner is not null) { return false; }

            Owner = owner;
        }

        _answered.TrySetResult();
        return true;
    }

    internal void Ring() => IsRinging = true;

    /// <summary>Reports that the microphone and playback both work.</summary>
    public void Connect() => _connected.TrySetResult();

    /// <summary>Lets the agent speak first in the saved thread.</summary>
    public void AllowOpening()
    {
        AwaitsOpening = true;
        _opening.TrySetResult();
    }

    /// <summary>Uses the single opening turn. The caller holds the thread's run lease.</summary>
    public void TakeOpening() => AwaitsOpening = false;

    /// <summary>
    /// Ends the call. Only the first reason counts. The default is what a waiting agent reads when the user stops a call
    /// that has not connected. After it connects, nothing reads the reason.
    /// </summary>
    public void End(string result = DeclinedResult)
    {
        lock (_gate)
        {
            if (Result is not null) { return; }

            Result = result;
        }

        // Registrations run before this returns, so a new call can start immediately.
        _ended.Cancel();
    }
}
