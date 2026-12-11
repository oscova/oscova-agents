# Main agent settings

Chat uses the main agent by default. Discord and Telegram use it when you haven't selected a custom agent. Configure its identity, instructions, model, memory, tools, skills and file access here.

> **Note:**
> **System instruction** means the standing prompt an agent receives every time it runs. Put durable behavior there, not one-time requests.

## Identity and instructions

Set the required **Name** and optional **Description**, then use **System Instruction** to define the agent's operating style, responsibilities and constraints.



When the main agent uses a supplied persona, its instruction editor offers **Use Default**, **Add to Default** and **Replace Default**. Defaults follow application updates while your custom text and mode stay saved.

**Restore default** clears custom text and switches to Use Default after confirmation.

Save the instruction editor, then save the Main Agent form. Cancelling the form keeps the saved instruction. See [Instructions](references/user-guide-knowledge-and-files-instructions.md) for the mode behavior.

Use instruction variables to include agent or user details.

| Variable | Value |
|---|---|
| `{{ agent_name }}` | The current agent name. |
| `{{ current_date }}` | The current local date. |
| `{{ user_name }}`, `{{ user_nickname }}`, `{{ user_username }}` and `{{ user_email }}` | The current user. |
| `{{ user_timezone }}` | The user's time zone. |

Allow the date/time tool when the agent needs the current time. Keeping changing time values out of the standing instruction preserves prompt-cache reuse for local models.

1. Select **Change profile picture**.
2. Choose a built-in picture or upload a PNG, JPEG or WebP file up to 2 MB.
3. Select **Use this picture**. The picture saves separately from the Main Agent save bar.

### Check context usage

**Context usage** beside the system instruction estimates the prompt the current editor settings would produce. The dialog shows **Estimated initial input tokens**, the resolved instruction contributors and tool declarations grouped by toolset or MCP server.

Expand a tool to inspect its description and parameter schema. Close the dialog, change a setting and reopen it to compare.

| Estimate | What it covers |
|---|---|
| Tools and skills | With tool discovery on, pinned tools and discovery count initially. Unpinned searchable tools appear under **Deferred tools**, outside that total. Skills contribute discovery text and loader tools initially, while their full content loads later. |
| Exclusions and capacity | The estimate excludes conversation input, later tool results and loaded skill bodies. Model tokenization and request formatting can differ. Context capacity and reserved output are shown separately when configured. |
| Provider | Previewing agent tools requires an available model provider. |

## Provider, memory and compaction

**Default Model Provider** applies when the run has no provider selection.

| Run or setting | Provider used |
|---|---|
| Chat | The provider you select in the composer. |
| Task | An explicit selection overrides the default. **Use agent default** uses the task agent's default. |
| Messaging channel | The selected agent's default. |
| **Use app default** | The app-wide provider. |

**Use chat model when joining another agent's chat** is off by default and controls web chat consultations. When enabled, this agent follows that chat's selected provider when consulted there.

Your own chat with this agent still follows its composer selection, and tasks, channels and delegated work keep their own provider choices.

| Setting | Effect |
|---|---|
| **Enable Compaction** | Summarizes long conversations when the context window needs room. |
| **Enable Memory** | Indexes the agent's chats so it can search and read past conversations. Saved memory and to-dos come from the `knowledge` workspace, which a new main agent has. |
| **Enable Task List** | The agent can maintain a task list during complex chat work. |
| **Use subagents** | On by default. The agent can hand independent tasks to up to four separate instances of itself in the background. Turning it off leaves **Agent Tools** unchanged. |
| **Goal max iterations** | Leave blank for **Default** (up to 2,147,483,647 goal work cycles) or enter a whole number from 1 to 2,147,483,647. Existing budgets still apply. |
| Later goal runs | Iteration changes take effect on later runs. Resume gives a fresh iteration allowance and keeps progress and elapsed time. |
| **Local only** | Blocks this agent from cloud model providers and internet tools even when global Offline mode is off. Local models, loopback and LAN endpoints, local tools and local embedding providers still work. |

The main agent stores encrypted chats and task runs by default. Unlock your Vault Password before running it.

> **Important:**
> Conversation indexing and recall require an unlocked Vault Password and a working embedding provider. Daily and long-term memory notes do not need embeddings. See [Chat memory](references/user-guide-chat-and-agents-chat-memory.md) for the distinction.

## Tools, skills and files

**Allowed Tools** controls which ordinary callable tools the agent may use. New main agents start with Oscova's general-purpose built-in tools selected, the **default** workspace granted and tool discovery on.

Oscova also assigns its product-guide skill so the assistant can consult guidance about the app. Existing agents keep their saved selections.

For each selected tool, pin it to keep it visible when discovery is on and choose an approval mode:

| Approval mode | Behavior |
|---|---|
| **Default** | Follows the tool's normal policy. |
| **Require approval** | Asks before the call proceeds in interactive chat. |
| **Auto-approve** | Allows the call without prompting. |
| **Deny** | Keeps the tool selected but blocks this agent from using it. |

Use these controls to find tools and grant access.

| Control or tool | Behavior |
|---|---|
| Selection filter | **Show enabled tools only** filters the table to the tools in the current draft and works with search and server filters. Clearing a tool removes its row while the filter is on. The filter starts off whenever the editor opens. |
| Tool discovery | Tool discovery keeps large tool sets out of the prompt until needed. Pinned tools are visible immediately and the agent searches for the rest. Turning discovery off keeps saved pins but exposes all selected tools. |
| Disabled tool matches | Your own agent can identify an unselected matching tool by name and tell you to enable it. It cannot call it. People using your shared agent cannot see the tools you left out. |
| Saved-chat tools | New main agents have unpinned listing and reading tools. For existing agents, select `chathistory__list` and `chathistory__read`. With your Vault Password unlocked, they search saved titles and messages across agents and projects. This includes unindexed chats and excludes incognito. See [Find a saved chat](references/user-guide-chat-and-agents-main-agent-chat.md). |
| Agent calls and skills | **Agent Tools** are other exposed agents this agent can call. **Skills** are imported skill packages assigned to this agent. |

### Workspace folders

**Workspace Folders** chooses the server workspaces the agent can access. Select a Project in chat to grant an external folder on its selected computer.

| Folder or path | Access |
|---|---|
| **tools** workspace | New main agents can read and write reusable scripts and tool projects in this account. Clear the selection to remove that grant. An explicitly selected project can still grant the folder. Runtime instructions list the folders available to each run. |
| Agent paths | Selected workspaces appear under `/workspace/<folder-name>` and agent private files under `/self` in every mode. Project files use `/project`. Shell commands select a folder through `workdir` and use relative paths or the listed root environment variables on the selected computer. |
| Library | Selecting **Library** grants read-only access to that workspace and adds `library__search` plus `library__get_index_status`. Manage Library content through **Settings > Files** so changes trigger indexing. |

## Save behavior

Edit a setting to show the save bar. Save the draft to apply it to future chat turns and task runs. Leaving with unsaved changes asks whether to discard them. A running response keeps its starting configuration.

Discord and Telegram can each select an available custom agent. Unlock your Vault Password before channel execution. If the selection later becomes unavailable, the channel uses your main agent on its next message.

If saving reports an unavailable provider, choose an available provider and save again.

## Related articles

- [Main agent chat](references/user-guide-chat-and-agents-main-agent-chat.md)
- [Model providers](references/user-guide-concepts-model-providers.md)
- [Library search](references/user-guide-knowledge-and-files-library-search.md)
- [Skills](references/user-guide-knowledge-and-files-skills.md)
- [Tool governance](references/user-guide-concepts-tool-governance.md)
