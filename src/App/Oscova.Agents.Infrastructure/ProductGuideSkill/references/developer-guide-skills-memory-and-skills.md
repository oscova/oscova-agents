# Memory and skills

Memory supplies durable, user-specific context. Skills give agents reusable knowledge, reference files, assets, and optional script-backed procedures without loading every instruction into the base system prompt.



> **Note:**
> Progressive disclosure loads detailed guidance only when the agent needs it. The starting prompt omits those details.

> **Note:**
> A skill is a folder with a `SKILL.md` file that declares a name and description. It can include resources or scripts for the model to load on demand.

## Runtime boundaries

Oscova builds active-agent context in this order, omitting providers that do not apply:

1. Environment, including the loaded knowledge indexes
2. Ordinary-tool exposure
3. The agent's standing instruction
4. Browser guidance, when applicable
5. Exposed agent tools
6. Assigned skills
7. Library
8. Task list
9. Request-specific providers

The standing instruction, environment prompt, skills prompt, and compaction prompt have separate responsibilities:

| Instruction or prompt | Responsibility |
| --- | --- |
| Agent's system instruction | Renders user, time, agent, and shared-agent personal-context variables. |
| `prompts/environment.md` | Loads the memory index, the last two daily logs, and the private notes index with `read_enc_file`. |
| `prompts/skills.md` | Advertises assigned skills. Keep the framework's `{skills}` placeholder. |
| `prompts/compaction.md` | Tells the chat reducer how to summarize older conversation messages. |

Compaction does not replace persistent memory or skill disclosure. It preserves system messages and reduces non-system conversation history only when the configured history budget is crossed.

Conversation recall tools and skills are added only when the definition is the active requested agent. A definition invoked through agent-as-tool keeps its instruction, ordinary tools, workspace policy, model, and compaction setting, but it does not receive conversation recall or skills during that delegated build. Running the same definition directly makes it active and restores them.

## Knowledge contract

`KnowledgeToolset` binds an `EncryptedKnowledgeStore` to the folder the model names, resolved through `PathHelper` against the run's allowed folders. The key comes from `OperatorVaultAccess` for that path: the operator's key in `/shared`, the user's key elsewhere. A plugin can construct the store on any root it owns. No code treats one folder, document or field specially.

| Folder | Holds | Loaded by `prompts/environment.md` |
|---|---|---|
| `/workspace/knowledge/memory` | Lasting user facts at the top level, detail in topic paths, `daily/<yyyy-MM-dd>` logs | First 100 lines of the index, last 100 lines of today and yesterday |
| `/workspace/knowledge/backlog` | To-dos with `added`, `state`, `assignee` and `completed` fields | Nothing. Night Shift and Morning Brief find them |
| `/self/notes` | A private agent's behavioral lessons | First 100 lines of the index |
| Conversation memory | Indexed chat excerpts behind the memory switch | Nothing. `memory__search` and `memory__get` read them |

The decrypted document follows Open Knowledge Format v0.2. It starts with YAML frontmatter containing a nonempty string `type`, followed by Markdown.

- Document IDs are folder-relative paths without `.md`. The agent chooses new IDs explicitly and reads existing IDs from indexes or find results each run.
- Save returns the canonical ID and logical Markdown reference. References start at the folder root (for example, `/design/details.md`), so copied links work in nested documents.

Frontmatter is an extensible metadata object. Title and description improve discovery. Updates preserve unsupplied top-level fields, including their nested values. Agent writes cannot supply `generated` or `verified`. The runtime records its actual writer and write time without claiming verification.

Vault protection and backup policy apply to `.md.enc` files at rest. Root and nested `index.md.enc` files derive from saved documents. Only the root declares `okf_version: "0.2"`.

- Markdown links disclose details on demand. Reads resolve contained references and report missing targets. They never fetch external links or recursively load linked bodies.
- Editing through **Files** is an ordinary encrypted file edit. The next knowledge save in that folder rebuilds its indexes.

Prompt and task templates load knowledge with `read_enc_file "<path>"` and `read_file "<path>"`.

| Template input | Behavior |
| --- | --- |
| `offset` | Starts at 1. A negative offset counts from the end. |
| `limit` | Defaults to 2000 lines. |
| Missing, undecryptable, or unauthorized file | Renders empty. The renderer never treats returned text as a template. |
| `current_date` | Renders the user's local date as `yyyy-MM-dd`. |
| `current_date days: -1` | Renders yesterday. |

- `knowledge__find(folder, query?, where?, offset?)` lists 20 documents per page with ID and frontmatter. A `query` uses the store's lexical best-match ranking, otherwise file-name order. `where` is equality on any frontmatter field.
- `knowledge__read(folder, document?)` reads one document, or the folder's index when `document` is omitted. A topic index is `document: people/index`.
- `knowledge__save(folder, document, frontmatter?, content?, mode?)` creates or changes one document and refreshes the indexes. Without `content` it changes only the given frontmatter of an existing document. `content` for an existing document needs `mode: append` or `mode: replace`. Given frontmatter applies in every mode. A new document needs a nonempty `type`.
- `knowledge__delete(folder, document | where | all)` takes exactly one scope and refreshes the affected indexes. It requires approval unless the tool is set to auto-approve. Deletion leaves the document's existing version IDs intact. Each changed index records its own version.
- `memory__search(query, maxResults)` and `memory__get(threadId)` retrieve indexed conversation excerpts. Search defaults to 5 results. Values below 1 use 5, values above 50 use 50.

Daily Memory and Dreaming run without handlers. Each finds its last completed run with task list and inspect, then reads chats with chat history list and read using `since`.

| Task | Tools and scope |
| --- | --- |
| Daily Memory | Adds `knowledge__save`. |
| Dreaming | Adds `knowledge__find`, `knowledge__read`, and `knowledge__save`. |

Both use only the `knowledge` workspace. Their instructions restrict them to their folders. Vector Indexing retains its deterministic owner.

## Skill disclosure

Oscova uses the same file discovery rules for Settings, Import and agent runs. Each agent receives only its assigned skill names and descriptions.

The provider implements progressive disclosure in this order:

1. It advertises available names and descriptions, ordered by ordinal skill name, in the starting instructions.
2. `load_skill` accepts an exact skill name and returns the complete `SKILL.md` plus authoritative `<available_resources>` and `<available_scripts>` lists.
3. `read_skill_resource` accepts the exact skill and relative resource names and returns that resource's UTF-8 text.
4. `run_skill_script` accepts exact skill and script names plus an optional JSON array of string arguments.

Oscova disables approval for the two read-only tools, `load_skill` and `read_skill_resource`. `run_skill_script` remains approval-required. Its approval covers the whole script invocation. Commands inside the script are not approved separately. All three functions are present when the provider has at least one assigned skill. A skill with no scripts advertises an empty scripts list rather than making up a script name.

The operator's installation-wide execution selection controls ordinary shell commands and file-skill scripts for every account.

| Selection | Effect |
| --- | --- |
| Host (default) | Uses the operating-system account running Oscova or the selected project's device. |
| Installed execution plugin | Supplies another environment, such as Microsoft MXC or Docker. |
| Disabled | Exposes no script extensions or shell execution. |

Each run snapshots the selection. If it changes, subsequent shell launches in that run fail without switching targets.

Host execution is rejected during Offline or agent-local-only runs because it cannot enforce network isolation. Scripts require an interpreter and invocation supported by the selected environment. For Docker, put the interpreter and dependencies in the image and use a shebang such as `#!/usr/bin/env python3` for an executable script. Tools installed on the host are not automatically present in that image.

Blank or unknown names return an error that identifies the missing skill, resource or script. Cancellation flows through file reads and script execution. A managed skill retains the publication version captured when the agent was built.

Import and settings changes invalidate cached agents so the next build picks up new assignments and files.

## File discovery and validation

`SkillDiscoverer` is the shared file metadata reader. It searches the skills root and two child levels for `SKILL.md`, then requires:

- YAML frontmatter delimited by `---`.
- A lowercase letter/digit/hyphen name no longer than 64 characters, with no leading, trailing, or consecutive hyphens.
- A description no longer than 1,024 characters.
- A name that matches the parent directory after Unicode NFKC normalization.

Candidate directories are sorted case-insensitively before parsing. Duplicate names therefore keep the first alphabetical directory, and the returned list is ordered by name.

Runtime file discovery applies these filters:

| Files | Discovery limits |
| --- | --- |
| Resources | Files at any depth under `references/` or `assets/` with extensions `.md`, `.json`, `.yaml`, `.yml`, `.csv`, `.xml`, or `.txt`. |
| Scripts | Files at any depth under `scripts/`. Disabled mode exposes no extensions. Enabled modes allow `.py`, `.js`, `.sh`, `.ps1`, `.cs`, and `.csx`. |
| Search depth | Use the path relative to the skill root for discovery, approval and execution, including nested folders. |

The reader normalizes relative paths and skips files that escape the skill directory, traverse through symlinks/reparse points, use disallowed extensions, or fail the configured directory filters. The configured skills root is trusted. Skill bodies, names, and descriptions are still inserted into model context as supplied. Treat imported skills as instruction-bearing code, and never enable script execution for an untrusted package.

## Import and agent-authored writes

The framework's `ISkillImportService` contract and `SkillImportService` implementation accept one raw `.md` file or one `.zip` package under a caller-selected per-user skills root.

| Import limit | Requirement |
| --- | --- |
| Upload size | Up to 10 MB |
| Expanded zip content | Up to 30 MB |
| Archive layout | Exactly one skill at the archive root or inside one wrapper directory. Extraction uses a containment-checked plan. |

Import preserves companion files regardless of extension. Oscova rejects paths that escape the package, invalid metadata, reserved Oscova provenance and duplicate names. `SkillImportResult` reports frontmatter such as `allowed-tools`, `user-invocable` and `disable-model-invocation` without changing tool policy.

The `skillauthoring__import` tool takes a granted folder in `path` and defaults `replace` to `false`. A replacement requires an assigned, editable skill with the same name. The `agentplugin__assign` tool takes an installed plugin ID or unique name in `plugin` and saves the calling agent's selection.

Agent-authored creation and update use the same import pipeline instead of raw filesystem tools. The approval-gated authoring path may stamp trusted Oscova provenance. The `skillauthoring__update` tool accepts only skills with that provenance.

> **Tip:**
> Use memory for user-specific facts and decisions. Use skills for reusable procedures, reference material, and domain knowledge that should be assigned deliberately.

## Host-visible behavior

Use the corresponding host view for each task:

| View | What you can inspect or change |
| --- | --- |
| Agent settings | Assigned skills and the memory enable switch |
| Skills settings | Installed packages, sharing, import validation, and warnings |
| Execution settings | Environment for commands and skill scripts |
| Prompt settings | Separate memory, skills, and compaction instructions |
| Chat tool activity | Memory and skill function calls and their returned evidence |
| Chat Memory | Indexed conversation chunks only. Long-term concepts and daily-log files are outside this view. |

If no assigned skills resolve, the framework provider contributes neither skill instructions nor skill tools. Invalid filesystem skills are skipped with logs during discovery, while explicit imports fail with a validation response. Memory search failures return a short host-safe message. Cancellation still propagates.

## Related articles

- [Context Providers](references/developer-guide-runtime-context-providers.md)
- [Skills](references/user-guide-knowledge-and-files-skills.md)
- [Chat Memory](references/user-guide-chat-and-agents-chat-memory.md)
- IAgentMemoryService
- AgentMemoryService
- MemoryContextProvider
- SkillDiscoverer
- ISkillImportService
- SkillImportService
- SkillImportResult
- SkillFileDiscoveryOptions
