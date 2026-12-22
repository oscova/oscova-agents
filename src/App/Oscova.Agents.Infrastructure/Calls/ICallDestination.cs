using Oscova.Agents.Infrastructure.Users;

namespace Oscova.Agents.Infrastructure.Calls;

/// <summary>Reaches a user by voice on one channel, so the call tools need no channel-specific logic.</summary>
public interface ICallDestination
{
    /// <summary>Gets the channel ID that selects this destination.</summary>
    string Channel { get; }

    /// <summary>
    /// Starts reaching the user and returns without waiting for an answer. Progress and hangup are reported on the call.
    /// The destination releases its audio when <see cref="VoiceCall.Ended"/> is cancelled.
    /// </summary>
    Task StartAsync(UserServiceScope user, VoiceCall call, CancellationToken ct);
}
