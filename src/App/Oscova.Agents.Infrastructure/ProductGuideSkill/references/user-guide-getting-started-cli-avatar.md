# Run the Avatar Engine from a terminal

Install the optional Oscova Avatar Engine on the Windows renderer computer.

## Install the Engine

Install and start the published release in a terminal.

```bash
oscova avatar install
oscova avatar start
```

The installer gets a temporary `oscova.ai` link without `oscova login`. It downloads from the release store and shows the percentage, speed and time left in an interactive terminal. It verifies the published byte count and SHA-256 before extraction.

| Situation | What to do |
| --- | --- |
| Connection drops | Oscova keeps the bytes already written, counts down five seconds, obtains a fresh link and resumes. Connection, timeout and service failures keep retrying while the command runs. |
| Stop a download | Press Ctrl+C at any time, press N during the countdown or close the window. The next `oscova avatar install` continues where the download stopped. A changed release downloads from the start. |
| No N prompt | Under `--quiet`, `--json`, `--no-interactive` or redirected input, use Ctrl+C or cancel from the calling process. |
| Offline installation | Use `oscova avatar install --source "C:\Downloads\avatar-engine.zip"`. `--source` requires a local file. The installer rejects an empty value, a missing file or a URL. |
| Validation, permission, release-change or disk error | The command stops. Resolve the reported problem before retrying. |

You can start, stop and restart Oscova during an installation. `oscova avatar start`, `oscova avatar uninstall`, `oscova update` and `oscova environment erase` refuse to run until it ends, and so does a second Engine installation.

Oscova compares existing and published content before downloading. A match skips the download. Changed, unknown or incomplete content requires confirmation.

Stop a running Engine first. Leave enough disk space for the old Engine, the ZIP and its replacement. A stopped download keeps its space until an installation finishes or you uninstall the Engine. Use `--yes` for unattended replacement. A verification or extraction failure preserves the installed Engine.

## Start or remove the Engine

`oscova avatar start` opens a `1280x720` window. The bridge listens on `0.0.0.0:11318` for a trusted LAN.

| Command or option | Effect |
| --- | --- |
| `--address 127.0.0.1` | Restrict the bridge to this computer. |
| `--port <PORT>` | Change the bridge port. |
| `oscova avatar status` | Read the stored release identity offline. For a local ZIP, the identity describes its content without assigning a release version. |
| `oscova avatar stop` | Stop the local Engine. |
| `oscova avatar uninstall` | Stop the Engine and remove it immediately, without a confirmation prompt. |

Startup makes one short availability check and reports an upgrade or unavailable check without blocking use. Pairing is separate. From another computer, enter the renderer's LAN address in Avatar settings. [Connect the Engine](references/avatar-engine-connecting.md)

## Connect a local MCP client

Avatar MCP runs independently on localhost without the Engine or web Host.

```text
oscova avatar mcp start
oscova avatar mcp status
oscova avatar mcp stop
```

| Setting | Effect |
| --- | --- |
| Client endpoint | Connect to `http://127.0.0.1:11319/mcp`. Use `start --port <PORT>` to change the port. |
| `start --avatar-url <URL>` | Save the downstream Avatar URL after successful startup. Other Avatar preferences stay in place. |

Stop and start a running service to change its options. Installations using the same app-data root share Avatar settings and pairing. A localhost listener can control a LAN Engine. `oscova avatar mcp stop` stops only MCP.

## Related articles

- [Avatar MCP server: pairing, 28 tools, confirmation limits and trust boundary](references/avatar-engine-mcp-server.md)
- [Command line](references/user-guide-getting-started-command-line.md)
