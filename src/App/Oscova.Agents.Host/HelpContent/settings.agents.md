# Agents

Create specialized agents with their own instructions and access.

## Create and configure

- Use **Browse prebuilt agents** for starters. Plugins supply names, descriptions, setup guidance and optional built-in pictures. Refresh Agents before retrying an uncertain installation.
- **New Agent** immediately saves an agent named **Assistant**, numbered if needed, and opens its editor. Use `{{ user_nickname }}` for the user's preferred name. The editor omits the changing current-time variable, so allow a date/time tool when the agent needs the clock.
- Delegated agents may inherit their caller's shared folders. A Project chat grants its external folder on the selected computer.
- Host Shell appears only when the selected execution provider supports it, and scheduled tasks or delegated agents never receive it.
- Resolve callable-name conflicts before saving. Leaving or selecting **Back** asks whether to discard unsaved changes.

## Share safely

Review write tools, credentials and writable folders before sharing. Use `{{ user_context }}` for personal context. Save it separately and keep secrets out.

> Deleting an agent removes every user's chat and task references, including for agents you shared in the past.

## Share an agent file

**Export agent** downloads one `.oscagent`. It excludes chats, memory, tasks and private agent notes.

## Encrypted conversations

Unlock your vault for encrypted chats and task runs. Agent and task definitions, tool policies, personal context, system prompts and user settings are stored as encrypted files.

## Related

- [Main Agent](settings.main-agent.md) - configure the default agent.
- [Tools](settings.tools.md) - browse available tools.
- [Files](settings.files.md) - manage Library files.
- [Import agent](dialog.agent-import.md)
- [Context usage](dialog.context-usage.md) - inspect the current instruction estimate.
- [Choose picture or wallpaper](dialog.image-gallery.md) - change a saved agent's picture.
