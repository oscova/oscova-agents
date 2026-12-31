# Install the command-line tool

Run the installer as a normal user, without an elevated terminal or `sudo`. On a Linux server where you sign in as `root`, run it as `root`.

## Check platform support

Use the terminal listed for your platform.

| System | Requirements |
| --- | --- |
| Windows | x64 only. Use PowerShell. |
| macOS | macOS 15 or newer. Use a native Intel x64 or Apple Silicon terminal. |
| Linux | x64 with glibc. |
| Linux without .NET | The installer can set up .NET 10 where `dnf` or `apt-get` offers it, such as on Fedora and Ubuntu. Otherwise, install it first with Microsoft's Linux instructions. |

Oscova does not support ARM Linux or musl Linux.

# Windows

```powershell
irm https://oscova.ai/install.ps1 | iex
```

# macOS

```bash
curl -fsSL https://oscova.ai/install.sh | bash
```

# Linux

```bash
curl -fsSL https://oscova.ai/install.sh | bash
```

***


1. The installer checks for a stable .NET SDK, version 10 or newer, and both of its runtimes. If any are missing, approve .NET setup in an interactive terminal. Only the system's own installer may request administrator approval.
2. It installs the newest stable `Oscova.Agents.App` from NuGet.org for your account. Accounts share the system SDK and install the tool separately.
3. It verifies `--version` and `--help`.
4. In an interactive terminal, the installer runs `oscova start --detach`, which asks the first-start questions. When it starts Oscova, open the printed address to complete setup. Oscova keeps running after you close the terminal. Non-interactive installation prints `oscova start` for you to run.

Rerunning verifies the installation and reports its version without replacing it. To change versions, follow [Update Oscova Agents](references/user-guide-getting-started-cli-update.md).

## Choose optional plugins

The first interactive start asks which optional plugins to install. On Windows, it first asks what the computer should run. You can change both later.

| Answer | What happens |
| --- | --- |
| **Oscova** | Oscova starts and prints its address. Add the Avatar Engine at any time with `oscova avatar install`. |
| **Oscova and the Avatar Engine** | Oscova starts and prints its address. The Engine then downloads in its own window. Closing that window stops only the download. Continue it later with `oscova avatar install`. |
| **Only the Avatar Engine** | The Engine is installed for an Oscova on another computer, without plugins or an Oscova server here. Open it with `oscova avatar start`. Running `oscova start`, `oscova update` or the installer again starts a server on this computer. |

macOS and Linux skip that question and direct you to run `oscova avatar install` on a Windows renderer computer.

Oscova then installs Agent Templates, Web, Browser and Microsoft MXC and lists the optional plugins with every box unchecked.

1. Move with the arrow keys, toggle with Space and continue with Enter. You can leave every box unchecked.
2. For each selected speech capability on Windows x64 or Linux x64, choose CPU (default) or NVIDIA CUDA. Recognition and synthesis can use different editions. Install the NVIDIA runtime prerequisites separately. On macOS, Oscova uses CPU without asking.

Foreground and detached startup ask the same questions. Unattended, quiet, JSON and redirected-input startup skip them and preserve installed editions and activation choices.

Cancelling at either question saves no choice, and the next `oscova start` asks again. You can install unchecked plugins later under **Settings** > **Plugins** > **Find plugins online**. Foundry Local is absent from this checklist because its native dependencies can conflict with other local runtimes.

## Install Oscova as a Chrome app

Chrome opens a separate app window with the usual sign-in, vault unlock and logout.

1. Run `oscova start` and open its localhost address in Chrome on the same computer.
2. When Chrome's install button appears in the address bar, select it and confirm.
3. Open the installed shortcut and keep the Oscova server running while you use the app.

HTTP localhost needs no certificate. Chrome requires a secure connection for installation on another device, so use HTTPS for a LAN address. [Network](references/user-guide-settings-and-admin-network.md)

Keep the address and port you used for installation. Chrome gives `localhost`, `127.0.0.1` and the Tailscale hostname separate installations and sign-in states. Install again if the address or port changes. After an Oscova update, reopen the app window once the server restarts.

## Recover an incomplete installation

To inspect the installer, save the PowerShell script or the Bash script, read it, then run `powershell -File .\install.ps1` or `bash ./install.sh` from its directory. The scripts accept consent only in an interactive terminal.

After declining SDK setup, cancelling administrator approval or encountering a setup failure:

1. Install the .NET SDK, version 10 or newer. A runtime alone cannot install a global tool. Microsoft's installation instructions
2. Rerun the installer or run `dotnet tool install --global Oscova.Agents.App`. For a partial installation, investigate the reported NuGet error before retrying.
3. On Linux or macOS, if a new terminal cannot find `oscova`, run `export PATH="$HOME/.dotnet/tools:$PATH"` and add it to your shell startup file. The installer adds it for bash on Linux and for zsh on macOS.
4. If you keep .NET in your own folder on Linux, set `DOTNET_ROOT` to that folder and put it before other .NET folders on `PATH`.

| Platform | Tool directory | SDK installer |
| --- | --- | --- |
| Windows | `%USERPROFILE%\.dotnet\tools` | WinGet, or a pinned official .NET 10 SDK installer with SHA-512 verification before execution. |
| macOS | `$HOME/.dotnet/tools` | Pinned official .NET 10 SDK installer with SHA-512 verification before execution. |
| Linux | `$HOME/.dotnet/tools` | Your system's own packages, through `dnf` or `apt-get`. |

Oscova and the SDK download have separate release schedules.

## Uninstall Oscova

Uninstalling removes the `oscova` command. Your data stays in `.oscova` under your user profile, and a later installation uses it again.

1. To remove your data and the Avatar Engine too, run `oscova environment erase` and go to step 4. It stops Oscova itself. [Erase local data](references/user-guide-getting-started-cli-environment.md)
2. Stop what runs on this computer.
   - **Oscova and Avatar MCP:** `oscova stop`. If `oscova` on this computer uses another server, run `oscova stop --host http://localhost:11317` with your own port, because the short command can stop that server.
   - **A device node:** `oscova node stop --host <SERVER_URL>`.
3. To remove only the Avatar Engine, run `oscova avatar uninstall`.
4. Uninstall the tool.

```bash
dotnet tool uninstall --global Oscova.Agents.App
```

If Windows reports `Access to the path ... is denied`, an `oscova` command is still running. Repeat step 2, leave any open `oscova` session and uninstall again.

## Related articles

- [First-time setup](references/user-guide-getting-started-first-time-setup.md)
- [Control the Oscova Host](references/user-guide-getting-started-cli-host.md)
- [Command line](references/user-guide-getting-started-command-line.md)
