# Task run conditions

A run condition is a true or false check that a scheduled agent task must pass before it starts. When the check is false, Oscova Agents skips that run and the agent makes no model request, so a quiet hour costs no tokens.

Daily Memory, Dreaming and Night Shift ship with a condition. You can add one to any task that an agent runs on an interval, on a cron schedule or after another task. Vector Indexing runs without an agent, so it has no condition.

## Add a condition

1. Open **Tasks** and create or edit a task.
2. Under the schedule, find **Run only if** and click **Edit**.
3. Enter one expression without braces, or click a shortcut under the editor to insert one.
4. Click **Save** in the editor, then save the task.

**Insert variable** searches every check the task may use. Each row shows what the check does, where it comes from and an example you can insert as written. Save the editor with no text to remove the condition. The row then shows **Not set**.

## Combine checks

`task_since` is the start time of the task's most recent completed run, or the time the task was created when it has none. Pass it to a check that takes a time, as in `has_new_messages(since: task_since)`. A task instruction can read the same value as `{{ task_since }}`.

Join checks with `&&` and `||`, reverse one with `!` and group them with brackets. An installed plugin can add its own checks, and they appear in the same list.

## When the condition is checked

| Start | Condition |
| --- | --- |
| Interval or cron schedule | Checked before the agent starts. |
| After another task | Checked before the agent starts. |
| **Run now** | Not checked. |
| Webhook | Not checked. |

A run that fails its condition appears in the task's history as **Skipped**. It sends no inbox notice, and a task chained after it does not start. The task stays enabled and checks again at its next scheduled time.

Automatic clean-up always keeps the most recent completed run, even past **Keep last runs**, because `task_since` reads it.

## Permissions

A condition runs with the same access as the task. It can read only the folders the task may read. Some checks also need a tool on the task.

The task's tools come from its agent, or from **Custom task settings** when the task has them. A check whose tools the task lacks is not offered in the editor.

## Fix a rejected condition

**Save** checks the text without running it. A wrong name, a wrong argument or a check the task cannot use shows the correction under the editor and keeps your draft.

| Problem | What to do |
| --- | --- |
| A name is not available | Pick the check from **Insert variable**. Names are case-sensitive. |
| A check needs tools | Add the named tools to the agent or to the task's custom settings, or remove the check. |
| The task is **One-shot** | Clear the condition or choose another schedule. A one-shot task cannot have one. |
| A run shows as failed | The check could not read its folder. Give the task access to that folder or change the path. |

## Example

A task that processes an export should run hourly, but only after the export arrives.

```text
file_exists("/workspace/default/export/ready.txt")
```

Set the schedule to **Interval** with 60 minutes and use the expression above. The task is skipped every hour until the file exists.

You can also ask an agent in chat to create a task that runs only when something is present. The approval card shows the condition beside the schedule before you approve it.

## Related articles

- [Agent tasks](references/user-guide-automation-agent-tasks.md)
- [Scheduling](references/user-guide-automation-scheduling.md)
- [Monitoring runs](references/user-guide-automation-monitoring-runs.md)
- [Instructions](references/user-guide-knowledge-and-files-instructions.md)
