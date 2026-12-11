# Workspace path safety

Use Oscova's workspace path contract when a tool reads or changes files. It translates stable agent-facing paths for host file operations. It also checks each marked argument against the active run's directory grants.

This contract is part of the reusable `Oscova.Agents` project. The supported extension points are `AllowedDirectory`, `WorkspacePathAttribute`, `WorkspacePathValidationMiddleware`, `PathHelper`, and `IWorkspaceFileAccess`.

## Keep translation and authorization separate

Translation identifies the host path behind an agent-facing path. Authorization checks whether the run may read or write it. Apply both checks:

1. Mark every file or directory parameter with `[WorkspacePath]` and the correct access mode.
2. Let `WorkspacePathValidationMiddleware` authorize the argument at invocation time.
3. Perform physical file operations through `IWorkspaceFileAccess`.
4. Apply the tool's own existence, format, size, content, and operation-specific checks.

Oscova includes `UseWorkspacePathValidation` in its agent pipeline. At each invocation, the middleware calls the directory resolver and finds marked parameters on the underlying tool method. It authorizes nonblank values before the tool runs.

For a `ChatClientBuilder` outside Oscova's pipeline, call `UseWorkspacePathValidation` yourself.

> **Warning:**
> The middleware denies nonblank `[WorkspacePath]` arguments when the allowed-directory list is empty. A standalone host must supply a current resolver for any permitted file access. Calling a tool method directly still bypasses invocation middleware.

## Describe resolved grants

`AllowedDirectory` describes one directory available to workspace-aware tools:

| Member | Meaning |
| --- | --- |
| `Value` | Resolved host directory path |
| `Label` | Human-readable name shown in workspace context |
| `Kind` | Source classification. Path resolution operates on `LocalPath` entries |
| `AccessMode` | `ReadOnly` or `ReadWrite` |
| `AgentPath` | Optional canonical file-tool alias and container mount target |

Resolve user-relative directory definitions to trusted host paths before adding them to the active list. Use a live `Func<IReadOnlyList<AllowedDirectory>>` where configuration can change, so prompt context, middleware, and tool resolution use the same grants.

The host combines selected managed workspaces, the agent's private directory, additional folder grants, and temporary run directories such as chat attachments. Each grant keeps its access metadata. For example, the Library workspace and chat attachments are read-only. The agent's private folder is read-write.

## Use the agent-facing path vocabulary

File tools accept stable logical roots in every execution mode:

| File source | Agent-facing root |
| --- | --- |
| Named managed workspace | `/workspace/<name>` |
| Agent private folder | `/self` |
| Additional or run-scoped directory | `/mnt/<label>` |

The agent private folder used the root `/private` before `/self`.

| Path or reference | Resolution |
| --- | --- |
| Reserved `private` root | Oscova refuses a relative `private/...` path or an ungranted `/private/...` path. |
| Native macOS path | A native path inside a granted folder under the system `/private` directory still resolves. |
| Stored chat artifact | Chat threads keep their stored paths. Opening an artifact maps the retired root to `/self` once, in `ArtifactFileAccessService`. |
| Markdown link | A native path under `/private` is read as an agent private folder path. Use canonical aliases for new links. |

To form a mount name, convert the workspace name or label to lowercase. Keep letters and digits. Replace runs of other characters with one hyphen and trim leading and trailing hyphens. Use `workspace` for an empty result. Reject duplicate effective mount paths before starting the run.

Assistant assigns the same `AgentPath` in every execution mode. The reusable framework also supports native-only grants without an alias, for which reverse projection returns the native path.

| Mode | `Value` | `AgentPath` | Shell address |
| --- | --- | --- | --- |
| Host on Linux | `/home/user/workspaces/research` | `/workspace/research` | `/home/user/workspaces/research` |
| Docker | `/home/user/workspaces/research` | `/workspace/research` | `/workspace/research` |

`RuntimeEnvironmentInfo.UsesHostPaths` identifies the shell namespace.

| Surface | Path behavior |
| --- | --- |
| Prompts and file-tool output | `PathHelper.ResolveToAgentPath` supplies canonical aliases in every mode. Directory rows include complete paths across pagination. |
| Shell | `workdir` resolves an existing granted directory on the executing device. Commands then use relative paths or root environment variables from the environment prompt. |
| Root variables | Native variables contain physical paths. Mapped variables contain mounted paths. Server roots beside a node project require server file routing, so node shell variables exclude them. |

Ordinary relative paths resolve against the operation's writable working directory in every mode. Oscova selects the file-tool base in this order:

1. The selected project in a project chat.
2. Without a project, the selected `default` workspace if writable.
3. Otherwise, the first writable local grant.

Use a bare relative path or full named alias. Oscova no longer supports the `/workspace` working-directory shorthand.

Built-in file and directory tools route granted workspace, private and attachment aliases to the server. They route `/project` to the selected project's device.

- The optional `environment` selects a different base for relative or native paths. With an alias, it must match the alias's owner.
- A native path alone cannot identify a device.
- Filename globs search the selected directory. An empty result identifies that directory without searching other roots.

Logical and mounted roots are matched exactly and case-sensitively. A leading slash is optional for file tools. Redundant separators and `.` segments are normalized before matching. A `..` segment inside a recognized logical route is rejected without falling back to the working directory. Unknown `workspace`, `private`, and `mnt` roots also fail instead of becoming relative subfolders.

Host containment follows the operating system's path behavior through `Path.GetRelativePath`, so Windows host paths compare case-insensitively while Linux host paths remain case-sensitive. Fully qualified native paths remain available when their physical directory is granted.

> **Important:**
> Never show the agent a path that cannot be resolved through `PathHelper.TryResolveToHostPath` or, in sandbox mode, is not mounted at that same path.

File, encrypted-file, directory, search, and PDF tools perform their file operations in the host process through one `IWorkspaceFileAccess` instance. In Docker execution, the shell receives bind mounts at the same agent-facing roots, with each mount set to read-only or read-write from its grant. Both surfaces therefore address the same bytes even though they execute in different processes.

Host placement alone does not make these surfaces equivalent. File tools remain bounded by path translation and workspace middleware. A host shell executes arbitrary commands with Oscova's operating-system account permissions, so its file and network reach is not contained by `AllowedDirectory` grants.

When a file operation returns a path to the model, project its authorized physical address through `PathHelper.ResolveToAgentPath`. Search, Library citations and indexing status, directory rows, file confirmations and offloaded results follow this contract. Artifact references are reauthorized against the producing agent's current grants. Native and alias file inputs remain accepted. Short aliases are not operating-system mounts in native execution.

## Understand the authorization checks

`PathHelper.ResolveAuthorizedHostPath` performs the checks used by workspace middleware:

1. Replace slash direction as needed and translate a matching agent-facing root.
2. Resolve relative paths against the working directory and normalize the result with `Path.GetFullPath`.
3. Require the normalized path to remain inside a local allowed directory.
4. Select the most specific containing grant when grants overlap.
5. Prefer `ReadOnly` when equal directory roots carry conflicting access modes.
6. Reject existing symlink or reparse-point segments beneath the selected root.
7. Require `ReadWrite` when the parameter declares write access.

Before rendering context or performing file IO, the host checks rooted logical aliases against other native grants in both containment directions. It rejects overlaps unless the alias reaches the same physical location.

On Linux, `/self` cannot identify agent private files while another grant uses a native `/self` folder. Remove that grant or move it to an unambiguous physical location.

Normalization blocks traversal such as `../../outside.txt` when it escapes the grant. Textual prefix checks are not sufficient because separators, `..` segments, rooted paths, and platform-specific path behavior can change the resolved location.

Missing target segments are allowed. This is necessary for tools that create a new file or directory. Existing inaccessible segments are treated conservatively as unsafe because their reparse-point status cannot be verified.

The grant root itself is trusted host configuration. The symlink check applies to path segments beneath that root.

## Keep physical operations inside the grant

A workspace process could replace an authorized descendant directory with a link before the tool opens it. `IWorkspaceFileAccess` holds the granted-root handle and opens each descendant relative to its held parent.

| Operation | Physical containment |
| --- | --- |
| Path traversal | The implementation rejects links. |
| Atomic write | It holds the destination parent open while publishing the write. The most specific grant applies, including a read-only grant inside a writable one. |
| Enumeration | It lists entries without following links. |
| Read | The returned stream owns the open file handle. Replacing the path cannot redirect the stream. |

Configured top-level grant roots and their ungranted ancestors remain trusted host configuration. Missing grant roots fail instead of being created. The boundary does not constrain a host process that can modify trusted configuration or access files outside workspace tools.

## Mark and resolve a tool path

This example follows the same pattern as the built-in read tools:

```csharp
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using Oscova.Agents;
using Oscova.Agents.Toolsets;
using Oscova.Agents.Workspace;

public sealed class NotesToolset(
    Func<IReadOnlyList<AllowedDirectory>> workspaceResolver) : IAgentToolset
{
    private readonly IWorkspaceFileAccess _files = new WorkspaceFileAccess(workspaceResolver);

    [AgentTool]
    [DisplayName("read_note")]
    [Description("Reads a text note from an approved workspace.")]
    public string ReadNote(
        [WorkspacePath(Access = WorkspacePathAccess.Read)]
        string path)
    {
        using Stream stream = _files.OpenRead(path);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
```

1. Middleware authorizes `path` before `ReadNote` runs.
2. `WorkspaceFileAccess` snapshots the same live resolver, repeats authorization, and returns a stream already open under physical containment.
3. For a write, use `WorkspacePathAccess.Write` and call `IWorkspaceFileAccess.Write`.

If your tool embeds more paths inside another argument, such as patch text or a manifest, middleware cannot discover those nested values. Parse them, normalize them, and authorize every target explicitly with `ResolveAuthorizedHostPath` before performing IO.

`CodingToolset.ApplyPatch` resolves `base_directory` through the same logical aliases. Paths inside the patch remain relative to that selected base directory. To patch another workspace, select its alias as `base_directory` and keep patch entries relative to it.

## Handle failures

Workspace checks can report these conditions before the tool body runs:

| Condition | Result |
| --- | --- |
| Path cannot be resolved or is outside every grant | `UnauthorizedAccessException` from authorization |
| Existing symlink or reparse-point hop | `UnauthorizedAccessException` |
| Descendant directory replaced during an operation | The operation fails or continues on its already opened file or directory, without following the replacement |
| Write requested in a read-only grant | `UnauthorizedAccessException` |
| Invalid platform path syntax | The normal path-format exception from .NET |
| Blank or omitted marked argument | Middleware skips it. The tool must enforce whether it is required |
| Missing file or directory inside a grant | Authorization succeeds. The tool decides whether absence is valid |

Keep errors actionable, but report the agent-facing input rather than a newly discovered host path. Use `PathHelper.SanitizeForLog` before placing an untrusted path in logs so control characters cannot inject log lines.

## Treat MCP execution as a separate boundary

`[WorkspacePath]` protects tool methods invoked through Oscova's function middleware. It does not inspect filesystem behavior inside an MCP server or another external process.

STDIO MCP servers can run in either environment:

| Environment | File access |
| --- | --- |
| **Host process** (default) | The server runs with Oscova's host permissions. Workspace middleware cannot confine its internal file access. |
| **Docker sandbox** | The shared sandbox image mounts the current user's managed workspaces read-write under `/workspace/<name>`. The mounts grant server-level access independently of the active agent's `AllowedDirectory` list. |

Choose the MCP execution environment and server configuration as an independent trust decision. HTTP MCP servers access files only through whatever capabilities their remote endpoint provides.

## API reference

- AllowedDirectory
- WorkspacePathAttribute
- WorkspacePathValidationMiddleware
- PathHelper
- IWorkspaceFileAccess
- WorkspaceFileEntry

## Related articles

- [Toolsets](references/developer-guide-toolsets-toolsets.md)
- [Tool Policies](references/developer-guide-governance-tool-policies.md)
- [Workspaces](references/user-guide-concepts-workspaces.md)
- [MCP Servers](references/user-guide-connections-mcp-servers.md)
