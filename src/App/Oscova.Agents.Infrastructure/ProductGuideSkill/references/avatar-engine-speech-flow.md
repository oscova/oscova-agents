# Speech and Avatar Flow

Oscova synthesizes speech from generated text and queues the audio for the Avatar Engine. During playback the engine shows message-panel text and animates lip sync.

Text-to-speech (TTS) converts written text into spoken audio.

## Output modes

Admins choose the playback destination.

| Output mode | Playback |
| --- | --- |
| **Browser only** | Plays in the web browser. |
| **Browser and avatar** | Plays in the browser and queues the same clips to the avatar. |
| **Avatar only** | Queues speech to the avatar without browser audio. |

Non-admin users resolve to browser-only output even when the saved admin setting includes the avatar.

## Queue model

Use the queue to play audio clips in order.

| Route | Effect |
| --- | --- |
| `speech/queue` | Accepts an absolute audio URL and its matching message text. |
| `speech/queue-file` | Accepts an audio file already on the engine machine. |
| `speech/stop` | Stops playback and clears queued speech. |
| `speech/volume` | Changes avatar playback volume. |

Queued clips play in order. The engine shows each clip's `Message` text while that clip plays, which keeps subtitles and lip sync aligned with audio.

Only the selected avatar processes speech. Switching avatars stops current playback and clears the outgoing avatar's queue. New clips play on the newly selected avatar. Reselecting the same avatar does not interrupt speech.

With both presentation layouts configured and Auto selected, speech controls the panel as follows:

1. The first sentence taller than the Subtitle box's available height switches the layout to Side. Later sentences keep Side even when short.
2. Speech text stays visible during playback. The configured display delay begins when the audio queue finishes. New speech cancels the countdown.
3. When the delay expires, the panel clears, Auto returns to Subtitle and gesture framing returns to the portrait camera. Explicit clear and forced stop reset the presentation immediately.

Oscova no longer uses a byte-stream speech route for the avatar path. It synthesizes a complete WAV clip, exposes it as a `/tts/` URL, and queues that URL.

## Chat read-aloud and Live Voice

For chat read-aloud and Live Voice:

1. Oscova splits the reply into sentence-sized chunks and synthesizes each into a WAV clip with a `/tts/` URL.
2. Oscova posts that absolute URL to `api/avatarbridge/speech/queue`.
3. The host bridge forwards it to `/avatarbridge/speech/queue` on the engine.

When output is **Browser and avatar**, browser playback is the timing source. Oscova waits until the browser starts a clip, then queues the same clip to the avatar.

With **Avatar only**, Read aloud queues clips directly to the engine. Live Voice requires browser output so it can hear what is playing.

The first avatar-routed clip in an assistant reply triggers one readiness attempt for that reply. If readiness fails, Oscova keeps browser speech working when browser output is enabled and skips avatar queueing for that reply.

If a later avatar queue post fails, Oscova marks the runtime unready and stops posting more avatar clips until the next reply.

## Emotion cues in spoken replies

Emotion cues require operator speech output that includes the avatar and a known engine emotion list. The agent may start a feeling sentence with `[emotion:NAME]` or use an emoji.

Oscova matches tag names without regard to case and uses the engine's name for the emotion. An explicit tag takes priority over emoji in the same speech clip.

Known tags are removed from speech and chat text. Tags inside code formatting or written as `\[emotion:NAME]` stay literal. Unknown tags also remain visible. Emoji stay visible in chat.

The avatar changes expression as the tagged words play, holds it, then returns to the currently selected emotion. A repeated emotion restarts the hold time. Stopping speech or ending Live Voice restores the selected emotion immediately. The timing controls are in [Avatar Settings](references/avatar-engine-settings.md).

## Live Voice timing

Choose browser output or browser and avatar together for the optional Live Voice plugin. The microphone keeps capturing audio while sentence-sized clips play. Live Voice uses browser playback to recognize interruptions. Read aloud also supports avatar-only playback.

## Agent tool speech

The built-in `avatar__speak(text)` and MCP `avatar_speak(text)` tools use one operator-only operation. It selects the operator's configured synthesis provider, model, endpoint, credential, and voice from Speech settings. Saving a new Speech voice affects the next request without saving Avatar settings.

1. The operation checks provider availability and applies saved Avatar settings.
2. It synthesizes one complete WAV clip in its own session and queues a reachable audio URL on the captured Engine target.
3. It cleans up its session without affecting browser speech sessions.

An unavailable provider, local-only block or failed readiness check returns an actionable failure. The operation does not switch providers.

MCP calls `POST /api/avatarbridge/speech/speak` on the matching running Assistant host using the saved operator CLI login. It remains discoverable while the host is stopped. See [Avatar MCP server](references/avatar-engine-mcp-server.md) for setup.

These tool speech requests do not parse emotion or gesture tags. MCP callers use `avatar_set_emotion` and `avatar_select_gesture` separately. Audio queue tools also treat their message as display text. Automatic cue parsing belongs to the chat speech pipeline.

A successful result means the Engine accepted the request. It does not prove completed playback or lip sync. Cancellation or a lost response can leave the outcome uncertain, so inspect the Engine before retrying.

## Message text without audio

Use the message panel to show text without playing speech.

| Route or control | Effect |
| --- | --- |
| `message/text` | Shows text in the engine message panel. |
| `message/display` | Shows text for one positive `durationSeconds` value. The global saved duration stays the same. Only the direct engine API exposes this route. |
| `message/clear` | Hides the message panel. |
| **Send Preview** and **Clear** | Use the message endpoints from Avatar settings. |

Use the panel to tune the two saved presentation layouts and their shared display duration.

## Preconditions

Check the following before sending speech to the avatar:

- Speech synthesis to produce a clip with a reachable `/tts/` URL.
- A bridge URL that points at a running engine.
- Saved avatar settings that can be applied, or an already-ready runtime.
- A paired Oscova installation that can activate in the engine's current Shared or Exclusive mode.
- For automatic chat read-aloud, an operator output mode that includes the avatar. Explicit `avatar__speak` does not require browser speech to be enabled.

Non-admin users resolve to browser-only speech output, even if avatar output modes exist in settings.

## Stop behavior

When speech synthesis is turned off or Live Voice stops after avatar speech has started, Oscova sends `speech/stop` through the host bridge. The engine is expected to stop current audio and lip sync and clear queued speech.

Keep `ForcedStop` set to `false` for the recommended graceful stop. Set it to `true` to interrupt immediately.

## Related articles

- [Bridge Service](references/avatar-engine-bridge-service.md)
- [Engine HTTP API](references/avatar-engine-http-api.md)
- [Avatar Settings](references/avatar-engine-settings.md)
- [Troubleshooting](references/avatar-engine-troubleshooting.md)
