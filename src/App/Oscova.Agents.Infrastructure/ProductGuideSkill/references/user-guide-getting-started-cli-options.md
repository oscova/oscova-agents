# Oscova CLI options

Global `oscova` options control the target Host, terminal output and prompts.

## Set options for one command

Every command accepts these options.

| Option | Meaning |
| --- | --- |
| `-H`, `--host <URL>` | Oscova host URL for client commands. |
| `--quiet` | Suppress informational output. Errors and requested data still print. |
| `--no-color` | Disable colour and ANSI styling. The `NO_COLOR` environment variable does the same. |
| `--no-interactive` | Never prompt. Commands that need input fail with exit code 4. |
| `--json` | Emit machine-readable JSON on stdout. |
| `-h`, `--help` | Print help for the CLI, a branch or a command. |
| `-v`, `--version` | Print the CLI version. |

## Choose the target Host

The first available source determines the Host URL.

1. `--host` on the command line.
2. The `OSCOVA_HOST` environment variable.
3. The `host` value in `~/.oscova/cli-config.yaml`.
4. The Host you last logged in to.
5. A running local Host discovered on its actual port.
6. The default local Host.

`status`, `stop` and `restart` use a running local Host before a saved login for another port on the same computer.

When no Host answers at a saved address on this computer, all commands use the local Host that runs on another port. Once you are signed in there, `oscova login` and commands that require a login also replace the old address in `cli-config.yaml`. The CLI always keeps an address from `--host` or `OSCOVA_HOST`.

The CLI validates the selected Host URL first. An invalid URL exits with code 4 before the CLI can try a saved local login.

If a command requires login and the selected Host lacks a token, the CLI can use a running local Host with a saved login. It saves that Host's URL when `cli-config.yaml` specifies a loopback address or leaves the Host unset. An explicit `--host`, `OSCOVA_HOST` or a saved non-loopback Host prevents this fallback.

## Save CLI preferences

The file `~/.oscova/cli-config.yaml` stores three settings: `host`, `default-agent-id` and `default-stream`.

| Command | Result |
| --- | --- |
| `config get [KEY]` | Print one CLI setting, or all of them. |
| `config set <KEY> <VALUE>` | Change one CLI setting. |

## Read command output

A long-running command shows activity, then leaves its result in the terminal.

| Result | What happened |
| --- | --- |
| Stop or restart requested | The request reached the Host. Verify the restart separately. |
| Task triggered | The task started. Check the run for its result. |
| Restore staged | The Host must restart to activate the restore. |

Use `--json` in scripts. JSON and JSONL retain their formats. Redirect a single configuration value to get its raw value.

## Interpret exit codes

Read the exit code after a command finishes.

| Code | Meaning |
| --- | --- |
| 0 | Success. |
| 1 | Internal failure, on the host or in the CLI. |
| 2 | Not authenticated. Run `oscova login`. |
| 3 | Authenticated but not allowed. |
| 4 | Invalid argument, missing required option or a prompt the CLI could not show. |

`oscova doctor` exits 0 even when a check fails, because reporting a broken environment counts as success. An invalid host address exits 4. Model diagnostics have their own [test exit codes](references/user-guide-getting-started-cli-components.md).

## Confirm destructive commands

These commands confirm before deleting or replacing data.

| Data | Commands |
| --- | --- |
| Chats | `threads delete`, `threads clear` |
| Tasks and skills | `tasks delete`, `skills remove` |
| MCP servers | `mcp remove` |
| Logs and notifications | `logs clear`, `notifications clear` |
| Environment | `environment restore`, `environment reset`, `environment recover` |

Pass `--yes` to confirm in a script. Without `--yes`, these commands exit 4 under `--no-interactive`. See the instructions for [`environment recover --yes`](references/user-guide-getting-started-cli-environment.md), [`environment erase`](references/user-guide-getting-started-cli-environment.md) and [Avatar removal](references/user-guide-getting-started-cli-avatar.md).

## Related articles

- [Sign in from the command line](references/user-guide-getting-started-cli-login.md)
- [Command-line examples](references/user-guide-getting-started-cli-examples.md)
- [Command line](references/user-guide-getting-started-command-line.md)
