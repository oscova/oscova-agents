# Agent plugin manifest

Put `.oscova-plugin/plugin.json` at the package root to publish skills, hooks or MCP servers. A skill-only manifest needs only a name.

```json
{ "name": "checklist" }
```

When several manifests exist, Oscova reads the first one it finds in this order.

1. `.oscova-plugin/plugin.json`
2. `.codex-plugin/plugin.json`
3. `.claude-plugin/plugin.json`

## Add a skill command

Create `skills/review/SKILL.md` to publish the `/review` chat command.

1. In the YAML header, set `name` to `review` and enter a `description`. The chat command menu shows the description beside `/review`.
2. Write the instructions in the file body.

## Declare hooks

Set the optional `hooks` field to one package-relative JSON filename, such as `hooks/events.json`. Native hook processes receive these environment variables.

| Variable | Directory |
|---|---|
| `PLUGIN_ROOT` | The installed revision of the plugin. |
| `PLUGIN_DATA` | The plugin's writable data directory. |

For installation and hook approval, see [Plugins](references/user-guide-settings-and-admin-plugins.md).
