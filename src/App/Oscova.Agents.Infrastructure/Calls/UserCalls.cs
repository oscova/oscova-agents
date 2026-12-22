using Oscova.Agents.Infrastructure.Users;

namespace Oscova.Agents.Infrastructure.Calls;

/// <summary>Holds a user's single pending or active call in memory, so a restart never resumes one.</summary>
public sealed class UserCalls(TimeProvider clock)
{
    // The user gets this long to answer, then the same again for the microphone and playback to start.
    private static readonly TimeSpan StepLimit = TimeSpan.FromSeconds(30);

    // An open chat takes its own call at once. This only has to outlast a busy page.
    private static readonly TimeSpan PickupLimit = TimeSpan.FromSeconds(1);

    private VoiceCall? _current;

    public VoiceCall? Current => Volatile.Read(ref _current);

    /// <summary>Raised when a call starts reaching the user, is answered and ends.</summary>
    public event EventHandler? Changed;

    /// <summary>Starts a call and waits until it connects or ends. Returns the result the agent reads.</summary>
    public async Task<string> StartAsync(ICallDestination destination, UserServiceScope user, VoiceCall call, CancellationToken ct)
    {
        if (!TryClaim(call)) { return VoiceCall.BusyResult; }

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct, call.Ended);
        try
        {
            await destination.StartAsync(user, call, ct).ConfigureAwait(false);
            Changed?.Invoke(this, EventArgs.Empty);
            if (!call.IsRinging)
            {
                try { await call.Answered.WaitAsync(PickupLimit, clock, stop.Token).ConfigureAwait(false); }
                catch (TimeoutException)
                {
                    // The user left the chat that asked, so the call rings on every open page like any other.
                    call.Ring();
                    Changed?.Invoke(this, EventArgs.Empty);
                }
            }

            await call.Answered.WaitAsync(StepLimit, clock, stop.Token).ConfigureAwait(false);
            await call.Connected.WaitAsync(StepLimit, clock, stop.Token).ConfigureAwait(false);
            return VoiceCall.ConnectedResult;
        }
        catch (TimeoutException)
        {
            call.End(VoiceCall.UnansweredResult);
        }
        catch (OperationCanceledException) when (call.Ended.IsCancellationRequested) { }
        catch
        {
            // A stopped run must not leave a prompt or an open microphone behind.
            call.End();
            throw;
        }

        // The first reason wins, so a decline that raced the time limit is still reported as a decline.
        return call.Result!;
    }

    /// <summary>Accepts a call for one browser session. A late answer or a second tab gets false.</summary>
    public bool Answer(VoiceCall call, object owner)
    {
        if (!call.Answer(owner)) { return false; }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Makes a call the user started the active one. The phone button always works, so it replaces any other call.</summary>
    public void Begin(VoiceCall call)
    {
        Current?.End();
        TryClaim(call);
    }

    private bool TryClaim(VoiceCall call)
    {
        if (Interlocked.CompareExchange(ref _current, call, null) is not null) { return false; }

        call.Ended.Register(() =>
        {
            Interlocked.CompareExchange(ref _current, null, call);
            Changed?.Invoke(this, EventArgs.Empty);
        });
        return true;
    }
}
