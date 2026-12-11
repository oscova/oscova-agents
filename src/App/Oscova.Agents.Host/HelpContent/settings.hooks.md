# Hooks

Outbound hooks call commands or HTTP endpoints on events. Task webhooks accept external task triggers. Rows group status with name, handler type and timeout with target, including labelled groups on narrow screens.

## Configure outbound hooks

- Select **Add hook** or edit a hook's handler and events. **Task start**, **User prompt submit** and **Before tool use** can block work.
- Hook infrastructure failures deny blocking events and allow observe-only events before individual **Failure mode** settings apply.
- Select **Save hooks** after visual edits or **Apply JSON**. Payloads include identity and status and omit prompts, attachments, tool arguments and task results.

> Only Admins author command hooks. They run unsandboxed in Oscova's host process with its full environment and script-level machine access. Payloads can contain sensitive run data. Trust every command and HTTP destination.

## Manage access and secrets

- Select **Create API key** for external task triggers. Disable or delete a key to stop its integration.
- For **409 Conflict** with an unlock message, unlock the task owner's Vault Password.
- Save outbound HTTP secrets before selecting them in **Secret headers**. Remove saved hook references before deleting a secret.

## Related

- [Agent Tasks](agent-tasks.md) - enable task webhooks.
- [Credentials](settings.credentials.md) - user-scoped secrets.
- [Configure outbound hook](dialog.hook-editor.md)
- [Create task webhook API key](dialog.hook-api-key-editor.md)
- [Save outbound hook secret](dialog.hook-secret-editor.md)
