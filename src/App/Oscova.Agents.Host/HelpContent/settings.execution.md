# Execution

In **Settings > Agents & AI > Execution**, the operator selects where all accounts run shell commands and bundled skill scripts.

- **Host** (default) uses Oscova's operating-system account or the selected project's device account. Offline and agent-local-only runs reject Host commands because they cannot guarantee no network access.
- **Disabled** blocks commands and bundled scripts. Full access preserves Disabled and otherwise selects Host for that conversation.
- Installed, enabled environment plugins appear after restart and admission. Each device checks its prerequisites. Scripts need a runtime and invocation the selected environment supports.
- **Microsoft MXC**, installed by default, applies existing workspace and network permissions through native operating-system isolation. Execution requires supported native dependencies on-device.
- Select an **Execution environment** and wait for its automatic check. **Save** is unavailable during the check or if the environment is unavailable. Correct setup and reselect to check again.
- Optional Docker shows its image panel on selection. MXC shows its information panel. Host and Disabled have no plugin panel.
- Confirm interruption of affected active work before saving. Start a new run afterward. An unavailable saved environment stays selected. Enable its plugin and restart, or select and save another environment.

## Related

- [Skills](settings.skills.md): find, import, share, and remove skills.
- [Plugins](settings.plugins.md): install and enable optional environments.
