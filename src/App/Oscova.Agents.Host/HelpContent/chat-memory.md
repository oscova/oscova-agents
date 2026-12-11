# Chat Memory Store

Browse conversation excerpts (saved memory chunks) that memory-enabled agents can recall in later chats. Rows fit the dialog width, grouping fields on narrow screens and showing agent names and thread titles when available.

## Browse entries

- Entries load on first open. Changing the agent or thread filter returns to page 1.
- Page through up to 50 entries with the arrows. **Refresh** reloads the filters and current page.
- Expand a row for full content, local time and diagnostic identifiers.

## Understand what appears

- In Files, open **workspace** > **knowledge** with your vault unlocked for saved memory, daily notes and to-dos in separate encrypted Markdown files. Each agent keeps private lessons in its notes.
- Chat memory requires **Enable Memory**, a working embedding provider and an unlocked **Vault Password**. Local-only and Offline rules apply to embedding calls.
- **Vector Indexing** indexes new conversations every 60 minutes by default. Your saved schedule controls indexing. Missing indexes rebuild at the next eligible run.
- Chat memory stays encrypted after closing Oscova. This browser is read-only. Disabling memory stops future use and indexing, but keeps existing chunks.

> Deleting a thread removes its indexed chunks.

## Related

- [Model Providers](settings.model-providers.md) - configure the embedding provider.
- [Main Agent](settings.main-agent.md) - enable or disable memory.
