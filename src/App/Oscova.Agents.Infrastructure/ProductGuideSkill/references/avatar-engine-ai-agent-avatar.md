# Give OpenClaw, Hermes Agent or any MCP agent a 3D avatar

Connect OpenClaw, Hermes Agent or another MCP agent to the free Oscova Avatar Engine for a realistic, speaking 3D avatar. Set it up once, then ask your agent in plain words to choose an emotion and speak on screen.

Your agent writes the words. Oscova Agents synthesizes them with your chosen voice. The Avatar Engine renders the avatar and moves its lips in time with the speech.

The connection uses the Avatar MCP server. Model Context Protocol (MCP) is the standard agents use to discover and call tools.

## Watch OpenClaw and Hermes Agent speak through the avatar

OpenClaw avatar demo:

> [!Video https://www.youtube.com/embed/WI-iwNQMZyk]

Hermes Agent avatar demo:

> [!Video https://www.youtube.com/embed/xQtLaYxmR8k]

## What you need

Use the same Windows PC for all three:

- The Avatar Engine, which renders the avatar.
- OpenClaw, Hermes Agent (by Nous Research) or another MCP agent.
- Oscova Agents, which you install in step 1.

## 1. Install Oscova Agents

1. Run the install command in PowerShell:
   
   ```powershell
   irm https://oscova.ai/install.ps1 | iex
   ```

2. When Oscova asks what should run on this computer, choose **Oscova and the Avatar Engine**. To add the Engine later, run `oscova avatar install`.

3. When Oscova lists optional plugins, select **Local Speech Synthesis** for a voice that runs on your PC.

4. The Engine downloads in its own window once Oscova opens. Finish [first-time setup](references/user-guide-getting-started-first-time-setup.md) in your browser. Setup downloads the local speech models.

## 2. Choose a voice

The avatar uses your saved voice. Follow [Choose and test a voice](references/user-guide-getting-started-voice.md) to pick and save one.

## 3. Start and pair the Avatar Engine

1. When the download window shows **Avatar Engine installed**, start the Engine:
   
   ```text
   oscova avatar start
   ```

2. In Oscova, pair it once as described in [Connect the Engine](references/avatar-engine-connecting.md). You enter the six-digit code that the Engine window shows.

Your agent reuses the pairing saved by Oscova. You do not need to give the agent a code.

## 4. Start the Avatar MCP server

```text
oscova login
oscova avatar mcp start
```

Run `oscova login` so the MCP server can use your Oscova voice. The server listens on `http://127.0.0.1:11319/mcp` and stays running after you close the terminal.

## 5. Connect your agent

### OpenClaw avatar setup

Add the `mcp` section to `~/.openclaw/openclaw.json`, next to your existing settings:

```json
{
  "mcp": {
    "servers": {
      "avatar": {
        "url": "http://127.0.0.1:11319/mcp",
        "transport": "streamable-http"
      }
    }
  }
}
```

Then start a new OpenClaw session, for example with `openclaw chat`.

### Hermes Agent avatar setup

Add the `mcp_servers` section to `~/.hermes/config.yaml`:

```yaml
mcp_servers:
  avatar:
    url: http://127.0.0.1:11319/mcp
```

Then start Hermes. To try it with only the avatar tools, run `hermes -t mcp-avatar`.

### Other MCP agents

Add an HTTP (Streamable HTTP) MCP server with the endpoint `http://127.0.0.1:11319/mcp` in your agent's MCP settings. The agent must run on the same PC as the Avatar MCP server.

## Add the avatar skill (optional)

The optional Oscova avatar skill instructs your agent to speak only when asked. It can keep your words as given or speak a short summary. It changes emotion only when a message carries clear feeling.

| Agent | Install command |
| --- | --- |
| OpenClaw | `openclaw skills install @oscova/oscova-avatar` |
| Hermes Agent | `hermes skills install oscova/oscova-agents/skills/oscova-avatar` |

Start a new agent session afterwards.

## 6. Try it

Ask your agent, for example:

```text
Turn these notes into a short spoken update and say it through my avatar with one fitting emotion: the payments fix is on staging, and QA signs off today.
```

The agent sets an emotion and calls `avatar_speak`. The avatar speaks the update with your voice.

## What the avatar can do

Use your agent to control speech, expression or appearance.

- Speak text with your saved voice.
- Show an emotion, such as happy or focused, at a chosen strength.
- Play a gesture.
- Switch to another avatar, hair style or outfit.
- Change the background color or show a text message.

The [Avatar MCP server](references/avatar-engine-mcp-server.md) article lists all 28 tools.

## Give the agent only the tools it needs

For speech with emotions and gestures, filter the `avatar` entry to the five tools shown in your agent's configuration example.

OpenClaw:

```json
"avatar": {
  "url": "http://127.0.0.1:11319/mcp",
  "transport": "streamable-http",
  "toolFilter": {
    "include": [
      "avatar_speak",
      "avatar_list_emotions",
      "avatar_set_emotion",
      "avatar_list_gestures",
      "avatar_select_gesture"
    ]
  }
}
```

Hermes Agent:

```yaml
mcp_servers:
  avatar:
    url: http://127.0.0.1:11319/mcp
    tools:
      include:
        - avatar_speak
        - avatar_list_emotions
        - avatar_set_emotion
        - avatar_list_gestures
        - avatar_select_gesture
```

## Let your agent speak on its own

By default, the agent speaks through the avatar when you ask. To request speech automatically, add a standing instruction to the file for your agent.

| Agent | Instruction file |
| --- | --- |
| OpenClaw | `~/.openclaw/workspace/AGENTS.md` |
| Hermes Agent | `~/.hermes/SOUL.md` |

For example:

```text
When you finish a task that took more than a few minutes, announce the result in one or two sentences with avatar_speak.
```

Save the file, then start a new agent session.

## Frequently asked questions

### Is the avatar free?

Yes. The Oscova Avatar Engine is a free Windows app. A cloud speech provider or your agent's own model may charge for use.

### Does my text leave my PC?

With **Local Speech Synthesis**, Oscova makes the avatar's speech on your PC and the Engine renders the avatar there. Your agent's own model follows that agent's settings.

### Which voice does the avatar use?

The voice saved in your Oscova speech settings. Change it there, and the agent's next sentence uses the new voice.

### Can I use another MCP agent?

Yes. Any MCP client that supports HTTP servers can connect at `http://127.0.0.1:11319/mcp` from the same PC.

## More from Oscova Agents

The avatar is part of Oscova Agents, a private AI agent OS. Its own agents keep chats, memory, instructions and settings encrypted under a Vault Password only you hold. The [Egress Audit](references/user-guide-monitoring-egress-audit.md) shows what Oscova's agents sent off your machine.

See [Get to know Oscova](references/user-guide-getting-started-get-to-know-oscova.md).

## Troubleshooting

| Symptom | What to do |
| --- | --- |
| The agent shows no avatar tools | Run `oscova avatar mcp status` and check that the URL in your agent's settings matches its endpoint. |
| Avatar actions fail | Start the Engine with `oscova avatar start`. |
| Actions report that pairing is required | Pair again in Oscova as in step 3. A reset Engine needs a fresh code. |
| `avatar_speak` fails | Check that Oscova is running, save a voice in speech settings, then run `oscova login` again. The error message names the missing step. |

See [Avatar MCP server troubleshooting](references/avatar-engine-mcp-server.md) for more detail.

## Related articles

- [Avatar MCP server](references/avatar-engine-mcp-server.md)
- [Connect the Engine](references/avatar-engine-connecting.md)
- [Voice](references/user-guide-getting-started-voice.md)
