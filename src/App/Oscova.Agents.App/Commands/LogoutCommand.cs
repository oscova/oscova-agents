using Oscova.Agents.App.Cli;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Oscova.Agents.App.Commands;

public sealed class LogoutCommand(CliHostResolver resolver, HostApiClient apiClient, CliConfigStore configStore, CliAuthFileStore authStore) : AsyncCommand<OscovaCommandSettings>
{
    public override async Task<int> ExecuteAsync(CommandContext context, OscovaCommandSettings settings, CancellationToken cancellationToken)
    {
        CliOutput.Configure(settings);
        var host = await resolver.ResolveAsync(settings, requireToken: false, cancellationToken).ConfigureAwait(false);
        var loggedOutHost = host.AuthEntry is null ? null : host.HostUrl;
        if (loggedOutHost is null)
        {
            // Oscova moved to another port, so the login of the old address ended there and is only removed here.
            var auth = await authStore.ReadAsync(cancellationToken).ConfigureAwait(false);
            var saved = CliHostResolver.GetSelectedHost(settings, configStore.Read(), auth);
            loggedOutHost = saved is null ? null : CliAuthFileStore.FindEntry(auth, CliHostResolver.NormalizeHostUrl(saved))?.Host;
        }
        else if (!string.IsNullOrWhiteSpace(host.Token))
        {
            using var client = apiClient.Create(host);
            try
            {
                using var response = await CliRender.StatusAsync(
                    "Revoking CLI login...", settings,
                    () => client.PostAsync("api/auth/cli/revoke", null, cancellationToken)).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    throw new CliExitException(1, $"The host returned {(int)response.StatusCode} while revoking this CLI login. Local auth was not removed.");
                }
            }
            catch (Exception exception) when (exception is HttpRequestException or CliExitException { ExitCode: 2 })
            {
                // A stopped host has ended the login already, and a rejected login only needs removing here.
            }
        }

        var message = "Logged out.";
        if (loggedOutHost is not null)
        {
            await authStore.RemoveAsync(loggedOutHost, cancellationToken).ConfigureAwait(false);
            message = $"Logged out of {loggedOutHost}.";

            // Another saved login can take over, so the user sees where the next command goes.
            var next = await resolver.ResolveAsync(new OscovaCommandSettings(), requireToken: false, cancellationToken).ConfigureAwait(false);
            if (next.AuthEntry is not null)
            {
                message += $" Commands now use {next.HostUrl}, saved login {next.AuthEntry.IdentityUserName}.";
            }
        }

        // Requested JSON results remain available when informational output is quiet.
        if (settings.Json)
        {
            await CliOutput.WriteJsonAsync(new { success = true, message }, cancellationToken).ConfigureAwait(false);
        }
        else if (!settings.Quiet &&
            AnsiConsole.Profile.Capabilities.Interactive && AnsiConsole.Profile.Capabilities.Ansi)
        {
            AnsiConsole.Write(CliRender.Card("CLI login", new Text(message, CliTheme.Value), CliTheme.AccentDim));
        }
        else
        {
            CliOutput.Info(message, settings.Quiet);
        }

        return 0;
    }
}
