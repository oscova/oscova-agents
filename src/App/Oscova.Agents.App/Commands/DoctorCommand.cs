using System.Reflection;
using Oscova.Agents.App.Cli;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Oscova.Agents.App.Commands;

/// <summary>
/// One diagnostic line: what was checked, how it went, and what to do about it.
/// </summary>
public sealed record CliDiagnostic(string Check, string State, string Detail, string? Remedy = null)
{
    public const string Pass = "pass";
    public const string Warn = "warn";
    public const string Fail = "fail";
    public const string Info = "info";
}

/// <summary>
/// Runs read-only diagnostics on the CLI, its host connection, and its credentials.
/// Reporting a broken environment is a successful run, so failed checks still exit 0.
/// </summary>
public sealed class DoctorCommand(CliSurfaceInspector inspector, HostApiClient apiClient, CliPaths paths)
    : AsyncCommand<OscovaCommandSettings>
{
    public override async Task<int> ExecuteAsync(CommandContext context, OscovaCommandSettings settings, CancellationToken cancellationToken)
    {
        CliOutput.Configure(settings);
        var report = await inspector.InspectAsync(settings, cancellationToken).ConfigureAwait(false);
        var hostVersion = await VersionCommand.ReadHostVersionAsync(apiClient, report.TargetHostUrl, cancellationToken).ConfigureAwait(false);
        // An Oscova that is starting already needs no second start.
        var startCommand = report.Busy ? null : "oscova start";

        var checks = new List<CliDiagnostic>
        {
            new("CLI version", CliDiagnostic.Info, Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "dev"),
            new("Target host", CliDiagnostic.Info, report.TargetHostUrl),
            // A successful remote version read proves reachability without local ownership.
            report.HostRunning || hostVersion is not null
                ? new CliDiagnostic("Host reachable", CliDiagnostic.Pass, "the host is running")
                : new CliDiagnostic("Host reachable", CliDiagnostic.Fail, report.Busy ? LocalHostControl.BusyState : "no host answered", startCommand),
            hostVersion is null
                ? new CliDiagnostic("Host version", CliDiagnostic.Fail, "could not be read", startCommand)
                : new CliDiagnostic("Host version", CliDiagnostic.Pass, $"{hostVersion.Version} (framework {hostVersion.FrameworkVersion})"),
            LocalControlCheck(report),
            LoginCheck(report),
            new("Config file", CliDiagnostic.Info, paths.ConfigFilePath)
        };

        if (settings.Json)
        {
            await CliOutput.WriteJsonAsync(checks, cancellationToken).ConfigureAwait(false);
            return 0;
        }

        var table = CliRender.Table("Check", "State", "Detail");
        foreach (var check in checks)
        {
            var detail = check.Remedy is null ? check.Detail : $"{check.Detail} - run '{check.Remedy}'";
            table.AddRow(
                CliRender.Identifier(check.Check),
                new Text(check.State, StateStyle(check.State)),
                CliRender.Value(detail));
        }

        CliRender.Separator($"Diagnostics ({checks.Count})");
        AnsiConsole.Write(table);
        return 0;
    }

    // A saved login passes only when the host accepted it just now.
    private static CliDiagnostic LoginCheck(CliSurfaceReport report) => report.Bearer switch
    {
        { Accepted: true } => new CliDiagnostic("Logged in", CliDiagnostic.Pass, report.Bearer.Describe()),
        { Accepted: false } => new CliDiagnostic("Logged in", CliDiagnostic.Fail, "expired", $"oscova login --host {report.TargetHostUrl}"),
        { LoggedIn: true } => new CliDiagnostic("Logged in", CliDiagnostic.Info, report.Bearer.Describe()),
        _ => new CliDiagnostic("Logged in", CliDiagnostic.Fail, "no CLI login for this host", $"oscova login --host {report.TargetHostUrl}")
    };

    private static CliDiagnostic LocalControlCheck(CliSurfaceReport report)
    {
        if (report.LocalControlAvailable)
        {
            return new CliDiagnostic("Local control token", CliDiagnostic.Pass, "available for lifecycle commands");
        }

        return report.TargetIsLoopback
            ? new CliDiagnostic("Local control token", CliDiagnostic.Warn, "not available; lifecycle commands use the CLI login instead")
            : new CliDiagnostic("Local control token", CliDiagnostic.Info, "not applicable for a remote host");
    }

    private static Style StateStyle(string state) => state switch
    {
        CliDiagnostic.Pass => new Style(CliTheme.Success),
        CliDiagnostic.Warn => new Style(CliTheme.Warning),
        CliDiagnostic.Fail => new Style(CliTheme.Danger),
        _ => CliTheme.Label
    };
}
