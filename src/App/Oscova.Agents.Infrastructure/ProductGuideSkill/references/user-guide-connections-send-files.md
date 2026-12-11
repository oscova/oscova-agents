# Send files to Telegram, Discord or Slack

Ask your agent for a workspace file in Telegram, Discord or Slack to receive a downloadable attachment in that conversation. From web chat or a task, name the channel that should receive it.

## What you need first

1. Select `notification__send_file` in the agent's **Allowed Tools**. The tool is not selected for any agent by default.
2. Configure and start the channel on its settings page. See [Telegram](references/user-guide-connections-telegram.md), [Discord](references/user-guide-connections-discord.md) or [Slack](references/user-guide-connections-slack.md).
3. Allow the bot to upload files, as described for each channel below.

## Allow the bot to upload files

| Channel | Upload permission |
|---|---|
| Telegram | Nothing to change. A configured bot can already send files. |
| Discord | In **Server Settings** > **Roles**, select the bot's role. Under **Permissions**, enable **Attach Files** and save. Allow **Attach Files** in any channel-specific settings for that role. Direct messages need no extra permission. |
| Slack | Open your app at api.slack.com/apps. Under **OAuth & Permissions** > **Bot Token Scopes**, select **Add an OAuth Scope** and choose `files:write`. The app needs this scope to send files. |
| Reinstall the Slack app | Select **reinstall your app** in the banner, then **Allow**. Save any new **Bot User OAuth Token** in **Credentials**. |

## Get a file in the chat you wrote from

Ask in Telegram, Discord or Slack, for example "Send me the expense spreadsheet". Delivery depends on where you wrote.

| Channel | Destination |
|---|---|
| Telegram | Your private chat with the bot. |
| Discord | The direct message or server channel where you wrote. Everyone who can read the server channel can download the file. |
| Slack | Your direct message with the app, in the thread if you wrote in one. |

The file can replace the agent's text answer. If the agent has nothing to add after delivery, you receive only the file.

## Send a file from web chat or a task

Name the channel in your request or in the task's instructions, for example "Send the weekly report to me on Slack". The file goes to the user saved on that channel's settings page.

| Named channel | Destination |
|---|---|
| Telegram | The authorized user's private chat. |
| Discord | A direct message to the authorized user. |
| Slack | A direct message to the authorized member. |

A named send delivers the file. An agent notification through `notification__notify` routes your next channel message back to the originating web conversation or task. File delivery leaves that routing alone.

## Limits

| Limit | What you can send |
|---|---|
| Count and size | One file per tool call, up to 10 MiB (10,485,760 bytes). Send larger content in smaller files. |
| Folder access | The file must be inside a folder the agent can read. A read-only folder grant is enough. |
| Device project | Files on an enrolled device cannot be sent yet. In a device project, ask for a file in the agent workspace instead. |
| Destination | The web app cannot receive files this way. Use a messaging channel. |

## Approvals, privacy and audit

The agent's approval policy and hooks apply as for any tool. A denied or rejected call sends nothing. The tool tells the agent to confirm with you before it sends sensitive files.

The channel setting decides delivery. Offline mode and an agent's **Local only** setting still allow sends through a running channel, the same as text replies.

Each upload attempt appears in Egress Audit as the channel name followed by `_file`, such as `discord_file`, separate from the channel's text replies. See [Egress Audit](references/user-guide-monitoring-egress-audit.md).

## Troubleshooting

| Problem | Action |
|---|---|
| The agent says the channel is not running | Open the channel's settings page and select **Start Bot**. |
| The agent asks which channel to use | You asked from web chat or a task. Name Telegram, Discord or Slack in the request. |
| Discord rejects the file | Give the bot **Attach Files** in that server channel, allow direct messages from the bot for a named send, or send a smaller file. |
| Slack rejects the file | Add the `files:write` scope, reinstall the app, then try again. |
| The file is too large | Ask the agent to split or compress the content into files of 10 MiB or less. |
| Device project files are refused | Copy the file into the agent workspace, then ask again. |

## Related articles

- [Telegram](references/user-guide-connections-telegram.md)
- [Discord](references/user-guide-connections-discord.md)
- [Slack](references/user-guide-connections-slack.md)
- [Included tools](references/user-guide-concepts-included-tools.md)
- [Privacy](references/user-guide-settings-and-admin-privacy.md)
