# Metrics dashboard

Use the metrics dashboard to review 30 days of agent activity. It combines chat and model-provider usage, tool calls, task runs, estimated cost, and audited egress events.

> **Note:**
> **Metrics** are usage counts recorded by Oscova Agents. They help you spot workload, cost, reliability and privacy patterns without opening every chat or task run.



## Open the dashboard

Open **Dashboard** from the main shell. Historical metrics cover the last 30 days.

| Dashboard state | What to do |
| --- | --- |
| **No metrics yet** | Run a chat or agent task. Return after the run finishes. |
| Recently completed run missing | Wait for the next aggregation cycle (normally about one minute), then refresh. Oscova caches snapshots for fast dashboard reads. Refreshing alone does not trigger aggregation. |

## Check activity before restarting

As an administrator, select **System idle** or **System busy** in the dashboard heading to check activity across all users.

The list counts web chats, queued follow-ups, channel messages, running tasks, libraries being indexed, managed downloads, and background commands. A chat and its background command can both appear.

> **Warning:**
> Restarting loses queued follow-ups.

The status refreshes every five seconds. **Activity unavailable** means the check failed. The next successful check restores the status. The same details are available from restart notices in **Plugins** and **Network**, and beside the interruption notice in **Application update**. You decide when to restart.

## Read the summary cards

| Card | What it shows |
| --- | --- |
| **Total tokens** | Input and output token volume. |
| **Estimated cost** | Reported input tokens times the saved input rate, plus reported output tokens times the saved output rate. Each run records rates in USD per million tokens. |
| **Egress** | Audited outbound events. Select the card to open the Egress Audit. |
| **Tool calls** | Successful and failed tool invocations. |
| **Task runs** | Scheduled, manual, webhook, and chained task executions. |
| **Model providers** | Number of configured providers, with agent count beside it. |

> **Note:**
> A **token** is a small piece of text counted by a model. Input tokens come from prompts and context. Output tokens come from model responses.

The cost estimate uses standard rates. Cached input uses the input rate, other provider charges are excluded and reported usage may omit billable tokens.

| Estimate | How to read it |
| --- | --- |
| **Partial estimate** | At least one usage entry lacks a needed price or contains tokens outside its reported input and output counts. Priced entries contribute to the subtotal. |
| **Unavailable** | No recorded usage can be priced. |
| Zero | A fully priced run at a zero rate has a real cost estimate of zero. |

## Review the charts and panels

The **Usage overview** chart shows input tokens, output tokens and egress by day. Use it to notice spikes, quiet days and whether egress rises with a particular workload.

The **Operational status** panel shows task success rate, average task duration and fallback activations. Fallback activations count runs where the fallback successfully starts a response. An attempt that fails before responding does not count.

Lower panels break usage down by:

- Provider, agent and model token totals.
- Provider cost totals.
- Tool success and failure counts.
- Usage distribution and input/output token mix.

When many providers, agents, models or tools exist, the dashboard shows the top rows and groups the remaining tail as **Other**.

## Understand egress on the dashboard

**Egress** counts audited events in the 30-day window. Each count represents an event. The audit covers:

- Cloud-provider calls.
- Internet-classified tool calls.
- Connected-channel replies.
- Cloud embedding activity for conversation memory or Library.

Token usage has its own count.

Providers classified as local, including trusted LAN endpoints, do not add provider egress. An empty egress count is not proof that every operation stayed on this machine. Local-only work can still contribute to token, tool and task activity when those metrics are recorded.

> **Tip:**
> Select the **Egress** card when you need the concrete event list behind the count. The audit dialog shows destinations, source type, agent context and related IDs.

## Admin view

Regular users see their own activity. Admins see a system-wide snapshot for the main cards and charts, plus **Admin usage by user** and **Storage by user** panels.

| Admin view | Details |
| --- | --- |
| Per-user panels | Token and egress volume by account, app-data storage per user folder, and file count. |
| System-wide charts | Other users' providers, models, agents, and MCP tools appear as **Users' own providers**, **Users' own models**, **Other users' agents**, and **Users' own tools**. Operator-shared providers and built-in or plugin tools keep their names. |
| Egress Audit opened from the dashboard | Can show system-wide rows and includes a user column. |

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| **No metrics yet** | Run a chat or agent task and wait for it to finish. |
| Recent activity missing | Refresh the page or wait briefly for the cached dashboard snapshot to update. |
| Estimated cost lower than expected | Check both model-provider prices and whether the provider reported all billable tokens. The estimate excludes storage and paid tools. |
| **Egress** is zero | Recent work may have used only local providers and local-only tools, or the past 30 days may contain no audited events. |
| A tool failure appears | Open the related chat, task run, or application logs for the detailed error. |
| Dashboard cannot load | Refresh the page. If it still fails, check application logs for dashboard or metrics errors. |

## Related articles

- [Egress audit](references/user-guide-monitoring-egress-audit.md)
- [Session inspector](references/user-guide-monitoring-session-inspector.md)
- [Monitoring runs](references/user-guide-automation-monitoring-runs.md)
- [Model providers](references/user-guide-concepts-model-providers.md)
