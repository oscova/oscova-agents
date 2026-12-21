# User guide

Oscova Agents is a self-hosted AI assistant and Agent OS. Chat with the main assistant, create specialized agents, approve tools, schedule repeatable work, inspect memory and monitor usage.



> **Note:**
> **Agent OS** means the managed environment around an AI model. It gives agents identity, tools, skills, memory, workspace files, account rules and logs so they can do useful work without every capability being built into the model itself.

## Start here

On a fresh installation, complete these steps.

1. Create the installation's operator. Oscova shows Operator Setup only while the database has no users.
2. Sign in and create your Vault Password.
3. During onboarding, choose a language and a required profile picture, add a model provider, optionally download speech models and name the main agent.

You can change the picture or upload your own later from Your Profile.

If Oscova is already set up, start with Main Agent Chat. That is the daily workspace where you send messages, attach files, switch agents, choose a chat provider, approve tool calls and inspect resulting activity and files.

On an empty chat, Oscova checks whether the selected provider is ready. Follow the start-screen action to add a provider, choose a default or retry a failed check before sending.

Pick the article that matches what you want to do.

| Goal | Where to start |
|---|---|
| Get an answer | [Local or cloud models](references/user-guide-getting-started-local-or-cloud-models.md). |
| Run unattended work safely | Read [Tool governance](references/user-guide-concepts-tool-governance.md), then [Agent tasks](references/user-guide-automation-agent-tasks.md). |
| Keep agent runs local | Read [Privacy](references/user-guide-settings-and-admin-privacy.md), then review model providers and tool policies. |
| Check what ran | Use [Metrics dashboard](references/user-guide-monitoring-metrics-dashboard.md), [Session inspector](references/user-guide-monitoring-session-inspector.md) and [Logs](references/user-guide-settings-and-admin-logs.md) together. |

## Main areas

The navigation rail includes **Chat**, **Tasks**, **Dashboard** (usage and task activity) and **Notifications**. Operators also see **Administration**. **Settings** opens the settings page and category panel.

On desktop, select or drag the rail's inner edge to show a name beside each icon. Do the same to return to icons only. The browser remembers your choice on this device.

In desktop chat, **Toggle sidebar** hides or restores the projects and conversation list. On smaller screens, **Show chats** opens the list over the conversation.

Find these topics in the guide.

| Guide area | Topics |
|---|---|
| Getting Started | First launch, model choice and voice. |
| Core Concepts | Agents, model providers, tools, skills and governance. |
| Chat and Agents | Live chat, run evidence, main agent settings, custom agents, shared agents and memory. |
| Automation | Agent tasks, schedules, webhooks and run history. |
| Monitoring and Audit | Metrics, egress review and session inspection. |
| Knowledge and Files | Files, skills, prompt templates and import/export. |
| Connections | MCP servers, connected accounts, Telegram, Slack and Discord. |
| Settings and Administration | Profile, credentials, network, privacy, users, roles and logs. |

## How Oscova stores work

Each user has a managed workspace under the app data folder. Files, skills, prompts, memory, chat threads and profile pictures are scoped to that user.

Settings are stored separately so backups can move an environment between installations.

> **Important:**
> Deleting the app data folder or a user's workspace folder deletes that user's files, memory, prompts and settings. Export a backup before moving or rebuilding an installation.

Agents do not see every server path automatically. Each run receives a limited file view based on the selected agent, selected task scope, uploaded chat attachments and any external folders you granted.

In sandboxed runs, those folders appear to the agent as paths such as `/workspace/<name>`, `/self` or `/mnt/<label>`.

## Connection recovery

| Connection state | What happens |
|---|---|
| Connection drops | Oscova makes up to three automatic reconnect attempts, waiting five seconds before each. |
| Automatic reconnection fails | Choose **Retry**. |
| Session ended | Choose **Reload** to continue. You may lose unsaved changes. |

## Common first checks

| Before you use | Check |
|---|---|
| Chat | Add and test at least one chat model provider. |
| Conversation recall | Configure an embedding provider and wait for scheduled indexing. Explicit daily and long-term memory notes work without embeddings. |
| Unattended tasks | Review each agent's tools and file access. |
| Voice controls | Download speech models or configure hosted speech providers. |
| Usage metrics | After a few chats or tasks, check token, cost, tool and task activity on the metrics dashboard. |

## Related articles

- [First-time setup](references/user-guide-getting-started-first-time-setup.md)
- [Main agent chat](references/user-guide-chat-and-agents-main-agent-chat.md)
- [Metrics dashboard](references/user-guide-monitoring-metrics-dashboard.md)
- [Agents, tools and skills](references/user-guide-concepts-agents-tools-skills.md)
- [Agent tasks](references/user-guide-automation-agent-tasks.md)
