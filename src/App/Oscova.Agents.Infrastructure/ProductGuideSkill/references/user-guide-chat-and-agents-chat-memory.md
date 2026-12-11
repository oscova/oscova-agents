# Chat memory

Your Vault Password protects two kinds of memory. Oscova indexes conversation chunks for meaning-based recall and stores knowledge in encrypted documents. Those documents can hold facts about you, daily notes, to-dos and an agent's own lessons. Daily Memory and Dreaming can read encrypted conversations while your vault is unlocked.

> **Note:**
> An **embedding provider** turns text into numbers for meaning-based search. Searching conversations and automatically recalling Knowledge passages both use an embedding provider. You can save and read Knowledge documents without one.

## Recall saved facts in a private chat

1. Open **Settings > Agents & AI > Memory** to see which embedding provider receives your Knowledge passages and questions.
2. Turn on **Automatic Knowledge recall** and select **Save**.
3. Give the agent **Enable Memory** and access to the Knowledge workspace.

Use **Try a message** to preview a question for a particular agent. A higher **Minimum similarity** admits fewer passages. Each model keeps its own cutoff.

During a private chat, the agent can receive up to two matching sources on a turn. Each source is delivered once per chat.

Open **Session Inspector → JSON** to see the exact excerpts for each turn.

Switch recall off and save to pause indexing and delivery. When you turn it back on, Oscova checks for changed documents and reuses current vectors.

## Requirements

| Feature | Requirements and effect |
|---|---|
| Saved knowledge | Saved knowledge needs the `knowledge` workspace on the agent and an unlocked Vault Password. A new main agent has it. Remove the workspace from an agent to stop it reading or saving your memory and to-dos. |
| Conversation recall | Conversation recall needs **Enable Memory** on the agent, a selected embedding provider and an indexing run. **Enable Memory** only indexes the agent's chats and gives it `memory__search` and `memory__get`. |
| Compaction | Compaction is separate: it summarizes the current thread, while memory stores reusable facts for later sessions. |

When you upgrade, the main agent, every agent with **Enable Memory** on and every agent that used the to-do tools get the `knowledge` workspace.

Your existing memory, daily notes and to-dos move into it unchanged, with their file history.

## No embedding provider

Without an embedding provider, the **Vector Indexing** task skips its runs and agents cannot search your past chats by meaning. Daily memory, Dreaming and saved knowledge keep working.

To add one, open **Settings** > **Agents & AI** > **Model Providers** and select **Add embedding provider**. See [Embedding provider](references/user-guide-concepts-model-providers.md) for the editor fields.

The next **Vector Indexing** run indexes your saved chats.

## Browse stored memory

Open **Chat Memory** from the profile menu to browse indexed conversation chunks.

| Where | What you can see |
|---|---|
| Indexing schedule | The **Vector Indexing** task is enabled by default and runs every 60 minutes on a new installation. Your saved schedule and enabled setting remain in control. New conversations and missing indexes become available after the next eligible run. |
| Memory browser | The memory browser is read-only. It does not expose manual edit, bulk delete or export. |
| Files | Saved knowledge is in Files under **workspace** > **knowledge**. Files shows decrypted Markdown while your vault is unlocked. |

## Find a saved conversation

With your Vault Password unlocked, an agent can find saved chat titles and matching excerpts with `chathistory__list`. Select `chathistory__read` as well to read the surrounding messages. These tools work without Enable Memory or an embedding provider. See [Find a saved chat](references/user-guide-chat-and-agents-main-agent-chat.md).

## Knowledge tools agents may use

Pass an allowed folder as the first argument to each knowledge tool.

| Tool | Action |
|---|---|
| `knowledge__find` | Lists the folder's documents, 20 at a time, with each document's ID and frontmatter fields. A `query` lists the best matches first. A `where` keeps only documents whose fields equal the given values, such as `state: open`. |
| `knowledge__read` | Reads one document, or the folder's index when no document is named. |
| `knowledge__save` | Creates a document, changes its frontmatter fields, or appends to or replaces its body, then refreshes the folder's indexes. |
| `knowledge__delete` | Deletes one document, the documents that match a `where`, or every document in the folder. It asks for approval unless you set the tool to auto-approve. Previously saved versions remain available under the document's recorded path. |

Oscova's instructions and tasks use these folders.

| Folder | Contents |
|---|---|
| `/workspace/knowledge/memory` | Lasting facts, preferences and decisions about you. Facts that matter in most chats sit at its top level, and detail goes in topic folders such as `people`. `daily/<date>` in it holds each day's short-term notes. |
| `/workspace/knowledge/backlog` | Your to-do list. |
| `/self/notes` | A private agent's lessons about its own methods. |

When an agent can use the `knowledge` workspace, every chat loads the first 100 lines of the memory index and the last 100 lines of today's and yesterday's daily notes.

A private agent also loads the first 100 lines of its lesson index. The agent reads the rest with `knowledge__read` when needed.

- Library Search is separate. `memory__search` and `memory__get` use indexed conversations, while `library__search` looks only in indexed files under the authorized Library workspace. Oscova does not automatically inject Library passages into every request. The agent calls Library Search when the question needs document evidence.
- Knowledge documents are ordinary encrypted files. When you edit one in Files, its folder index is rebuilt the next time an agent saves in that folder.

## To-do list

Ask any agent to mark something down as a to-do, such as "mark this down as a to-do: renew the domain". The item is yours by default.

Say "you do this tonight" to delegate it to the agent, so the Night Shift task works it overnight and the Morning Brief reports the result.

Each to-do is an encrypted document in `/workspace/knowledge/backlog`.

| Field | Value |
|---|---|
| `added` | Date added. |
| `state` | open, done or withdrawn. |
| `assignee` | user or agent. |
| `completed` | Completion date for a done item. |

Done items stay until you or an agent remove them. Task runs reject tools that need approval, so set `knowledge__delete` to auto-approve before adding a request such as "delete done to-dos older than 7 days" to Night Shift.

## What to store

Ask agents to remember durable preferences, naming conventions, recurring project facts and decisions that should survive a chat.

Avoid storing secrets, one-time instructions or large source files. Use workspaces or files for reference documents.

## Troubleshooting recall

| Check | What to look for |
|---|---|
| Vault and workspace | Unlock your Vault Password and confirm **Enable Memory** is on. Saved knowledge needs only the unlocked vault and the `knowledge` workspace. |
| Provider | Check that the embedding provider works. Local-only and Offline restrictions also apply to embeddings. |
| Task | Check the **Vector Indexing** task and its last run. A disabled task stays disabled, including when an index needs rebuilding. |
| Index | If an index is missing, the next eligible task run rebuilds it from saved conversations. Authentication failures are reported and preserve the existing files. |
| Backup | An environment backup preserves encrypted indexes and the wrapped vault key, so the same Vault Password unlocks them after restore. |

## Related articles

- [Library search](references/user-guide-knowledge-and-files-library-search.md)
- [Model providers](references/user-guide-concepts-model-providers.md)
- [Main agent settings](references/user-guide-chat-and-agents-main-agent-settings.md)
- [Backup and restore](references/user-guide-knowledge-and-files-backup-and-restore.md)
