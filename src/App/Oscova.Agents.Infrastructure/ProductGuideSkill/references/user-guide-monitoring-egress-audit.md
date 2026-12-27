# Egress audit

Use the Egress Audit to identify the external service, time, and chat, task, agent, provider, model, or tool involved in outbound activity. It lists cloud-classified provider calls, Internet-classified tools, messages and files sent to connected channels, and cloud embedding activity.

> **Note:**
> **Egress** describes outbound activity recorded by these integrations. An entry can describe an attempted call and does not by itself prove successful delivery.

## Open the audit

1. Open **Dashboard** and select the **Egress** card.
2. Start with **Last 30 days**, the same period as the dashboard.
3. Choose **All time** to browse older stored events.



On the system-wide dashboard, admins can see rows across users. The table adds a **User** column.

| Other users' rows | What you can see |
| --- | --- |
| Event metadata | Time, type, source, and user. |
| Provider destination | Provider and model if the operator shares that provider. Otherwise the row says **Own destination**. |
| Tool destination | Tool name only for a built-in tool or a tool from an installed plugin. |

## Read the summary

| Summary | What it counts |
| --- | --- |
| **Total events** | All egress rows matching the active filters. |
| **Provider events** | Model-provider calls from chats or tasks. |
| **Tool events** | Internet-connected tool calls. |
| **Embedding events** | Conversation-memory or Library indexing and search calls that used a cloud embedding provider. |

> **Note:**
> Providers classified as local do not create provider egress rows. Local includes trusted LAN endpoints, so an empty audit does not prove that every operation stayed on this machine.

## Filter events

| Filter | Choices or matching fields |
| --- | --- |
| **Range** | **Last 30 days** or **All time** |
| **Kind** | All kinds, provider, tool, or embedding |
| **Source** | All sources, chat, task, memory indexing, or memory search |
| **Search egress** | Thread, run, task, agent, provider, model, tool, kind, and source metadata. In admin system scope, search matches only the visible metadata for other users, plus owner information. |

Press **Enter** or select **Search** to search the audit.

**Refresh** reloads the current page and filters. The dialog shows 50 rows per page.

## Read event rows

| Column | Meaning |
| --- | --- |
| **Time** | Local time when the event was recorded |
| **Type** | Provider, tool or embedding |
| **Destination** | The tool name, or the provider and model when available |
| **Source** | Chat, task, memory indexing or memory search |
| **Agent** | The agent associated with the event when known |
| **Context** | The thread ID or task ID |
| **User** | Shown only for admin system-wide review |
| **Inspect** | Shown for chat and task-run rows when the related session is available to you |

Expand a row to see the thread ID, run ID, task ID, provider ID, model and tool. Use these IDs to match an audit event to a specific chat thread, scheduled task run or provider configuration.

Rows show current names, so a renamed agent or provider appears under its new name. An agent or provider deleted after the event reads **Deleted agent** or **Deleted provider**.

## Inspect a related session

Select **Inspect** on a chat-thread or task-run row to open the session inspector. You can read the saved conversation, tool calls, system instruction, and evidence JSON behind the event.

| Row | Session access |
| --- | --- |
| Embedding | No chat or task session to inspect. |
| System-wide admin view | You can open only sessions your current account owns. Other users' rows remain visible for audit, with their transcripts private. |

## What appears here

The audit records provider, tool and embedding egress events, for example:

- A chat or task using a hosted model provider.
- A task using an internet-connected tool.
- Each reply on a connected channel, recorded as the channel name followed by `_reply`, such as `telegram_reply`. Replies include answers, approval requests, questions, confirmations, command results and notices.
- An agent notifying you on Telegram, Discord or Slack, recorded as the channel name followed by `_notify`, such as `telegram_notify`.
- An agent sending a file to Telegram, Discord or Slack, recorded as the channel name followed by `_file`, such as `slack_file`. Each upload attempt appears once.
- Conversation-memory or Library indexing and search using a cloud embedding model.

When tracing an event, account for what each integration records:

- Inbound Discord and Telegram gateway, polling and attachment traffic does not appear. Only outbound messages and files do.
- Local provider activity can appear in dashboard token totals without creating a provider egress event. Channel messages appear even when the agent uses a local model or offline mode is on.
- The **Memory indexing** and **Memory search** source labels also cover Library embedding work.
- Tool events include successful and failed invocations, and a provider event can be recorded before its request finishes. An event does not prove that a remote call succeeded.
- The audit is not a complete network monitor. Network access by host commands, network-enabled containers or tools declared **Can reach network** is not captured as a complete list of destinations. Review those permissions alongside the audit.

> **Caution:**
> The audit tells you that egress happened and records the related destination and context. It is not a full copy of every prompt, attachment or response sent to an external service.

## Troubleshooting

| What you see | What to check |
| --- | --- |
| No matching entries | Choose **All time**, clear the search text, or select **All kinds** and **All sources**. |
| **Inspect** is missing | The row may represent embedding, lack a saved thread or run ID, or belong to another user in system-wide admin scope. |
| **Inspect** reports an unavailable session | Someone may have deleted the chat thread or task run after the audit recorded the event. |
| Local work is missing | The audit excludes local-only model work. |
| Cloud work is missing | Clear filters, refresh, and check application logs for egress audit warnings. |
| Destination is unknown | The event lacks a provider, model, or tool label. Expand the row and trace the available IDs. |
| Audit cannot load | Refresh the dialog. If it still fails, check application logs for egress audit errors. |

## Related articles

- [Metrics dashboard](references/user-guide-monitoring-metrics-dashboard.md)
- [Session inspector](references/user-guide-monitoring-session-inspector.md)
- [Monitoring runs](references/user-guide-automation-monitoring-runs.md)
- [Logs](references/user-guide-settings-and-admin-logs.md)
- [Verify that nothing leaves your machine](references/user-guide-settings-and-admin-verify-nothing-leaves.md)
