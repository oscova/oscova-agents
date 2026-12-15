# Avatar Engine

Pair, save and preview live settings. Oscova reconnects after either program restarts. A new code is needed only after pairing resets.

## Connect and pair

- **Bridge URL** defaults to `http://127.0.0.1:11318`. **Shared** accepts other paired clients. **Exclusive** blocks them until Engine restart.
- **Connect** saves only URL and mode, then connects. **Start Avatar Engine** appears only for an offline installed local Engine. Avatar MCP shares pairing and connection in the same app-data directory.

## Save and apply

**Apply to Live Avatar** requires **Save Settings** and an online Engine. Section **Apply** sends only that draft. Sliders have number fields for precision. Select an avatar for live **Hair** and **Outfit** choices. **Apply Appearance** previews them. Save for later sessions.

## Place the message box

**Edit layout** shows the box within the selected Avatar screen resolution. **Apply Message Box** sends draft position, size and duration. Save for later sessions.

## Tune the avatar

- Visible lip sync requires nonzero **Speech Volume**. With **Browser and avatar** speech on one computer, set it to `1%` so you hear each reply once.
- **Clear files…** reports successful and failed deletions of cached Engine speech downloads.
- Save the emotion onset, duration and return settings. **Reset to defaults** changes only the draft until saved.
- **Shutdown Avatar** asks before closing the Engine at the current bridge URL.

## Related

- [Agents](settings.agents.md) - speak agent replies through the avatar.
- [Pair Avatar Engine](dialog.pair-avatar-engine.md)
- [Message layout](dialog.avatar-message-layout.md)
