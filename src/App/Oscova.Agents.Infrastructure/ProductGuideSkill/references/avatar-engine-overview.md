# Avatar Engine

The Oscova Avatar Engine renders a visible, speaking avatar in a separate program. Oscova Agents calls its HTTP API to select a character, change expressions, queue speech, show text or adjust the rendered window.



An HTTP API is a set of addresses another program can call. The Avatar Engine provides the `/avatarbridge` API. Oscova Agents calls it through its host-side bridge service.

## Mental model

Oscova and the Avatar Engine run as separate programs. The host bridge connects them.

| Component | Responsibility |
| --- | --- |
| Oscova Agents | Stores settings, provides the Blazor settings screen, synthesizes speech and decides when to speak an assistant reply. |
| Avatar Engine | Renders the avatar, plays queued clips, drives lip sync, shows message-panel text and applies live visual settings. |
| Host bridge service | Connects the two programs. It keeps one protected pairing credential and reconnects after either program restarts. |

The default local bridge URL is `http://127.0.0.1:11318`. Use that when both programs run on the same machine. Use a reachable LAN URL only when the engine is intentionally running on another computer.

> **Important:**
> Saving avatar settings does not start the engine or change the live engine. The running engine changes only when Oscova applies settings or sends a live command.

## What the engine controls

The engine controls what you see and hear:

- The selected avatar model.
- The hair and outfit choices available through the engine API for each avatar.
- The current emotion and transition speed.
- The rendered window, background, graphics preset, and selected presentation layout.
- The message panel used for subtitles, captions, previews, or announcements.
- Speech playback, clip queueing, volume, and lip sync.

Oscova Agents is responsible for configuration, speech synthesis, chat timing, and access control. The host stores avatar settings, applies them to the live engine on demand, and exposes internal `api/avatarbridge` routes for the Blazor settings screen.

## Setup path

Connect and pair the running engine, then choose and apply its appearance:

1. Start the Avatar Engine binary and leave it running.
2. Open **Settings** > **Avatar** in Oscova.
3. Confirm **Bridge URL** is `http://127.0.0.1:11318`, or enter the reachable engine address.
4. Choose **Shared** or **Exclusive**, then click **Connect**.
5. Enter the six-digit code shown by the Avatar Engine when prompted.
6. Choose an avatar, expression, window, subtitle and side layouts, audio, and voice configuration.
7. Click **Save Settings**.
8. Click **Apply to Live Avatar** to push the saved snapshot to the running engine.
9. Use **Send Preview** to confirm the message panel works without audio.

One apply sends the saved resolution, graphics preset, background color, both presentation layouts and selected mode. It also sends speech volume, selected avatar and selected emotion.

Pairing survives ordinary restarts. After an Avatar Engine restart, Oscova activates the saved client again and reapplies the saved runtime settings before reporting that it is ready.

## How speech reaches the avatar

A clip combines a complete synthesized audio file with its matching text. The engine receives each clip through `POST /avatarbridge/speech/queue`, downloads it from its URL and plays the queue in order.

Chat read-aloud and Live Voice synthesize sentence-sized clips so the avatar can speak before the full answer is complete.

| Output | Timing |
| --- | --- |
| Browser and avatar | The browser starts each clip first. Oscova then queues the same clip to the avatar to keep playback aligned. |
| Avatar only | Oscova queues clips directly and estimates completion from the synthesized audio duration. |

The `avatar__speak` tool also uses the queue path: it synthesizes the requested text, builds an absolute `/tts/` URL, and sends that URL to the engine.

> **Note:**
> A `/tts/` URL is a temporary audio URL served by the Oscova host. If the Avatar Engine is on another machine, that machine must be able to reach the Oscova host URL it receives.

## Message panel

Use the panel for any of these messages:

- Speech text while the avatar talks.
- A caption or accessibility note without audio.
- A persistent announcement when display duration is set to `0`.
- Preview text from Avatar settings.
- A temporary message with its own duration through the direct `message/display` API.

Use `message/text` to show text without audio and `message/clear` to hide it. A queued speech clip with non-empty `Message` text replaces the panel text while that clip plays.

Pairing uses the same message panel to show its six-digit code and a brief confirmation. It keeps the panel's configured appearance and position.

## Security and ownership

Only admins can use Avatar settings and host proxy routes. This restricts control of the shared runtime to the operator. Regular users can chat, and their assistant speech plays only in their browser.

Avatar settings are shared system settings. Changing the bridge URL, selected avatar, message box, camera, or volume changes the shared avatar runtime configuration for the application.

Speech uses the operator's selected provider and voice from Speech settings.

## Where to go next

- [Connect the Engine](references/avatar-engine-connecting.md) explains the first setup path.
- [Avatar Settings](references/avatar-engine-settings.md) documents every visible setting.
- [Bridge Service](references/avatar-engine-bridge-service.md) explains the host-side proxy and readiness behavior.
- [Engine HTTP API](references/avatar-engine-http-api.md) lists the engine endpoints and JSON shapes.
