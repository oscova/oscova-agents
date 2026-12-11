# Task run scope

Override the selected agent's runtime settings for this task alone.

- **Enable Compaction** summarizes conversation history near the context limit.
- **Enable Memory** gives the run access to search and read past conversations. Saved knowledge comes from the `knowledge` workspace and the knowledge tools.
- **Enable Task List** gives the agent a list for tracking multi-step work.
- With **Use subagents**, the agent can give independent tasks to separate instances of itself. The run waits for them to finish.
- **Local only** blocks cloud providers and internet tools.
- **Tool discovery** shows pinned tools first. The agent can search for others.
- Choose **Allowed Tools**, **Agent Tools**, **Skills** and the server **Workspace Folders** this task may access.

**Save** updates the task editor's scope draft. Save that editor separately to keep the scope. **Cancel** discards these scope edits. The selected agent keeps its own settings.

## Related

- [Agent Tasks](agent-tasks.md)
