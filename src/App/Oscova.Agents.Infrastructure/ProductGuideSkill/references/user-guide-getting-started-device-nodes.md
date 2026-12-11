# Run projects on another computer

Connect a node to run project file and shell tools on another computer. Oscova Agents keeps your account, agents, conversations and workspaces on the server. Use a browser on the project computer, your phone or another device.

The node is the `oscova node` process on the project computer. It enrolls once with your central account and executes project work sent by the server.

## Start the server

1. As operator, start Oscova with `oscova start` and create the user accounts. You can use the same operator account on both computers.
2. Review each regular user's permissions in the user editor. Projects, Workspace shell and Project shell start enabled for new regular users. You can change each separately.

## Connect your computer

1. Install the same Oscova release on the project computer:
   
   ```bash
   dotnet tool install --global Oscova.Agents.App
   ```

2. Start the node with the server URL your operator provides and a recognizable name:
   
   ```bash
   oscova node --host http://server-address:port --name "Barry's laptop" --allow-http
   ```

3. Approve the displayed sign-in request in a browser using your own central account. The terminal shows the connection and permission state.

4. On later starts, run the same command to reuse this computer's enrollment.

> **Warning:**
> `--allow-http` explicitly accepts unencrypted credentials, commands and file contents. For an existing HTTPS endpoint, use its HTTPS URL and omit the option. Oscova checks certificates using operating-system trust rules and does not provision them.

- Keep the terminal open for foreground use. Ctrl+C stops the node and requests cancellation of its managed work.
- Start the node manually after a reboot or process exit. Oscova does not install automatic startup. A sleeping or powered-off computer cannot serve project requests.
- To replace a revoked enrollment, use `--enroll` and approve again in the browser. Replacement creates a new device identity. Existing projects keep their previous identity, so add them again under the newly enrolled device.

### Run the node in the background

Add `--detach` to keep the node running after closing the terminal, then control it from the same computer:

```bash
oscova node --host http://server-address:port --allow-http --detach
oscova node status --host http://server-address:port
oscova node stop --host http://server-address:port
```

| Operation | Behavior |
| --- | --- |
| Detached start | Reports success after the node connects. Starting the same enrollment twice keeps one connection. |
| Status | Distinguishes connected, reconnecting and stopped. |
| Stop | Works while the server is offline and preserves enrollment for the next launch. |

## Add a project

1. In the chat list, select **Add project**.
2. Choose the connected computer.
3. Enter a name and the absolute path of an existing folder on that computer, then save.



Install Git and the project's required build tools on that same computer. Regular users require Projects permission and a connected project-capable node. The operator can also select a folder on the server.

Project file tools and shell commands run on the selected computer. Explicit server-workspace file requests use your own central workspace. Choosing a folder in the Files panel changes only the preview. It does not move shell execution.

Project shell requires the operator's project-shell permission. Project selection provides no operating-system isolation.

| Project shell mode | Execution |
| --- | --- |
| **Host** | Runs with the node process's operating-system permissions. |
| **Docker** | Runs in Docker on that device. If Docker is unavailable, the command stops without switching to Host mode. |
| **Disabled** | Permits file tools without shell access. |

## Permissions and disconnections

The operator can change execution permissions while you are connected. Oscova stops accepting affected calls and requests cancellation of affected calls and managed background jobs in progress. Changes already made remain in place.

| Connection state | What happens |
| --- | --- |
| Missing acknowledgement | If a node does not acknowledge a permission update or conversation cleanup within 10 seconds, the server disconnects it so account administration can continue. A forced disconnect does not prove the remote processes stopped. Inspect the node terminal and running work before continuing. |
| Offline node | Project history stays visible. Project actions are unavailable. |
| Server outage | A running node keeps trying to reconnect during a server outage and refreshes permissions when reconnected. Oscova does not run project operations on the server or replay interrupted writes. If the node process has stopped, start it again, inspect any files changed before the interruption and retry deliberately. |

## Project artifacts and files

The Artifacts panel identifies workspace and project outputs separately. Select a project artifact to preview Markdown, text, raster images or PDF, or download its current contents from the owning device.

| File or device state | What you can do |
| --- | --- |
| Text up to 512 KiB | Preview inline. Download larger files and unsupported preview types. |
| HTML or SVG | View HTML as text. Download SVG. |
| Device offline, access revoked or file removed | The viewer reports the file unavailable. Restore access or start the node, then reopen the preview. Files stay on their original computer, with no server-side offline copy. |
| Workspace artifact | Access it from your central workspace. |

Accounts and configuration stay central. Oscova transfers a skill's bundled files when its script runs on a node project.

Personal STDIO MCP connections run on their assigned device, where you install the required program. Shared central connections and HTTP connections stay on the server. Sharing a tool does not give its service implicit access to a laptop's files.

## Related articles

- [Skills](references/user-guide-knowledge-and-files-skills.md)
- [MCP servers](references/user-guide-connections-mcp-servers.md)
