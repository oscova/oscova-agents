# Email channels

Connect a Gmail or Outlook mailbox to have an agent answer one authorized email address in the same thread. The optional Google Workspace and Microsoft Graph plugins add these channels under **Settings > Channels**, beside Telegram, Slack and Discord.

> **Note:**
> The channel mailbox is a second account of the same Google or Microsoft provider that **Connected Accounts** uses. Your personal account, its tools and its connection stay separate.

## What you need first

| Prerequisite | What you need |
|---|---|
| Plugin | The Google Workspace plugin for Gmail, or the Microsoft Graph plugin for Outlook, enabled in **Plugins**. |
| OAuth app | The provider's OAuth app configured by an administrator. See [Set up the Google and Microsoft OAuth apps](references/user-guide-connections-oauth-app-setup.md). |
| Mailbox | A mailbox for the agent, such as a new Gmail or Outlook.com address. Using a mailbox other than your personal one keeps the agent's mail apart from yours. |
| Google testing | For Google apps in testing mode, the agent's mailbox added as a test user. |

## Configure the channel

1. Open **Settings > Channels > Gmail** or **Settings > Channels > Outlook**.
2. Select **Connect** and sign in to the agent's mailbox. Choose the agent's mailbox in the provider's account chooser. After consent Oscova returns to the channel page, which shows **Connected as** and the mailbox address.
3. Enter the **Authorized Sender**, the one email address allowed to send requests.
4. Choose the **Agent** that replies. The main agent is selected by default.
5. Turn on **Connect at startup** if the channel should start checking mail when Oscova starts.
6. Select **Save Settings**, then **Start Channel**.

| Channel state | What happens |
|---|---|
| Disconnect | **Disconnect** removes only the channel mailbox sign-in. Your personal account in **Connected Accounts** stays connected. |
| Storage | Settings are saved encrypted under your Vault Password in `app_data/users/{userId}/settings/oscova.google-workspace.channel.yaml.enc` or `oscova.microsoft-graph.channel.yaml.enc`. The mailbox token is stored like any connected-account token. |
| Host restart | After a host restart, sign in and enter your Vault Password before an enabled channel checks mail. Mail received meanwhile stays in the mailbox and is picked up then. |

## How requests and replies work

The channel checks the inbox when it starts and once a minute while it runs. A check that finds nothing starts no agent run.

Oscova treats an email as a request only when all three checks pass.

| Check | Requirement |
|---|---|
| Sender | It comes from the authorized sender. |
| Recipient | The channel mailbox is in **To** or **Cc**. Copying the agent on mail to someone else counts. |
| Authentication | The receiving provider confirms the sender. Its own `Authentication-Results` header must report a DMARC pass, or a DKIM pass for the sender's domain. Mail that only claims to come from the authorized address is ignored. |

- Each new email thread opens a new Oscova chat. A reply in that thread continues the same chat, also after a restart.
- The agent reads only your own words. Quoted earlier mail and common signatures such as "Sent from my iPhone" are left out.
- The reply goes only to the authorized sender, from the channel mailbox, in the original thread. People you copied do not receive it.
- When the agent replies, every request it handled in that thread is marked read. A request that has not been answered stays unread and is picked up again after a restart.

## Tool approvals by email

When a tool needs your approval, the agent sends the question into the same thread. Reply **yes** or **no** above the quoted text.

The same five-minute deadline and matching rules as Telegram and Discord apply. A word that appears only in the quoted part does not count.

Write `/permissions auto` (or `default`, `reject`, `full`) as the first line of an email to set that chat's approval preset. Only the operator can set `full`. [Choose an approval preset](references/user-guide-chat-and-agents-main-agent-chat.md) describes each preset.

Write `/resume` as the first line to receive your 10 most recently updated saved chats with their IDs. `/resume` with an ID moves the email thread to that chat, and later replies in the thread continue it. A request on the lines below either command runs after the command succeeds.

## Limits

| Limit | Behavior |
|---|---|
| Accounts | One authorized sender per channel and one channel mailbox per provider. |
| Files and notifications | The agent cannot read email attachments or send files or notifications through an email channel. |
| Timing | The channel checks once a minute. A reply can take up to a minute plus the agent's run time. |

## Troubleshooting

| Problem | Action |
|---|---|
| The Gmail or Outlook page is missing | Enable the Google Workspace or Microsoft Graph plugin in **Plugins** and restart Oscova. |
| Connect returns an error | The provider's OAuth app is missing, or the mailbox is not a test user. See [Set up the Google and Microsoft OAuth apps](references/user-guide-connections-oauth-app-setup.md). |
| Start Channel reports that the mailbox is not connected | Select **Connect** and sign in to the mailbox first. |
| Mail is not answered | Check that it came from the authorized sender, that the mailbox is in To or Cc, and that the sender's provider signs its mail. Some forwarding services break the signature. |

## Related articles

- [Connected accounts](references/user-guide-connections-connected-accounts.md)
- [Set up the Google and Microsoft OAuth apps](references/user-guide-connections-oauth-app-setup.md)
- [Telegram](references/user-guide-connections-telegram.md)
