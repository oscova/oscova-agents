using Oscova.Agents.Core.Cli;

namespace Oscova.Agents.App.Cli;

public sealed class CliHostResolver(CliConfigStore configStore, CliAuthFileStore authStore, StartCollisionChecker collisionChecker)
{
    public async Task<ResolvedHost> ResolveAsync(OscovaCommandSettings settings, bool requireToken, CancellationToken cancellationToken)
    {
        var config = configStore.Read();
        var auth = await authStore.ReadAsync(cancellationToken).ConfigureAwait(false);
        var explicitHost = GetTypedHost(settings);
        var host = await SelectHostAsync(settings, config, auth, collisionChecker, cancellationToken).ConfigureAwait(false);
        var entry = CliAuthFileStore.FindEntry(auth, host);

        if (requireToken && string.IsNullOrWhiteSpace(entry?.Token))
        {
            var liveHost = await TryResolveLiveAuthenticatedLocalHostAsync(explicitHost, config.Host, auth, cancellationToken).ConfigureAwait(false);
            if (liveHost is not null)
            {
                return liveHost;
            }

            throw new CliExitException(2, $"Run 'oscova login --host {host}' first.");
        }

        // The settings still name the old address when the selected one is where Oscova moved to.
        var correctsConfig = explicitHost is null && config.Host is not null && NormalizeHostUrl(config.Host) != host;
        if (requireToken && correctsConfig) { configStore.SetHost(host); }

        return new ResolvedHost(host, entry?.Token, entry, correctsConfig);
    }

    /// <summary>
    /// Selects the address every command uses. An old address on this computer gives way to the Oscova that runs here,
    /// unless the user typed it or another Oscova answers there.
    /// </summary>
    internal static async Task<string> SelectHostAsync(
        OscovaCommandSettings settings, CliConfigFile config, CliAuthFile? auth, StartCollisionChecker collisionChecker, CancellationToken cancellationToken)
    {
        var running = LocalHostControl.ReadRecordedHost();
        var runningHost = running is null ? CliHostUrlSelector.DefaultLocalHost : CliHostUrlSelector.SelectLocalHost(running.Urls);
        var host = NormalizeHostUrl(GetSelectedHost(settings, config, auth) ?? runningHost);
        if (running is null || GetTypedHost(settings) is not null ||
            !CliHostUrlSelector.IsLoopback(host) || CliHostUrlSelector.PortMatchesAny(host, running.Urls))
        {
            return host;
        }

        return await collisionChecker.AnswersAsync(host, strict: false, cancellationToken).ConfigureAwait(false) ? host : NormalizeHostUrl(runningHost);
    }

    /// <summary>Shares command, environment, configuration and saved-login target precedence across CLI surfaces.</summary>
    internal static string? GetSelectedHost(OscovaCommandSettings settings, CliConfigFile config, CliAuthFile? auth) =>
        GetTypedHost(settings) ?? config.Host ?? auth?.CurrentHost;

    private static string? GetTypedHost(OscovaCommandSettings settings) =>
        settings.Host ?? Environment.GetEnvironmentVariable("OSCOVA_HOST");

    private async Task<ResolvedHost?> TryResolveLiveAuthenticatedLocalHostAsync(
        string? explicitHost,
        string? configuredHost,
        CliAuthFile? auth,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(explicitHost) || !ShouldRepairConfiguredHost(configuredHost))
        {
            return null;
        }

        var descriptor = await collisionChecker.FindRunningHostAsync(cancellationToken).ConfigureAwait(false);
        if (descriptor is null)
        {
            return null;
        }

        var host = NormalizeHostUrl(CliHostUrlSelector.SelectLocalHost(descriptor.Urls));
        var entry = CliAuthFileStore.FindEntry(auth, host);
        if (string.IsNullOrWhiteSpace(entry?.Token))
        {
            return null;
        }

        configStore.SetHost(host);
        return new ResolvedHost(host, entry.Token, entry);
    }

    private static bool ShouldRepairConfiguredHost(string? configuredHost) =>
        string.IsNullOrWhiteSpace(configuredHost) || new Uri(NormalizeHostUrl(configuredHost)).IsLoopback;

    public static string NormalizeHostUrl(string host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return CliHostUrlSelector.DefaultLocalHost;
        }

        var trimmed = host.Trim().TrimEnd('/');
        if (!trimmed.Contains("://", StringComparison.Ordinal))
        {
            trimmed = "http://" + trimmed;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) || string.IsNullOrWhiteSpace(uri.Host))
        {
            throw new CliExitException(4, $"'{host}' is not a valid host URL.");
        }

        return uri.ToString().TrimEnd('/');
    }
}

/// <summary>The address and login a command uses. A login there also replaces an old address in the settings when <paramref name="CorrectsConfig"/> is set.</summary>
public sealed record ResolvedHost(string HostUrl, string? Token, CliAuthHostEntry? AuthEntry, bool CorrectsConfig = false);
