using Oscova.Agents.Core.Cli;
using Oscova.Agents.Core.Utils;
using Spectre.Console;

namespace Oscova.Agents.App.Cli;

/// <summary>Names what the first interactive start on a computer leads to.</summary>
public enum FirstStartChoice { NotAsked, Oscova, OscovaAndAvatar, AvatarOnly }

/// <summary>Asks once what a new computer runs, before any Oscova process starts.</summary>
public sealed class FirstStartSetup(AvatarEngineManager avatarEngine, CliPaths paths)
{
    /// <summary>Tells whether this terminal can answer setup questions.</summary>
    public static bool CanAsk(OscovaCommandSettings settings) =>
        !settings.NoInteractive &&
        !settings.Quiet &&
        !settings.Json &&
        !Console.IsInputRedirected &&
        AnsiConsole.Profile.Capabilities.Interactive;

    /// <summary>Returns the choice for this computer. After an Avatar-only choice the Engine is installed and Oscova must not start.</summary>
    public async Task<FirstStartChoice> AskAsync(OscovaCommandSettings settings, CancellationToken cancellationToken)
    {
        if (Directory.Exists(paths.AvatarEngineDirectory))
        {
            if (!(await avatarEngine.GetStatusAsync(cancellationToken).ConfigureAwait(false)).Installed)
            {
                CliOutput.Info("Avatar Engine installation is incomplete. Repair it with 'oscova avatar install'.");
            }

            return FirstStartChoice.NotAsked;
        }

        if (File.Exists(paths.AvatarOnboardingMarkerFilePath)) { return FirstStartChoice.NotAsked; }

        if (!OperatingSystem.IsWindows())
        {
            CliRender.AvatarPlatformNotice();
            RememberAnswer();
            return FirstStartChoice.NotAsked;
        }

        // Only one window asks. Another one that starts Oscova meanwhile is told to finish or cancel here.
        FirstStartChoice answer;
        using (var startup = LocalLifecycleLease.TryAcquire(paths.RootDirectory))
        {
            if (startup is null || !avatarEngine.TryRemoveInterruptedInstallations()) { return FirstStartChoice.NotAsked; }

            var size = await CliRender.StatusAsync("Checking the Avatar Engine download...", settings,
                () => ReadDownloadSizeAsync(cancellationToken)).ConfigureAwait(false);
            CliRender.AvatarInstallNotice();
            var prompt = new SelectionPrompt<FirstStartChoice>
            {
                Title = "[bold]What should run on this computer?[/]\nYou can change this later. The Avatar Engine can be added or removed at any time.",
                Converter = choice => choice switch
                {
                    FirstStartChoice.OscovaAndAvatar => $"Oscova and the Avatar Engine ({(size is null ? string.Empty : $"{size} download, ")}Oscova opens first)",
                    FirstStartChoice.AvatarOnly => $"Only the Avatar Engine{(size is null ? string.Empty : $" ({size} download)")}, for an Oscova on another computer",
                    _ => "Oscova"
                }
            };
            prompt.AddChoices(FirstStartChoice.Oscova, FirstStartChoice.OscovaAndAvatar, FirstStartChoice.AvatarOnly);
            answer = await prompt.ShowAsync(AnsiConsole.Console, cancellationToken).ConfigureAwait(false);
        }

        if (answer == FirstStartChoice.AvatarOnly)
        {
            const string addOscova = "To use Oscova on this computer too: oscova start";
            CliOutput.Info(addOscova);
            await CliRender.RunAvatarInstallAsync(
                (progress, token) => avatarEngine.InstallAsync(null, token, progress), settings, cancellationToken).ConfigureAwait(false);
            CliRender.AvatarInstalled(settings);
            CliOutput.Info(addOscova);
        }

        return answer;
    }

    /// <summary>Finishes the choice once Oscova is open, so cancelling an earlier step leaves it unanswered.</summary>
    public void Complete(FirstStartChoice choice)
    {
        if (choice == FirstStartChoice.Oscova)
        {
            RememberAnswer();
            CliOutput.Info("Add the Avatar Engine later: oscova avatar install");
        }
        else if (choice == FirstStartChoice.OscovaAndAvatar)
        {
            DetachedProcessLauncher.OpenWindow("avatar install");
            CliOutput.Info("The Avatar Engine is downloading in its own window. You can close that window and continue later: oscova avatar install");
        }
    }

    // The question still works offline, without the size.
    private async Task<string?> ReadDownloadSizeAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            return ByteSize.Format((await avatarEngine.GetPublishedAsync(timeout.Token).ConfigureAwait(false)).SizeBytes);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested) { return null; }
    }

    private void RememberAnswer()
    {
        CliFileSecurity.EnsurePrivateDirectory(paths.AvatarDirectory);
        File.WriteAllText(paths.AvatarOnboardingMarkerFilePath, string.Empty);
    }
}
