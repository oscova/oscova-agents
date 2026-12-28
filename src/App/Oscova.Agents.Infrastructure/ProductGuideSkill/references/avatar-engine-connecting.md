# Connect the Engine

Oscova Agents reaches the Avatar Engine through its HTTP bridge. The default address, `http://127.0.0.1:11318`, means "this same machine, port 11318".

Use a local bridge URL for an engine on the same computer, or its LAN address for an engine on another computer. This URL tells Oscova how to reach the running program.

## Before you begin

Check the renderer, account and network before connecting.

- The Avatar Engine binary running on the machine that will render the avatar.
- An Oscova account with the `Admin` role.
- Speech synthesis configured if the avatar will speak.
- A bridge URL that the Oscova host can reach.
- For remote engines, network access from the engine machine back to Oscova's `/tts/` URLs.

> **Note:**
> If Oscova and the engine are on the same PC, `127.0.0.1` is correct. If they are on different PCs, `127.0.0.1` points at the wrong machine from at least one side.

## Install and start the engine

On the Windows computer that will render the avatar, install and start the engine through Oscova:

```text
oscova avatar install
oscova avatar start
```

On a new computer that only renders, the [website install command](references/user-guide-getting-started-cli-install.md) also installs the engine. Choose **Only the Avatar Engine** when it asks what the computer should run.

The installer downloads and verifies the server's current release regardless of the harness version. You do not need `oscova login`. For offline installation, use `oscova avatar install --source "C:\Downloads\avatar-engine.zip"`. For progress, retries, cancellation and disk-space checks, see the [Command Line installation reference](references/user-guide-getting-started-cli-avatar.md).

The Engine runs in a separate Windows window. Two monitors or a dedicated Windows renderer PC are recommended when using it fullscreen. Installation leaves it stopped so you can finish Oscova onboarding before starting it.

`oscova avatar start` opens a restored `1280x720` window and listens on `0.0.0.0:11318` for trusted LAN access. From another computer, connect to the renderer's real LAN IP.

| Option | Effect |
| --- | --- |
| `--address 127.0.0.1` | Local access only. |
| `--port <PORT>` | Use a different port. |

The operator receives Avatar release notifications even if the harness computer has no local Engine. To install or update from the app:

1. Select the notice or **Avatar Engine** in the application update dialog.
2. Review the current publication and confirm **Install Avatar** or **Update Avatar**. Closing the dialog leaves the operation running. Reopen it to see progress or the result.
3. On a Windows harness launched through `oscova`, an update stops a running managed Engine and restarts it at its previous binding. A stopped or freshly installed Engine stays stopped. If installation succeeds but restart fails, follow the displayed local-start guidance.

These actions affect the harness computer only. Install or update a separate Windows renderer on that computer.

For a CLI upgrade, stop the Engine with `oscova avatar stop`, then run `oscova avatar install` and confirm replacement.

Current content is not downloaded again. Use `--yes` for unattended replacement.

An installation without a release record is shown as unknown and can be replaced after confirmation. Failed download verification or extraction preserves the existing Engine.

Each `oscova avatar start` launches the installed Engine before a brief update check. A failed check does not stop the Engine. Use `oscova avatar status` for local status without a network check.

Ordinary Oscova updates preserve Engine files and saved pairing. Complete `oscova environment erase` removes them and requires pairing again after reinstallation.

For an engine installed by Oscova on the same Windows computer:

1. Open **Settings** > **Avatar**.
2. Keep **Bridge URL** on an `http` loopback address such as `http://127.0.0.1:11318`.
3. Select **Start Avatar Engine** beside **Connect**.
4. Wait for the Avatar Engine window to finish opening.
5. Choose an access mode and select **Connect**.
6. Enter the six-digit code shown in the Avatar Engine window.

The start button appears only when the exact managed executable exists and the configured engine is not reachable. It uses the port from the current draft **Bridge URL** and listens on `0.0.0.0`, so other devices on your network can reach it.

For a separately started or remote engine:

1. Start the Avatar Engine with `oscova avatar start`, or start the binary through an equivalent supported deployment.
2. Leave it running while you configure Oscova.
3. Open **Settings** > **Avatar** in Oscova.
4. Confirm **Bridge URL** points at the running engine.
5. Choose an access mode and select **Connect**.
6. Enter the six-digit code shown in the Avatar Engine window.



If the engine is on another machine, use that machine's reachable HTTP address. The Avatar Engine must be able to fetch `/tts/` audio URLs from the Oscova host for speech queue playback.

Pairing is required only once for an Oscova installation. Oscova protects the returned credential locally and reuses it when Oscova or the Avatar Engine restarts.

The pairing dialog keeps the access mode selected on the Settings page and shows the code's remaining lifetime. Select **Pair** once after entering the six digits.

If the code expires or the dialog reports a terminal error, close it and select **Connect** for a fresh code. Oscova does not retry an old code automatically.

| Access mode | Who can activate |
| --- | --- |
| **Shared** | Other paired clients can activate during the same engine run. |
| **Exclusive** | Blocks other clients until the engine restarts. If a Shared client already activated, restart the engine and let the Exclusive client activate first. |

## Understand the status badge

For another assistant, start the independent [Avatar MCP server](references/avatar-engine-mcp-server.md). It shares this screen's saved URL and pairing when both applications use the same app-data directory. Pair through either interface once. MCP restores access internally before protected actions without requiring repeated connect calls.

The Avatar settings screen checks the saved connection silently when it loads and when catalogs refresh. Only **Connect** starts pairing:

| Badge | Meaning |
| --- | --- |
| **Not checked** | The bridge URL has not been verified yet, or you edited it after the last check. |
| **Checking** | Oscova is connecting and loading live choices. |
| **Connected** | The health check passed and live lists were loaded. |
| **Offline** | Oscova could not reach the bridge URL. |
| **Pairing required** | This Oscova installation needs the engine's six-digit code. |
| **Access conflict** | The requested mode conflicts with clients already active in this engine run. |
| **Rate limited** | The public pairing service rejected repeated requests temporarily. |
| **Configuration issue** | The connection preferences are invalid or Oscova could not save the connection settings or protected credential. |
| **Engine error** | The engine answered with an invalid or unexpected response. It is not an offline or local-start condition. |
| **Catalog issue** | The engine answered, but avatar or emotion lists could not be loaded. |



Editing **Bridge URL** resets the status to not checked and clears live choices until the next connection check.

## Save before applying

Choose an action according to which values you want to keep or send.

| Action | Values affected |
| --- | --- |
| **Save Settings** | Stores the form values in Oscova. |
| **Apply to Live Avatar** | Connects to the saved bridge URL and sends the saved visual and audio settings to the running engine. |
| Section-level **Apply** | Sends only that section's current draft values to the live engine. |

Opening Avatar settings, selecting **Connect**, or refreshing live choices also runs saved-settings synchronization when needed. These actions can restore the saved appearance and audio configuration. Other unsaved fields are not applied by that synchronization.

> **Important:**
> **Apply to Live Avatar** is disabled while there are unsaved changes or while the engine is offline. Save first, then refresh/apply.

You can prepare and save settings while the Engine is offline. Only a live connection can apply them. A successful save does not confirm an engine change.

## Apply live sections

Use a section button to see its changes immediately.

| Button | What changes |
| --- | --- |
| **Apply Avatar** | Loads the selected avatar. |
| **Apply Expression** | Sends the selected emotion and blend speed. |
| **Apply Window** | Sends resolution, fullscreen, graphics preset, and background color. |
| **Apply Presentation** | Sends Auto, Subtitle, or Side mode and both layouts, including camera yaw and message appearance. |
| **Apply Audio** | Sends speech volume. |

**Send Preview** shows message text without audio. **Clear** hides the preview panel. **Shutdown Avatar** asks for confirmation before requesting engine shutdown.

**Shutdown Avatar** stops the engine connected at the current Bridge URL through HTTP. The CLI command `oscova avatar stop` closes an engine started with `oscova avatar start` on this computer. It also closes one started from Settings when Oscova itself was started with `oscova start`.

Section-level apply buttons require a reachable engine. **Apply Avatar** also requires that the selected avatar is present in the live avatar list. **Apply Expression** requires that the selected emotion is present in the live emotion list.

## Confirm the connection

A successful **Apply to Live Avatar** confirms that Oscova connected and sent the saved settings. If it fails, check:

- Is the engine process running?
- Can Oscova reach the bridge URL?
- Does the firewall allow the port?
- Has another client claimed the engine?

For speech, also confirm the reverse direction: the Avatar Engine must be able to download the absolute `/tts/` URL Oscova sends. A local engine usually can. A remote engine may need Oscova to be served on a LAN-visible host name or IP address.

## Remote engine checklist

Connect to the renderer using an address both machines can reach:

1. Start the engine on the remote machine.
2. Find that machine's LAN IP address or DNS name.
3. Enter a bridge URL such as `http://192.168.1.25:11318`.
4. Allow the engine port through the remote machine's firewall.
5. Make sure the remote engine can reach the Oscova host URL used in queued `/tts/` clips.
6. Avoid **Shutdown Avatar** unless you intend to shut down that remote engine.

## Related articles

- [Avatar Settings](references/avatar-engine-settings.md)
- [Bridge Service](references/avatar-engine-bridge-service.md)
- [Troubleshooting](references/avatar-engine-troubleshooting.md)
