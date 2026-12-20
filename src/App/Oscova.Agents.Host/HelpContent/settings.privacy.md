# Privacy

Limit where agent runs send data and choose when an idle browser signs out.

## Keep runs offline

- Enable **Keep agent runs offline**. Save to apply it, or reset to discard your edits.
- Offline runs can use local models, local tools, loopback services and LAN endpoints. They block cloud providers, Internet tools, public requests, cloud speech and cloud embeddings.
- **Live effect** lists affected Internet tools and configured cloud providers. Stop Discord, Telegram and Slack separately since they still use external servers.

## Hide text from agents

- Under **Masked words**, select **Add word** to list text that agents should not see, such as a person's name. Use the pencil to edit an entry and the bin to remove it.
- When an agent reads, searches or lists your files or extracts text from a PDF, it sees the replacement. When it writes or edits a file, the real text is saved.
- Each entry needs its own text and its own replacement. Changes apply after **Save Privacy Settings**.
- Masked words cover the built-in file tools only. Text you type in chat, attachments, images, shell commands and plugin tools are sent as they are.

## Sign out an idle browser

- Under **Automatic sign-out**, choose **Off**, **5 minutes**, **15 minutes** or **30 minutes**.
- Mouse, touch, keyboard, scrolling and submitted messages count as activity. Activity in another open Oscova tab for the same user keeps this browser profile signed in. Other profiles and devices count idle time separately.

> Automatic sign-out discards incognito chats, as ordinary logout does. Running tasks continue and encrypted data stays unlocked if it was already unlocked.

## Related

- [Masked word](dialog.masked-word-editor.md)
- [Tools](settings.tools.md) - review effective network classifications.
- [Network](settings.network.md) - configure host and LAN access.
