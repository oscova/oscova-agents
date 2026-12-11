# Conversation persistence

Use IChatThreadRepository to persist conversations. Its file-backed implementation, ChatThreadRepository, stores thread summaries, display transcripts, and serialized framework sessions under the users root your host selects.

The repository belongs to the reusable `Oscova.Agents` package. Your host remains responsible for user identity, authorization, path policy, dependency lifetimes, and choosing the users root.

## Construct the repository

Supply a root resolver, one shared FileSessionIndexCoordinator, an IRedactionService, an IContentProtector, and a logger. The repository calls the resolver when it derives a path. Your host can change the active root without rebuilding the repository.

```csharp
using Microsoft.Extensions.Logging;
using Oscova.Agents.Conversations;
using Oscova.Agents.Persistence;
using Oscova.Agents.Secrets;

var repository = new ChatThreadRepository(
    () => usersRoot,
    new FileSessionIndexCoordinator(),
    redactionService,
    contentProtector,
    logger);
```

Use one coordinator for repositories that can update the same users root. The redaction service masks persisted instructions, message text, tool arguments, and tool results according to host policy. The protector encrypts every stored conversation record under its owner and storage purpose. The host owns the key lifecycle behind that interface.

## Use the conversation contract

`IChatThreadRepository` supports these operations:

- list, load, create, update, and delete ChatThread records.
- rename an existing thread with `TryRenameThreadAsync`, without creating a missing thread.
- list in-memory incognito threads with `GetIncognitoThreadsAsync`.
- save, load, and delete serialized framework session state.
- mark or clear the current thread for an agent.
- update indexing, summary, and reflection watermarks.
- delete all threads for a user or agent.

`GetThreadAsync` returns complete display history by default. For paging, use these options:

| Input or result | Behavior |
| --- | --- |
| `messageLimit` | A positive value requests a display page. Pages keep complete exchanges, so the message count can exceed the target. |
| `beforeMessageId` | Requests an older page. |
| `firstMessageId` | Refreshes an existing window. |
| `HasOlderDisplayMessages` | Reports whether earlier display history remains. |

Either cursor requires a limit. Supply only one cursor per call. A cursor message that no longer exists is an error, and the caller must reopen the conversation. Display paging leaves the serialized model session intact.

Pass the caller's cancellation token to repository methods. Asynchronous mutations pass it through index coordination, redaction, and file writes. Local file reads are synchronous, so the token does not interrupt every individual read.

`TryRenameThreadAsync` returns `false` for a missing thread or a locked encrypted record. `SaveSessionElementAsync` updates only an existing persisted thread, so a late session save cannot recreate a deleted conversation. Every stored session is encrypted.

## Keep incognito state in memory

Create a `ChatThread` with `IsIncognito = true` to keep it in the repository instance. The repository never writes its transcript, index row, or session sidecar, or marks it current.

| Read operation | Incognito behavior |
| --- | --- |
| `GetThreadAsync` | While the vault is unlocked, checks in-memory state first. A complete read returns the retained instance. A paged read returns a display-window copy. |
| `GetThreadsAsync` | Lists persisted threads only. |
| `GetIncognitoThreadsAsync` | Lists incognito threads separately. |

Thread deletion and user- or agent-wide deletion remove matching incognito state too. Keep the repository alive for the intended session lifetime. A restart or a new repository instance loses its in-memory incognito threads.

## Coordinate conversation runs

Use ThreadRunGuard to share one active run across transports for an exact user and case-insensitive thread identity.

- `Acquire` admits immediately or returns `null`.
- `AcquireAsync` waits for the current run or user-wide block to release.
- Dispose the returned run lease to free the slot.

| Cancellation method | Effect |
| --- | --- |
| `Cancel` | Stops the current run. |
| `CancelExact` | Stops only the matching run. |
| `CancelOrDefer` | Preserves an exact cancellation that arrives before admission. |
| `CancelAndAcquireUserAsync` | Cancels and drains all active runs for one user, then blocks admissions until disposal of the user lease. |

```csharp
using Oscova.Agents.Conversations;

using var lease = runGuard.Acquire(userId, threadId, runId);
if (lease is null)
{
    // The host decides whether to reject the request or wait with AcquireAsync.
    return;
}

await agent.RunAsync(message, session, cancellationToken: lease.CancellationToken);
```

Your host remains responsible for authorization, user identity, transport behavior, service lifetime, and deciding whether a competing run is rejected or waits.

## Understand the disk layout

For a users root such as `/app/users`, the repository uses this stable layout:

```text
<users root>/
  <user id>/
    chat/
      index.jsonl
      <thread id>.jsonl
      <thread id>.session.json.enc
```

| File | Contents |
| --- | --- |
| `index.jsonl` | Thread summaries |
| `<thread id>.jsonl` | Display transcript |
| `.session.json.enc` (optional sidecar) | Serialized framework session state |

`ArchivedAt` is the nullable UTC time a chat entered the archive. `AutoArchived` identifies automatic archiving. `LastRestoredAt` starts a new inactivity interval without changing history order.

The host checks the account's policy after vault preparation and then daily. It commits eligible chats in one encrypted index update. `TrySetArchivedAsync` sets or clears archive membership and preserves the activity date, transcript, and model session. Archiving clears the current selection. History enumeration includes archived conversations for discovery and deletion.

Oscova encrypts index rows, transcript records, and sessions for every persisted conversation. Index rows and transcript records use the owner's identity and their storage purpose. Session files use the standard encrypted-file purpose, so the owner can open them in **Files**.

| Operation | Persistence behavior |
| --- | --- |
| GetThreadsAsync(userId, ct) | Returns no persisted summaries while locked. |
| CreateThreadAsync | Creates a thread. |
| SaveThreadAsync | Updates an existing thread without recreating deleted state. |

Keep a host draft unpersisted until you select its project and incognito state.

Persist channel values with ChatChannels: `web_chat` for the built-in web surface and `channel` for plugin channels. The plugin channel ID is recorded separately as `channel_id` in channel hook payloads. These values are stable runtime identifiers rather than product UI labels.

## Own identity and path policy in the host

The repository requires user and thread IDs to be single nonempty path segments. It rejects rooted paths, traversal names, invalid filename characters, and symlink or reparse-point hops beneath the trusted users root. Index, transcript, and session files must remain contained in the selected user's chat directory.

These checks do not authenticate callers. Authorize each operation and apply your product's identity and root-selection policy before calling the repository. User identity is exact, while thread lookup uses case-insensitive identity and retains the stored spelling for its sidecars.

| Failure | Repository behavior |
| --- | --- |
| Null root resolver | Construction fails. |
| Invalid thread path, file-system, redaction or protection failure, or cancellation | Propagates to the caller. |
| Malformed decrypted index or transcript record | Logs and skips the record. |
| Unreadable encrypted envelope or corrupt session payload | The read fails. |

Use the supplied logger to diagnose these records.

## Related API

- IChatThreadRepository
- ChatThreadRepository
- ChatThread
- ChatChannels
- ThreadRunGuard
- FileSessionIndexCoordinator
- IRedactionService
- IContentProtector
