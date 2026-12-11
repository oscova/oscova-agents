# Notifications

**Notification delivery** covers work that finished, failed or needs attention. **Sound effects** controls volume and individual cues.

## Delivery and inbox

- **Mute all** pauses live bell alerts and disables delivery controls. New messages still reach the inbox.
- Failed and skipped tasks always reach the inbox except Vector Indexing skipped for a missing embedding provider, which stays in run history. Each task's **Notify on completion** controls its success notice.
- Enable **Show log warnings** for warnings. Admins can also enable **Show system errors**.
- Normal-priority toasts show the title. Low-priority messages reach only the inbox. A missing chat provider produces a low-priority **Needs attention** entry for a skipped task.
- Toasts disappear after four seconds or when you close them. The bell entry remains.
- Open the bell to filter, mark all read, clear entries or open settings. **View all** opens the larger inbox.

## Sounds and recovery

- Turn **Play UI sounds** on or off. **Volume** applies to every cue. Use **Sound cues** for individual switches.
- Check browser and operating-system audio if cues are silent. If saving or loading the inbox fails, reload and retry when the connection recovers.

## Related

- [General](settings.general.md) - set language, time zone, profile display, and cleanup options.
- [Notification inbox](dialog.notification-inbox.md)
- [Notification details](dialog.notification-details.md)
