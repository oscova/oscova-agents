# Instructions

Edit shared templates that supply agent instructions and context. Saved instructions are encrypted under your Vault Password.

## Edit an instruction

Select **Edit**, then **Use Default**, **Add to Default** or **Replace Default**. Updates refresh defaults and retain custom text and mode. **Restore default** asks before clearing custom text and switching to Use Default. **Save** applies the draft. **Cancel** discards it. Changes apply on the next message or task run. Empty replacements stay empty.

## Choose the instruction

- **Chat Resume Instruction** continues interrupted replies. **Chat Title Instruction** generates titles with `{{ chat_history }}`. **Tool Failure Recovery Instruction** follows repeated failures.
- **Goal judge instruction** guides the selected model's completion check. Preserve `answered`, `gapAnalysis` and the `VERDICT: DONE` / `VERDICT: MORE` text fallback.
- **Goal continuation template** instructs the worker after an incomplete verdict. Single-braced `{gap_analysis}` inserts the judge's explanation.
- **Browser use** guides website interaction, login help and confirmation before consequential actions for agents with browser access. Detection is not guaranteed.
- **Environment Prompt** describes workspace access, the agent's private folder and shell paths. `workspace_has_aliases` and `uses_host_paths` are true or false environment conditions. Other rows cover compaction, memory, Library Search, tool discovery, task lists, skills and avatar emotion tags.
- **Skills Instruction** requires `{skills}` for the generated list.

## Related

- [Main Agent](settings.main-agent.md) - edit its system instruction.
- [Chat Memory Store](chat-memory.md) - saved conversation memory.
- [Edit instructions](dialog.prompt-editor.md)
