# Manage Host services from a terminal

Operate scheduled tasks and MCP servers on an Oscova Host. Use logs, notifications and the Egress Audit to inspect activity.

## Run a scheduled task

Use the ID from `tasks list` to trigger a task or inspect a run.

| Command | What it does |
| --- | --- |
| `tasks list` | List scheduled tasks. |
| `tasks show <TASK_ID>` | Show one task's configuration. |
| `tasks runs <TASK_ID>` | List a task's recent runs. `--limit <N>` defaults to 20. |
| `tasks run-show <TASK_ID> <RUN_ID>` | Show one run's result. |
| `tasks trigger <TASK_ID>` | Run a task now. |
| `tasks delete <TASK_ID>` | Delete a task. |

## Connect MCP servers

An MCP server makes tools available to agents. Choose a connection type with `--transport http|stdio` or supply a full JSON definition.

| Command | What it does |
| --- | --- |
| `mcp list` | List MCP servers and their connected tools. |
| `mcp add` | Register a server and connect to it. |
| `mcp remove <SERVER_ID>` | Remove a server. |
| `mcp restart <SERVER_ID>` | Reconnect one server. |
| `mcp reconnect` | Reconnect every server. |

| Input for `mcp add` | Required options |
| --- | --- |
| HTTP | `--name`, `--transport http`, `--endpoint <URL>` |
| Standard input and output | `--name`, `--transport stdio`, `--command <EXECUTABLE>`. Repeat `--arg <VALUE>` for each argument. |
| JSON file | Use `--file <PATH>` for headers, environment variables or a working directory. |

Removing or reconnecting a server can stop work that uses it. Removal asks for confirmation. Restart and reconnect ask when the Host reports active work. Pass `--yes` to confirm unattended commands.

## Inspect logs, notifications and tool use

Filter one page of logs or Egress Audit entries at a time.

| Command | What it does |
| --- | --- |
| `logs files` | List the log files on the host. |
| `logs read` | Read one page of log entries. Filter with `--file`, `--level`, `--search`, `--page`, `--page-size`. |
| `logs clear --file <NAME>` | Empty one log file. `--file` is required. There is no clear-all. |
| `notifications list` | List notifications, newest first. |
| `notifications read <ENTRY_ID>` | Mark one notification read. |
| `notifications read-all` | Mark every notification read. |
| `notifications clear` | Empty the notification inbox. |
| `tools list` | List governed tools with their network scope and call budget. |
| `egress list` | Read one page of the Egress Audit ledger. Filter with `--page`, `--page-size`, `--from`, `--to`, `--kind`, `--source`, `--search`. |

Edit tool policies in the web UI, where you set the network scope and call limit together.

## Related articles

- [Agent tasks](references/user-guide-automation-agent-tasks.md)
- [Command-line examples](references/user-guide-getting-started-cli-examples.md)
- [Command line](references/user-guide-getting-started-command-line.md)
