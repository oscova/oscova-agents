# Notifications

Open **Settings > Preferences > Notifications** to choose which events appear in the bell and inbox and which actions play a sound. Changes save as you make them.



> **Note:**
> The bell is the notification icon in the navigation rail. The inbox is the saved list of notifications you can review later.

## Choose what reaches you

**Notification delivery** controls live interruptions and saved notices.

| Control or event | Delivery |
|---|---|
| **Mute all** | Pauses live bell alerts and disables other delivery controls. New and existing notifications stay in the inbox. Use the bell's clear action to empty it. |
| Task outcomes | Failures and skipped runs always send an inbox notice, except Vector Indexing skips for a missing embedding provider. Each task's **Notify on completion** toggle controls the additional success notice. |
| **Show log warnings** | Shows warnings from application logs. |
| **Show system errors** | Controls system-level error notifications. Only admins see it. |

Automatic task outcome notices contain stock status text and link to task details. Task entries show the task's name, and skipped-run notices state the stock skip reason.

Agent-initiated messages through `notification__notify` are separate. The agent picks the channel its instructions name, or the web app when none is named.

## Use the bell and inbox

The bell shows an unread marker while unread entries exist. Open it to review newest entries first and filter by **All** or **Tasks**.

Admins also get a **System** tab.



| Priority | How it appears |
|---|---|
| Normal | Shows an information, success, warning or error toast. Close it or wait four seconds. The full message stays in the bell. |
| Low | Appears in the bell and inbox without a toast. |

A task skipped because no chat model provider is configured uses low priority. Its **Needs attention** notice opens the run with its setup reason. Other skipped tasks show the ordinary toast unless their handler lowers priority. A Vector Indexing skip for a missing optional embedding provider appears only in task run history. Arrival sounds follow your sound and mute settings at either priority.

Selecting an entry marks it as read. Chat entries open their conversation, task entries open the task and recorded run, and harness or Avatar release entries open current update details. Other entries open a detail dialog with the title, status, timestamp and message.

Agent-initiated chat notifications show a generic notice. Open the linked conversation to read the private message, which is stored with your encrypted chats.

**Mark all read** keeps entries without the unread marker. **Clear notifications** removes saved entries without a confirmation prompt. For an admin, both actions also include visible system entries.

**View all** opens the larger inbox. It keeps the latest 50 entries for each user scope. Consecutive entries with the same kind, title, conversation link, task identifier and run identifier within one minute are combined, with the newest details retained. Notifications linking to different conversations, task runs or releases remain separate even when their titles match.

Harness and Avatar release checks run automatically at startup and every six hours. New releases notify the operator even when Avatar is absent from this computer. **Mute all** keeps these notices in the inbox while suppressing live alerts, and repeated checks and restarts do not announce the same release again. **Refresh** in the update dialog checks immediately. See [Update the installed application](references/user-guide-getting-started-cli-update.md) for installation and restart steps.

## Sound effects

**Sound effects** controls brief confirmation sounds for actions in the interface. Spoken audio is separate.

| Sound control | Effect |
|---|---|
| **Play UI sounds** | Turns all cues on or off. Turning them off disables volume and individual cue controls. |
| **Volume** | Sets one level for all cues. |
| **Sound cues** | Toggle **Send message**, **Enter chat**, **Response complete**, **Response error**, **Notification arrival**, **Starter prompt tap**, **Onboarding complete**, **Incoming call**, **Call connected** and **Call ended** individually. **Mute all** also silences **Incoming call**. |

## Practical setups

| Use case | Settings |
|---|---|
| Quiet daily work | Turn on **Mute all** to pause live alerts and review saved notices in the inbox. Turn **Notify on completion** off on tasks whose success does not need a notice. |
| Unattended automation | Leave **Mute all** off and keep **Notify on completion** on for tasks whose successful runs need a notice. For messages on a connected channel, name the channel in the task's instructions and keep the channel running. Admins who operate the host may also want **Show system errors** on. |

## Troubleshooting

| Problem | Action |
|---|---|
| Delivery controls are disabled | Turn off **Mute all**. |
| Volume or cue controls are disabled | Turn on **Play UI sounds**. |
| Show system errors is missing | Sign in with an admin account. |
| A success notice is missing | Check **Notify on completion** on the task. If live alerts are silent, check **Mute all** and review saved notices in the inbox. For agent-initiated messages, check that the instructions name the channel and that the channel is running. |
| The bell cannot load or a setting shows an error | Reload the page and retry after the connection recovers. |
| Cues stay silent | Confirm browser or operating-system audio is not muted. |

## Related articles

- [General settings](references/user-guide-settings-and-admin-general.md)
- [Agent tasks](references/user-guide-automation-agent-tasks.md)
- [Monitoring runs](references/user-guide-automation-monitoring-runs.md)
- [Logs](references/user-guide-settings-and-admin-logs.md)
