# Plugins

Admins enable trusted plugin code for all users' agents. Narrow screens group activation and detail controls under labels.

## Agent plugins

Install a personal plugin with `oscova plugins install`. You can select a read-only plugin marked **Managed by operator** without installation rights. Selections apply on the next turn.

- **Share with users** lets everyone read the whole package. Only the operator can share a plugin, and only if it has no project restriction.
- **Update for users** publishes private edits. Changed hooks need fresh approval.
- Uninstalling your copy leaves the plugin shared. Turn off **Share with users** to remove managed copies and selections. Each user keeps their data.

**Update** replaces the package for every selected agent. **Review hooks** lists approvals by agent. **Uninstall** clears your selections and keeps your data and retained approvals.

## Install and review

Filter installed entries with **Search plugins**. The information button shows manifest fields and diagnostics.

Package validation checks structure, not signatures, reputation, or safety. Enabled plugins run in the Oscova process.

## Channel plugins

Active channel plugins add their own fields to a shared **Channels** panel. Save channels separately from activation.

Google Workspace and Microsoft Graph are optional. Connect each separately in **Connected Accounts**. Removing one leaves the other available after restart.

## Apply changes

**Save Plugin Settings** stores **Load On Next Restart** choices. **Reset** discards draft toggles. Restart when warned. **Active** means running.

## Plugins on project devices

Device rows show preparing, ready or unavailable. Fix setup issues and select **Retry** in the operator notification.

## Uninstall a plugin

1. Turn off **Load On Next Restart** and select **Save Plugin Settings**.
2. If **Active**, restart and return to Plugins.
3. Select **Uninstall** and confirm.

> Uninstall removes this plugin's credentials across users. Other credentials, settings and data remain.

## Related

- [Shared browser](shared-browser.md) covers the Browser plugin's chat Workspace viewer, file transfers and interaction limits.
- [Tools](settings.tools.md) - view capabilities currently available to agents.
- [Find plugins online](dialog.plugin-registry-browser.md)
- [Plugin details](dialog.plugin-details.md)
- [Review hooks](dialog.agent-plugin-hooks.md)
- [Agent plugin details](dialog.agent-plugin-details.md)
