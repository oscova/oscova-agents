# Monitoring runs

Oscova Agents records a run each time an agent task executes. Open its history to confirm what happened, investigate failures or decide whether to change the task.

A run record includes its status, timestamps, result summary, error text, token count and any stored conversation messages.

## Read the task directory

| Agent Tasks view | What it shows |
| --- | --- |
| Page totals | Total tasks, running tasks, completed runs and failed or attention-needed work. |
| Task row | Name, agent, model, schedule, latest run, enabled state and actions. |

Status filters include running, completed, failed, orphan, never run and disabled. An orphan task is linked to an agent that no longer exists.

## Open task history

1. Select a task row to see its summary fields, current state and recent executions.
2. Select **View all** or **View runs** to browse a larger recent run list.



| Action | Result |
| --- | --- |
| Open an outcome notification | Selects the task and loads more recent runs to show the reported run if it is still in recent history. |
| Delete a run with the trash button | After confirmation, deletes a finished run and its transcript. You cannot delete a running run or the newest finished run. The latter sets the next scheduled time. |
| Set **Keep last runs** in the task editor | After each run finishes, deletes runs beyond that count along with their transcripts. The most recent completed run always stays. Leave it empty to keep them all. |
| A task deletes itself while its details are open | The dialog shows **Deleted task**. The loaded result remains available for **Inspect**. **View all**, **Runs**, **Edit** and **Run now** are disabled because the task no longer exists. |

## Inspect a run

Select **Inspect** for a run with stored messages. Its full conversation is usually the best evidence of why the agent succeeded, failed or skipped work.

- All task run content requires the owner's unlocked Vault Password. A task paused by a locked vault has no new run to inspect. Unlock the vault to resume scheduled execution or use **Run now**.
- A missing chat or embedding provider records a skipped run with the required setup action. The task remains enabled, so recurring tasks try again at their next occurrence after setup.
- Missing credentials, provider initialization problems and execution errors remain failed runs.
- When a task fails, read the first model, tool, credential or workspace error before changing the schedule. A missing credential or blocked tool usually needs configuration, not a different interval.

## Respond to failures

| Problem | Response |
| --- | --- |
| Failure before useful work | Fix provider or credential settings. |
| Run skipped for missing provider | Configure the named provider. Wait for the next schedule or select **Run now**. |
| Agent asks for missing details | Adjust the instruction. |
| Automation blocks a tool call | Review tool approvals. |
| Runs last longer than the interval | Reduce schedule frequency. |
| Manual retry | Use **Run now** only while the task is idle. |
| Orphan task | Reassign it if its agent was deleted. |
| External trigger never starts a run | Check the webhook API key scope and allowed slugs. |
| Completed run with no outcome notification | Check application logs. |

> **Tip:**
> A failed one-shot task remains enabled but does not retry automatically. Fix the failure and use **Run now** to retry it.

## Live versus historical state

Check row status for work in progress and run history for previous executions. During a long run, wait for it to finish or inspect the active messages before editing the task.

## Related articles

- [Agent tasks](references/user-guide-automation-agent-tasks.md)
- [Scheduling](references/user-guide-automation-scheduling.md)
- [Logs](references/user-guide-settings-and-admin-logs.md)
