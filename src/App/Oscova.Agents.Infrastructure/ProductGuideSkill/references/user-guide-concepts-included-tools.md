# Included tools

Oscova Agents includes tools for files, commands, knowledge, connected services, automation and the Oscova Avatar Engine. Each tool has its own setup and default approval policy.

A run can use a catalogue tool under these conditions:

- Select ordinary catalogue tools for the agent or the task run scope.
- Local-only restrictions, approval policy and call, account or path limits still apply.
- With tool discovery, the agent may need to search for a selected tool before it appears.
- Enable Memory, Library and other runtime-provided tools through their feature settings. They have no separate selection in **Allowed Tools**.

> **Note:**
> Check qualified names and policy in **Settings > Tools**. Ordinary and encrypted file tools share base names such as `read`. The qualified names identify their sources, for example `file__read` and `encryptedfile__read`.



## Workspace and execution

| Capability | Callable tools | Access or effect | Default approval | Available when |
| --- | --- | --- | --- | --- |
| Workspace files | `read`, `write`, `edit`, `apply_patch`, `grep`, `glob` | Reads or changes files and searches for text or paths in granted workspaces. | Writes and edits are automatically approved. Patches require approval. | The tools are selected and the path is inside an allowed workspace. |
| Encrypted files | `read`, `write`, `edit`, `apply_patch`, `grep`, `glob` | Reads, changes or searches encrypted `.enc` files inside granted workspaces. | Writes and edits are automatically approved. Patches require approval. | The encrypted tools are selected, the Vault Password is unlocked and the path is allowed. |
| Directory listing | `directory__list` | Lists folders and files without changing them. | No approval prompt. | The tool is selected and the directory is inside an allowed workspace. |
| PDF text | `pdf__extract_text`, `pdf__search_text` | Reads or searches text in PDF files. | No approval prompt. | The tools are selected and the PDF is inside an allowed workspace. |
| Commands | `shell__exec`, `shell__start`, `shell__read_output`, `shell__kill` | Runs commands, follows background output or stops a background command. | Starting, running and stopping commands require approval. | Command execution is enabled. In Docker execution, commands run in the configured container. |
| Host command escape | `host_shell__exec` | Runs one command outside the container, on the host. | Requires approval. | Docker execution is active and the tool is selected. Scheduled tasks and delegated surfaces without a web approval route do not receive it. |
| Date and time | `datetime__get_current`, `datetime__convert` | Reads the current time or converts a time between zones. | No approval prompt. | The tools are selected. |
| Wait | `wait__sleep` | Pauses the current run for 1 to 300 seconds. Stopping the run cancels the wait. | No approval prompt. | The tool is selected. |

**Enable Memory** adds conversation recall while your Vault Password is unlocked. To inspect saved long tool output, select the encrypted readers explicitly.

## Memory, knowledge and agent workflow

**Enable Memory** adds conversation recall tools. A Library workspace grant adds Library tools. You can use both groups without selecting them in **Allowed Tools**.

| Capability | Callable tools | What it affects | Available when |
| --- | --- | --- | --- |
| Conversation recall | `memory__search`, `memory__get` | Searches the agent's indexed past chats and reads excerpts from one indexed chat. | Memory is enabled for the agent and an embedding provider is selected. |
| Knowledge | `knowledge__find`, `knowledge__read`, `knowledge__save`, `knowledge__delete` | Finds, reads, saves or deletes encrypted Markdown documents with frontmatter in an allowed folder, such as memory, to-dos and private lessons. Delete asks for approval. | The tools are selected. Save and delete need a writable folder. |
| Saved-chat discovery | `chathistory__list`, `chathistory__read` | Finds titles and matching excerpts across your saved chats without an embedding index, then reads a numbered range of one chat's messages. Use `since` (ISO 8601 date and time with offset) to return only chats updated and messages created after that time. | The tool is selected and your vault is unlocked. Incognito chats are excluded, and chats with local-only agents only reach local-only runs. |
| Selected speech | `speech__speak` | Speaks supplied text through your saved Speech provider, voice and output destination. | The directly selected agent is running in web chat and synthesis is available. |
| Transcription | `speech__transcribe` | Transcribes a WAV file (up to 20 MB), such as an attachment, with your speech recognition provider. For long transcripts, the tool shows the start and saves the full text for the agent to read. | The tool is selected, the WAV is inside an allowed workspace and speech recognition is available. |
| Image generation | `image__generate` | Creates one image from a text description using the provider in Image generation settings. Saves it in the chat's generated images folder and shows it in the reply. | The tool is selected, the directly selected agent is running in web chat, an image provider is selected and Local-only is off. |
| Interactive visualizations | `visualization__create`, `visualization__show`, `visualization__read`, `visualization__edit`, `visualization__delete` | Creates and manages encrypted interactive documents in the conversation. | The tools are selected in web chat and Offline and Local-only restrictions permit them. |
| Library | `library__search`, `library__get_index_status` | Searches the managed Library or reports its indexing state. | The agent has a Library workspace grant. |
| Scheduled tasks | `agenttask__list`, `agenttask__inspect`, `agenttask__read`, `agenttask__create`, `agenttask__update`, `agenttask__delete`, `agenttask__run` | Reviews and searches tasks and their run results, reads a run's transcript, changes task definitions or starts a run. | The tools are selected. Creating, changing, deleting and running tasks require approval. |
| User notifications | `notification__notify` | Adds a notification for the signed-in user. | The tool is selected. |
| Voice calls | `call__start`, `call__end` | Calls you through Live Voice in the browser, or hangs up. See [Live Voice](references/user-guide-getting-started-live-voice.md). | The tools are selected, Live Voice is set up and Oscova is open in a browser. |
| Channel files | `notification__send_file` | Sends one readable workspace file of up to 10 MiB to the messaging conversation you wrote from, or to Telegram, Discord or Slack when named. See [Send files](references/user-guide-connections-send-files.md). | The tool is selected and the channel is running. |
| User questions | `user_question__ask` | Presents one to four questions, each accepting one suggested answer or custom text. Submit continues the conversation. Cancel closes the card silently. | Selected directly in authenticated web chat. Enabled and pinned for new main agents, manually enabled for existing or custom agents. |
| Skill authoring | `skillauthoring__create`, `skillauthoring__update`, `skillauthoring__import` | Creates or edits a skill, or imports one folder containing `SKILL.md` for the current agent. | You can manage custom skills. Changes require approval by default. |
| Plugin assignment | `agentplugin__assign` | Selects an installed plugin for the current agent from the next turn. | Assignment requires approval by default. Hooks and MCP servers need separate approval. |
| Skill registry | `skillregistry__search`, `skillregistry__inspect`, `skillregistry__install` | Searches the online registry, reviews a result or installs a skill. | Internet access is allowed. Installation requires approval. |
| MCP registry | `mcpregistry__search`, `mcpregistry__install` | Searches the online registry or installs an MCP server configuration. | Internet access is allowed. Installation requires approval. |
| Application logs | `logs__read` | Reads application logs available to the calling user. | The tool is selected. |

## Connected services and Internet

Plugin tools appear here by base function name. Select their qualified names in **Settings > Tools**, where the prefix identifies the installed plugin.

| Service | Callable tools | Required setup | Data effect | Available when |
| --- | --- | --- | --- | --- |
| Web page retrieval | `web__fetch` | No connected account. | Sends a URL request and returns readable page content. | Internet access is allowed and the tool is selected. |
| Gmail | `search_emails`, `read_email`, `send_email` | The Google Workspace plugin and a connected Google account. | Searches or reads messages in that account, or sends an email. | The matching account is connected and Internet access is allowed. Sending email may require approval. |
| Google Calendar | `list`, `get` | The Google Workspace plugin and a connected Google account. | Lists or reads calendar events. | The matching account is connected and Internet access is allowed. |
| YouTube | `list_subscriptions`, `check_new_uploads`, `get_video_details` | The Google Workspace plugin and a connected Google account. | Reads subscriptions, recent uploads or video details. | The matching account is connected and Internet access is allowed. |
| Outlook | `list_emails`, `read_email`, `search_emails`, `send_email` | The Microsoft Graph plugin and a connected Microsoft account. | Reads account data or sends an email. | The matching account is connected and Internet access is allowed. Sending email may require approval. |
| Microsoft To Do | `list_task_lists`, `list_tasks`, `create`, `update`, `delete` | The Microsoft Graph plugin and a connected Microsoft account. | Reads or changes task lists and tasks. | The matching account is connected and Internet access is allowed. Creating, updating or deleting data may require approval. |

Local-only runs cannot use Internet-classified tools. Review the arguments and approval policy before allowing a tool to change data in a connected account.

## Avatar Engine

Select the tools you need. They require an installed, running and reachable Avatar Engine.

| Action | Callable tools |
| --- | --- |
| Connect or check health | `avatar__connect`, `avatar__check_health` |
| List and select avatars | `avatar__list`, `avatar__select` |
| List and set emotions | `avatar__list_emotions`, `avatar__set_emotion` |
| Change the visible presentation | `avatar__set_background_color`, `avatar__set_resolution`, `avatar__set_presentation_settings` |
| Show or clear a message | `avatar__show_message`, `avatar__clear_message` |
| Speak text | `avatar__speak` |
| Shut down the engine | `avatar__shutdown` |

Pair the engine with the Host before using these controls. If a tool reports a pairing or access issue, open **Avatar** settings and complete pairing yourself. Agent tools cannot approve pairing. See the [Avatar Engine guide](references/avatar-engine-overview.md).

## Runtime-provided tools

Oscova adds these tools to individual agent runs. **Settings > Tools** has no separate rows for them.

| Capability | Callable tools | Available when | Important boundary |
| --- | --- | --- | --- |
| Tool discovery | `search_tools` | Tool discovery is enabled for the agent. | Search returns only selected tools that remain eligible for the current run. |
| Assigned skills | `load_skill`, `read_skill_resource`, `run_skill_script` | The active agent has assigned skills. Script execution must also be enabled for `run_skill_script`. | Skill reads are scoped to assigned packages. Script execution follows its configured execution mode and approval policy. |
| In-session todo list | `todos_add`, `todos_complete`, `todos_remove`, `todos_get_remaining`, `todos_get_all` | Todo support is enabled for the active agent. | These todos organize the current run and are separate from Microsoft To Do. |
| Image analysis | `analyze_image` | The selected model supports image input and the run includes vision support. | The image must be in an allowed location and is sent to the selected model provider. |
| Configured agents as tools | Dynamic names based on the target agents | The current agent is allowed to call one or more compatible agents. | The called agent keeps its own tools, file grants and local-only restrictions. |

## Official plugins

| Plugin | Capability type | Callable tools | Required setup | Available when |
| --- | --- | --- | --- | --- |
| Web | Agent tools | Base names `search` in Web and News, plus `get_top_headlines` in News | Activate the plugin and configure the relevant user-supplied credential. | The plugin is active, its credential is available and Internet access is allowed. |
| Foundry Local | Model provider | None | Install and activate the plugin, then configure a local model. | The plugin is active and its model is ready. |
| LlamaSharp | Model provider | None | Install and activate the plugin, then configure a supported model file. | The plugin is active and its model is ready. |
| Local Speech Recognition | Whisper recognition provider, with separate CPU and CUDA editions | None | Install and activate the recognition plugin, then download its model. | The plugin is active and recognition is ready. |
| Local Speech Synthesis | Kokoro synthesis provider, with separate CPU and CUDA editions | None | Install and activate the synthesis plugin, then download its model. | The plugin is active and synthesis is ready. |
| OpenAI and ElevenLabs | Hosted speech providers | None | Install the optional plugin you want. Select its credential and provider settings. | The plugin is active and the saved speech configuration is usable. |
| Browser | Managed website tools | Inspect the Browser entries in the live catalog | Enable the Browser plugin and prepare Chromium on first use. | An authenticated web chat is active and its network policy permits browser tools. |
| Microsoft MXC and Docker | Shell and skill execution environments | Existing shell and skill tools | Select an available environment in operator Execution settings. Docker is optional. | The selected plugin and prerequisites are available on the execution device. |

## Dynamic and installed tools

Installed MCP servers and custom plugins add tools with configuration-specific names. Configured agents can also appear as dynamically named tools. Check **Settings > Tools** for the live catalog.

Manage tool sources in:

- [MCP servers](references/user-guide-connections-mcp-servers.md)
- [Custom agents](references/user-guide-chat-and-agents-custom-agents.md)
- [Plugins](references/user-guide-settings-and-admin-plugins.md)

## Related articles

- [Agents, tools and skills](references/user-guide-concepts-agents-tools-skills.md)
- [Tool governance](references/user-guide-concepts-tool-governance.md)
- [Workspaces](references/user-guide-concepts-workspaces.md)
- [Connected accounts](references/user-guide-connections-connected-accounts.md)
- [Plugins](references/user-guide-settings-and-admin-plugins.md)
- [Avatar Engine](references/avatar-engine-overview.md)
