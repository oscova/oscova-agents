using Microsoft.AspNetCore.Connections;
using Oscova.Agents.Core.Backup;
using Oscova.Agents.Core.Cli;
using Oscova.Agents.Host.Hosting;
using Oscova.Agents.Infrastructure.Backup;
using Oscova.Agents.Infrastructure.Utils;
using Spectre.Console.Cli;

namespace Oscova.Agents.App.Cli;

public sealed class CliExitException(int exitCode, string message) : Exception(message)
{
    public int ExitCode { get; } = exitCode;
}

/// <summary>Reports that someone stopped a setup step on purpose.</summary>
public sealed class SetupCancelledException(string message = "No choice was saved. Run 'oscova start' to choose again.") : OperationCanceledException(message);

public static class CliExceptionRenderer
{
    /// <summary>Formats safe startup details for both the foreground terminal and detached startup pipe.</summary>
    public static string FormatStartupFailure(Exception exception)
    {
        // Another window owns the startup, so there are no logs to point at.
        if (exception is LifecycleBusyException) { return exception.Message; }

        var diagnosis = exception is DatabaseStartupException
            ? exception.Message
            : FindPortConflict(exception) ?? "Oscova startup failed.";
        var message = $"{diagnosis}\nDetails: {PathUtil.SystemLogsPath}";
        if (exception is not DatabaseStartupException) { return message; }

        try
        {
            // Only an interrupted activation has retained data that environment recovery can restore.
            var pending = EnvironmentRestoreBootstrapper.ReadPendingOperationOrNull();
            if (pending is { Phase: EnvironmentRestorePhase.AwaitingHealth })
            {
                message += $"\n{EnvironmentRestoreBootstrapper.BuildRecoveryRequiredMessage(pending.Mode, pending.Phase)}";
            }
        }
        catch (Exception) { /* An unreadable recovery journal must not hide the database diagnosis. */ }

        return message;
    }

    // Kestrel wraps a port conflict in an IOException that names the address, so the advice only adds what to do.
    private static string? FindPortConflict(Exception exception)
    {
        for (var current = exception; current.InnerException is { } inner; current = inner)
        {
            if (inner is AddressInUseException)
            {
                return $"{current.Message}\nAnother program uses this port. Close it, or start Oscova on another port: oscova start --port 11330";
            }
        }

        return null;
    }

    public static int Render(Exception exception)
    {
        // Direct commands share the same HTTP exit contract as HostCommandBase.
        if (exception is HttpRequestException { StatusCode: { } status })
        {
            exception = new CliExitException(CliHttpErrors.MapExitCode(status), $"The host answered HTTP {(int)status}.");
        }

        // The option parser names a .NET number type, so say what the option expects instead.
        if (exception is CommandRuntimeException { InnerException: ArgumentException })
        {
            exception = new CliExitException(4, exception.Message
                .Replace(" to Nullable`1.", " to a whole number.", StringComparison.Ordinal)
                .Replace(" to Int32.", " to a whole number.", StringComparison.Ordinal));
        }

        if (exception is CliExitException cliExit)
        {
            CliRender.Failure(cliExit.Message, HintFor(cliExit));
            return cliExit.ExitCode;
        }

        // Stopping setup is a choice, so it is not shown as an error.
        if (exception is SetupCancelledException)
        {
            CliOutput.Info(exception.Message);
            return 1;
        }

        CliRender.Failure(FindPortConflict(exception) ?? exception.Message);
        return 1;
    }

    private static string? HintFor(CliExitException exception) => exception.ExitCode switch
    {
        // A sentence that already names the login command needs no second one.
        2 when exception.Message.Contains("oscova login", StringComparison.Ordinal) => null,
        2 => "Run 'oscova login' to sign this CLI in to the host.",
        3 => "Your account does not have permission for this operation.",
        4 => "Run 'oscova <command> --help' for usage.",
        _ => null
    };
}
