# General settings

In **Settings**, open **Preferences**, then **General**. Oscova Agents saves your chat, scheduling and display preferences to your account as you change them.





If a setting shows an error, it keeps its previous value. Retry when the connection recovers.



## Choose how your chats open

| Setting | What to choose |
|---|---|
| **Generate chat titles** | Your selected chat model renames conversations after a few messages. Leave this off to save tokens and keep the title from your first message (or file name for a file-only message). You can also name chats yourself. |
| **Resume recent chats** | Return to your most recent chat if your last message falls within the window. Enter whole minutes (`0` or more, default `10`). An expired window or a value of `0` opens the start screen. |
| **Auto-archive inactive chats after (days)** | Enter a whole number of days (default `0`, off). The next check moves eligible saved chats, including existing ones, into **Archived chats**. Follow the link there to change the interval. |



## Send a follow-up during a reply

**Follow-up behavior** determines when the agent receives a message you send during a reply. Ctrl+Enter uses the other choice once.

| Choice | When the agent receives your text |
|---|---|
| **Queue** (default) | The agent answers each message separately, in order, after the current reply. |
| **Steer** | The next time the agent calls the model during this reply. |

Above the message box, use **Steer** or **Delete** on a queued message. Under **More actions**, **Edit message** removes it from the queue and returns its text to the original chat's message box. Once the message starts, you can no longer retrieve it for editing.

- **Stop** stays beside Send as you type, even during an approval wait. Stopping keeps your draft.
- A stop or failure pauses the queue until a later reply finishes in the same web chat. Channel replies leave the web queue untouched.
- A denied follow-up or undelivered steering message returns to the original chat's message box, after any newer draft. A queued message keeps its place if Oscova denies a request to steer it.
- Web follow-ups accept text, references to existing workspace files, or both. Select **Add to chat** on a workspace file to include it. Send newly uploaded attachments in a normal chat turn.
- A restart clears the queue, and draft recovery lasts while the chat page is open. Connected channels keep their own behavior.

[Send follow-up messages in Main agent chat](references/user-guide-chat-and-agents-main-agent-chat.md).



## Skip automatic tasks on low battery

**Skip scheduled tasks on low battery** starts off. It checks the computer running Oscova, even when you connect from another device.

| Setting or condition | What happens |
|---|---|
| **Battery threshold (%)** | Enter a whole number from 1 through 100 (default 10). |
| Battery below the threshold | Oscova skips scheduled and chained starts only with a detected battery and confirmed loss of external power. Tasks can start at the threshold. |
| No battery or missing power information | The switch explains why you cannot turn protection on. You can still turn it off. |
| Power information becomes unavailable | Protection stays on. Automatic starts continue until readings confirm a low battery and disconnected power. |

The run shows **Skipped** with a low-battery reason. Its inbox notification links to both task and run.

- A skipped run starts no chained tasks. Running tasks continue, and webhooks can still start tasks.
- Plugging in does not retry the run. Recurring tasks keep their next scheduled occurrence.
- Use **Run now** to retry manually. A skipped one-time task needs a manual start.



## Change the theme or wallpaper

Open **Customization** from the palette icon near the bottom of the navigation rail. Layout changes apply immediately and save in this browser.

| Control | What it changes |
|---|---|
| **Theme** | **System** follows your device's appearance and is the default in a fresh browser. **Light** and **Dark** stay selected until you change themes. |
| **Sidebar** | Only the **Light** theme offers light and dark sidebars. Font, text direction, fullscreen and wallpaper controls work with every theme. |
| **Wallpaper and glass effects** | Switch between wallpaper with translucent surfaces and a solid theme. Switching back restores the same image. |
| **Reset** | Restore browser defaults, including **System**, and keep your saved wallpaper. |

1. Select **Change wallpaper**. The default built-in image appears until you save one.
2. Choose a built-in image or upload a PNG, JPEG or WebP file up to 10 MB. The gallery previews your selection.
3. Select **Use this wallpaper** to save the image to your account.

For best results, use a 1920 by 1080 image. Wallpaper fills the screen without stretching, so its edges can be cropped on a differently shaped display.

If the gallery fails to load, check the connection, then close and reopen it. A rejected upload preserves your wallpaper.



## Set the time zone or language

| Setting | What it changes |
|---|---|
| **Time Zone** | **Server Default** displays timestamps throughout the interface in the server's local time zone. If times look wrong, search for your preferred zone. |
| **Language** | The choices here and in first-time setup use native names: English, Spanish, Simplified Chinese, Hindi, Arabic, French, Bengali, Brazilian Portuguese, Indonesian and Urdu. |

Oscova sets the text direction, then reloads the page so server and browser text use your language. Arabic and Urdu read right to left. The other languages read left to right.

- Text direction saves in this browser. To override it, open **Customization** and choose **Direction**.
- Reload the page if some interface text still shows the previous language. Saved agent instructions, prompts, file contents and chat history keep their original language.



## Check achievements, versions and licenses

| Control | What you can do |
|---|---|
| **Achievements and XP** | Turn this off to hide **Achievements** in the profile menu and the navigation award icon. The achievements page then opens chat, and badge notifications stop. |
| **About** | Include the Oscova Agents host and reusable framework versions shown here when reporting a bug or comparing installations. |
| **Credits and licenses** | Expand a third-party component to read its full license or notice. The bundled notices work offline and have no external links. |

Dashboard activity continues while achievements are off. Oscova keeps no permanent achievement record. Turning them back on restores your badges and experience points (XP) without replaying missed notifications.



## Delete saved conversations

Select **Delete Conversations** and confirm to remove all chats, chat attachments and chat memory from your account. This also stops your background shell jobs on the host, including jobs started by scheduled tasks. The button is disabled while General saves a preference or when you have no saved chats.

Your saved task definitions, agents, other files, credentials, providers, settings and separate memory files stay. **Resume recent chats** can reopen a chat once you create or open another one.

> **Caution:**
> You cannot undo deletion in the app. Export a backup first if you need the history.



## Related articles

In **Settings**, open **Preferences**, then **Notifications**, to pause bell alerts, show log warnings or control short sounds. Administrators can also show system errors. For an extra notice when a task succeeds, enable **Notify on completion** in the task editor.

- [Notifications](references/user-guide-settings-and-admin-notifications.md)
- [Files](references/user-guide-knowledge-and-files-files.md)
- [Profile](references/user-guide-settings-and-admin-profile.md)
- [Main agent chat](references/user-guide-chat-and-agents-main-agent-chat.md)
