# Session inspector

Inspect the saved model conversation for a chat or task run in Oscova Agents. It is the fastest way to review what the agent saw, which tool calls happened and whether the session reached an external service.

> **Note:**
> A **session** is the stored model conversation state for one chat thread or task run. It can include messages, tool calls, tool results, usage details, system instruction and audited egress entries.

## Open the inspector

| Starting point | How to open the session |
| --- | --- |
| Chat | Use the session inspector action on a thread with saved session data. |
| **Agent Tasks** | Open task details or run history. Select **Inspect** on a run with stored messages. |
| **Egress Audit** | Select **Inspect** on a chat or task-run row if the related session is still available. |

If an inspect action is not available, the selected chat or run may not have stored messages yet.



## Use the Conversation tab

Open **Conversation** to read the saved session:

- An egress summary at the top, which says either **No egress data recorded** or **This session reached the internet**.
- The saved system instruction, when present.
- User, assistant, tool and system messages.
- Reasoning supplied by the model, displayed separately from its answer.
- Tool calls and tool results.
- Usage details when the model response included them.
- Error content when an error was part of the stored message stream.

> **Tip:**
> Start in **Conversation** when diagnosing a failed task. The first model, tool, credential or workspace error usually explains the next fix better than the final status alone.

## Use the Egress tab

Open **Egress** to see audited entries for the inspected chat thread or task run. Each row matches the Egress Audit and shows time, type, destination, source, agent, context, and expandable metadata.

Providers classified as local, including trusted LAN endpoints, do not create provider egress rows. Older sessions may also show no provider egress data if they were created before the current provider egress records existed.

## Use the JSON tab

The **JSON** tab shows the same session evidence in a technical format.

| Action | Result |
| --- | --- |
| **Copy** | Copy evidence to share with another developer or compare with application logs. |
| **Download** | Save a timestamped `oscova-evidence-...json` file. A task-run filename includes task and run IDs. A chat filename includes the thread ID. |

The JSON view includes a versioned evidence envelope, the chat thread ID or task and run IDs, `systemInstruction`, an egress summary, `egressEntries` and `messages`.

> **Caution:**
> The inspector is diagnostic evidence. Session JSON can include prompts, tool arguments, tool results, URLs, file names and other operational details. Review it before sharing it outside your team, especially when chats or tools handled private files, credentials, customer data or internal URLs.

## What local-only means here

**Conversation** and **JSON** show session state, including local-only work. You can inspect a complete session even when it has no egress entries.

- A local model can produce an inspectable conversation without a provider egress row.
- A Discord or Telegram reply can still add egress for that session even when the agent ran locally.
- **No egress data recorded** means only that no audit entries were saved. The audit is not a complete network monitor, and entries can include failed calls. See [Egress audit](references/user-guide-monitoring-egress-audit.md) for the coverage boundaries.

## Troubleshooting

| Message or symptom | What to check |
| --- | --- |
| **No messages in session** | The selected chat or run has no stored session messages. |
| **No egress data recorded** | The session may have used only local resources or may predate provider egress records. |
| **Inspect** from **Egress Audit** reports an unavailable session | The original chat thread or task run may have been deleted. |
| Egress fails to load for a task run | Close and reopen the inspector. If it still fails, check application logs for task run or egress audit errors. |
| Copied JSON is too large to review | Find the message or event in **Conversation** or **Egress** first. Copy JSON when you need exact evidence. |
| A failed task run has missing messages | Open the task run history and application logs. Some failures occur before a model session is available. |

## Related articles

- [Egress audit](references/user-guide-monitoring-egress-audit.md)
- [Metrics dashboard](references/user-guide-monitoring-metrics-dashboard.md)
- [Monitoring runs](references/user-guide-automation-monitoring-runs.md)
- [Agent tasks](references/user-guide-automation-agent-tasks.md)
