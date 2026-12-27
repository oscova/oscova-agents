# Telegram

Connect the optional Telegram plugin to have your selected agent answer private messages through a bot. The active plugin adds its fields and icon under **Settings > Channels**. Disabling or uninstalling it removes the panel after restart and keeps your settings.

> **Note:**
> A Telegram bot is created with BotFather. Oscova uses the saved bot token to long-poll Telegram and accepts only private messages from the saved numeric user ID.

## What you need first

1. Create the bot in Telegram with BotFather and save its token in the **Telegram Bot** credential slot. The Telegram settings page does not store the token itself, and stored tokens need your vault unlocked.
2. Find the numeric Telegram user ID of the one private user allowed to chat with the bot. This is a number such as `123456789`, not an `@username`. In Telegram, search for `@userinfobot`, open it and select **Start**. It replies with your ID.
3. Start a conversation with the bot in Telegram before expecting replies. Telegram bots cannot initiate the first private conversation with a user.

## Configure the page

1. Open **Settings > Channels > Telegram**.
2. Turn on **Connect at startup** only if you want automatic connection on app start.
3. Enter the numeric **Authorized Telegram User ID**, from 1 to 9223372036854775807. A blank ID can be saved while startup is off, but the bot cannot start without a valid ID.
4. Choose the **Agent** that should reply. The main agent is selected by default. Choose an agent you are authorized to use.
5. Select **Save Settings**. All changes require it, including the startup toggle.
6. Select **Start Bot** to connect immediately. Save pending changes first.



| Save or connection state | What happens |
|---|---|
| Running or stopped | Saving writes your settings first, then restarts the bot if it was running. A stopped bot stays stopped. |
| Write or restart failure | If the file cannot be saved, the current connection is left alone. If reconnection fails after a successful save, your saved values remain intact. Correct the reported issue and select **Start Bot**. |
| Unreadable settings | If saved settings cannot be read, the page still shows connection status and **Stop Bot** for a running connection. Correct the reported settings problem before saving or starting again. |
| Configuration and token | The plugin saves its configuration encrypted under your Vault Password in `app_data/users/{userId}/settings/oscova.telegram.channel.yaml.enc`. The bot token stays in **Credentials**. |

To disconnect now, select **Stop Bot**. If the bot should remain stopped after the next host restart, also turn off **Connect at startup** and save.

After a host restart, sign in and enter your Vault Password before expecting an enabled bot to connect or process messages.

## Runtime behavior

Oscova accepts only private Telegram messages from the authorized user while the bot runs. It ignores group chats and messages from other users.

An agent can message you on Telegram from a web chat or an agent task. Your reply continues the notified conversation with its agent and project for your chat resume window. The latest notification replaces that destination.

Send `/new` to start your next message in a fresh conversation with the selected agent. If an approval or tool question is waiting, `/new` cancels that run and its prompt first. `/permissions` and `/resume` get their own reply and leave the prompt waiting. Other text still answers the prompt.

Send `/permissions` to see the conversation's approval preset. Add `default`, `auto`, `reject` or `full` to set it for that conversation, such as `/permissions auto`. Only the operator can set `full`. [Choose an approval preset](references/user-guide-chat-and-agents-main-agent-chat.md) describes each preset.

Send `/resume` to list your 10 most recently updated saved chats with their IDs. Send `/resume` with an ID from the list to continue that chat here. A request on the lines below `/permissions auto` or `/resume` with an ID runs after the command succeeds.

See [Notifications and agent messages](references/user-guide-automation-agent-tasks.md) for expiry and restart behavior.

| Telegram message | Run behavior |
|---|---|
| Agent | The selected agent uses its current provider, tools, skills, memory, privacy and file access. |
| Approvals and denials | Answer policy-required tool approvals in Telegram. If a hook denies a prompt or tool call, the bot replies with the denial message. |
| Tool questions | When a tool or MCP server asks a follow-up question through text elicitation, the next matching reply from the same private chat is consumed as that answer instead of starting a new run. |
| Long replies | Agent replies longer than Telegram's 4,096-character message limit are split into multiple messages. |
| Workspace files | An agent with `notification__send_file` can send you a workspace file in your private chat with the bot. See [Send files to Telegram, Discord or Slack](references/user-guide-connections-send-files.md). |
| Unavailable agent | If the saved agent is deleted or no longer shared with you, the next message uses your main agent. The stale selection cannot enter or continue the former agent's conversation. |
| History and metrics | Runs appear in the selected agent's current chat and in metrics. A session started from Telegram has the title **Telegram**. |
| Egress Audit | Records every message and file sent to Telegram, including approval requests, questions and notices. Inbound polling and attachment downloads stay outside the ledger. |
| External traffic | Telegram polling and replies always use Telegram's external network service. A local-only user or agent does not download message attachments, but it does not make the Telegram channel itself offline. |

### Attachments

Text, captions, documents and photos can become agent input when they pass the same attachment validation used by web chat.

| Attachment limit | What Telegram accepts |
|---|---|
| Count and size | As in web chat, up to 50 usable attachments per message, 10 MB each (20 MB for a WAV recording). |
| Types | Images, PDFs, WAV recordings sent as files, and common text formats including Markdown, TXT, JSON, CSV, XML, YAML and logs. |

- Before downloading an attachment, Oscova gives `UserPromptSubmit` hooks its Telegram-supplied file name, media type and size. A denied prompt downloads and stages nothing.
- Unsupported files and files reported over the limit are skipped before download. When Telegram omits the size, the download stops if the actual bytes exceed the limit, and the temporary file is removed.
- Deleting the conversation cancels its pending attachment transfers.

### Follow-up messages

Text you send during a response reaches the agent at its next model call, without a separate acknowledgement. A message with attachments waits for the current run to finish, then starts its own turn.

The web Follow-up behavior setting applies only to web messages. Live steering works even when the Resume recent chats window is zero or has expired.

## Troubleshooting

| Problem | Action |
|---|---|
| The Telegram panel is missing | Enable the Telegram plugin in **Plugins** and restart Oscova. |
| Start Bot asks you to save the bot token in Credentials | Create or update the **Telegram Bot** credential. |
| Start Bot warns about the user ID | Save a positive numeric **Authorized Telegram User ID** first. |
| The bot ignores messages | Make sure you are messaging it privately from the saved user ID. |
| A reply answered a tool prompt instead of starting a new chat | Finish the pending approval or elicitation first, then send a new message. |
| No first reply arrives | Open the bot conversation in Telegram before using it from Oscova. |
| Startup does not connect | Confirm the startup toggle and user ID were saved, then restart Oscova Agents. |
| The status changes to an error | Check that the token is valid and the Oscova host can reach Telegram. After a temporary polling failure, the next Telegram update restores the connected status. |

## Related articles

- [Credentials](references/user-guide-settings-and-admin-credentials.md)
- [Discord](references/user-guide-connections-discord.md)
- [Hooks](references/user-guide-settings-and-admin-hooks.md)
- [Send files to Telegram, Discord or Slack](references/user-guide-connections-send-files.md)
