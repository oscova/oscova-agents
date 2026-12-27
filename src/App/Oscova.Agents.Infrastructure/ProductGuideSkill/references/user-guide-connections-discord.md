# Discord

Connect a Discord bot to have your selected Oscova agent answer messages. Choose the optional plugin during interactive startup or install it through **Plugins**. Enable it and restart.

**Settings > Channels > Discord** appears while the plugin is active. Disabling or removing it takes effect after restart and keeps the saved configuration.

> **Note:**
> A Discord bot is a separate Discord application account. Oscova signs in as that bot and only accepts messages from the numeric **Authorized User ID** saved on this page.

## What you need first

1. Save the bot token in the plugin-declared **Discord Bot** credential slot. The Discord settings page does not ask for the token directly, and stored tokens need your vault unlocked.
2. Copy your Discord user ID. It is a long number such as `123456789012345678`, not your username, display name or email address. In Discord, open **User Settings > Advanced** and turn on **Developer Mode**. Then right-click your name in a server member list or chat and select **Copy User ID**.
3. Enable the Discord application's **Message Content Intent**.
4. For server-channel use, invite the bot to the server and give it permission to view the chosen channel, read messages and send replies. Add **Attach Files** where the agent should send you files. Direct-message use requires the user and bot to be able to open a DM channel.

## Configure the page

1. Open **Settings > Channels > Discord**.
2. Turn on **Connect at startup** only if the bot should connect when Oscova starts. This requires a valid authorized user ID.
3. Enter your numeric **Authorized User ID**.
4. Choose the **Agent** that should reply. The main agent is selected by default. Choose an agent you are authorized to use.
5. Select **Save Settings**. All edits require it, including the startup toggle.
6. Select **Start Bot** to connect immediately. The button becomes available once edits are saved.



| Save or connection state | What happens |
|---|---|
| Running or stopped | Saving restarts a running connection with the saved values. A stopped channel stays stopped. |
| Write or restart failure | If writing settings fails, the current connection continues unchanged and the page shows an error. If settings save but restarting fails, the saved values remain. Check credentials and connectivity, then select **Start Bot** again. |
| Unreadable settings | If saved settings cannot be read, the page still shows connection status and **Stop Bot** for a running connection. Correct the reported settings problem before saving or starting again. |
| Storage | The plugin saves its configuration encrypted under your Vault Password in `app_data/users/{userId}/settings/oscova.discord.channel.yaml.enc`. The token remains in Credentials. |

To disconnect now, select **Stop Bot**. If the bot should stay stopped after the next host restart, also turn off the startup toggle and save.

After a host restart, sign in and enter your Vault Password before expecting an enabled bot to connect.

## Runtime behavior

While the bot runs, messages from the authorized user in any direct or server channel the bot can receive go to the selected agent. Messages from every other user and from the bot itself are ignored.

An agent can message you on Discord from a web chat or an agent task. Your reply continues the notified conversation with its agent and project for your chat resume window. The latest notification replaces that destination.

Send `/new` to start your next message in a fresh conversation with the selected agent. If an approval or tool question is waiting, `/new` cancels that run and its prompt first. `/permissions` and `/resume` get their own reply and leave the prompt waiting. Other text still answers the prompt.

Send `/permissions` to see the conversation's approval preset. Add `default`, `auto`, `reject` or `full` to set it for that conversation, such as `/permissions auto`. Only the operator can set `full`. [Choose an approval preset](references/user-guide-chat-and-agents-main-agent-chat.md) describes each preset.

Send `/resume` to list your 10 most recently updated saved chats with their IDs. Send `/resume` with an ID from the list to continue that chat here. A request on the lines below `/permissions auto` or `/resume` with an ID runs after the command succeeds.

See [Notifications and agent messages](references/user-guide-automation-agent-tasks.md) for expiry and restart behavior.

| Discord message | Run behavior |
|---|---|
| Agent and policies | The selected agent uses its current provider, tools, skills, memory, privacy and file access. A `UserPromptSubmit` hook can block a message. Tool policy can require approval before a call. |
| Approvals and questions | Answer tool approvals and questions from tools or MCP servers in the same Discord channel. The authorized user's next matching reply answers the prompt. Bot messages cannot answer. The matching reply does not start a new run. |
| Long replies | Agent replies longer than Discord's 2,000-character message limit are split into multiple messages. |
| Workspace files | An agent with `notification__send_file` can send you a workspace file in the channel where you wrote, or as a DM when you ask from web chat or a task. See [Send files to Telegram, Discord or Slack](references/user-guide-connections-send-files.md). |
| Unavailable agent | If the saved agent is deleted or no longer shared with you, the next message uses your main agent. The stale selection cannot enter or continue the former agent's conversation. |
| History and metrics | Runs appear in the selected agent's current chat and in metrics. A session started from Discord has the title **Discord**. |
| Egress Audit | Records every message and file sent to Discord, including approval requests, questions and notices. Inbound gateway traffic and attachment downloads stay outside the ledger. |

### Attachments

| Attachment limit | What Discord accepts |
|---|---|
| Count and size | As in web chat, up to 50 usable attachments per message, 10 MB each (20 MB for WAV). |
| Types | Images, PDFs, WAV recordings and common text formats including Markdown, TXT, JSON, CSV, XML, YAML and logs. |

- Before downloading an attachment, Oscova gives `UserPromptSubmit` hooks its Discord-supplied file name, media type and size. A denied prompt downloads and stages nothing. Accepted attachments use the same attachment path as web chat.
- Unsupported file extensions, oversized files and attachment-only messages with no usable content are skipped.
- If the selected agent or user is local-only, Oscova does not download attachments. The Discord gateway and outbound replies still use an external network service.
- Deleting the conversation cancels its pending attachment transfers.

### Follow-up messages

Text you send during a response reaches the agent at its next model call, without a separate acknowledgement. A message with attachments waits for the current run to finish, then starts its own turn.

The web Follow-up behavior setting applies only to web messages. Live steering works even when the Resume recent chats window is zero or has expired.

## Troubleshooting

| Problem | Action |
|---|---|
| A task reports a failed Discord notification | Confirm the saved authorized user, start the bot and check that the bot can send you DMs. |
| Start Bot asks you to save the bot token in Credentials | Create or update the plugin-declared **Discord Bot** credential. |
| Start Bot warns about the user ID | Save a numeric **Authorized User ID** first. |
| A file is not delivered | Give the bot **Attach Files** in that server channel, allow direct messages from the bot for a named send, and keep the file at 10 MiB or less. |
| The bot connects but does not answer | Confirm the author ID, Message Content Intent and the bot's access to that direct or server channel. |
| A reply answered a tool prompt instead of starting a new chat | Finish the pending approval or elicitation first, then send a new message. |
| The wrong person can talk to the bot | Recheck the numeric authorized ID. The page does not use display names. |
| Startup does not connect | Confirm both the startup toggle and authorized ID were saved, then restart Oscova Agents. |

## Related articles

- [Credentials](references/user-guide-settings-and-admin-credentials.md)
- [Telegram](references/user-guide-connections-telegram.md)
- [Hooks](references/user-guide-settings-and-admin-hooks.md)
- [Send files to Telegram, Discord or Slack](references/user-guide-connections-send-files.md)
