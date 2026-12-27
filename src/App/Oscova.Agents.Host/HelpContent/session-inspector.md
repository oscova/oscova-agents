# Session Inspector

Review a saved chat or task-run conversation alongside its audited egress (cloud providers, Internet tools, messages sent to connected channels and cloud embeddings).

## Review a session

- Open **Conversation** for captured messages, tool calls and the run's system instruction. Model-supplied reasoning appears separately from the answer.
- Use **JSON** to copy or download the whole session as a versioned evidence record.
- **Egress** shows each associated event's destination and whether the source was a provider, tool or embedding call. A recorded event can represent an unsuccessful call.
- Local providers, including trusted LAN endpoints, create no provider egress rows. An empty list cannot establish that all work stayed on this machine.

> Copied or downloaded evidence can contain prompts, tool arguments, results, file names and private data.

## Related

- [Metrics Dashboard](metrics-dashboard.md) - see egress counts across recent activity.
