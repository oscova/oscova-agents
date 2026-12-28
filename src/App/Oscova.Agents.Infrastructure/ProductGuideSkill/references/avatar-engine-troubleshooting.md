# Troubleshooting

Start with the engine process, bridge URL, whether settings reached the running engine, or whether the engine can fetch the speech clip. Most issues occur in one of these places.

Saving writes the configuration. Applying sends a command to the running engine.

## Quick diagnosis

| Symptom | Most likely boundary | First check |
| --- | --- | --- |
| Release is unavailable | Website configuration or release publication | Check your connection to `oscova.ai`, then try again later. |
| Download keeps retrying | Connection interruption or temporary service failure | Leave the command open so it can resume, or press N during the countdown to cancel. |
| Release changed | Publication changed during a retry | Run `oscova avatar install` again. |
| SHA-256 verification fails | Downloaded bytes do not match the published release | Keep the installed files. Run the installation again and report repeated failures. |
| Disk-space check fails | Compressed or expanded files do not fit | Free space on the Avatar Engine destination volume, then retry. |
| Status says **Offline** | Engine process or bridge URL | Start the engine and click **Connect**. |
| Status says **Pairing required** | No usable saved credential | Click **Connect** and enter the code shown by the engine. |
| Status says **Access conflict** | Shared or Exclusive activation conflict | Restart the engine, then activate the intended client first. |
| Status says **Rate limited** | Repeated public pairing calls | Wait for the displayed retry period before selecting **Connect**. |
| Status says **Configuration issue** | Local key or settings storage | Fix `app_data` permissions, then pair with a new code. |
| Status says **Engine error** | Invalid or unexpected engine response | Keep the current engine running, click **Connect** once more, then collect both host and engine logs if it repeats. |
| Status says **Catalog issue** | Engine catalog routes | Check avatar and emotion list support in the engine. |
| **Apply to Live Avatar** is disabled | Unsaved draft or offline engine | Save settings, then refresh the engine. |
| Avatar speaks in browser but not engine | Output mode or `/tts/` reachability | Confirm admin output mode and engine access to Oscova URLs. |
| Message preview does nothing | Message endpoints or offline engine | Test `message/text` and `message/clear`. |
| Lips do not move | Volume or engine lip-sync input | Use a low nonzero speech volume. |

## Installation and download issues

| Installation state | What to do |
| --- | --- |
| Current release | The published archive matches the local content identity. There is nothing to download. |
| Changed content | A changed release can retain the same version label. Confirm `oscova avatar install` to replace it, or supply `--yes` unattended. |
| Incomplete installation or unknown version | Stop a running Engine before replacing it. An incomplete installation or unknown version can be repaired through the same command. |
| Availability check failed | An unavailable check after `oscova avatar start` leaves the Engine running. Retry the check later through installation. |
| Recovery directory reported | If interrupted replacement reports a recovery directory, preserve it. Do not delete the only complete Engine copy. |

| Download issue | Check or recovery |
| --- | --- |
| Online installation | `oscova avatar install` needs Windows and a working HTTPS connection to `oscova.ai`. No CLI login is required. |
| Release unavailable | Check access to `oscova.ai` and retry later. |
| Interrupted transfer | Leave the command open. Oscova keeps the bytes written, counts down five seconds, obtains a fresh temporary link and resumes. Retries have no attempt deadline. |
| Cancellation | Press N during the countdown or Ctrl+C at any time. Quiet, JSON, noninteractive and redirected runs use caller or process cancellation. The next `oscova avatar install` continues the download. |
| Release changed during reconnection | Start a new installation to get all metadata and bytes from one release. |
| Validation, permission or disk failure | The download stops. Follow the reported action before starting again. |
| SHA-256 or size mismatch | The installer rejects the download before extraction. Report repeated mismatches instead of bypassing the check. |
| Free space | Allow space for the compressed ZIP and expanded engine. Disk usage can change after the advisory check and extraction can still fail. |
| Temporary files | Blocked cleanup reports the exact temporary path. Closing the window or ending the process while the Engine unpacks can leave a `.engine-<id>` directory under `~/.oscova/avatar`. The next `oscova avatar install` or `oscova avatar uninstall` removes it. |
| Stopped download uses disk space | It stays in `~/.oscova/avatar/.download` until an installation finishes or you run `oscova avatar uninstall`, which also removes the Engine. To keep the Engine, delete only the `.download` folder while no installation is running. |
| Offline installation | Use a local ZIP, for example `oscova avatar install --source "C:\Downloads\avatar-engine.zip"`. The `--source` option rejects URLs. |

## Connection checks

1. Start the Avatar Engine binary.
2. Confirm **Bridge URL** in Avatar settings, usually `http://127.0.0.1:11318`.
3. Choose **Shared** or **Exclusive**, then click **Connect**.
4. Enter the six-digit engine code if Oscova requests pairing.
   The countdown must move while the dialog is open. If it reaches zero, close the dialog and select **Connect** for a fresh code.
5. Click **Save Settings** if the form has other unsaved changes.
6. Click **Apply to Live Avatar**.
7. If apply fails, check host logs and engine logs.

If the engine runs on another machine, confirm the Oscova host can reach that machine and port. Also confirm the engine machine can reach Oscova's `/tts/` URLs when avatar speech is used.

If you edit **Bridge URL**, the settings screen intentionally clears the previous live status and catalogs. Click **Connect** again before applying avatar or expression choices.

Oscova and Avatar Engine restarts normally reuse the saved pairing automatically. If the engine loses activation, Oscova activates again and reapplies saved runtime settings.

An Exclusive client cannot activate while Shared clients are already active. Restart the Avatar Engine and let the Exclusive client connect first. Shared clients cannot activate while an Exclusive client owns that run.

If Oscova reports a local configuration issue, first run `oscova avatar mcp status` and note its app-data path.

Confirm Oscova can read and write `avatar-bridge.key` and `settings/avatar-bridge-credentials.yaml` beneath that effective root. A newly consumed pairing code can replace corrupt local credential state.

To revoke every paired client:

1. Stop the Avatar Engine.
2. Delete `Saved/AvatarBridge/pairings.json` beside its saved configuration.
3. Restart the engine and pair each application again.

There is no reset button or endpoint.

## Save and apply issues

For [Avatar MCP](references/avatar-engine-mcp-server.md), `oscova avatar mcp status` checks the MCP process, not Engine connectivity. CLI Host and CLI Avatar MCP select the same `.oscova/app_data` root automatically.

If a directly started Host asks to pair again, compare its effective `OSCOVA_APP_DATA_DIR` with the path reported by MCP. Both need the same saved URL, encrypted credential, and matching installation key.

Restarting MCP does not normally require pairing again. MCP appearance changes are live only and may be replaced by a later web settings apply.

| Symptom | What to check |
| --- | --- |
| **Apply to Live Avatar** is disabled | Save the form first and confirm the engine is reachable. |
| Saving works but the engine does not change | Use the relevant **Apply** button. |
| A section-level apply fails | Check whether the engine is running and whether that section's values are valid. |
| **Reset to defaults** seems temporary | It changes only the draft until you save. |
| The next spoken reply reconnects unexpectedly | Saving invalidates the ready cache. |
| A saved avatar or emotion appears as unavailable | Refresh against the correct running engine or choose a value from the live list. |
| Expression apply fails with a zero **Blend Speed** | Increase it above zero. The engine requires a positive value even though the settings slider reaches zero. |
| A full apply fails partway through | Earlier settings may already have changed. Fix the reported setting and retry. The apply operation does not undo earlier commands. |

## Speech issues

| Symptom or task | What to check |
| --- | --- |
| Automatic chat read-aloud | The output mode must include the avatar and the current user must be the operator. |
| Queue failure | The synthesized clip needs an absolute URL under `/tts/`. |
| Remote engine | Check that it can download the Oscova `/tts/` URL. |
| Speech stops early | Try **Apply to Live Avatar** and queue a shorter test phrase. |
| Text without lip movement | Keep **Speech Volume** above `0%`. |
| Playback continues | Disable read-aloud or call the stop action to send `speech/stop`. |
| Browser and avatar play at different times | Oscova queues the avatar clip after browser playback starts. |
| Live Voice requests a different output | Include the browser in the destination so it can hear its own playback. |
| Wrong voice | Avatar speech and chat read-aloud use the saved voice. Save a compatible voice for the selected provider in Speech settings. |
| `avatar_speak` cannot synthesize | Check the operator's provider, model, credential and voice in Speech settings. Unlock stored credentials if needed. Oscova tries no other provider. |
| Local-only policy blocks synthesis | Choose a local provider endpoint. |
| MCP text speech reports a stopped host | Start Oscova Assistant. If login is required, run the reported `oscova login --host` command as the operator. |
| MCP host mismatch | Launch Assistant and Avatar MCP with the same `OSCOVA_APP_DATA_DIR`. |
| Success, cancellation or lost response | Success confirms queue acceptance. Check audible playback separately. Inspect the Engine before retrying a cancelled or lost response. |

## API issues

Use `/avatarbridge/...` for the direct engine API. Use `api/avatarbridge/...` only for Oscova's authenticated host proxy.

1. Pair through `identity`, `pairing/start` and `pairing/complete`. Send the returned bridge token as a bearer credential.
2. Call `POST /avatarbridge/activate` with `Shared` or `Exclusive` before command routes in each engine run.

| Symptom or operation | Check |
| --- | --- |
| `401 pairing_required` | Missing or invalid credential. |
| `409 activation_required` | The paired client must activate again. |
| `403 exclusive_access_denied`, `409 exclusive_unavailable` or `409 access_mode_conflict` | Access-mode conflict. |
| Presentation settings | Send font, color, box geometry, camera yaw and display duration together through `presentation/settings`. |
| Host proxy rejects `speech/queue` | Use an absolute `http` or `https` URL under `/tts/`. |
| HTTP success | Inspect JSON `success` and `description`. The body can report command validation or audio download failures. |
| Empty hair or outfit list | Get the exact avatar name from `avatar/list`. The engine returns only its configured options. Select them in Avatar settings and use **Save Settings** to restore them in later Engine sessions. |

## Visual issues

| Symptom | What to do |
| --- | --- |
| Avatar choices are empty | Start the engine and click **Refresh Avatars**. |
| Emotion choices are empty | Select or load an avatar, then click **Refresh Emotions**. |
| An avatar or emotion does not apply | Confirm the selected name exists in the engine list. |
| The window looks wrong | Reapply **Window** settings together. |
| Message text is off-screen | Use **Reset to defaults**, save, then apply the message box. |
| Message preview does nothing | Confirm the engine supports `message/text` and `message/clear`. |
| A setting applies live but returns after restart | You probably used a section-level **Apply** without **Save Settings**. |

## What to collect

Include these details when you report a bug.

- The bridge URL.
- The exact button or API call that failed.
- Whether **Apply to Live Avatar** succeeds.
- Host logs around `AvatarBridgeController` or `AvatarBridgeService`.
- Engine logs for the matching `/avatarbridge` request.
- Whether speech synthesis produced a `/tts/` URL.
- Whether the failing host response was an HTTP error or a JSON response with `Success = false`.
- Whether the current user is an admin.

## Related articles

- [Connect the Engine](references/avatar-engine-connecting.md)
- [Bridge Service](references/avatar-engine-bridge-service.md)
- [Avatar Settings](references/avatar-engine-settings.md)
- [Speech and Avatar Flow](references/avatar-engine-speech-flow.md)
