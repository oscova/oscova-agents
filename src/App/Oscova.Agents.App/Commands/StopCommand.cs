using System.ComponentModel;
using System.Net;
using Oscova.Agents.App.Cli;
using Oscova.Agents.Core.Cli;
using Oscova.Agents.Host.Hosting;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Oscova.Agents.App.Commands;

public sealed class StopCommand(
    CliHostResolver resolver,
    HostApiClient apiClient,
    LocalHostControl localControl,
    CliSurfaceInspector inspector,
    AvatarEngineManager avatarEngine,
    CliPaths paths) : AsyncCommand<OscovaCommandSettings>
{
    private const string StoppingText = "Stopping Oscova Host and Avatar MCP...";

    public override async Task<int> ExecuteAsync(CommandContext context, OscovaCommandSettings settings, CancellationToken cancellationToken)
    {
        CliOutput.Configure(settings);

        var local = await localControl.TryResolveLocalAsync(settings, cancellationToken, allowUnresponsive: true).ConfigureAwait(false);
        var selected = await resolver.ResolveAsync(settings, requireToken: false, cancellationToken).ConfigureAwait(false);
        if (!CliHostUrlSelector.IsLoopback(selected.HostUrl)) { local = null; }

        var ownedLocal = local is not null;
        string? silentHost = null;
        if (!ownedLocal)
        {
            CliSurfaceReport report;
            try { report = await inspector.InspectAsync(settings, cancellationToken, strictHostProbe: true).ConfigureAwait(false); }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new CliExitException(1, "The Host status check timed out. Shutdown could not be confirmed. Check 'oscova status' before trying again.");
            }

            var descriptor = RuntimeDescriptorWriter.ReadOrNull();
            ownedLocal = report.TargetIsLoopback && !report.HostRunning &&
                (descriptor is null || CliHostUrlSelector.PortMatchesAny(report.TargetHostUrl, descriptor.Urls)) &&
                CliHostUrlSelector.PortMatchesAny(report.TargetHostUrl, [CliHostUrlSelector.DefaultLocalHost]);

            if (!ownedLocal && report.TargetIsLoopback && !report.HostRunning)
            {
                // A restart can still be bringing Oscova back at this address, so this waits for it and looks again.
                local = await CliRender.StatusAsync(StoppingText, settings, async () =>
                {
                    using var lease = await LocalLifecycleLease.AcquireAsync(paths.RootDirectory, cancellationToken).ConfigureAwait(false);
                    return await localControl.TryResolveLocalAsync(settings, cancellationToken, allowUnresponsive: true).ConfigureAwait(false);
                }).ConfigureAwait(false);
                ownedLocal = local is not null;
                silentHost = report.TargetHostUrl;
            }
        }

        if (ownedLocal)
        {
            // One activity line covers every step, because the Host can need up to 30 seconds to finish its work.
            var stopped = await CliRender.StatusAsync(
                StoppingText, settings,
                () => StopLocalAsync(settings, selected.HostUrl, local, cancellationToken)).ConfigureAwait(false);
            var message = stopped ? "Oscova Host and Avatar MCP are stopped." : "Oscova is already stopped.";
            if (await IsAvatarEngineRunningAsync(cancellationToken).ConfigureAwait(false))
            {
                message += "\nThe Avatar Engine is still running. To close it: oscova avatar stop";
            }

            await RenderResultAsync(settings, message, "stopped", cancellationToken).ConfigureAwait(false);
            return 0;
        }

        var host = await resolver.ResolveAsync(settings, requireToken: true, cancellationToken).ConfigureAwait(false);
        // Another program can use this port by now, so the saved login goes only to an Oscova that answered.
        if (host.HostUrl == silentHost) { throw Unreachable(host.HostUrl); }

        using var client = apiClient.Create(host);
        HttpResponseMessage response;
        try
        {
            response = await CliRender.StatusAsync(
                "Requesting host stop...", settings,
                () => client.PostAsync("api/host/shutdown", null, cancellationToken)).ConfigureAwait(false);
        }
        catch (HttpRequestException exception) when (
            exception.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.NameResolutionError)
        {
            throw Unreachable(host.HostUrl);
        }

        using var ownedResponse = response;
        if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            throw new CliExitException(3, "Only an admin CLI login can stop the host.");
        }

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new CliExitException(2, $"Your CLI login for {host.HostUrl} is no longer valid. Run 'oscova login --host {host.HostUrl}' again.");
        }

        response.EnsureSuccessStatusCode();
        await RenderResultAsync(settings, "Stop requested.", "requested", cancellationToken).ConfigureAwait(false);
        return 0;
    }

    private async Task<bool> StopLocalAsync(OscovaCommandSettings settings, string selectedHost, RuntimeDescriptor? local, CancellationToken ct)
    {
        // Shutdown ends Host-owned work before this waits for the lifecycle lease.
        if (local is not null) { await localControl.StopAsync(local, ct).ConfigureAwait(false); }

        using var lease = await LocalLifecycleLease.AcquireAsync(paths.RootDirectory, ct).ConfigureAwait(false);
        var remaining = await localControl.TryResolveLocalAsync(settings, ct, allowUnresponsive: true).ConfigureAwait(false);
        var descriptor = RuntimeDescriptorWriter.ReadOrNull();
        // A Host that had to be ended leaves its record, so only the record of another Host counts here.
        if (remaining is null && descriptor is not null && descriptor.Pid != local?.Pid && !CliHostUrlSelector.PortMatchesAny(selectedHost, descriptor.Urls))
        {
            throw new CliExitException(1, "The local Host uses a different port. Run 'oscova status' and select its address before stopping it.");
        }

        return await localControl.StopLocalServicesAsync(remaining, ct).ConfigureAwait(false) || local is not null;
    }

    private static CliExitException Unreachable(string hostUrl) => new(1, $"Could not reach the Oscova host at {hostUrl}. It may already be stopped.");

    private async Task<bool> IsAvatarEngineRunningAsync(CancellationToken ct)
    {
        try { return (await avatarEngine.GetStatusAsync(ct).ConfigureAwait(false)).Running; }
        // Oscova is stopped by now, so an Engine that cannot be checked does not turn that into a failure.
        catch (Exception exception) when (exception is Win32Exception or CliExitException) { return false; }
    }

    private static async Task RenderResultAsync(OscovaCommandSettings settings, string message, string state, CancellationToken ct)
    {
        if (settings.Json)
        {
            await CliOutput.WriteJsonAsync(new { state, message }, ct).ConfigureAwait(false);
        }
        else if (!settings.Quiet &&
            AnsiConsole.Profile.Capabilities.Interactive && AnsiConsole.Profile.Capabilities.Ansi)
        {
            AnsiConsole.Write(CliRender.Card("Host stop", new Text(message, CliTheme.Value), CliTheme.AccentDim));
        }
        else
        {
            CliOutput.Info(message, settings.Quiet);
        }
    }
}
