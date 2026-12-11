# Avatar MCP server

Connect another assistant to your Avatar through Model Context Protocol (MCP), a standard for discovering and calling tools. The `oscova` tool runs the MCP server independently.

Direct Engine controls work without the Oscova web host. To speak text through `avatar_speak`, run the Assistant host and sign in as its operator.

For step-by-step setup with OpenClaw, Hermes Agent or another MCP agent, see [Give any MCP agent a 3D avatar](references/avatar-engine-ai-agent-avatar.md).

## Start and connect

1. Install the [Oscova command-line tool](references/user-guide-getting-started-command-line.md).
2. Run `oscova avatar mcp start` on the machine running your MCP client.
3. Add an HTTP (Streamable HTTP) server to that client with endpoint `http://127.0.0.1:11319/mcp`.
4. Start the Avatar Engine when you want to use its controls. On a Windows renderer, use `oscova avatar start`.

In Oscova's [MCP Servers](references/user-guide-connections-mcp-servers.md) editor:

1. Choose **HTTP** and enter the endpoint. Leave authentication headers empty.
2. Declare **Can reach network** because the tools can contact a LAN Avatar and ask the Engine to download audio.

MCP starts detached and remains running when the terminal closes. It lists tools even while the Engine is offline. Starting MCP does not install or start Unreal or the Oscova web host.

```text
oscova avatar mcp start
oscova avatar mcp status
oscova avatar mcp stop
```

Stop a running service before changing its startup options.

| Startup option | When to use it |
| --- | --- |
| `start --port 11320` | Use another port if the default is occupied. Update the client endpoint to match. |
| `start --avatar-url http://192.168.1.25:11318` | Save a different downstream target after successful startup. Omit the URL to reuse Avatar Settings. |

`status` reports MCP readiness, its endpoint and process, the app-data root, and the saved Avatar URL. Avatar connectivity is **unchecked**. MCP readiness does not mean the Engine is running or paired.

## Pair once

Try an ordinary action first. If no usable pairing exists:

1. Ask the assistant to call `avatar_pairing_start`.
2. Read the six-digit code in the Avatar Engine window.
3. Give the code to the assistant, which calls `avatar_pairing_complete` with the code and a client name.
4. Request your action again.

The completion tool stores the credential privately. The assistant receives neither the bearer token nor the installation key. The six-digit pairing code is temporary and is not the saved credential.

Pairing through Avatar Settings or MCP works for both when they use the same app-data root. Subsequent actions restore pairing and activation internally, including after MCP restarts.

There is no separate connect tool to call before each action. An Engine restart also works if its pairing registry survives.

Every assistant connected to this MCP server acts through one installation identity. **Shared** and **Exclusive** retain their Engine meanings. Explicit `avatar_activate` saves its chosen access mode only after successful activation and only if the saved target has not changed.

## Tools and effects

Use the argument names in each tool's MCP schema. The server maps 27 direct controls to Engine HTTP operations. The additional `avatar_speak` tool synthesizes text through Assistant.

| Tool | Engine operation after `/avatarbridge` |
| --- | --- |
| `avatar_identity` | `GET /identity` |
| `avatar_pairing_start` | `POST /pairing/start` |
| `avatar_pairing_complete` | `POST /pairing/complete` |
| `avatar_activate` | `POST /activate` |
| `avatar_speech_queue_file` | `POST /speech/queue-file` |
| `avatar_speech_queue` | `POST /speech/queue` |
| `avatar_speech_stop` | `POST /speech/stop` |
| `avatar_speech_volume` | `POST /speech/volume` |
| `avatar_presentation_settings` | `POST /presentation/settings` |
| `avatar_message_text` | `POST /message/text` |
| `avatar_message_display` | `POST /message/display` |
| `avatar_message_clear` | `POST /message/clear` |
| `avatar_list` | `GET /avatar/list` |
| `avatar_select` | `POST /avatar/select` |
| `avatar_hair_list` | `GET /hair/list` |
| `avatar_hair_select` | `POST /hair/select` |
| `avatar_outfit_list` | `GET /outfit/list` |
| `avatar_outfit_select` | `POST /outfit/select` |
| `avatar_list_gestures` | `GET /gesture/list` |
| `avatar_select_gesture` | `POST /gesture/select` |
| `avatar_list_emotions` | `GET /emotion/list` |
| `avatar_set_emotion` | `POST /emotion/select` |
| `avatar_set_background_color` | `POST /background/color` |
| `avatar_set_resolution` | `POST /resolution` |
| `avatar_set_graphics_preset` | `POST /graphics/preset` |
| `avatar_health_check` | `GET /health` |
| `avatar_shutdown` | `POST /shutdown` |

Direct Engine controls affect the live Engine without saving appearance preferences or applying the web host's entire saved appearance before each action.

Save durable preferences through [Avatar Settings](references/avatar-engine-settings.md). A later web settings synchronization can replace MCP's live changes.

`avatar_speech_queue` and `avatar_speech_queue_file` queue prepared audio. Supply paths on the Engine machine or URLs the Engine can reach. File names on the assistant's machine do not identify Engine files. For fields and limits, see the [Engine HTTP API](references/avatar-engine-http-api.md).

Shutdown is marked destructive, so MCP clients that honor tool annotations ask you before calling it. Closing the Engine does not stop MCP.

## Speak text with the operator's provider

Call `avatar_speak` with one required `text` argument, for example `{"text":"Hello from Oscova."}`. It uses the single operator's selected speech provider, model, endpoint, credential, and voice from Speech settings.

Browser speech output switches do not control this explicit request.

1. Start Oscova Assistant on the MCP machine with the same app-data directory.
2. Run `oscova login --host <host-url>` and sign in as the operator.
3. Select an available synthesis provider and save a compatible voice in Speech settings.
4. Call `avatar_speak`. Assistant applies saved Avatar settings, generates a complete clip, and sends its reachable URL to the Engine queue.

The tool remains listed when prerequisites are missing. Invocation reports how to start the host, repair login, align app-data roots, or correct provider and pairing settings.

Provider selection respects the operator's local-only policy and does not fall back to another provider.

A successful response means Engine acceptance, not completed playback. Check the Engine before retrying a cancelled or lost response.

The built-in Avatar tool shares the same operation. Its qualified name is `avatar__speak`. An MCP server named `Avatar MCP` imports the tool as `avatar_mcp__avatar_speak`.

## Shared files and development runs

The CLI Host and CLI Avatar MCP share `.oscova/app_data` under the same user profile. Set `OSCOVA_APP_DATA_DIR` to choose another shared directory.

| Shared file | Contents |
| --- | --- |
| `settings/avatar.yaml` | Connection preferences. |
| `settings/avatar-bridge-credentials.yaml` | Encrypted credential. |
| `avatar-bridge.key` | Installation key. |

A Host started directly from a development or published application still defaults to its package-relative `app_data`. Set `OSCOVA_APP_DATA_DIR` to the same absolute directory before launching a direct Host if it should share pairing with CLI Avatar MCP.

Do not copy only the credential file without its matching key. Runtime discovery under `~/.oscova/avatar` does not replace these pairing files.

Stopping MCP preserves all three files. A stopped MCP server must be started explicitly again after a reboot. There is one managed MCP process and one saved Avatar target per CLI installation.

## Trust and troubleshooting

> **Warning:**
> The listener trusts local processes and has no separate inbound login. Do not expose it through a reverse proxy, tunnel, or port forward. The first release binds only to IPv4 loopback and rejects unexpected Host and Origin values.

Run MCP beside the assistant. An assistant on another machine cannot reach the listener directly. The Engine can run on another trusted LAN machine. Save its LAN URL in MCP. Requests have a 64 KiB limit.

| Symptom | What to do |
| --- | --- |
| MCP starts but actions fail | Start the Engine and check the saved URL. Then follow pairing guidance if needed. |
| Pairing appears lost | Compare app-data roots and check the matching key and encrypted credential. A reset Engine registry or changed Engine identity requires a fresh code. |
| Access conflict | Resolve Shared/Exclusive ownership at the Engine. MCP does not silently change modes or restart it. |
| Start fails | Run `status`, choose another port if needed, and inspect the system log directory reported by the CLI. Another listener is never stopped to free the port. |
| Action times out | Its effect may be unknown. MCP does not automatically resend ambiguous actions such as queued speech. |
| Storage fails | Fix read/write permissions on the shared directory. A failed credential save requires pairing again with a new code. |

## Related articles

- [Give OpenClaw, Hermes Agent or any MCP agent a 3D avatar](references/avatar-engine-ai-agent-avatar.md)
- [Connect the Engine](references/avatar-engine-connecting.md)
- [Troubleshooting](references/avatar-engine-troubleshooting.md)
- [MCP Servers](references/user-guide-connections-mcp-servers.md)
