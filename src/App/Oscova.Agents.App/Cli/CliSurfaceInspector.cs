using System.Net;
using System.Net.Mime;
using System.Net.NetworkInformation;
using Oscova.Agents.Core.Cli;
using Oscova.Agents.Host.Hosting;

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
        var targetHost = ResolveTargetHost(settings, config, auth, descriptor);
        var targetIsLoopback = CliHostUrlSelector.IsLoopback(targetHost);

        if (!targetIsLoopback || descriptor is not null && !CliHostUrlSelector.PortMatchesAny(targetHost, descriptor.Urls))
        {
            descriptor = null;
        }

        var fallbackHostRunning = descriptor is null &&
            targetIsLoopback &&
            await IsKnownLoopbackHostReachableAsync(targetHost, strictHostProbe, cancellationToken).ConfigureAwait(false);
        var localControlAvailable = !string.IsNullOrWhiteSpace(descriptor?.ControlToken);
        var bearer = ResolveBearerState(auth, targetHost);

        return new CliSurfaceReport(
            targetHost,
            targetIsLoopback,
            descriptor is not null || fallbackHostRunning,
            descriptor?.Pid,
            descriptor?.Urls ?? (fallbackHostRunning ? [targetHost] : []),
            descriptor?.StartedAtUtc,
            localControlAvailable,
            bearer,
            localControlAvailable ? "control-token" : bearer.LoggedIn ? "bearer" : "none",
            bearer.LoggedIn ? "bearer" : "login-required");
    }

    private static string ResolveTargetHost(OscovaCommandSettings settings, CliConfigFile config, CliAuthFile? auth, RuntimeDescriptor? descriptor)
    {
        // Runtime discovery supplies only the implicit target; saved and explicit choices stay authoritative.
        var target = CliHostResolver.GetSelectedHost(settings, config, auth)
            ?? (descriptor is null ? CliHostUrlSelector.DefaultLocalHost : CliHostUrlSelector.SelectLocalHost(descriptor.Urls));

        return CliHostResolver.NormalizeHostUrl(target);
    }

    /// <summary>
    /// Verifies a selected loopback target is alive when runtime.json is absent.
    /// </summary>
    private async Task<bool> IsKnownLoopbackHostReachableAsync(
        string targetHost,
        bool strictHostProbe,
        CancellationToken cancellationToken)
    {
        // Windows takes seconds to refuse a connection, while it knows at once that nothing listens on the port.
        var port = new Uri(targetHost).Port;
        if (!IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(listener => listener.Port == port)) { return false; }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        // Dual-stack localhost refusal can take over three seconds on Windows.
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        using var client = httpClientFactory.CreateClient();
        try
        {
            var requestUri = new Uri(new Uri(targetHost.TrimEnd('/') + "/"), "api/host/version");
            using var response = await client.GetAsync(requestUri, timeout.Token).ConfigureAwait(false);
            // Oscova answers 503 while it closes, so that is not reported as stopped.
            if (strictHostProbe && response.StatusCode == HttpStatusCode.ServiceUnavailable)
            {
                response.EnsureSuccessStatusCode();
            }

            // Any other answer without the version document comes from another program on this port.
            return response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType == MediaTypeNames.Application.Json;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException exception) when (
            strictHostProbe &&
            exception.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.NameResolutionError)
        {
            return false;
        }
        catch (Exception) when (!strictHostProbe)
        {
            return false;
        }
    }

    private static CliBearerState ResolveBearerState(CliAuthFile? auth, string targetHost)
    {
        var entry = CliAuthFileStore.FindEntry(auth, targetHost);
        return entry is null || string.IsNullOrWhiteSpace(entry.Token)
            ? new CliBearerState(false, null, null)
            : new CliBearerState(true, entry.IdentityUserName, entry.Host);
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
    string ChatPath);

/// <summary>
/// Describes the bearer login entry selected for the effective CLI target host.
/// </summary>
public sealed record CliBearerState(
    bool LoggedIn,
    string? UserName,
    string? HostUrl);
