using System.ComponentModel;
using System.Diagnostics;
using Oscova.Agents.App.Cli;
using Oscova.Agents.Core.Cli;
using Oscova.Agents.Host;
using Oscova.Agents.Host.Hosting;
using Spectre.Console;
using Spectre.Console.Cli;
using Oscova.Agents.Core.Backup;
using Oscova.Agents.Infrastructure.Backup;
using Oscova.Agents.Infrastructure.Utils;
using Oscova.Agents.Infrastructure.Updates;

namespace Oscova.Agents.App.Commands;

public sealed class StartCommand(
    StartCollisionChecker collisionChecker,
    DetachedHostLauncher launcher,
    RemoteHostStartPrompt remoteHostPrompt,
    OriginalCommandLineArgs originalArgs,
    AvatarEngineManager avatarEngineManager,
    ApplicationToolInstallation toolInstallation,
    FirstStartSetup firstStart,
    CliPaths paths) : AsyncCommand<StartCommand.Settings>
{
    public sealed class Settings : OscovaCommandSettings
    {
        [CommandOption("--detach")]
        [Description("Show startup progress, then leave the ready host running in the background.")]
        public bool Detach { get; init; }

        [CommandOption("--port <PORT>")]
        [Description("TCP port to bind when starting locally. Defaults to the configured port.")]
        public int? Port { get; init; }

        [CommandOption("--host-bind <HOST>")]
        [Description("Network interface to bind when starting locally.")]
        public string? HostBind { get; init; }

        [CommandOption("--wait-for-pid <PID>")]
        [Description("Wait for an existing host process to exit before starting.")]
        public int? WaitForPid { get; init; }

        [CommandOption("--startup-pipe <NAME>", IsHidden = true)]
        [Description("Connect to the terminal that owns this detached startup.")]
        public string? StartupPipe { get; init; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        CliOutput.Configure(settings);
        // Restarts and updates repeat the recorded arguments, so only a port someone typed is refused.
        if (settings is { Port: < 1 or > 65535, WaitForPid: null, StartupPipe: null })
        {
            throw new CliExitException(4, "Port must be between 1 and 65535.");
        }

        using var pipe = settings.StartupPipe is null ? null : await CliStartupPipe.ConnectChildAsync(settings.StartupPipe, cancellationToken).ConfigureAwait(false);
        // A non-interactive child needs no answers from its terminal, so closing that terminal leaves it starting.
        using var startupCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, pipe?.Interactive == true ? pipe.ParentDisconnected : CancellationToken.None);
        cancellationToken = startupCancellation.Token;
        // A replacement claims startup while its predecessor still runs, so a stop typed during a restart waits for it.
        // A detached start leaves the claim to the process it launches.
        using var lifecycleLease = settings.WaitForPid is null || settings.Detach
            ? null
            : await LocalLifecycleLease.AcquireAsync(paths.RootDirectory, cancellationToken).ConfigureAwait(false);
        if (settings.WaitForPid is int waitForPid)
        {
            await WaitForProcessExitAsync(waitForPid, cancellationToken).ConfigureAwait(false);
        }

        var runningHost = await collisionChecker.FindRunningHostAsync(cancellationToken).ConfigureAwait(false);
        if (runningHost is not null)
        {
            await RenderRuntimeAsync(runningHost, settings, alreadyRunning: true, cancellationToken).ConfigureAwait(false);
            return 0;
        }

        if (remoteHostPrompt.ShouldUseRemote(settings) && !RemoteHostStartPrompt.ConfirmStartLocal(settings))
        {
            CliOutput.Info("Using configured remote host.", settings.Quiet);
            return 0;
        }

        // Nothing has started yet, so a computer that only renders the avatar never runs a server.
        var firstStartChoice = FirstStartSetup.CanAsk(settings)
            ? await firstStart.AskAsync(settings, cancellationToken).ConfigureAwait(false)
            : FirstStartChoice.NotAsked;
        if (firstStartChoice == FirstStartChoice.AvatarOnly) { return 0; }

        try
        {
            if (!settings.Detach)
            {
                await RunAsync(settings, pipe, firstStartChoice, lifecycleLease, cancellationToken).ConfigureAwait(false);
                return 0;
            }

            var startupMessages = new List<string>();
            var descriptor = await launcher.LaunchAsync(settings, cancellationToken, startupMessages.Add).ConfigureAwait(false);
            await RenderRuntimeAsync(descriptor, settings, alreadyRunning: false, cancellationToken, startupMessages).ConfigureAwait(false);
        }
        catch (Exception exception) when (pipe is null && exception is not OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            // Another window can win the start, so a failed one shows the Oscova that runs by now.
            if (await collisionChecker.FindRunningHostAsync(cancellationToken).ConfigureAwait(false) is not { } running) { throw; }

            await RenderRuntimeAsync(running, settings, alreadyRunning: true, cancellationToken).ConfigureAwait(false);
            return 0;
        }

        firstStart.Complete(firstStartChoice);
        return 0;
    }

    /// <summary>Runs Oscova in this process until it stops.</summary>
    private async Task RunAsync(
        Settings settings, CliStartupPipe? pipe, FirstStartChoice firstStartChoice, FileStream? lifecycleLease, CancellationToken cancellationToken)
    {
        var pendingOperation = EnvironmentRestoreBootstrapper.ReadPendingOperationOrNull();
        var restartArgs = pendingOperation is { Mode: EnvironmentOperationMode.Reset, ResetRestartArguments: not null }
            ? pendingOperation.ResetRestartArguments.ToArray()
            : originalArgs.Args;
        var toolIdentity = await toolInstallation.TryResolveCurrentAsync(restartArgs, cancellationToken).ConfigureAwait(false);

        var showActivity = !settings.Json && !settings.Quiet && !settings.NoInteractive &&
            AnsiConsole.Profile.Capabilities.Interactive &&
            AnsiConsole.Profile.Capabilities.Ansi;
        CliActivity BeginStartupActivity() => new(showActivity, "Starting Oscova...");
        var activity = BeginStartupActivity();
        try
        {
            var options = new WebHostRunOptions
            {
                BindingOverride = settings.Port is null && string.IsNullOrWhiteSpace(settings.HostBind)
                    ? null
                    : new NetworkBindingOverride(settings.HostBind, settings.Port),
                ContentRootPath = AppContext.BaseDirectory,
                WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot"),
                OriginalCommandLineArgs = restartArgs,
                ToolInstallation = toolIdentity,
                AvatarEngineOperations = avatarEngineManager,
                LifecycleLease = lifecycleLease,
                StartupCancellationToken = cancellationToken,
                StartupVersionChanged = message =>
                {
                    if (pipe is not null)
                    {
                        pipe.SendAsync(new(StartupMessageKind.Version, message), cancellationToken).GetAwaiter().GetResult();
                        return;
                    }

                    activity.StopAsync().GetAwaiter().GetResult();
                    if (!settings.Json) { CliOutput.Info(message, settings.Quiet); }

                    activity = BeginStartupActivity();
                },
                StartConsole = toolIdentity is null
                    ? null
                    : async (targetVersion, token) =>
                    {
                        // The update runs from a copy of the current version, so it survives replacing the tool store.
                        var updater = ApplicationToolInstallation.PrepareUpdaterCopy(
                            toolIdentity.GlobalToolsPath, toolIdentity.PackageVersion, toolIdentity.UpdatesDirectory);
                        return await DetachedProcessLauncher.LaunchInConsoleAsync(
                            toolIdentity.DotnetPath,
                            [updater, "update", "--version", targetVersion],
                            toolIdentity.WorkingDirectory,
                            ApplicationUpdateFiles.PrepareConsoleLog(),
                            token).ConfigureAwait(false);
                    },
                StartupComponentInstallation = async install =>
                {
                    if (pipe is not null)
                    {
                        await pipe.SendAsync(new(StartupMessageKind.ComponentsBegin), cancellationToken).ConfigureAwait(false);
                        await install(progress => pipe.SendAsync(new(StartupMessageKind.Component, Component: progress), cancellationToken).GetAwaiter().GetResult()).ConfigureAwait(false);
                        await pipe.SendAsync(new(StartupMessageKind.ComponentsEnd), cancellationToken).ConfigureAwait(false);
                        return;
                    }

                    await activity.StopAsync().ConfigureAwait(false);
                    await CliComponentProgress.RunAsync(install, settings).ConfigureAwait(false);
                    activity = BeginStartupActivity();
                },
                StartupPluginSelection = (pipe?.Interactive ?? FirstStartSetup.CanAsk(settings))
                    ? async (offered, token) =>
                    {
                        await activity.StopAsync().ConfigureAwait(false);
                        var selected = pipe is not null
                            ? await pipe.RequestPluginSelectionAsync(offered, token).ConfigureAwait(false)
                            : await CliStartupPlugins.SelectAsync(AnsiConsole.Console, offered, token).ConfigureAwait(false);
                        activity = BeginStartupActivity();
                        return selected;
                    }
                : null,
                StartupNotice = message =>
                {
                    if (pipe is not null) { pipe.SendAsync(new(StartupMessageKind.Notice, message), cancellationToken).GetAwaiter().GetResult(); }
                    else if (!settings.Json)
                    {
                        activity.StopAsync().GetAwaiter().GetResult();
                        CliOutput.Info(message, settings.Quiet);
                        activity = BeginStartupActivity();
                    }
                },
                StartupPluginResults = reasons =>
                {
                    if (reasons.Count == 0) { return; }

                    var text = string.Join(Environment.NewLine, reasons.Select(item => $"{item.Key}: {item.Value}")) + Environment.NewLine + "Plugin files and settings have been kept.";
                    if (pipe is not null) { pipe.SendAsync(new(StartupMessageKind.PluginResults, text), cancellationToken).GetAwaiter().GetResult(); }
                    else if (!settings.Json)
                    {
                        activity.StopAsync().GetAwaiter().GetResult();
                        var table = new Table().AddColumn("Disabled plugin").AddColumn("Reason");
                        foreach (var item in reasons) { table.AddRow(Markup.Escape(item.Key), Markup.Escape(item.Value)); }

                        AnsiConsole.Write(new Panel(table).Header("Plugin files and settings kept"));
                        activity = BeginStartupActivity();
                    }
                },
                StartupComponentsReady = pipe is null ? null : token => pipe.SendAsync(new(StartupMessageKind.Prepared), token),
                StartupReady = (urls, stop) =>
                {
                    if (pipe is not null)
                    {
                        pipe.ReleaseWhenReadyAsync(cancellationToken).GetAwaiter().GetResult();
                        return;
                    }

                    // Nobody can press a key in the replacement that a restart starts without a window.
                    if (settings.WaitForPid is null) { StopOnCtrlC(stop); }

                    if (settings.Json) { return; }

                    // The Host callback is synchronous, join only the released display.
                    activity.StopAsync().GetAwaiter().GetResult();
                    RenderRuntime(Environment.ProcessId, urls, settings, alreadyRunning: false);
                    firstStart.Complete(firstStartChoice);
                }
            };
            var restarting = await WebHostStartup.RunAsync(originalArgs.Args, options).ConfigureAwait(false);
            if (pipe is null && settings.WaitForPid is null && !settings.Json)
            {
                // Marked text in an old Windows console holds output back, and an update waits for this process to end.
                await Task.Run(() => CliOutput.Info(restarting ? "Oscova is restarting in the background." : "Oscova has stopped.", settings.Quiet), CancellationToken.None)
                    .WaitAsync(TimeSpan.FromSeconds(2), CancellationToken.None).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
        catch (Exception exception) when (pipe is not null || exception is DatabaseStartupException)
        {
            var message = CliExceptionRenderer.FormatStartupFailure(exception);
            if (pipe is not null)
            {
                try
                {
                    await pipe.SendAsync(new(StartupMessageKind.Failed, message), CancellationToken.None)
                        .WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
                }
                catch (Exception) { /* A disconnected parent already owns child cleanup. */ }
            }

            if (exception is DatabaseStartupException) { throw new CliExitException(1, message); }

            throw;
        }
        finally
        {
            await activity.StopAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Reads Ctrl+C as a key in the Windows console that runs Oscova. As a signal it also reaches cmd.exe, which runs
    /// the installed oscova.cmd and then holds the prompt back with "Terminate batch job (Y/N)?".
    /// </summary>
    private static void StopOnCtrlC(Action stop)
    {
        // A prompt that started Oscova in the background already reads the keys of its window, and keeps them.
        if (!OperatingSystem.IsWindows() || Console.IsInputRedirected || Console.TreatControlCAsInput) { return; }

        _ = Task.Factory.StartNew(() =>
        {
            Console.TreatControlCAsInput = true;

            // Reading on takes repeated presses too, which would otherwise end up on the next command line.
            while (true)
            {
                if (Console.ReadKey(intercept: true).KeyChar == '\x03') { stop(); }
            }
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    private static async Task RenderRuntimeAsync(RuntimeDescriptor descriptor, Settings settings, bool alreadyRunning, CancellationToken cancellationToken, IReadOnlyList<string>? startupMessages = null)
    {
        if (settings.Json)
        {
            await CliOutput.WriteJsonAsync(
                new RuntimeDescriptorOutput(descriptor.Pid, descriptor.Urls, descriptor.StartedAtUtc, startupMessages ?? []),
                cancellationToken).ConfigureAwait(false);
            return;
        }

        RenderRuntime(descriptor.Pid, descriptor.Urls, settings, alreadyRunning);
    }

    /// <summary>Shows the running address, and says so when this command did not start it.</summary>
    private static void RenderRuntime(int pid, IReadOnlyList<string> urls, Settings settings, bool alreadyRunning)
    {
        // A wildcard bind such as 0.0.0.0 is not an address a browser can open.
        var url = CliHostUrlSelector.SelectLocalHost(urls);
        var message = $"Oscova is {(alreadyRunning ? "already " : string.Empty)}running at {url} (pid {pid}).";
        var showCard = !settings.Quiet && !settings.NoInteractive &&
            AnsiConsole.Profile.Capabilities.Interactive &&
            AnsiConsole.Profile.Capabilities.Ansi;
        if (showCard)
        {
            CliRender.KeyValue(alreadyRunning ? "Oscova is already running" : "Oscova is ready",
            [
                ("Address", url),
                ("Process", pid.ToString()),
                ("Environment", PathUtil.AppDataPath),
                ("Next", "Open this address to continue setup or sign in."),
                ("Next time", "oscova start")
            ]);
        }
        else
        {
            CliOutput.Info(message, settings.Quiet);
            CliOutput.Info($"Environment: {PathUtil.AppDataPath}. Open this address to continue setup or sign in.", settings.Quiet);
        }
    }

    private sealed record RuntimeDescriptorOutput(int Pid, string[] Urls, DateTimeOffset StartedAtUtc, IReadOnlyList<string> StartupMessages);

    private static async Task WaitForProcessExitAsync(int processId, CancellationToken cancellationToken)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            while (!process.HasExited)
            {
                await Task.Delay(250, cancellationToken).ConfigureAwait(false);
                process.Refresh();
            }
        }
        catch (ArgumentException)
        {
        }
    }
}
