# Avatar Settings

Use Avatar settings to connect Oscova Agents to the separate Avatar Engine and choose which settings to apply while it runs.

Oscova saves the settings locally. When you apply them, the Blazor web host sends HTTP commands to the separate engine process.

Only the operator can open this screen because its commands control the shared avatar runtime. The settings apply to the whole system.

## Save and apply behavior

Changes start in the on-screen draft.

| Action | Result |
| --- | --- |
| Edit a field | Changes only the draft. |
| **Save Settings** | Writes the draft to Oscova's shared avatar settings. Saving marks the runtime as not ready. The next speech sequence or **Apply to Live Avatar** reconnects and reapplies the saved snapshot. |
| **Apply to Live Avatar** | Available when the engine is reachable and you have no unsaved changes. |
| **Reset to defaults** | Replaces the draft with default values without saving. |

Section-level **Apply** buttons send current draft values to the live engine immediately. They do not replace **Save Settings** when you want the values kept for later sessions.

> **Important:**
> A section-level **Apply** can change the live engine with unsaved draft values. Save afterward if you want those values to survive a restart or the next runtime sync.

A full apply sends the saved settings in order:

1. Resolution, graphics preset and background color.
2. Speech volume.
3. Selected avatar, optional hair and optional outfit.
4. Both presentation layouts and their selected mode.
5. Selected emotion.

## Connection

**Bridge URL** is the engine address. The default is `http://127.0.0.1:11318`. A blank saved value falls back to the default.

**Access mode** controls who may activate during one Avatar Engine run. Shared permits other paired clients. Exclusive blocks them until the engine restarts. An Exclusive request cannot displace clients that already activated in Shared mode.

**Connect** saves only **Bridge URL** and **Access mode**, leaving other unsaved Avatar fields unchanged. It then checks the saved pairing.

If pairing is required, Oscova asks for the six-digit code shown in the Avatar Engine window. The dialog displays the saved mode without editing it and counts down to the code's expiry. An expired code requires a fresh **Connect**.



Connecting, opening this screen, and refreshing live choices also synchronize the saved settings when needed. They can therefore change the running engine even if you have not selected **Apply to Live Avatar**. Unsaved visual fields remain draft values.

On Windows, **Start Avatar Engine** appears beside **Connect** only when Oscova finds the exact managed executable at `~/.oscova/avatar/engine/OscovaAvatarEngine.exe` and the configured engine is offline. Pairing, access conflicts, rate limits, and local configuration errors do not offer another local start.

The operator can install the server's current Engine from its release notification or **Avatar Engine** in the application update dialog. After installation completes, this screen refreshes local installation availability.

A harness launched through `oscova` tracks local starts so an Avatar update can restart a previously running Engine. Saved connection and appearance settings remain available. Updating affects this computer only, even when **Bridge URL** points at another renderer. See [Connect the Engine](references/avatar-engine-connecting.md) for installation and update steps.

Local start accepts only an `http` Bridge URL whose host is `localhost` or `127.0.0.1`. Oscova uses the URL's effective port and binds the local Engine to `0.0.0.0` for trusted LAN access. The client Bridge URL remains a reachable address such as `http://127.0.0.1:11318` on the same computer.

After **Start Avatar Engine** succeeds, wait for the Avatar Engine window to finish opening, then select **Connect**. Oscova does not poll startup readiness. The start button stays hidden until a connection check reports that the engine is still offline, which then permits a retry.

> **Note:**
> `oscova avatar start` listens on all interfaces by default. Connect through the renderer's real LAN address. For access from the renderer alone, use `oscova avatar start --address 127.0.0.1`.

Use **Apply to Live Avatar** after starting or restarting the engine. The apply pass connects, applies window, graphics, background, message, camera, audio, avatar, and emotion settings, then reloads the avatar and emotion lists.

Check the status badge after a live refresh.

| Status | Meaning |
| --- | --- |
| **Connected** | The bridge health check and catalog load succeeded. |
| **Offline** | The bridge URL could not be reached. |
| **Pairing required** | **Connect** must complete the six-digit pairing flow. |
| **Access conflict** | The requested Shared or Exclusive mode is unavailable for this engine run. |
| **Rate limited** | You must wait before selecting **Connect** again. |
| **Configuration issue** | The connection preferences are invalid or Oscova could not save the settings or protected credential. |
| **Engine error** | The engine returned an invalid or unexpected response. Starting another local engine will not fix it. |
| **Catalog issue** | Health succeeded but avatar or emotion choices failed to load. |
| **Not checked** | The bridge URL has changed or has not been refreshed. |

Ordinary Oscova and Avatar Engine restarts do not require pairing again. Oscova reactivates the saved client after an engine restart and reapplies the complete saved settings snapshot.

## Avatar and expression

**Refresh Avatars** calls the running engine for available avatar names. **Apply Appearance** is disabled until a non-empty avatar is selected.

**Refresh Emotions** calls the running engine for available emotion names. **Apply Expression** is disabled until a non-empty emotion is selected. **Blend Speed** ranges from `0` through `5` in the UI and is sent with the selected emotion.

Spoken chat replies use these emotion cue settings:

| Setting | Range | Default |
| --- | --- | --- |
| **Cue Blend-In Seconds** | `0.1` through `2` | `0.5` |
| **Cue Restore After Seconds** | `1` through `10` | `3` |

Use **Save Settings** to keep them. **Apply Expression** does not send them to the engine. **Blend Speed** controls the return to the selected emotion.

Choose a blend speed greater than zero. Although the slider reaches zero, the engine rejects zero when applying an expression.

Avatar and emotion names are case-sensitive at the engine boundary.

After selecting an avatar, choose its **Hair** and **Outfit** from the live Engine lists. The lists show display names, while Oscova saves the Engine's exact IDs. Outfits contain the complete garment combinations curated for that avatar.

An empty choice sends no hair or outfit override. An Engine option named `default` is a real choice.

**Apply Appearance** previews the draft by selecting the avatar, then hair, then outfit. **Save Settings** stores those choices for later Engine sessions. Changing the avatar clears the draft hair and outfit choices. Saving by itself does not immediately preview the change.



A saved avatar, hair, outfit or emotion can be missing from the running Engine catalog. It stays visible as unverified or unavailable until you replace it. **Apply Appearance** requires a live selected avatar and reports a rejected hair or outfit choice without hiding the avatar.

A rejected saved hair or outfit choice is logged during background synchronization without blocking avatar speech.

Older saved top-clothing fields are ignored and removed the next time you save settings. Choose an outfit from the live list when you want Oscova to restore it after an Engine restart.

## Window and camera

| Control | Available values |
| --- | --- |
| **Resolution** | Presets from `1280x720` through `5120x2160`. |
| **Graphics Preset** | `Low`, `Medium`, `High`, `Epic` and `Cinematic` correspond to engine levels `0` through `4`. |

**Ray Tracing** is independent of the graphics preset. It defaults to Off and requires compatible hardware, drivers, and rendering configuration.

Turning it on makes supported ray-traced effects available and can reduce performance. It does not automatically enable Lumen or add ray-traced effects that the Avatar Engine project has not configured.

**Fullscreen**, **Ray Tracing**, and **Background Color** are applied with the same **Apply Window** action.

**Camera Yaw** is shown as `-45` to `45` degrees in Oscova. The engine receives the mapped yaw value from `-5.0` through `5.0`.

Default window settings are `1280x720`, windowed mode, graphics preset `Medium`, ray tracing Off, and RGB background `134,134,134`. CLI and Settings launches request a restored window with a title bar, initially positioned at `100,100`.

## Message panel

The message panel can show speech text, captions, or a preview without audio.

Each **Subtitle** and **Side** layout has its own font size (`8` through `120`), color, opacity, camera yaw and message rectangle.

1. Select **Edit layout** for an aspect-correct preview at the selected Avatar screen resolution.
2. Drag the box, resize it from any corner or enter exact **Left**, **Top**, **Width** and **Height** percentages. **Left** and **Top** measure from the corresponding screen edges. Keep the entire box on screen. The editor requires at least `1%` for width and height.
3. Select **Save** to update the preset in the page draft.

| Control | Effect |
| --- | --- |
| **Test Layout** | Applies the preset temporarily and shows the preview message for the configured duration, then restores Auto, Subtitle or Side. |
| **End Test** | Clears the message and restores the selected mode immediately. |
| **Apply Presentation** | Sends both layouts and the selected mode to the running engine. |
| **Save Settings** | Saves the layouts and mode for later sessions. |
| **Display Duration** | Seconds. `0` disables ordinary message display. |
| **Send Preview** | Calls `message/text`. |
| **Clear** | Calls `message/clear`. |

| Starting layout | Yaw | Left | Top | Width | Height |
| --- | --- | --- | --- | --- | --- |
| Subtitle | `0` | `25%` | `75%` | `50%` | `20%` |
| Side | `-23` degrees | `6.5%` | `25%` | `41.5%` | `45%` |

Both layouts use font size `32` and white text at full opacity. They share the display duration (default `5` seconds). Check avatar framing at your supported window sizes because the engine does not measure containment.

The settings UI displays box values as percentages, but the engine receives fractions. For example, `25%` is sent as `0.25`.

## Audio and shutdown

Avatar speech uses the operator's selected provider, model, endpoint, credential, and voice from **Speech** settings. This applies to built-in `avatar__speak` and MCP `avatar_speak`. Save voice changes in Speech settings to use them on the next request.

**Speech Volume** ranges from `0%` through `100%`. At zero volume, the engine may stop driving lip sync. For very quiet speech with visible mouth movement, use a low nonzero value.

**Cached speech files** shows how many speech downloads the connected Engine holds across all clients. Select **Refresh** for a current count or **Clear files…** to remove the downloads.

Oscova displays the numbers deleted and unsuccessful, then checks how many remain. Let queued speech finish first if you want to hear it.

**Shutdown Avatar** asks for confirmation, then sends a shutdown request to the engine at the current bridge URL. This can affect an engine running on another machine if the bridge URL points there.

The Settings start action and the `oscova avatar` CLI lifecycle are separate. A UI-started engine is not recorded by `oscova avatar status` and is not stopped by `oscova avatar stop`.

After connecting, use **Shutdown Avatar**. If the engine never becomes reachable, close its window.

The Audio section keeps **Speech Volume** available independently of synthesis plugins. Install and configure a synthesis provider in Speech settings before requesting avatar speech.

## Default values

| Setting | Default |
| --- | --- |
| Bridge URL | `http://127.0.0.1:11318` |
| Access mode | Shared |
| Emotion blend speed | `1.0` |
| Cue blend-in | `0.5` seconds |
| Cue restore after | `3` seconds |
| Background color | RGB `134,134,134` |
| Resolution | `1280x720`, windowed |
| Graphics preset | `Medium` (`1`) |
| Ray tracing | Off |
| Subtitle | Yaw `0`, font size `32`, white RGBA, Left `25%`, Top `75%`, width `50%`, height `20%` |
| Side | Yaw `-23` degrees, font size `32`, white RGBA, Left `6.5%`, Top `25%`, width `41.5%`, height `45%` |
| Message display duration | `5` seconds |
| Presentation mode | Subtitle |
| Speech volume | `100%` |

## Related articles

- [Connect the Engine](references/avatar-engine-connecting.md)
- [Bridge Service](references/avatar-engine-bridge-service.md)
- [Speech and Avatar Flow](references/avatar-engine-speech-flow.md)
