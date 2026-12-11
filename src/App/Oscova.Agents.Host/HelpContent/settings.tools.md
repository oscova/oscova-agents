# Tools

Set per-user network classifications and 24-hour call limits for known tools. Select tools separately in agent or task settings. Identifiers appear beneath names. Narrow screens group the same policy controls under labels.

## Find and govern a tool

- Search by tool name, server or qualified name, or filter the catalogue by server.
- **Internet** shows effective network classification. **Blocked** means global offline mode blocks that Internet tool. Classification does not sandbox a host process.
- **Policy** shows default or custom rules and quota usage. Open its row action to change policy for future runs. Saving does not select the tool for any agent.
- Choose **Auto-approve** only for unattended use with the agent's full configured access.

> With host execution enabled, auto-approved shell commands can change the machine running Oscova.

## Resolve a blocked call

- Confirm the agent or task selected the tool, then check global Offline mode and the agent's **Local only** setting.
- Check for **Deny** in agent approvals and review quota usage and the reported UTC reset time.
- If file tools fail, check for an inaccessible or replaced folder under Workspace Access.

## Related

- [Agents](settings.agents.md) - select tools for custom agents.
- [Privacy](settings.privacy.md) - control offline runs.
- [Tool policy](dialog.tool-governance.md)
