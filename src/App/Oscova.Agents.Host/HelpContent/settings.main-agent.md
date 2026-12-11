# Main Agent

Set the default instructions and access when chat, Discord, Telegram or Slack has no available custom agent selected.

## Shape behavior

Set the required name, description and system instruction. Insert `{{ user_nickname }}` for your preferred name. The editor omits the changing current-time variable. Allow a date/time tool for clock access.

- **Default Model Provider** serves the main agent's messages and tasks left on **Use agent default**. **Use app default** falls back to the app-wide provider.
- **Use chat model when joining another agent's chat** is off by default.
- Set compaction, **Enable Memory**, **Enable Task List**, **Use subagents** and **Goal max iterations**. **Local only** blocks cloud models and internet tools for this agent.

Unlock your **Vault Password** before using encrypted chats or task runs.

## Choose access

- **Allowed Tools** controls tools and approvals. General-purpose tools and **Tool discovery** start enabled. New main agents include unpinned saved-chat listing. Existing agents select it manually.
- Filter with **Show enabled tools only**. **Agent Tools** selects exposed agents and **Skills** selects imported packages.
- Name a workspace for files outside the default. Library adds read-only search. **Shared folder** starts selected with read/write access for permitted users at `/shared`.
- Projects grant external folders. Project shell uses the selected computer's native project path.
- Select **Save** in the save bar. Active replies keep their settings. Leaving prompts before discarding edits.

## Related

- [Agents](settings.agents.md) - create custom agents.
- [Instructions](settings.prompts.md) - edit shared prompt templates.
- [Context usage](dialog.context-usage.md) - inspect the current instruction estimate.
- [Choose picture or wallpaper](dialog.image-gallery.md) - change a saved agent's picture.
