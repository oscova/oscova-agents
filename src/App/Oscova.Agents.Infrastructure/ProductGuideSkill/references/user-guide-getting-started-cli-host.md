# Control the Oscova Host

`oscova start` launches the Host, the process that runs Oscova Agents. Device nodes connect other computers for project work.

## Control the Host or a device node

| Command | What it does |
| --- | --- |
| `start` | Start the Host in the foreground. Add `--detach` to run it in the background. Set its listening address and port with `--host-bind <HOST>` and `--port <PORT>` (1 to 65535). |
| `oscova stop` | Stop the local Host you control and Avatar MCP, then wait for both to exit. An Avatar Engine started through Oscova keeps running, and the result says so. Already-stopped services report a normal stop. Remote targets require an authorized CLI login. |
| `restart` | Restart a running Host only. The Host continues in the background, and a terminal that ran it in the foreground returns to its prompt. |
| `status`, `st` | Show whether the Host runs, its addresses and your CLI login. The state also says when Oscova is starting, stopping or updating. **Restart required** says whether a restart would apply a saved change. |
| `version` | Show the CLI version and, if reachable, the host version. |
| `doctor` | Run read-only diagnostics on the CLI, its host connection and its credentials. |
| `node --host <url> --name <name>` | Connect this computer for project work after browser approval. Add `--allow-http` to consent to unencrypted HTTP and `--detach` to continue after closing the terminal. |
| `node status` | Show whether this computer's enrolled node is connected, reconnecting or stopped. |
| `node stop` | Stop this computer's node and its managed work while keeping enrollment. Works while the server is offline. |

## Follow startup progress

Foreground `oscova start` stays attached. Press Ctrl+C to stop Oscova and return to the prompt. An interactive colour terminal shows the address and process ID on the **Oscova is ready** card. When listening on every interface, the Host prints a loopback address for the local browser.

A second `oscova start` says that Oscova is already running and shows its address. If another program uses the port, startup fails and names the address. Close that program, or start the Host on another port with `oscova start --port <PORT>`.

| Startup mode | What you see |
| --- | --- |
| Detached | The terminal shows the [first-start questions](references/user-guide-getting-started-cli-install.md) and component progress. Preparation has no time limit. The Host then has 90 seconds to report readiness. Cancellation or failure stops the launched child process. |
| Plugins to install | One row per package. The bar counts completed attempts, regardless of bytes. A failed component does not stop startup. [Plugin recovery](references/user-guide-settings-and-admin-plugins.md) |
| Redirected, `--no-color` or `--no-interactive` | Plain lines replace the live display. Redirected or non-interactive startup prints `Oscova is running at <URL> (pid <PID>).` |
| `--quiet` or `--json` | Startup suppresses component feedback and the readiness message. Neither mode asks the first-start questions. |

## Diagnose a database startup failure

`oscova start` and `oscova start --detach` report the failure cause and system log location. Check that log before choosing a remedy.

| Cause | Next step |
| --- | --- |
| Unsupported migration history | Oscova refused the database migrations. Use a compatible release or a corrected release containing the required migrations. Updating or reinstalling preserves data without repairing missing migrations. A version change alone cannot confirm readiness. |
| Interrupted application update | Run `oscova update status` and follow its recovery instructions. |
| Another interrupted environment operation | Run the recovery command shown for that operation. Ordinary database failures create no recovery copy. |

## Related articles

- [Device nodes](references/user-guide-getting-started-device-nodes.md)
- [Manage the Oscova environment](references/user-guide-getting-started-cli-environment.md)
- [Command line](references/user-guide-getting-started-command-line.md)
