# Instructions

Oscova includes reusable instruction templates in every agent run. Edit them to change the context and guidance agents receive. You can extend or replace each template.

> **Note:**
> **Prompt** here means a saved instruction file used by Oscova during agent construction, not a message typed into chat.

## Prompt catalogue

Open **Settings > Agents & AI > Instructions**. The **Custom Prompts** catalogue lists the editable templates and where each is stored. Select **Edit** to open the full editor.



An instruction with missing or invalid metadata shows an error and its **Edit** button is disabled.

Other instructions stay available, the rejected file stays unchanged and the agent runtime rejects it until its metadata is corrected.

| Instruction | Purpose | Topic variables |
| --- | --- | --- |
| Compaction Instruction | How long conversations are summarized | `{{ chat_history }}` |
| Environment Prompt | Runtime context, shell guidance and the loaded memory and lessons | See below |
| Library Instruction | Semantic search across Library files, distinct from conversation memory | `{{ library_path }}` |
| Tool Discovery Instruction | How agents search for deferred tools | |
| Task List Instruction | Task-list behavior when **Enable Task List** is on | |
| Skills Instruction | How agents discover, load and use assigned skills | `{skills}` |
| Avatar Emotion Instruction | Feeling tags in web-chat replies spoken through a connected avatar | `{{ emotion_names }}` |
| Chat Resume Instruction | Continuation of an interrupted chat after you select Resume or Retry | |
| Goal judge instruction | How the selected model checks completion after goal work | See below |
| Goal continuation template | Turns an incomplete verdict into the worker's next instruction | `{gap_analysis}` |
| Chat Title Instruction | Automatic title creation | `{{ chat_history }}` |
| Tool Failure Recovery Instruction | What the agent does after repeated tool failures. Failure counts and reasons come from the actual failures | |

The Environment Prompt accepts these variables.

| Context | Variables |
|---|---|
| Execution environment | `{{ os }}`, `{{ architecture }}`, `{{ shell }}`, `{{ working_directory }}`, `{{ path_separator }}`, `{{ home_directory }}`, `{{ temp_directory }}` |
| Workspace and private folders | `{{ workspace_directories }}`, `{{ private_directories }}`, `{{ has_private_directory }}` |
| Host | `{{ host_os }}`, `{{ host_architecture }}`, `{{ host_shell }}`, `{{ host_path_separator }}` |
| Path handling | `{{ workspace_has_aliases }}`, `{{ uses_host_paths }}` |

Every double-brace prompt and task instruction can also call `read_file "<path>"` for a plain file and `read_enc_file "<path>"` for an encrypted `.enc` file, with optional `offset:` and `limit:` in lines. A negative offset counts from the end, so `offset: -100` reads the last 100 lines.

Paths use the agent's folder names, such as `/workspace/knowledge/memory/index.md.enc`. A missing file, or one outside the agent's folders, renders empty.

`current_date` renders your local date as `yyyy-MM-dd`, and `current_date days: -1` renders yesterday.

Variables without the `host_` prefix describe the selected execution environment. The `host_` variables describe the machine running Oscova, which can differ when commands run in Docker.

The default Environment Prompt lists user workspaces under **Workspace Access** and the agent's own persistent folder under **Your Private Folder**. `workspace_directories` excludes that private grant, `private_directories` lists it and `has_private_directory` indicates whether it is available.

The Environment Prompt also owns shell guidance. `shell_root_variables` lists variable names beside their canonical folder aliases, and `has_shell_roots` controls its presence. These variables contain actual paths for the execution device. `uses_host_paths` is true for native execution, where aliases are file-tool addresses and `workdir` selects the shell folder.

The goal judge instruction must preserve the `answered` and `gapAnalysis` fields for structured output, plus `VERDICT: DONE` and `VERDICT: MORE` for the built-in text fallback. Both markers or neither marker cause continuation.

The judge has no tools or automatic access to the whole chat or your files.

The goal continuation template inserts the judge's explanation through `{gap_analysis}` with single braces and goes to the worker after substitution.

Oscova encrypts these files in your user prompt folder.

| Instructions | Files |
|---|---|
| Compaction, environment and Library | `compaction.md.enc`, `environment.md.enc`, `library.md.enc` |
| Tools, tasks and skills | `tool-search.md.enc`, `todo-provider.md.enc`, `skills.md.enc` |
| Avatar and chat continuation | `avatar-markup.md.enc`, `chat-continuation.md.enc` |
| Goal judging and continuation | `goal-judge.md.enc`, `goal-continuation.md.enc` |
| Chat titles and tool failure | `chat-title.md.enc`, `tool-failure-recovery.md.enc` |

## Edit safely

| Mode | Instruction sent |
|---|---|
| **Use Default** | The current supplied instruction. Ignores saved custom text. |
| **Add to Default** | The supplied instruction followed by your custom text. |
| **Replace Default** | Only your custom text, even if empty. |

1. Choose an instruction mode.
2. Edit the custom text. Expand **Default instruction** to read the supplied reference. Click a shortcut or open **Insert variable…** to search. Every instruction offers tool names. Select a tool to insert its variable at the cursor.
3. Select **Save**, or **Cancel** to discard the draft.

| When you edit | What to expect |
|---|---|
| Updates | Application and plugin updates can refresh defaults while preserving your custom text and mode. Add to Default and Replace Default share one custom body. |
| Conflicting rules | Oscova does not resolve conflicting rules, so express any priorities in your own text. |
| Timing | Saved changes take effect on the next message or task run, including an existing chat. They do not rewrite a response already in progress. |
| Size | Each prompt must stay within the 512 KB text-editor limit. If **Save** reports that the content is too large, shorten the template. |

> **Caution:**
> Variable names are case-sensitive. `{{ os }}` and `{{ OS }}` are different text to the renderer.

The Skills prompt uses single-brace placeholders because the skill provider consumes it, not the double-brace renderer used by compaction and environment prompts.

Its saved template must contain `{skills}`, or the skill provider rejects it.

## When to edit prompts

Edit a shared template when you want to change how agents handle these situations.

| Template | When to edit it |
|---|---|
| Compaction | Compaction summaries are losing decisions or open questions. |
| Memory | Loaded memory needs clearer dates or caution, or should load more or fewer lines. |
| Environment | Environment context is too noisy or missing useful workspace detail. |
| Tool discovery | Tool discovery should search more narrowly or more broadly. |
| Task lists | Task lists need a different style for complex work. |
| Skills | Skill loading instructions should explain when to read `SKILL.md`, when to load resources or how to treat bundled scripts. |

For a single agent's persona or job description, edit that agent's System Instruction instead. For a repeatable capability with resources or scripts, use a skill.

## Recover from a bad edit

1. Reopen the prompt and select **Restore default**.
2. Confirm **Yes** to clear your custom text and switch to Use Default. **No** or dismissing the confirmation preserves your edits.
3. Select **Save** to apply it. **Cancel** discards the restored draft without changing the saved instruction.

The selected mode and custom body are stored together in the encrypted instruction file under your Vault Password.

Defaults come from the installed application or active plugin, so an instruction without a customization file uses its current default.

Browser instructions appear when the Browser plugin supplies them. Saving a prompt immediately updates the cached agent instructions, and the next turn uses the updated template.

## Related articles

- [Main agent settings](references/user-guide-chat-and-agents-main-agent-settings.md)
- [Task run conditions](references/user-guide-automation-task-run-conditions.md)
- [Skills](references/user-guide-knowledge-and-files-skills.md)
- [Chat memory](references/user-guide-chat-and-agents-chat-memory.md)
