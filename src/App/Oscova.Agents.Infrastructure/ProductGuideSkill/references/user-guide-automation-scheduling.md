# Scheduling

An agent task's schedule determines when it runs. Choose the simplest trigger that fits the work and review the agent before enabling unattended actions.

A schedule can use a timer, another task's completion or an optional webhook. The task instruction determines what the agent does.



## Interval schedules

Choose Interval for work that repeats after a fixed number of minutes, such as every 30 minutes. The minimum is one minute. Allow more time for expensive tasks or external API calls.

| Task state | When the interval is due |
| --- | --- |
| Never run | Immediately. |
| Completed or failed | After the configured number of minutes since that run. |
| Still running | Oscova Agents skips the scheduler tick. Only one copy runs. |

> **Tip:**
> Pick an interval longer than the task usually takes. A 15-minute task scheduled every 5 minutes will spend most ticks waiting for the previous run.

The fresh-install maintenance defaults are hourly Daily Memory and Vector Indexing, plus Dreaming at 03:00 in your user timezone. Edit their schedules to suit your routine. Daily Memory and Dreaming skip a run when you wrote no chat message since their last completed run (see [Task run conditions](references/user-guide-automation-task-run-conditions.md)).

## Wait during active requests

New tasks have **Wait while I'm using the provider** enabled. If your request is using its provider, the task stays due. It can start on the next check after your request ends (normally within 30 seconds).

- Requests from other users and separate provider entries do not delay it.
- **Run now**, webhooks and tasks started by a successful predecessor bypass this wait.
- Once a task starts, it continues normally and your new chat requests proceed immediately.
- Turn the option off when the task should start on schedule regardless of your provider activity.

## One-shot schedules

Schedule One-shot for a single future run, such as a delayed check, reminder or maintenance job.

- For a new task, **Run At** uses your configured user time zone. Existing tasks keep their saved zone when edited. Confirm your profile's zone before creating a time-sensitive reminder.
- One-shot tasks do not retry automatically after a failed run. Fix the failure and use **Run now** to retry.
- The task disables or deletes itself only after a completed run when configured that way.

## Cron schedules

Use Cron for recurring calendar patterns, such as every weekday morning. Set the time zone in your profile before creating the task. A new task saves that zone. Editing an existing task preserves its saved zone. The task editor has no separate time-zone picker.

A cron expression is a compact pattern for recurring times.

Expressions use five fields: minute, hour, day of month, month and day of week.

| Expression | Schedule |
| --- | --- |
| `30 9 * * 1-5` | 09:30 Monday through Friday. |
| `0 */6 * * *` | Every 6 hours. |
| `0 8 1 * *` | 08:00 on the first day of each month. |

> **Caution:**
> Invalid cron expressions cannot be saved. If a saved cron task never runs, verify that it is enabled and review its expression and timezone before changing model settings.

## Task-chain triggers

Choose **After another task** to run after a specific upstream task completes successfully. A chained task cannot follow itself, and should not also be given a timer. Its trigger is its predecessor's successful completion.

| Upstream condition | What happens |
| --- | --- |
| History save failure | When a temporary run-history save error recovers, the completed task still starts its chained tasks and applies its one-shot completion settings. If history cannot be saved, check the host logs before manually restarting the chain. |
| Deleted predecessor | If the upstream task is deleted, the chained task no longer receives a successful-completion trigger. Its schedule shows **Deleted task** until you choose another upstream task. |

## Webhook triggers

Use a webhook when another system needs to start a task. Ask an administrator for a task webhook API key. The request must supply valid values for any required parameters.

- External webhook triggers use the task's saved webhook slug. Slugs are normalized before lookup, and ambiguous slugs are rejected so a caller cannot accidentally start the wrong task.
- Webhook-triggered runs use the same saved instruction, agent, run scope, model override, approval mode and notification mode as scheduled or manual runs. The trigger payload only supplies allowed parameters and does not rewrite the task definition.

## Pause or run manually

Pause a task in the task list to keep its definition and stop future runs. A run in progress continues.

| Action or state | Effect |
| --- | --- |
| **Run now** | Uses the same saved instruction, agent, provider, run scope, approval behavior and notification settings as scheduled runs. |
| Paused task | Scheduled runs stop. Enable it again before using **Run now**. |
| Disabled task with webhook | External callers receive a not-found response. |

## Related articles

- [Agent tasks](references/user-guide-automation-agent-tasks.md)
- [Task run conditions](references/user-guide-automation-task-run-conditions.md)
- [Monitoring runs](references/user-guide-automation-monitoring-runs.md)
- [Model providers](references/user-guide-concepts-model-providers.md)
