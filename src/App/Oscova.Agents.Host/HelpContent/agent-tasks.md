# Agent Tasks

Run instructions manually, on schedule, by task chain or webhook. Each task shows its agent and model underneath. Small screens use task cards and labelled history fields with visible summaries.

## Configure tasks

Select **New task** for an available agent. Edit instructions, schedule, notifications and scope. Overrides apply only to this task. Schedules wait for onboarding to save.

## Built-in tasks

Hourly **Daily Memory** saves chat highlights. Hourly **Vector Indexing** indexes messages for recall. **Night Shift** works delegated to-dos at 01:00. **Dreaming** saves memories and lessons at 03:00. **Morning Brief** reports at 07:00. All except Vector Indexing need a chat model.

## Operate and review

- **Refresh** reloads status and recent runs. Notification details open once and stay closed after dismissal, refreshes or toggles.
- Search by name, agent or instruction. Filter by status or preview with **Show instructions**.
- Toggle a row to pause or resume. **Run now** starts enabled, idle tasks. Open a row to inspect runs and stored messages.
- A failed task stays enabled with **Needs attention** and its latest reason. Interval and cron failures retry at the next occurrence.
- Missing chat or embedding setup records a skipped run. Its inbox notice names the task and where to set it up.
- Only your commands here show interactive toasts.

## Related

- [Create or edit task](dialog.agent-task-editor.md)
- [Task details](dialog.agent-task-details.md)
- [Task runs](dialog.agent-task-runs.md)
- [Task run scope](dialog.task-run-scope.md)
