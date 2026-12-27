# Egress Audit

Review which external services Oscova contacted and why. The audit covers cloud providers, Internet tools, messages sent to connected channels and cloud embeddings for conversation memory or Library.

## Review events

- Choose **Last 30 days** for the dashboard window or **All time** for the full stored log. Filter by event type, source or search text.
- Each row shows time, destination, source, agent and context. Inspect eligible chats or task runs in **Session Inspector**. Embeddings have no session.
- In system-wide metrics, admins see the user on each row and can inspect only their own sessions. Other users' rows name only shared providers and built-in or plugin tools.
- Trusted LAN endpoints count as local providers and create no provider egress rows. Even an empty audit cannot establish that all work stayed on this machine.
- Failed calls can create entries, including public HTTP hooks that time out or lose their connection after dispatch. Rows identify events and destinations without copying every prompt, attachment or response.

## Related

- [Metrics Dashboard](metrics-dashboard.md) - open this audit from the Egress card.
- [Session Inspector](session-inspector.md) - review egress for one chat or task run.
