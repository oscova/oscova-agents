# Agent plugin details

Check which revision of an agent plugin is running and choose which skills or hooks your selected agents can use.

## Review and control

- **Source** identifies the repository and revision.
- **Scope** identifies the selected agents and, for a project-specific plugin, the project.
- Turn individual skills and hooks on or off. The switches apply to every selected agent from the next turn.
- Type `/` in chat to find enabled skills for the addressed agent and project.
- **Not supported** lists the parts this host cannot run.
- **Uninstall command** appears only for plugins you installed yourself. Only the operator can withdraw a shared plugin.

> **Revoke approval** stops running hook processes immediately. All hooks then need approval in **Review hooks**.

## Related

- [Review hooks](dialog.agent-plugin-hooks.md)
- [Plugins](settings.plugins.md)
