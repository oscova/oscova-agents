# Create or edit task

Choose an agent, its instructions and a schedule.

## Define the work

- Enter **Name**, **Instruction** and **Agent**. You need an available agent.
- Keep **Use agent settings** or choose **Custom task settings**. You can override the model.
- Background **Approval Mode** must automatically reject or approve required actions.

> Auto-approved host shell commands can change the server.

## Schedule and notify

- **Interval** starts at one minute. **One-shot** and **Cron** show the schedule's time zone.
- Cron examples include weekdays at 09:30 (`30 9 * * 1-5`), every six hours (`0 */6 * * *`) and 09:00 monthly on the first (`0 9 1 * *`).
- **After another task** needs a different existing task without a dependency cycle.
- **Run only if** shows the check a scheduled or chained start must pass, or **Not set**. **Edit** opens it. **One-shot** tasks have none.
- **Wait while I'm using the provider** delays scheduled starts during your active provider requests.
- **Notify on completion** sends a success inbox notice.
- **Keep last runs** deletes older runs and transcripts after each run. Leave it empty to keep all.

## Save the task

- Copy the complete webhook endpoint and define required parameters. Each name must be unique, start with a letter and use letters, digits, underscores or hyphens.
- For webhook-enabled one-shot tasks, leave **Delete task after run** off.
- Choose **Enabled**, then **Create** or **Save**. Cancel discards edits.

## Related

- [Agent Tasks](agent-tasks.md)
- [Run only if](dialog.task-run-condition.md)
