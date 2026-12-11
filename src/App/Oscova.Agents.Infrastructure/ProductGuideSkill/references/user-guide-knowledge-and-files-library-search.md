# Library search

Library Search finds passages by meaning across reference files an agent can access. Use it when you know the information exists but cannot remember its file name, location or exact wording.

> **Note:**
> The Library workspace contains your source files. Its vector index is a rebuildable search aid derived from those files, not a second editable copy.

## Add files to Library

1. Open **Settings > Files** and browse to **workspace > library**.
2. Create, upload, edit or delete files as you would in another workspace.

| Requirement | Accepted files |
|---|---|
| Format | `.txt`, `.md` and text-bearing `.pdf` files. |
| Size | Up to 10 MB per file. |
| Scanned or image-only PDFs | Library skips them because it does not perform OCR. Convert scans to searchable text before adding them. |

Each create, upload, edit or delete in **Settings > Files** asks Library to reconcile the folder's current contents promptly.

An update replaces the complete old index for that file, and deleting a source removes its indexed passages.

Library does not watch for changes made directly on disk. Those changes are picked up at the next reconciliation, including when Library indexing starts after a host restart.

Manage files through **Settings > Files** to queue reconciliation immediately.

## Configure embeddings

Library needs a selected embedding provider to index additions and updates or to search. Existing files remain in place when no eligible provider is available and are discovered after one is selected.

| Provider or policy | Effect |
|---|---|
| Local provider | Extracted text stays on the local endpoint. |
| Cloud provider | Receives extracted document text for indexing and receives search queries. |
| Global Offline mode | Blocks cloud embedding during background indexing. |
| Agent-level local-only policy | Blocks cloud embedding for that agent's searches. |
| Missing, invalid, unavailable or blocked provider | Indexing additions and updates does not start. |

**Settings > Files** shows the active provider behavior while you browse Library.

No extra cloud-consent dialog is required, so review the warning before placing private documents in Library.

## Understand file status

| File status | Meaning |
|---|---|
| **Ready** | The current indexed version can be searched. |
| **Queued** | The file is waiting for indexing. |
| **Indexing** | The file is being processed. |
| **Skipped** | The file is unsupported, too large, empty, encrypted or has no extractable text. |
| **Failed** | Indexing could not finish for the current file and embedding provider. |

Queued and indexing rows update automatically while the Library folder remains open.

Library Search may report incomplete results while files are queued, indexing, failed or rebuilding after an embedding-provider change.

- Changing the selected embedding provider or its vector dimensions rebuilds the Library index. Old vectors are excluded from results during the rebuild so content from incompatible embedding spaces is not mixed.
- When a reconciliation batch finishes, Oscova Agents sends a notification. A failed batch sends a warning that directs you back to **Settings > Files > Library**.

## Grant an agent access

In the agent editor, select the **Library** workspace.

This authorization adds the read-only `library__search` and `library__get_index_status` tools for that agent.

- Selecting Library grants read-only access to its source files. Agents can inspect the live files but cannot create, edit, move or delete them.
- In sandbox mode the path is `/workspace/library`.
- Library Search is on demand. Oscova does not place Library content into every model request. The agent calls the search tool when it needs semantic discovery across the collection.

## Choose the right source

| Question | Source |
|---|---|
| A specific file | Use file or PDF tools for an exact inspection when you name or attach the file. They read the live source. |
| Passages across Library files | Use `library__search` for evidence across files or when your prompt names no source. Results give the Library path and a one-based page number for PDFs. Check precise claims in the live file. |
| Result count | The default is up to 5 matches. An agent can request up to 50 per search. |
| An earlier conversation | Use `memory__search` for relevant conversation chunks. Conversation memory and Library files have separate indexes and purposes. |

## Troubleshooting

| Check | Action |
|---|---|
| Embedding provider | Confirm an embedding provider is selected and available. |
| Local-only policy | If local-only policy is active, select a local embedding provider. |
| File status | Check the file status in **Settings > Files > Library**. |
| Failed file | Failed files are not retried while their content and embedding-provider configuration are unchanged. Correct the file content or change the provider configuration after fixing the failure, then let indexing reconcile the new state. |
| Scanned PDF | Convert scanned PDFs with OCR before adding them again. |
| Agent access | Confirm the active agent has the Library workspace selected. |
| File changes | Make Library changes through **Settings > Files**, not through an agent. |

## Related articles

- [Files](references/user-guide-knowledge-and-files-files.md)
- [Workspaces](references/user-guide-concepts-workspaces.md)
- [Main agent settings](references/user-guide-chat-and-agents-main-agent-settings.md)
- [Chat memory](references/user-guide-chat-and-agents-chat-memory.md)
