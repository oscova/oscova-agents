# Agent tasks

An agent task saves an instruction, its agent, an optional model provider override, a trigger and run history. It runs on the hardware that hosts Oscova. Start it on demand, on a schedule, after another task or through an authenticated webhook.

Your Vault Password protects encrypted run transcripts, sessions, parameters, summaries and errors.



## Create a task

1. Open **Agent Tasks** and select **New Task**.
2. Choose the agent. Optionally choose a model provider. **Use agent default** uses the agent's **Default Model Provider**, or your app-wide default when the agent has none.
3. Write an instruction the agent can run without follow-up questions. Name the input source, expected output and where to save or send it. Specify what to do with missing data and whether to notify someone.
4. Choose a trigger and approval behavior, then save.

The task uses the agent's tools, skills, memory setting, workspace access and system instruction. Review that agent before scheduling work with side effects.

### Run scope

Choose how the task gets its settings in **Run Scope**.

| Choice | Effect |
| --- | --- |
| **Use agent settings** | Inherits the agent's settings. |
| **Custom task settings** | Saves the task's own tools, approval overrides, tool discovery, compaction, memory, task-list, subagent, local-only, agent-tool, skill and workspace settings. Choose this for a daily job that needs narrower access. |

A custom scope is saved on the task and applies to its future runs. It never edits the agent definition.

### Provisioned instructions

Tasks from Oscova or a plugin offer **Use Default**, **Add to Default** and **Replace Default**. This keeps your custom text while allowing the supplied instruction to follow updates. Tasks you create use plain editing.

1. Choose the instruction mode in the editor. **Restore default** asks for confirmation before clearing custom text.
2. Save the instruction editor, then save the task form. Cancelling the form keeps the saved instruction.

You can ask your agent to add a requirement, replace the supplied instruction or switch back to the default. If the task's handler ignores instructions, the agent explains why it cannot edit them. See [Instructions](references/user-guide-knowledge-and-files-instructions.md).

## Manage tasks from chat

Ask an agent to list your tasks, inspect one with its recent runs, create, change, run or delete a task. For example, ask "Did yesterday's report task write the file?" The agent searches task names, instructions and results, then reads the matching run's transcript.

Before creating one, the agent should confirm the schedule and ask whether you want an extra inbox notice after success.

A proposed create, update, delete or immediate run appears as an approval card naming the task and owning agent. Create and update cards also show the schedule and how approval-required tools behave during unattended runs.

> **Important:**
> **Auto-approved during runs** means the task may use tools that normally need your approval for each call. Host shell commands can change the machine running Oscova. Approve this only when you trust the instruction, agent, tools, credentials and file access.

Tasks you create in chat belong to that agent. They support interval, one-shot and cron schedules. The **Agent-created** badge's tooltip names the creating agent.

Use the task editor to choose another agent, configure a chain or webhook, or change the run scope.

## Choose a trigger

| Trigger | When the task runs |
| --- | --- |
| **Interval** | Every chosen number of minutes. |
| **One-shot** | Once at the chosen date and time. |
| **Cron** | On a recurring pattern, such as weekday mornings, in the task's saved time zone. It initially uses your user settings. The dialog helps build the pattern. Review advanced expressions yourself. |
| **After another task** | After the selected upstream task completes successfully. |
| **Allow external webhook trigger** | When an outside system calls its URL. |

Interval, cron and one-shot schedules wait until your onboarding is complete. Due tasks start on the next scheduler check, within about 30 seconds while Oscova runs, and keep running while you are signed out.

### Wait for your provider

**Wait while I'm using the provider** starts on. A due task waits while your active request uses its provider. It starts on the next check, normally within 30 seconds after your request finishes.

Waiting creates no run record and does not reset the schedule.

- Only your own requests on the same provider entry delay the task. Other users sharing an operator provider do not. A memory search can briefly use the embedding provider and defer Vector Indexing. Chat on a separate provider does not delay indexing, even on the same server.
- **Run now**, webhooks and chained tasks always bypass the wait. A running task continues when you start chatting.
- Turn the option off to allow starts during your requests. The provider can still queue requests by its own capacity.

### Built-in tasks

New installations schedule five tasks. You can edit their settings independently.

| Task | Schedule | Work |
| --- | --- | --- |
| **Daily Memory** | Every 60 minutes | Reads chats since its last completed run and saves noteworthy parts to today's encrypted daily memory. |
| **Vector Indexing** | Every 60 minutes | Indexes new conversation messages for recall. Select an embedding provider in **Settings > Agents & AI > Model Providers**. |
| **Dreaming** | 03:00 in your time zone | Reads chats since its last completed run. It moves stable facts from today's and yesterday's daily memory into long-term memory and saves lessons from those chats to the main agent's private notes. It skips a night when you wrote no new message. |
| **Night Shift** | 01:00 in your time zone | Works on up to three of the oldest to-dos you delegated (for example, "you do this tonight"). It marks finished items done with a line of evidence and leaves the rest open. It rejects tools requiring approval. It skips a night with no open item delegated to the agent. |
| **Morning Brief** | 07:00 in your time zone | Delivers one conversation and a bell notice. It covers what Night Shift finished, items that need you, open items and a few lines from yesterday's daily memory. It includes your added instructions every morning. A quiet morning gets one line plus your additions. |

Daily Memory and Dreaming read chats with `chathistory__list` and `chathistory__read` since `task_since`, the start of the task's last completed run.

Before its first completed run, a task reads chats since it was created. Chats with local-only agents stay hidden from runs that may use a cloud model.

Daily Memory, Dreaming, Night Shift and Morning Brief need a chat model provider. Without its provider, a task records a skipped run and its inbox notice says where to set it up.

## Use webhooks

A webhook is a URL another program calls to start the task.

1. An administrator creates a task webhook API key.
2. Enable **Allow external webhook trigger** and copy the full endpoint from the task editor. The address includes your user ID before the webhook name, so another user with the same name gets a different address. The slug follows the 80-character URL normalization, and API-key allowed slugs must contain the full owner-qualified slug.
3. Add a webhook parameter for each JSON field the instruction expects, such as `customerId`, `ticketId` or `summaryText`. Mark it required when the task must not start without it.
4. The caller sends `Authorization: Bearer <token>` and a JSON body with a `parameters` object.

| Webhook request | Response |
| --- | --- |
| Missing or wrong-shaped required parameter | Bad request. Oscova validates required parameters before starting. |
| Accepted run | Run ID, status, message and status URL. |
| Task already running | Conflict. |
| External status check | Status, trigger source and timestamps. Summary and error content stay private. |

Webhook-enabled one-shot tasks cannot use **Delete task after run**, so the status URL stays available after the run.

## Choose approval behavior

Background tasks handle approval-required tools automatically because they cannot show the chat approval prompt.

| Approval setting | When to use it |
| --- | --- |
| **Auto-reject approval-required tools** | Safer for read-only routines and monitoring. |
| **Auto-approve approval-required tools** | Use after reviewing the instruction, agent, tools, credentials and file access. |

> **Important:**
> Auto-approve removes the interactive approval step. Host shell commands can change the machine running Oscova, and broad tool access is not made safe by itself.

## Operate tasks

The task directory shows status, agent, schedule, last run, enabled state and actions.

| Action | Effect |
| --- | --- |
| Pause or resume | Use the row toggle to pause or resume a task. Pausing prevents new runs without cancelling one in progress. |
| Start now | **Run now** starts a task immediately. It is disabled while the task is paused or running. |
| Find a task | Enabled cron tasks show their next run time above the pattern. Search matches names, agents and instruction text. **Show instructions** adds a short preview to each row. |
| Inspect | Select a row for details and recent executions, **View runs** for a larger list and **Inspect** when a run has stored messages. |
| Delete | Deleting an active task stops its current run, then removes the task and its history. |

### Notifications and agent messages

**Notify on completion** starts on for new tasks. Earlier tasks keep their saved setting. Automatic inbox notices contain stock status text and a link to the task.

| Run result | Automatic inbox notice |
| --- | --- |
| Success | One notice if enabled. Turn it off to skip success notices. |
| Failed or skipped | Sends one, with two exceptions: a run skipped by its [run condition](references/user-guide-automation-task-run-conditions.md), and Vector Indexing skipping for a missing embedding provider. A skipped-run notice gives the reason, such as a missing provider, and where to set it up. |
| Cancelled | No notice. |

To receive an agent message during a run, name the channel in the instructions, for example "message me on Telegram when the report is ready". Discord, Telegram and Slack work while the channel is running. With no channel, the message goes to the web app. You may receive both an agent message and an automatic notice.

Each task message creates a conversation named **Handoff from** followed by the agent's name, unless the agent supplies a title. Reply on the web or the notified channel to continue with that agent, even if the channel normally uses another one.

You can also ask an agent in an ordinary chat to message you on Discord, Telegram or Slack when it finishes. Your channel reply continues that same chat with its agent and project. No copy of the chat is created.

The latest notification selects the conversation for that channel. Replies continue it for your **Resume recent chats** window, counted from the notification, without extending the window when you reply.

A zero window disables this selection, and restarting Oscova clears it. After the window ends, the channel resumes its normal selected-agent behavior. Send `/new` to end the selection immediately and start your next message in a fresh conversation with the channel's selected agent.

### Skipped and failed runs

| Condition | Run and recovery |
| --- | --- |
| Missing provider | A missing chat or embedding provider records a **Skipped** run with a setup reason. Recurring tasks stay enabled and retry at their next occurrence after you configure the provider. Start a skipped one-shot manually. |
| Execution failure | A configured provider with missing credentials, initialization trouble or an execution error records a **Failed** run. So does a run that reaches the 40-step tool limit before it finishes. |
| Plugin disabled or removed | Tasks added by plugins keep their settings and history when the plugin is disabled or removed. Its tasks record **Skipped** with a reason until you enable or reinstall the plugin and restart, whatever their instruction mode. You can still edit, pause or delete it. |
| Vault locked after restart | After a restart, tasks wait until their owner unlocks the Vault Password. Locked attempts invoke no handler, tool or hook and create no run record. Tasks keep their enabled state and resume after unlocking, and a persistent task keeps its earlier session. |

Notifications use a content-free body in the in-app inbox. Open the task to read its result.

## Low battery skips

Enable **Skip scheduled tasks on low battery** in **Settings > Preferences > General** to protect automatic scheduled and chained starts. The setting defaults to off. Set **Battery threshold (%)** to a whole number from 1 through 100 (default 10).

- Oscova checks that the host has a battery below the threshold and confirms that external power is disconnected. It records that occurrence as **Skipped** with a linked inbox notice. A skipped parent starts no children, and each chained child checks fresh host facts before starting.
- Recurring tasks stay enabled for their next occurrence. Plugging in does not retry, and a skipped one-shot needs **Run now**. Manual and webhook starts stay available, and a running task is not stopped.
- Unknown power facts permit execution. The setting cannot be turned on until battery, percentage and external-power facts are known.

## Related articles

- [Scheduling](references/user-guide-automation-scheduling.md)
- [Task run conditions](references/user-guide-automation-task-run-conditions.md)
- [Monitoring runs](references/user-guide-automation-monitoring-runs.md)
- [Tool governance](references/user-guide-concepts-tool-governance.md)
- [Instructions](references/user-guide-knowledge-and-files-instructions.md)
