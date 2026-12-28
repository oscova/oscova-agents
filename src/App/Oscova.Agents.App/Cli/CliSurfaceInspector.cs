using System.Net;
using System.Net.Http.Headers;
using Oscova.Agents.Core.Cli;
using Oscova.Agents.Host.Constants;

namespace Oscova.Agents.App.Cli;

/// <summary>
/// Inspects the CLI-visible host, bearer, and local-control surfaces without changing state.
/// </summary>
public sealed class CliSurfaceInspector(
    StartCollisionChecker collisionChecker,
    CliAuthFileStore authStore,
    CliConfigStore configStore,
    IHttpClientFactory httpClientFactory)
{
    /// <summary>
    /// Reports which host and auth surfaces this command invocation would use.
    /// </summary>
    public async Task<CliSurfaceReport> InspectAsync(
        OscovaCommandSettings settings,
        CancellationToken cancellationToken,
        bool strictHostProbe = false)
    {
        var config = configStore.Read();
        var auth = await authStore.ReadAsync(cancellationToken).ConfigureAwait(false);
        var descriptor = await collisionChecker.FindRunningHostAsync(cancellationToken).ConfigureAwait(false);
        var targetHost = await CliHostResolver.SelectHostAsync(settings, config, auth, collisionChecker, cancellationToken).ConfigureAwait(false);
        var targetIsLoopback = CliHostUrlSelector.IsLoopback(targetHost);

        if (!targetIsLoopback || descriptor is not null && !CliHostUrlSelector.PortMatchesAny(targetHost, descriptor.Urls))
        {
            descriptor = null;
        }

        var fallbackHostRunning = descriptor is null &&
            targetIsLoopback &&
            await collisionChecker.AnswersAsync(targetHost, strictHostProbe, cancellationToken).ConfigureAwait(false);
        var localControlAvailable = !string.IsNullOrWhiteSpace(descriptor?.ControlToken);
        var hostRunning = descriptor is not null || fallbackHostRunning;
        // A strict caller sends the login itself, and a stopped Oscova cannot judge one.
        var bearer = await ReadBearerStateAsync(
            auth, targetHost, check: !strictHostProbe && (hostRunning || !targetIsLoopback), cancellationToken).ConfigureAwait(false);

        return new CliSurfaceReport(
            targetHost,
            targetIsLoopback,
            hostRunning,
            descriptor?.Pid,
            descriptor?.Urls ?? (fallbackHostRunning ? [targetHost] : []),
            descriptor?.StartedAtUtc,
            localControlAvailable,
            bearer,
            localControlAvailable ? "control-token" : bearer.LoggedIn ? "bearer" : "none",
            bearer.LoggedIn ? "bearer" : "login-required",
            targetIsLoopback && !hostRunning && LocalHostControl.IsBusy());
    }

    /// <summary>Describes the saved login, and asks the server whether it still accepts it because every restart ends all logins.</summary>
    private async Task<CliBearerState> ReadBearerStateAsync(CliAuthFile? auth, string targetHost, bool check, CancellationToken cancellationToken)
    {
        var entry = CliAuthFileStore.FindEntry(auth, targetHost);
        if (string.IsNullOrWhiteSpace(entry?.Token)) { return new CliBearerState(false, null, null); }

        bool? accepted = null;
        if (check)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            using var client = httpClientFactory.CreateClient();
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(targetHost + "/"), ApiRoutes.HostControl.Status));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", entry.Token);
            try
            {
                using var response = await client.SendAsync(request, timeout.Token).ConfigureAwait(false);
                accepted = response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized => false,
                    // An ordinary account and a locked Vault are refused only after the login was accepted.
                    HttpStatusCode.OK or HttpStatusCode.Forbidden or HttpStatusCode.Conflict => true,
                    // Any other answer, such as one from a proxy, says nothing about the login.
                    _ => null
                };
            }
            catch (Exception exception) when (
                exception is HttpRequestException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
            {
                // Without an answer the login stays unchecked.
            }
        }

        return new CliBearerState(accepted != false, entry.IdentityUserName, entry.Host, accepted);
    }
}

/// <summary>
/// Describes the target host, local runtime descriptor, and auth paths visible to CLI commands.
/// </summary>
public sealed record CliSurfaceReport(
    string TargetHostUrl,
    bool TargetIsLoopback,
    bool HostRunning,
    int? Pid,
    string[] Urls,
    DateTimeOffset? StartedAtUtc,
    bool LocalControlAvailable,
    CliBearerState Bearer,
    string LifecyclePath,
    string ChatPath,
    bool Busy = false);

/// <summary>
/// Describes the bearer login entry selected for the effective CLI target host, and whether that host accepted it when asked.
/// </summary>
public sealed record CliBearerState(
    bool LoggedIn,
    string? UserName,
    string? HostUrl,
    bool? Accepted = null)
{
    /// <summary>Says in plain words what the saved login is worth right now.</summary>
    public string Describe() => (HostUrl, Accepted) switch
    {
        (null, _) => "not logged in",
        (_, false) => $"expired - run 'oscova login --host {HostUrl}'",
        (_, true) => $"{UserName} at {HostUrl} (until Oscova restarts)",
        _ => $"{UserName} at {HostUrl} (saved, not checked)"
    };
}
