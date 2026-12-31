# Update Oscova Agents

Oscova checks for application and Avatar Engine releases at startup and every six hours. Operators can update from the web UI or terminal.

## Choose a release

When a check finds a newer Oscova release, the operator receives a saved notification for the newest stable version it found. Mute settings govern live alerts.

Oscova also saves a notice when it detects changed published Avatar content, even without an installed Engine. Repeated checks of the same content do not send another notice.

| Command | Result |
| --- | --- |
| `update` | Stop the Host, install the most recent stable release with its plugin updates and restart the Host. If the running Oscova and its plugins are up to date, the Host keeps running. |
| `update --version <N>` | Install exactly version N, including an older version. If NuGet reports that version N does not exist, the Host keeps running. |
| `update status` | Show the most recent update state and retained recovery paths. |

GitHub lists release history. Packages come from NuGet, so an unavailable GitHub page cannot block updates. GitHub Releases

## Update from the web UI

1. Select **Check for updates**, **Update available** or **Update check unavailable** in the operator navigation rail. The dialog shows progress until completion. **Refresh** rechecks both sources independently, even if one lookup fails.
2. Review the available release and the plugin table. **Read release notes** opens that release. **All release notes** and the **Release notes** link in Help open the complete history.
3. Finish important work, confirm you control startup and select **Update and restart**.

The table lists eligible plugin updates, even when Oscova is up to date. It excludes previews. Oscova attempts every listed update and continues if one fails. A plugins-only update keeps the application version.

## Follow the restart

The dialog runs `oscova update --version <VERSION>` in a console on the Host computer. You can run it there yourself.

1. The updater stops the Host and Avatar MCP, preserves the Avatar Engine, updates the global tool and starts the target version in the background.
2. On first start, Oscova saves and verifies an encrypted recovery checkpoint, then updates the environment and plugins.
3. The console shows progress, reports a healthy Host and closes. To restart MCP, run `oscova avatar mcp start`.

| What you see | What to do |
| --- | --- |
| No desktop terminal, for example over SSH | The update runs in the background. Run `oscova update status` for progress. |
| Console closed or Ctrl+C pressed | Neither action by itself stops a running Host or cancels package replacement. The updater stops the Host before replacing the package. If Oscova did not restart, wait until the `oscova` command works again and run `oscova start` to resume the update. |
| Host still running two minutes after confirmation | The console did not start. The page reloads and reports that Oscova was unchanged. Check the update window on the Host computer, then retry. |
| Download taking several minutes | After five minutes, the browser shows a longer-wait notice and keeps checking. Keep the console open until Oscova runs again. |
| Browser disconnected or login expired | Sign in again or run `oscova update status` to see the outcome. An unresolved operation blocks a second update. |

Oscova shows the result in the operator's unlocked session or on the next visit after sign-in and vault unlock. It lists updated and disabled plugins, plus any plugin kept at its installed version because an update failed. That entry includes the reason.

Select **See what's new** for the installed release or **Close** to dismiss the result. When the result lists a disabled plugin, select **Open Plugins** to open the Plugins page. Upgrades do not add optional plugins you never installed.

## Update the Avatar Engine

Select **Avatar Engine** in the update dialog to compare the local installation with the server's published content. Only the harness computer changes.

| Installation | Action |
| --- | --- |
| Windows harness started through `oscova` | Confirm **Install Avatar** for an absent Engine or **Update Avatar** when its content differs. The online installer uses the current published archive regardless of the harness version. Matching content needs no download. |
| Managed Engine running | Oscova stops it and restarts it at its previous address and port. |
| Engine stopped or installed for the first time | It stays stopped. |
| Standalone web Host or non-Windows harness | The dialog gives instructions for installing the Engine. |

The result reports verification or launch failures and gives recovery information. [Connecting the Avatar Engine](references/avatar-engine-connecting.md)

## Update from a terminal

Automatic updates require a standard global installation with the default file-backed database. Other installations show terminal instructions.

1. Finish active work.
2. Run `oscova update`, or replace the package manually and start it yourself.

```bash
dotnet tool update Oscova.Agents.App --global --version <VERSION> --source https://api.nuget.org/v3/index.json
```

First start runs the same checkpoint and checks for newer compatible plugin releases, including third-party packages. The next successful start records the application version and reports the change once.

| During startup after an update | Result |
| --- | --- |
| In-app update or manual package replacement | After `dotnet tool update`, startup compares the installed application version with the saved version. A detected change runs the same plugin update process as an in-app update. |
| Eligible NuGet plugin | The installed package must support this platform and have a readable recorded version. If a newer compatible stable release exists, Oscova tries the newest one once, including during unattended startup. The update runs without a separate prompt and preserves the plugin's enabled state on success. |
| Installed plugin remains incompatible | Oscova disables it before loading and preserves its files, settings and data. Install a compatible release and enable it to use it again. |

Updates never request a data reset or erase. Uninstalling Oscova preserves the shared .NET SDK.

The update console shows each step and waits after a failure when it accepts input. `--no-interactive`, `--json`, `--quiet` and `--no-color` apply only during preparation, before the console takes over.

## Recover from a failed update

If the environment has not changed, Oscova keeps the current version. Sign in for the reason and **Retry**.

If `oscova update` stops with `Unrecognized command or argument '--format'`, an older .NET comes first on `PATH`. Put the folder with .NET 10 or newer before it and run the update again.

After a failure that changed the environment, the updater reports the failed phase, previous version and paths for the checkpoint, recovery key and log. An interactive console stays open and offers to restore the previous version. An unattended run prints the recovery command and exits.

1. Use any terminal on the Host computer to run the command below.
2. Confirm the restore. Recovery downloads the previous version from NuGet, so the computer needs network access.
3. The previous version restores the checkpoint at the original data path, reinstalls the recorded plugin versions and starts.

```bash
oscova update --version <PREVIOUS_VERSION>
```

`oscova update status` shows the same recovery paths. The operation's `recovery.txt` gives commands for its data root, including the `dotnet tool update --allow-downgrade` fallback when `oscova` cannot run. Installing an older version after a completed update keeps the current data.

## Related articles

- [Manage the Oscova environment](references/user-guide-getting-started-cli-environment.md)
- [Command line](references/user-guide-getting-started-command-line.md)
