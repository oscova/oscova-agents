# Outlook Channel

Answer email from one authorized sender through an Outlook mailbox.

> **In plain terms:** Mail from one saved address reaches the agent, and the agent replies in the same email thread.

## Configure the channel

- Select **Connect** and sign in to the mailbox the channel reads and replies from. Use a mailbox other than your personal Microsoft account.
- Enter the **Authorized Sender** email address. Only mail from this address that passes the receiving provider's authentication starts a turn.
- Choose the **Agent** that replies, then click **Save Settings**.
- Use **Start Channel** to begin checking the mailbox or **Stop Channel** to stop. Save pending changes first.
- **Disconnect** removes only the channel mailbox sign-in. Your personal Microsoft account in **Connected Accounts** stays connected.

## How it works

- The channel checks the inbox when it starts and once a minute while it runs.
- Mail must come from the authorized sender and name the channel mailbox in To or Cc.
- Each new email thread opens a new chat. A reply in the thread continues that chat.
- Replies go only to the authorized sender, from the channel mailbox, in the original thread.
- Answered messages are marked read. Unanswered ones stay unread and are picked up again after a restart.
- Tool approvals arrive in the same thread. Reply **yes** or **no** above the quoted text.
- Write `/permissions auto` (or `default`, `reject`, `full`) on the first line to set the chat's approval mode.
- Write `/resume` on the first line to list recent chats. Add an ID from the list to continue that chat in this thread.
- Unlock your Vault Password in Oscova before the channel can check mail after a restart.

## Related

- [Email channels](https://oscova.ai/docs/articles/user-guide/connections/email-channels.html) - setup and behavior in detail.
- [Telegram Bot](?helptopic=plugin%3Aoscova.telegram%3Asettings) - configure Telegram.
