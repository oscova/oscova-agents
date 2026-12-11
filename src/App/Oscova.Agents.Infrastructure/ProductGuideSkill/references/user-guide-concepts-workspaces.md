# Workspaces

Use named workspaces to review which files an agent can access. An agent sees only managed workspaces and additional folders granted in its settings or task run scope.

A managed workspace is a folder inside your private Oscova file area. The grant excludes the rest of your user-data folder and your browser downloads folder.

## Understand the file-access sources

The source of a file determines how a run receives access.

| Source | How it is granted | Access |
| --- | --- | --- |
| Managed workspace | Select it under **Workspace Folders** | Read and write, except Library |
| Agent private folder | Added automatically for that agent | Read and write |
| Additional folder | Add it under **Additional Folder Access** | Your selected mode |
| Run attachment | Attach it to the current chat | Temporary read-only access |

- New main agents start with the **default** workspace selected. Other agents and custom task scopes use their own saved selections, so review their grants separately. Existing agents keep their saved workspace choices.
- The agent's private folder stores that agent's working documents, notes and progress records.
- The managed **Library** workspace is always read-only to agents. Selecting it also enables Library Search. Manage Library files through **Settings > Files** so indexing stays synchronized.
- Choose **External** for an existing folder on the Oscova host, or **Managed** for a folder inside your private Oscova user area. Give every additional folder a label and choose **Read Only** or **Read & Write**. Prefer read-only for reference material.

## Use agent-facing paths

Use the same aliases with file tools in every execution mode.

| Source | Agent-facing path |
| --- | --- |
| Managed workspace | `/workspace/<name>` |
| Agent's private folder | `/self` |
| Additional folder | `/mnt/<label>` |
| [Shared folder](references/user-guide-knowledge-and-files-shared-folder.md) | `/shared` when both the agent and its user have access. |

Labels and workspace names are normalized for mount paths: repeated punctuation becomes a hyphen and letters become lowercase. Saving is blocked when two entries under the same mount root normalize to the same path.

Oscova also rejects a configuration when a stable path could mean a different native host folder. On Linux, for example, an additional grant for a physical `/self` folder conflicts with the agent private folder that uses the `/self` stable path.

Choose a different physical folder or remove the conflicting grant. Renaming its label does not change the physical conflict.

| Operation | How to address the file |
| --- | --- |
| Workspace Access, listings, search and Library results | Use stable paths in every execution mode. Each directory entry has its complete path, even on a page without its parent folders. |
| Shell commands | Select a folder with `workdir`. Use relative paths or the root environment variables from the agent's environment context. |
| Project on another computer | File and directory tools route granted workspace and private aliases to the server, and `/project` to the project computer. Relative paths default to the selected project. The project computer's shell cannot access server workspace paths. |
| Filename alone | Uses the run's writable working directory, normally the selected default workspace or first writable grant. To choose another destination, use a path. For example, `self/drafts/outline.md` goes in the agent's private `drafts` folder. `workspace/research/outline.md` goes in your research workspace. |

File tools run in the host process, resolve the agent-facing path to an approved host path and perform host file operations there.

Container-sandboxed shell commands see the same files through bind mounts. A Docker sandbox therefore isolates command execution, while path grants remain the file-access boundary shared by both surfaces.

MCP servers have their own execution environment and permissions. Review the server configuration as well as the agent's tool selection before trusting an MCP tool with files.

## Know what containment blocks

Oscova checks the path again when a file tool runs. It rejects:

- paths outside the run's approved directories.
- `..` traversal that resolves outside a grant.
- symlink or reparse-point hops beneath an approved root.
- writes inside a read-only grant.

When grants overlap, the most specific matching directory controls access. If the same path has conflicting modes, read-only wins.

This enforcement does not make every tool safe. Host shell commands use Oscova's operating-system account permissions. File-tool grants do not confine them. Tools must mark file parameters for workspace validation. Commands and external programs retain the permissions of their configured execution environment.

## Edit files in chat

1. Open **Workspace** in chat and select a file through **Files** or **Artifacts**.
2. For supported writable text, select **Edit**. Use **Save** to write your changes or **Cancel** to abandon the edit.

- Saving uses current folder permissions and the original computer, including connected node projects. Read-only grants remain read-only. Successfully decrypted `.enc` text stays encrypted after saving.
- Files and artifacts share document tabs in Workspace. Hiding the panel or switching tabs retains unsaved drafts. Closing a dirty tab or replacing the chat or file-root scope asks you to save, discard or cancel.
- If another writer changed a file, you can explicitly overwrite it or confirm reloading the latest text. See [Edit a workspace file](references/user-guide-chat-and-agents-main-agent-chat.md) for limits and recovery.

## Troubleshoot file access

| Check | What to do |
| --- | --- |
| Grant | Confirm the workspace or folder is selected for the current agent or task scope, and save the agent after changing grants. |
| Tools | Confirm the agent has an appropriate file or PDF tool. |
| Path | Use the agent-facing path shown for the current execution mode. |
| Write access | Check whether the grant is read-only before requesting a write. |
| Label collision | Rename labels that collide after mount-name normalization. |
| Native path conflict | If the run reports a native path conflict, remove the conflicting grant or choose a different physical folder. |
| Library search | For Library search problems, manage files through **Settings > Files** and check indexing status. |
| MCP file access | For MCP file problems, review that server's host or Docker execution environment. |

## Related articles

- [Files](references/user-guide-knowledge-and-files-files.md)
- [Library search](references/user-guide-knowledge-and-files-library-search.md)
- [Shared folder](references/user-guide-knowledge-and-files-shared-folder.md)
- [Main agent settings](references/user-guide-chat-and-agents-main-agent-settings.md)
- [MCP servers](references/user-guide-connections-mcp-servers.md)
