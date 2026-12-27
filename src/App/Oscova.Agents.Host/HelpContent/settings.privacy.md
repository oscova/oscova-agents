# Privacy

Limit where agent runs send data and choose when an idle browser signs out.

## Keep runs offline

- Enable **Keep agent runs offline**. Save to apply it, or reset to discard your edits.
- Local models, local tools and LAN endpoints still work. Cloud models, speech and embeddings, Internet tools and public requests are blocked.
- **Live effect** lists affected Internet tools and configured cloud providers. Stop Discord, Telegram and Slack separately because they still use external servers.

## Hide text from agents

- Under **Masked words**, select **Add word** for text that agents should not see, such as a person's name. The pencil edits an entry and the bin removes it.
- Built-in file tools show agents the replacement and save the real text in your files.
- Each entry needs its own text and replacement. Changes apply after **Save Privacy Settings**.
- Text you type in chat, attachments, images, shell commands and plugin tools are sent as they are.

## Sign out an idle browser

- Under **Automatic sign-out**, choose **Off**, **5 minutes**, **15 minutes** or **30 minutes**.
- Mouse, touch, keyboard, scrolling and submitted messages count as activity, in any open Oscova tab in this browser profile.

> Automatic sign-out discards incognito chats, as ordinary logout does. Running tasks continue and encrypted data stays unlocked if it was already unlocked.

## Related

- [Masked word](dialog.masked-word-editor.md)
- [Tools](settings.tools.md)
- [Network](settings.network.md)
