using System.Net;
using Oscova.Agents.App.Cli;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Oscova.Agents.App.Commands;

public sealed class RestartCommand(
    CliHostResolver resolver,
    HostApiClient apiClient,
    LocalHostControl localControl) : AsyncCommand<OscovaCommandSettings>
{
    public override async Task<int> ExecuteAsync(CommandContext context, OscovaCommandSettings settings, CancellationToken cancellationToken)
    {
        CliOutput.Configure(settings);

        var local = await localControl.TryResolveLocalAsync(settings, cancellationToken).ConfigureAwait(false);
        if (local is not null)
        {
            await CliRender.StatusAsync(
                "Requesting host restart...", settings,
                () => localControl.RestartAsync(local, cancellationToken)).ConfigureAwait(false);
            await RenderResultAsync(settings, cancellationToken).ConfigureAwait(false);
            return 0;
        }

        // Only a running host can ask for a login, so a stopped one is reported before any login is required.
        var host = await resolver.ResolveAsync(settings, requireToken: false, cancellationToken).ConfigureAwait(false);
        using var client = apiClient.Create(host);
        using var response = await CliRender.StatusAsync(
            "Requesting host restart...", settings,
            () => client.PostAsync("api/host/restart", null, cancellationToken)).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            throw new CliExitException(3, "Only an admin CLI login can restart the host.");
        }

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new CliExitException(2, host.Token is null
                ? $"Run 'oscova login --host {host.HostUrl}' first."
                : $"Your CLI login for {host.HostUrl} is no longer valid. Run 'oscova login --host {host.HostUrl}' again.");
        }

        await CliHttpErrors.EnsureSuccessAsync(response, "Restarting the host", cancellationToken).ConfigureAwait(false);
        await RenderResultAsync(settings, cancellationToken).ConfigureAwait(false);
        return 0;
    }

    private static async Task RenderResultAsync(OscovaCommandSettings settings, CancellationToken ct)
    {
        const string message = "Restart requested.";
        // Restart acceptance is requested data, even in quiet mode.
        if (settings.Json)
        {
            await CliOutput.WriteJsonAsync(new { state = "requested", message }, ct).ConfigureAwait(false);
        }
        else if (!settings.Quiet &&
            AnsiConsole.Profile.Capabilities.Interactive && AnsiConsole.Profile.Capabilities.Ansi)
        {
            AnsiConsole.Write(CliRender.Card("Host restart", new Text(message, CliTheme.Value), CliTheme.AccentDim));
        }
        else
        {
            CliOutput.Info(message, settings.Quiet);
        }
    }
}
