using Oscova.Agents.App.Cli;
using Spectre.Console.Cli;

namespace Oscova.Agents.App.Commands;

public sealed class WhoamiCommand(CliSurfaceInspector inspector) : AsyncCommand<OscovaCommandSettings>
{
    public override async Task<int> ExecuteAsync(CommandContext context, OscovaCommandSettings settings, CancellationToken cancellationToken)
    {
        CliOutput.Configure(settings);
        var report = await inspector.InspectAsync(settings, cancellationToken).ConfigureAwait(false);

        if (settings.Json)
        {
            await CliOutput.WriteJsonAsync(report, cancellationToken).ConfigureAwait(false);
            return 0;
        }

        CliRender.KeyValue("Identity",
        [
            ("CLI login", CliRender.State(FormatBearer(report), report.Bearer.LoggedIn)),
            ("Local control", CliRender.State(FormatLocalControl(report), report.LocalControlAvailable)),
            ("Browser", CliRender.Value("sign-in is separate; the website cookie never applies to this terminal"))
        ]);

        return 0;
    }

    private static string FormatBearer(CliSurfaceReport report) =>
        report.Bearer.HostUrl is null ? $"not logged in - run 'oscova login --host {report.TargetHostUrl}'" : report.Bearer.Describe();

    private static string FormatLocalControl(CliSurfaceReport report)
    {
        if (!report.LocalControlAvailable)
        {
            return report.HostRunning ? "not available for target host" : "no local host running";
        }

        return $"available (host pid {report.Pid} on this machine)";
    }
}
