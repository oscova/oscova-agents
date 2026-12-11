# Metrics Dashboard

Use the last 30 days' usage counts to spot model costs, workload, tool failures, task activity and egress. Recent activity may take about a minute to appear.

## Read usage

**Total tokens** counts input and output. **Estimated cost** uses reported tokens and saved standard USD rates. **Partial estimate** means a missing rate or other reported tokens. **Unavailable** means nothing could be priced. A fully priced zero-rate run shows zero.

Select **Egress** for the audit. **Tool calls** includes failures. **Task runs** includes scheduled, manual, webhook and chained work.

## Review charts

**Usage overview** charts daily input, output and egress. **Usage distribution** groups top providers and the remaining tail. **Token mix** compares input and output. **Operational status** shows task success, average duration and fallbacks that started a response.

## Model budget

Cards show your providers' estimates, limits and reset time at a limit. Shared totals combine consumers without exposing conversations or figures to others. Incognito usage omits conversation, task and agent identity. Amber means at least 80%. Red blocks new work. Use **Edit budget** in **Model Providers**.

## Related

- [System activity](system-activity.md) - see what a restart could interrupt for any user.
- [Egress Audit](egress-audit.md) - review data-leaving events in detail.
- [Model Providers](settings.model-providers.md) - set provider cost rates.
