# Custom agents

Create a custom agent for a job such as editing, research or email triage when the main agent is too broad. Each custom agent has its own instructions, model behavior, tools, skills, memory settings and file access. The owner's Vault Password protects its definition and conversations with encryption.



## Create an agent

1. Open **Agents** settings and select **New Agent**. Oscova saves an agent named **Assistant**, adding a number if needed, and opens its editor.
2. Keep or change the required name, then fill in the description and system instruction.
3. Choose a built-in profile picture or upload a PNG, JPEG or WebP image up to 2 MB.
4. Review tools, skills and folder access, then select **Save**.

If saving reports a callable-name conflict, choose a name that normalizes differently from every other custom agent.

### Check the context cost

**Context usage** beside the system instruction estimates what the current editor settings send on every request. The dialog shows **Estimated initial input tokens**, the instruction contributors and the tool declarations grouped by toolset or MCP server.

Expand a tool to read its description and parameter schema. Close the dialog, change a setting and reopen it to compare.

| Context estimate | What it includes |
|---|---|
| Tools and skills | With discovery on, the estimate counts pinned tools, the discovery tool, skill discovery text and loader tools. Unpinned tools appear under **Deferred tools** outside the total. Full skills load later. |
| Exclusions and capacity | The estimate excludes conversation input, later tool results and loaded skill bodies. Model tokenization can differ. Context capacity and reserved output are shown separately when configured. |
| Provider | Previewing tools needs an available model provider. |

## Install a prebuilt agent

The bundled **Agent Templates** plugin supplies eight starters, available offline. Other enabled plugins add templates to the same catalog.

1. Open **Agents** settings and choose **Browse prebuilt agents**.
2. Select a starter, read its setup guidance and expand **System Instruction** to inspect its instructions. **Cancel** closes the catalog without creating anything.
3. Select **Install agent**. Oscova creates an editable agent and opens its editor.
4. Review the selected tools and the setup guidance, then enable extra capabilities only when needed.

| Starter | What to bring and what it helps produce |
|---|---|
| Researcher | A question and sources, for evidence-based investigation and comparison. |
| Study Coach | A topic or learning material, for explanations, practice and quizzes. |
| Interview Coach | A target role or practice answer, for interview practice and specific feedback. |
| Writing/Brand Editor | Text and an optional style guide, for revisions that preserve meaning and voice. |
| Document Analyst | Documents or pasted passages, for cited answers, extraction and version comparisons. |
| Meeting Analyst | Notes or a transcript, for supported decisions, commitments and open questions. |
| Planning Assistant | Goals, commitments and constraints, for realistic priorities and next actions. |
| Email Assistant | Messages or threads, for summaries, triage and reply drafts. |

Templates use the following defaults.

| Setting | Installed behavior |
|---|---|
| Tools and accounts | Oscova selects available tools requested by the template and omits missing ones. Its usual execution and approval rules apply. A template never installs providers or connects accounts. |
| Model and workspace | Starters use **Use app default** for the model, with the chat selection taking precedence. Memory starts off, compaction stays on, and only the default workspace is selected. |
| Actions | Selected tools read only. No file writing, shell commands, message sending or calendar and task changes. Installation creates no scheduled work, attends no meetings and performs no external actions. |
| Input and language | All starters work with pasted text, and readable text and PDF attachments can use the file tools. Starter text is English and your installed copy is editable. |

Some starters can use additional sources.

| Starter | Setup |
|---|---|
| Researcher | Supplied URLs can use web fetching. Open-web discovery needs a search tool enabled in the editor, from the Web plugin or your search provider. |
| Researcher and Document Analyst | To search indexed Library material, select **Library** under **Workspace Folders** and complete indexing and provider setup. |
| Planning Assistant | Optional Google Calendar and Microsoft To Do reads need those connected accounts. |
| Email Assistant | Paste messages, or connect Google or Microsoft for inbox reads. Replies stay as text drafts in chat. |

After installation, you can customize or export the agent.

| Action | What happens |
|---|---|
| Install again | Installing the same starter again creates another agent with a unique name. |
| Instruction modes | Installed templates offer **Use Default**, **Add to Default** and **Replace Default**. Updates refresh the default and preserve custom text, mode and other settings. |
| Restore and save | **Restore default** clears custom text after confirmation. Save the instruction editor, then the agent form. Cancelling the form keeps the saved instruction. New Agent uses plain instruction editing. |
| Remove the template plugin | Disabling or removing the template plugin and restarting removes its catalog entries. Saved agents survive, and a saved default stays usable. |
| Export and import | An exported agent contains the complete selected instruction. Importing it creates an ordinary custom agent that no longer follows template updates. Runtime and personal context are not part of that instruction. |

| Problem | Recovery |
|---|---|
| Catalog did not load | Select **Retry**. |
| Installation uncertain | Refresh **Agents** and check for a new copy before installing again. |
| Installation succeeded but the editor did not load | Refresh **Agents** and open the saved copy. |

## Configure behavior

The editor uses the same controls as the main agent. Configure each custom agent separately because it has its own settings.

| Setting | Behavior |
|---|---|
| **Default Model Provider** | Used for tasks on **Use agent default** and delegated work from other agents. Your own chat and explicit task choices override it. **Use app default** selects the app-wide provider. |
| **Use chat model when joining another agent's chat** | Off by default. Off, mentions and same-chat consultations use this agent's default provider. On, they follow the chat's selected provider. Tasks, messaging channels and separate delegated work keep their own provider choices. |
| **Enable Compaction** | Summarizes long conversations. |
| **Enable Memory** | Indexes the agent's chats so it can search and read past conversations, which also needs an embedding provider. Saved memory and to-dos need the `knowledge` workspace and the knowledge tools. |
| **Enable Task List** | The agent can track multi-step work in chat. |
| **Use subagents** | On by default. The agent can hand independent tasks to up to four separate instances of itself in the background. Turning it off leaves **Agent Tools** unchanged. |
| **Goal max iterations** | Your personal cap. Blank **Default** allows 2,147,483,647 cycles. Set a whole number from 1 to 2,147,483,647. Budgets still apply. Sharing and export exclude this value. |
| **Local only** | Blocks cloud model providers and internet tools for this agent. |
| **Tool discovery** | Keeps unpinned selected tools deferred until the agent searches for them. With discovery on, you can pin tools so they are visible immediately. Turning discovery off keeps saved pins and exposes every selected tool up front. |
| **Allowed Tools**, **Agent Tools** and **Skills** | Choose capabilities. **Show enabled tools only** filters the current selection together with search and server filters, and starts off each time you open the editor. Select **Save** to keep selection changes. |
| **Workspace Folders** | Chooses server workspace access. Select **tools** to grant read and write access to reusable scripts and tool projects in your account. New agents start without it. |
| Projects | Grant read and write access to their folder when you select one in chat. The operator controls whether regular users can use projects and the project shell. |

A shared agent is available after its owner unlocks their vault. Your personal context with it is encrypted under your own Vault Password. If access is removed while your vault is locked, Oscova removes the obsolete context after you unlock.

## Export or import an agent

Select the download action on an agent card to create one `.oscagent` file. It contains the instructions, selected tools, tool approval rules, skills, compatible workspace names, behavior settings and profile picture.

It never includes chats, memory, tasks, private notes, ownership, sharing or direct folder grants, and import removes subagent links.

1. Select **Import** and choose a package up to 5 MB.
2. Keep its saved name or enter another. Import creates a new agent and adds a number if the name is in use.
3. Review the number of references removed. The installation keeps only the tools, workspaces and model providers it has.
4. Select a Project if the imported agent needs an external folder.

## Encrypted conversations

Every agent, including the main agent and subagents, stores encrypted conversations and task runs. Your Vault Password unlocks their titles, messages, tool calls and results, instructions, indexes and saved sessions. Memory and private notes are encrypted too.

| Feature | Vault behavior |
|---|---|
| Memory and recall | Daily Memory and Dreaming can read your encrypted conversations while the vault is unlocked. Conversation indexing and recall need an unlocked Vault Password, **Enable Memory** and a working embedding provider. |
| Locking and task execution | Logging out leaves the key unlocked in the running Host. Restarting locks it. While locked, conversations and task execution wait for you to unlock, and scheduled attempts create no run records. |
| Hooks and notifications | Hooks receive identity and status fields without prompt text, attachments, tool arguments, task parameters, summaries, errors or decision reasons. Task outcome notifications use a generic message. Open the task to inspect its result. |

### Use encrypted text files

Select the encrypted file tools the agent needs. They read, write, append, edit and patch files inside its allowed folders.

Keep the original extension and append `.enc`, such as `notes.md.enc`.

- File paths stay visible. Contents are authenticated ciphertext, which is what ordinary file tools and shell commands see.
- The Files editor opens valid encrypted text after the vault is unlocked and encrypts it on save.
- Long tool output is saved encrypted too. Select the encrypted reader or search tool when the agent needs to inspect it. Encrypted write tools are separate selections.
- Duress credentials keep the vault and encrypted files unless your deletion selection removes them.

## Use Host Shell when Docker cannot persist a host tool

In Docker execution, normal commands run in Docker. An agent allowed to use **Host Shell** can ask for approval to run a foreground command as your current host user.

Use it only for host-persistent installs or host-only tools, and keep normal project work on the ordinary shell tool.

| Host Shell | Availability and approvals |
|---|---|
| Tool selection | Host Shell appears under **Allowed Tools** only when the selected execution provider supports it. Docker does. |
| Approval policy | Selecting it approves nothing. Its default policy asks before every call. Choosing **Auto Approve** removes that prompt under the saved agent policy. |
| Scheduled and delegated work | Scheduled tasks cannot use it. In delegated web-chat work it follows the called agent's selected tools and the parent chat's approval flow. Delegated surfaces without that approval route omit it, even with **Auto Approve** saved. |

## Expose an agent as a tool

Turn on **Expose as Tool** so other agents can call this agent, then select it in the caller's **Agent Tools** list.

Use this to delegate a focused job, such as release notes, triage or file cleanup, without putting every instruction into one agent.

| Delegated call | Behavior |
|---|---|
| Configuration and approvals | A delegated call uses the called agent's instructions, default model provider, file access, compaction and allowed tools. In web chat it uses the chat's approval flow. Where that flow is unavailable, approval-required tools are omitted. |
| Conversation | Within one chat, a call continues the called agent's default conversation unless the caller names one. Reusing a name continues that work, and a new name starts a separate child conversation. Open a read-only transcript under **Agent conversations** in the chat list. |
| Context exclusions | A delegated call does not attach that agent's memory, skills, private notes, Library context, to-do list or extra run providers. Run the agent directly when the work depends on them. |

## Edit or delete

Select **Edit** on an agent card. Saved changes apply to future runs. A response already in progress keeps its starting configuration.

Leaving the page with unsaved changes asks whether to discard the draft.

Confirm deletion to remove the agent and its entry in the chat selector. Oscova removes its threads, scheduled-task references and indexed chat memory for every user, including when the agent is or was shared.

> **Caution:**
> Deleting a shared agent affects every user who can see it. Confirm no one depends on it first.

## Related articles

- [Shared agents](references/user-guide-chat-and-agents-shared-agents.md)
- [Agents, tools and skills](references/user-guide-concepts-agents-tools-skills.md)
- [Tool governance](references/user-guide-concepts-tool-governance.md)
- [Main agent settings](references/user-guide-chat-and-agents-main-agent-settings.md)
