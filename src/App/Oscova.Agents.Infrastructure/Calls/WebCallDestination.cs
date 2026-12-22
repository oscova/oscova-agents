using Oscova.Agents.Core.Speech;
using Oscova.Agents.Infrastructure.Users;
using Oscova.Agents.Tasks;

namespace Oscova.Agents.Infrastructure.Calls;

/// <summary>Reaches the user through Live Voice in an open web session.</summary>
public sealed class WebCallDestination : ICallDestination
{
    public string Channel => NotificationChannels.Web;

    /// <summary>Checks that replies play in the browser. Open tabs then pick the call up from <see cref="UserCalls.Changed"/>.</summary>
    public Task StartAsync(UserServiceScope user, VoiceCall call, CancellationToken ct)
    {
        if (!SpeechOutputPolicy.IncludesBrowser(SpeechOutputPolicy.ResolveTargets(user.IsInRole("Admin"), user.SpeechSettings.AssistantSpeechOutputMode)))
        {
            call.End($"{VoiceCall.FailedResult}: replies do not play in the browser. Ask the user to select browser output in Speech settings.");
        }

        return Task.CompletedTask;
    }
}
