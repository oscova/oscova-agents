# Get to know Oscova

Oscova Agents is a private AI assistant that runs on a computer you own. Your chats, memory and settings are encrypted there under a Vault Password only you hold, and anything that leaves the machine shows up in the Egress Audit.

After [first-time setup](references/user-guide-getting-started-first-time-setup.md), select **Get to know Oscova** on the chat start screen. You can also ask "What can you do?" at any time. Your agent introduces Oscova and asks where you want to start.

## What you get

| Feature | What it does |
| --- | --- |
| Stored data | Encrypts chats, memory, instructions, settings and task runs on disk. Oscova sends no telemetry or crash reports. |
| Egress Audit | The Egress Audit lists every call that leaves the machine. |
| Incognito chats | They never touch disk. |
| Agent tasks | Run on schedules, webhooks and chains. |
| Household or office accounts | Each person gets their own sign-in, agents, chats and tasks. |
| Model choice | Use a local model through Ollama, LM Studio or a GGUF file, or opt into a cloud provider. |

## Choose where to start

Choose one of the four starting points or type your own answer. The agent replies directly to a typed answer.

### Help me with something right now

Ask for help with writing, research, planning or a question on your mind. The agent starts work right away.

### Automate something

1. Tell the agent what should happen and when, for example "Every Friday at 5 PM, remind me to send my timesheet."
2. The agent creates the task right away. Approve Oscova's card to save it.
3. Open **Tasks** to find the task. New tasks notify you after each successful run. Select **Run now** to try it immediately.

See [Agent tasks](references/user-guide-automation-agent-tasks.md) for schedules, webhooks and chains.

### Set up a household or team

Only the administrator can add people. Other users can ask the administrator.

1. In **Administration**, select **Create user** in the **User Directory** header.
2. Each new account gets **User** access. Turn **Projects**, **Workspace shell** and **Project shell** permissions on or off for that person.
3. At first sign-in, the person creates their own Vault Password. The administrator never sees it.

See [Users, roles and PIN](references/user-guide-settings-and-admin-users-roles-pin.md) for sign-in modes and PINs.

### Work with confidential files

Before sending a message, attach files with the paperclip. PDF and text attachments have a limit of 50 per message and 10 MB per file. WAV recordings can be up to 20 MB.

- To work in a folder on this computer or a connected device, select **Add project** in chat.
- With a cloud provider, the files you share go to that provider. Enable **Local only** in **Main Agent** settings to keep the agent on local models and tools.
