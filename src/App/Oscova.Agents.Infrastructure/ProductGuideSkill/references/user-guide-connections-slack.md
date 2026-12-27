# Slack

Connect the optional Slack plugin to have one Oscova agent answer direct messages from one authorized user in one workspace. Oscova uses Socket Mode, which needs no public request URL. Slack's Socket Mode documentation.

Choose the plugin during interactive startup or install it through **Plugins**. Enable it and restart to make its page available under **Settings > Channels > Slack**.

## Create and install a Slack app

1. Create an app from the manifest below in Your apps, selecting the workspace where the authorized user will message it. The fields follow Slack's app manifest reference.
2. In **Basic Information > App-Level Tokens**, create an App-Level Token with `connections:write`.
3. Install the app to the workspace under **OAuth & Permissions**, then copy its **Bot User OAuth Token**. A workspace administrator may need to approve the installation.
4. Copy the workspace ID. Open the workspace in a browser and take only the ID starting with `T` after `/client/`, stopping at the next slash before the channel ID. Slack explains where to find the workspace ID.
5. Copy your member ID. Open your own Slack profile and choose **More > Copy member ID**. Slack documents member IDs. Both values are opaque IDs, not display names.
6. Save both tokens in the plugin-declared **Slack Bot** credential under **Settings > Accounts & Access > Credentials**. The Slack settings page never displays or stores token values.

```yaml
display_information:
  name: Oscova
features:
  app_home:
    messages_tab_enabled: true
    messages_tab_read_only_enabled: false
  bot_user:
    display_name: Oscova
  slash_commands:
    - command: /new
      description: Start a fresh Oscova conversation
      should_escape: false
    - command: /permissions
      description: Show or set tool approvals
      usage_hint: "[default | auto | reject | full]"
      should_escape: false
    - command: /resume
      description: List or open a recent chat
      usage_hint: "[chat ID]"
      should_escape: false
oauth_config:
  scopes:
    bot:
      - im:history
      - chat:write
      - files:read
      - files:write
      - commands
settings:
  event_subscriptions:
    bot_events:
      - message.im
  socket_mode_enabled: true
```

An undistributed app stays in its associated workspace and is not listed for other workspaces. Members of that workspace can view installed apps.

Oscova ignores messages from members other than the authorized one, but that does not hide the app from them. If the app must be visible only to you, install it in a workspace where you are the only member.

## Connect Oscova

For an existing Slack app, add the `/new`, `/permissions` and `/resume` slash commands and the `commands` and `files:write` bot scopes from the manifest, then reinstall the app to authorize the added scopes. Without `files:write` the agent cannot [send you files](references/user-guide-connections-send-files.md).

Socket Mode delivers slash commands without a public request URL. Use the commands in your direct message with the app. `/new` takes no arguments.

1. Open **Settings > Channels > Slack**.
2. Enter the **Slack workspace ID** and **Authorized Slack member ID**.
3. Choose the replying **Agent**. Choose an agent you are authorized to use.
4. Select **Save Settings**, then **Start Bot**.
5. Optionally enable **Connect at startup** and select **Save Settings** for future host starts.



| Connection change | What to expect |
|---|---|
| Save and start | Save identity or agent edits before starting. Start uses the saved identity and credential. Saving restarts a running connection and leaves a stopped connection stopped. |
| Save or reconnect fails | If saving fails, the current connection remains unchanged. A successful save keeps the values even if reconnection fails. |
| Replacing a token | Replacing a token requires **Stop Bot** and **Start Bot**. |
| App already connected | If the same Slack app is already connected for another Oscova account on this host, the second start is refused. Do not run the same Slack app in another Oscova instance at the same time. |
| Temporary disconnection | The status shows the observed connection state. A temporary disconnection leaves **Stop Bot** available while the SDK reconnects. |
| Unreadable settings | If saved settings cannot be read, the page still shows connection status and **Stop Bot** for a running connection. Correct the reported settings problem before saving or starting again. |
| Stored settings and tokens | The plugin saves its configuration encrypted under your Vault Password in `app_data/users/{userId}/settings/oscova.slack.channel.yaml.enc`. Tokens stay in Credentials. Disabling or uninstalling the plugin removes its panel and runtime after restart while preserving saved configuration. |

To disconnect now, select **Stop Bot**. If the app should stay stopped after a host restart, also turn off **Connect at startup** and save.

Stored tokens require the Oscova vault to be unlocked when the bot starts, so unlock your Vault Password before expecting the bot to process messages.

An agent can message you privately on Slack from a web chat or an agent task. Your reply continues the notified conversation with its agent and project for your chat resume window. The latest notification replaces that destination.

Send `/new` to start your next message in a fresh conversation with the selected agent. If an approval or tool question is waiting, `/new` cancels that run and its prompt first. `/permissions` and `/resume` get their own reply and leave the prompt waiting. Other text still answers the prompt.

Send `/permissions` in the direct message to see the conversation's approval preset. Add `default`, `auto`, `reject` or `full` to set it for that conversation, such as `/permissions auto`. Only the operator can set `full`. [Choose an approval preset](references/user-guide-chat-and-agents-main-agent-chat.md) describes each preset.

Send `/resume` to list your 10 most recently updated saved chats with their IDs. Send `/resume` with an ID from the list to continue that chat here. A request on the lines below `/permissions auto` or `/resume` with an ID runs after the command succeeds.

See [Notifications and agent messages](references/user-guide-automation-agent-tasks.md) for expiry and restart behavior.

## Messages and files

Oscova accepts direct messages from the saved user and workspace. Group, shared-channel, bot and other-user messages are ignored.

| In Slack | Conversation behavior |
|---|---|
| Threads and prompts | Direct-message threads share the selected agent's current Oscova conversation. A reply to a pending approval or follow-up question is consumed as that answer. |
| Agent and settings | The selected agent's current provider, tools, memory and privacy settings apply. If that agent becomes unavailable, the next message uses the main agent. |
| Replies | The Egress Audit records every message and file sent to Slack, including approval requests, questions and notices. Long replies are sent in multiple Slack messages. |
| Transport | Slack transport uses Slack's external servers for inbound messages, approvals and replies, even when the agent is local-only. |

### Attachments

| Attachment rule | Behavior |
|---|---|
| Input | Validated images, PDFs, WAV recordings and common text files can enter the run. |
| Limits | 50 files per message. Each file can be up to 10 MB (20 MB for a WAV recording). Oscova skips unsupported or oversized files. |
| Prompt hooks | Prompt hooks run before download, and a rejected prompt downloads nothing. |
| Local-only runs | Local-only runs skip Slack file downloads. |

### Follow-up messages

Text you send during a response reaches the agent at its next model call, without a separate acknowledgement. A message with attachments waits for the current run to finish, then starts its own turn.

The web Follow-up behavior setting applies only to web messages. Live steering works even when the Resume recent chats window is zero or has expired.

## Troubleshooting

| Problem | Action |
|---|---|
| Start fails | Check both saved IDs, both tokens, Socket Mode, the bot scopes and app installation. |
| Unknown `/new`, `/permissions` or `/resume` command | Add the slash command to the Slack app and reinstall it with the `commands` scope. |
| No reply | Message the app directly from the saved user in the saved workspace. Check that App Home messages and `message.im` are enabled. |
| Disconnected | Check network access and Slack status. The connection can reconnect without another Start. |
| A reply answers a prompt | Complete the pending approval or follow-up question before sending a new task. |

## Related articles

- [Credentials](references/user-guide-settings-and-admin-credentials.md)
- [Privacy](references/user-guide-settings-and-admin-privacy.md)
- [Telegram](references/user-guide-connections-telegram.md)
