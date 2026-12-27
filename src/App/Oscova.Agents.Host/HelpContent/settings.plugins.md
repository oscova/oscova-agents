# Plugins

Admins enable trusted plugin code, which runs in the Oscova process for all users' agents.

## Agent plugins

Install a personal plugin with `oscova plugins install`. Plugins marked **Managed by operator** are read-only and need no installation rights.

- **Share with users** lets everyone read the package. Turning it off removes managed copies and selections.
- Only the operator can share, and only plugins without a project restriction.
- **Update for users** publishes private edits. Changed hooks need fresh approval.
- **Update** replaces the package for every selected agent.
- **Review hooks** lists approvals by agent.
- **Uninstall** clears your selections. Your data, approvals and shared copies stay.

## Install and review

**Search plugins** filters installed entries. The information button shows manifest fields and diagnostics.

Validation checks a package's structure, not its safety.

## Channel plugins

Active channel plugins add their settings under **Channels**. Save them separately from activation.

## Apply changes

**Save Plugin Settings** stores **Load On Next Restart** choices. **Reset** discards edits. Restart when warned. **Active** means running.

## Plugins on project devices

Fix an unavailable device's setup issue, then select **Retry** in the operator notification.

## Uninstall a plugin

1. Turn off **Load On Next Restart** and select **Save Plugin Settings**.
2. If **Active**, restart first.
3. Select **Uninstall** and confirm.

> Uninstall removes this plugin's credentials for all users. Its settings and data remain.

## Related

- [Shared browser](shared-browser.md)
- [Tools](settings.tools.md)
- [Find plugins online](dialog.plugin-registry-browser.md)
- [Plugin details](dialog.plugin-details.md)
- [Review hooks](dialog.agent-plugin-hooks.md)
- [Agent plugin details](dialog.agent-plugin-details.md)
