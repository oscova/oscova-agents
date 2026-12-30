# Main agent chat

Use the dashboard to chat with your AI agents. Choose an agent and model, attach files, approve tools, talk by voice or work in a project folder. You can inspect the work behind each reply. Your Vault Password protects saved chats with on-disk encryption. Incognito chats stay in memory.

Start by sending a message and approving any tool requests. The same screen has controls for goals, projects, the Workspace panel and website browsing.



## Start a chat

Select the plus button above the chat list. If you leave the new chat empty, returning to the dashboard can reopen your most recent saved conversation.

On mobile, tap **Continue last chat** above the empty message box to reopen the latest saved chat in the current project. The shortcut disappears when you start a message or attach a file. It also stays hidden in Incognito mode.

### Choose the agent and model provider

| Control | How it works |
|---|---|
| **Agent** | Choose the conversation's owner beside the message box. After your first message, start another chat to change agents. |
| Provider selector | Choose a saved connection to a local or hosted AI model. You can change providers between turns without editing the agent's saved default. |
| Default chat provider | Sets the initial selection. Changing the draft agent keeps the provider you selected. |
| Invited agent | Its model follows its own setting. See Consult another agent. |

Oscova shows progress while it checks the selected provider before the chat starts.

| Check result | Action |
|---|---|
| No providers | Add a provider. |
| No default provider | Choose a provider beside the message box. |
| Check failed | Fix the provider or credential and select **Retry now**. |

The service status indicator keeps checking the active provider. When it is red, the input row is disabled until you fix the provider, credential or local service and select **Retry now**.

### Use a starter card

An empty chat shows three starter cards from a larger set. The selection refreshes each hour. Your first chat includes a welcome and a tour card.

Select a card to fill the message box. You can edit the prompt before selecting **Send**.

### Make the chat Incognito

For a temporary conversation, select **Incognito** in the chat header before sending. The header shows a persistent notice and the chat carries an **Incognito** badge in the list. The setting is fixed after the first message.

Incognito chats:

- stay in memory and are excluded from the history available to learning tasks;
- are deleted with their attachments when you sign out, after about 30 minutes of inactivity, or when Oscova restarts;
- do not stop external models or tools from receiving what you send them.

If the active Incognito chat expires, Oscova opens a new ordinary draft and shows a notice. You can also delete an Incognito chat from its row menu.

## Send a message

| Input | Action |
|---|---|
| Return on a phone or tablet | Insert a line break. Tap the send arrow to send your message. |
| Enter on desktop | Send the message. During a response, Enter does not cancel the run. |
| Shift+Enter | Insert a line break. |
| Escape | Stop the selected run during a response. |
| Attachment only | Send a supported attachment without typing a message. |

Each chat keeps its unsent text when you switch chats or visit Tasks on the same browser connection, even before its first message. Sending or clearing the text removes the draft.

Drafts stay in memory. Switching chats stops unfinished uploads and keeps ready files with the draft. Reloading, closing the tab or restarting Oscova clears your drafts.

### Attach files

Attach files with the paperclip, or paste a copied image with **Ctrl+V** (**Cmd+V** on Mac). You can remove each pasted image or send it with or without a message. If the name is already in the draft, the next copy gets a number, such as `image (2).png`.

While files upload, Oscova shows progress and locks the message box. Tap **×** beside the percentage to stop the current upload and skip the remaining files. Your draft and any files already marked ready stay in place.

| Attachment limit | What you can send |
|---|---|
| File types | PNG, JPEG, GIF, WebP, TXT, Markdown, JSON, CSV, LOG, XML, YAML, PDF and WAV. |
| Per message | Up to 50 attachments. |
| Size | Up to 10 MB per attachment (20 MB for WAV). Keep the entire upload below 200 MB. |
| Larger reference material | Use the Files screen or an assigned workspace folder. |

Attachments belong to that message and are separate from the long-term workspace files uploaded through the [Files](references/user-guide-knowledge-and-files-files.md) screen.

The agent can analyze image attachments only when the active provider has **Supports images** enabled. Without it, images stay attached but the agent may not be able to inspect them.

To ask what a WAV recording says, turn on the **Speech** tools for the agent and set up speech recognition in [Voice](references/user-guide-getting-started-voice.md). The agent transcribes the recording with your recognition provider.

### Watch the context estimate

When the selected provider has a saved **Context Window Size**, Oscova estimates the draft, prior session context, provider instructions, tools, attachments and reserved output before sending.

If the estimate is too large, you can cancel and shorten the message, or continue anyway. Oscova sends your attachments to the agent only when you send the message.

The context ring in the chat header shows used and remaining space. Select it for the breakdown, or type `/context` to refresh it. Use it for planning. The provider counts billed tokens separately.

## While the agent works

### Follow the response

An accepted response keeps running if you navigate away, switch chats, refresh, close the tab or end a CLI viewer. Return to the chat to see the current partial response and watch it update.

New content follows the bottom while you stay near it. Scroll up and following pauses until you select **Jump to latest**. Several chats can generate at the same time.

If a run pauses for a tool approval or a question, returning to the chat shows that card so you can answer and continue the same run.

### Stop, resume and retry

| When | Run behavior |
|---|---|
| **Stop** | Cancels the selected run, even while it waits for approval. Your draft and other chats keep their state. Shutting down the host cancels in-flight work. |
| Partial response | Stopping keeps partial text and completed tool results. Unfinished calls show **Cancelled**. Changes a tool already made stay in place. |
| **Resume** | After a stop, select the Play icon in the empty composer. The agent continues from saved text and completed tool results without adding a user bubble. |
| Continuation | The agent gets instructions to avoid repeating earlier text and check interrupted actions before retrying. A separate assistant bubble holds the fresh response, so wording may differ. |
| **Send** | Typing a message or attaching files switches the composer back to Send. |
| Restart | After restarting, unlock your Vault Password and select Resume in the saved, stopped chat. Resumption is manual. A forced shutdown before saving can prevent recovery. |
| **Retry** | Continues a failed text request using the saved conversation and completed tool results. Your next draft stays in the composer. Attachment-only failures have no Retry. |
| Start or upload failure | If starting or uploading fails, Oscova restores the draft and pending attachments when it can. |

### Send follow-up messages

When you send a message during a reply, **Follow-up behavior** in **Settings > General** determines when the agent receives it.

| Follow-up behavior | When the message runs |
|---|---|
| **Queue** (default) | After the current response. Each queued message gets a separate turn, in order. |
| **Steer** | During the current response, at the next model call. |
| Ctrl+Enter | Switches to the other behavior for this message only. |

Follow-up rows appear above the composer. Use **Steer** to move a queued message into the current response, **Delete** to remove it, or **More actions > Edit message** to return its text to the composer.

Accepted steering text shows **Steering** until the agent receives it.

Limits and recovery:

- Follow-ups accept text and references to existing workspace files. Send new uploads in a normal turn. See Use slash commands for command behavior during a reply.
- Stop or failure pauses queued messages until a later web turn completes. A turn from a messaging channel on the same chat does not drain the web queue.
- Queues are held in memory and are lost when Oscova restarts.
- A denied follow-up returns its text to the original chat's composer. Steering text the agent never received returns there once when the run ends, appended to any newer draft.
- Editing a queued message that has already started only refreshes the list.

### Answer agent questions

An agent can ask up to four questions at once. The card becomes active after the agent finishes its response.

1. Select each heading.
2. Choose a suggested answer or write your own. Nothing is selected automatically.
3. Select **Submit answers** to send all answers and continue.

**Cancel**, or Escape inside the card, closes the questions without continuing. Sending a normal message instead makes the unanswered card inactive.

Pending questions survive a reload, unsaved answer drafts do not. Incognito questions disappear with their chat.

New main agents include the **User Question** tool. For an existing main agent or a custom agent, enable it under **Allowed Tools**.

It works when that agent is selected directly in web chat and collects preferences and missing information. Tool permissions still use their own approval prompts.

If submission fails, your choices stay while the question is active. Select **Submit answers** again. If an interrupted response leaves an unfinished card, send a new message to ask again.

## After a response

| Action | Result |
|---|---|
| **Copy** | Copies the original Markdown, including code indentation. Find it beneath the final text bubble. |
| **Regenerate** | Replaces the latest completed response to a human request. Regeneration keeps no alternate versions and does not repeat the prompt. If the replacement fails, the chat shows the usual failed-run recovery. |
| **Branch in new chat** | Opens an independent chat from that point. See Branch a chat. |

Each table in a reply has **Copy** and **Expand table** above it. Copy produces tab-separated text with headings, ready for a spreadsheet. Expand table opens a larger read-only view that scrolls in both directions.

Code blocks have their own **Copy**, which copies only the code and preserves spacing. If a copy fails, try again or select and copy the text manually.

Replies display LaTeX equations inline when enclosed in single dollar signs, such as `$x^2$`. For an equation on its own line, put `$$` on a separate line above and below it. **Copy** preserves the LaTeX source.

## Approve tools

When a tool requires approval, Oscova shows the tool name and its arguments before continuing. Shell and skill-script approvals start with their full arguments expanded and say whether they run on the host or in Docker.

Approving a skill script runs the whole script. Its commands are not approved one by one.

### Read tool activity

Consecutive tool calls collapse into one activity line. It names the first two tool categories, adds "and more" for others, and counts every call.

Assistant commentary, reasoning and requests for approval or information start a new group. Failed tools appear in the warning color with their count.

Expand the line to see every call in order, then select a call for its input, result and timing. **Technical details** shows the full arguments, the exact tool name and the timestamp.

Long results show 1,600 characters first, and **Show full result** reveals the complete retained output. Details you open stay open while activity arrives.

### Decide on an approval card

Choose how to handle the pending call.

| Decision | Effect |
|---|---|
| **Allow once** | Approves that pending call. |
| **Allow for this session** | Approves it and remembers the tool for this conversation and executing agent, across different arguments. Shell and skill-script grants also include the selected project, device and Host or Docker target. |
| **Deny** | Rejects the call without creating a permanent deny rule. |

If Oscova cannot establish the tool's identity, session approval is disabled and you can still allow once or deny.

### Choose an approval preset

New chats start with **Use agent policy** until you choose another preset under **Approvals** beside the composer. Your choice applies to this chat and becomes the default for new chats across projects and devices on your account, even before you send a message.

Reopening a chat keeps its own preset. Changes in Incognito stay in that chat. Hover over a choice or focus it to preview what it does.

Typing `/permissions default`, `/permissions auto`, `/permissions reject` or `/permissions full` selects the matching preset in the table for this chat only. The default for new chats stays as it was.

| Preset | Behavior |
|---|---|
| **Use agent policy** | Follows each tool's policy. Matching session permissions satisfy approval requests. |
| **Auto-approve** | Approves otherwise available tools that ask for approval. |
| **Auto-reject** | Rejects approval-required calls, including calls with a matching session permission. |
| **Full access** | Only the operator can choose this. It approves otherwise available tools. The ordinary shell runs outside Docker on the named machine with the destructive-command filter disabled. |

> **Warning:**
> Before selecting Full access, check the machine named in the menu. A project on a connected device runs there, and a disconnected device fails rather than falling back to the server. Commands get the reach of the operating-system account running that process, without added administrator privileges. Tool denial, account permissions, Offline or Local-only restrictions, disabled shell execution and operating-system limits still apply.

The preset applies to runs admitted after you change it. A running turn and existing background jobs keep their captured preset and target, and the composer names the running turn's actual mode when it differs.

Use **Stop** to interrupt current work.

Auto-approved calls show a compact **Auto-approved** status.

Expand the activity and its approval row to see the saved tool, agent and decision, such as **Auto-approved by session permission** or **Full access**, plus the machine and target when available.

A delegated agent's tool calls appear in its transcript under **Agent conversations** in the chat list.

### Manage session permissions

Open **Session permissions** beside the composer to see current grants from the server. Each grant names its agent and, when available, its device. Under **Auto-approve**, **Auto-reject** or **Full access**, grants show as unused. Select **Revoke** to remove one or **Revoke all** to remove every grant for this conversation.

Revocation affects future decisions. Approved work stays in place and running processes continue. Changing presets keeps grants. Auto-reject takes precedence over grants, and revoking them leaves Full access on.

### What survives a refresh or restart

| State | Refresh or change chats | Restart Oscova |
|---|---|---|
| Allow once or Deny | The decision stays in history. A later call may prompt again. | History remains without granting permission. |
| Allow for this session | The grant remains for this conversation and executing agent. | The grant expires. Its historical label remains. |
| Saved composer preset | The choice remains. | The choice remains, with current authority checked before execution. |
| Incognito permissions and history | Remain while that temporary conversation exists. | Discarded. |

Branches start with **Use agent policy**. New chats and branches start without session grants. Copied history carries no authority. A pending request that is stale after a restart shows that it expired, and the agent must request the tool again.

## Use slash commands

Type `/` as the first character to open the command menu. Keep typing to filter, use Up and Down to move, Tab to complete, Enter to run and Escape to close.

The menu includes built-in actions and the skills assigned to the addressed agent in this project. Selecting a skill puts its command in the composer. Add any arguments and press **Send**, or type the whole command yourself. The transcript displays the command beside its arguments.

When two plugins publish the same skill name, use the qualified command shown in the menu, such as `/checklist:review`.

| Command | What it does |
|---|---|
| `/compact` | Asks the selected model to summarize older session context while protecting the two most recent user turns. Available once the chat has a saved model session. The visible transcript does not change and pending attachments stay staged. |
| `/context` | Refreshes and opens the context-usage estimate. Available when a model provider is selected, including on a new draft. |
| `/goal` | Opens goal entry. `/goal <objective>` saves the objective and starts goal pursuit without adding a human message. |
| `/new` | Starts a new draft through the normal new-chat action, clearing pending attachments with the old draft. |
| `/permissions` | Shows this chat's approval preset and the four mode words. `/permissions auto` (or `default`, `reject`, `full`) sets the preset for this chat. |
| `/rename` | Opens the rename dialog. Oscova renames a draft locally. For a started chat, it renames the saved conversation. Pending attachments stay staged. |
| `/research` | Completes to `/research ` for a topic. `/research <topic>` sends your text as typed, as an ordinary message or a follow-up during a reply. The agent saves a sourced Markdown report under `research/` in the default workspace and links it in the reply. |
| `/resume` | Lists your 10 most recently updated saved chats with their IDs. `/resume` with an ID, or its first characters, opens that chat. |

A request on the lines below `/permissions auto` or `/resume` with an ID is sent after the command succeeds. A mistyped mode or an unmatched ID stays in the message box with the correction, and nothing is sent.

An unknown or unavailable command stays in the message box with an error instead of being sent.

## Work toward a goal

A goal keeps the agent working on an objective across several replies until a completion check finds nothing left to do.

1. Type `/goal`, enter the objective and select **Start goal**. Or type `/goal <objective>` to start directly.
2. Watch the goal strip above the composer. It shows the objective, state and cumulative working time.
3. Review the result yourself. A model can wrongly judge a goal complete, so ask for evidence such as the finished file's contents.

How it runs:

- The objective is saved separately from chat messages. Starting while the agent is busy lets its current work finish first.
- After each reply, a completion check assesses the objective against the latest response. Checks use the same model and provider and add token usage.
- Steer and Queue behave as usual. Queued messages run before more goal work. Goal tools appear automatically during pursuit.

Use the controls above the composer to manage pursuit.

| Goal action | What changes |
|---|---|
| Pause or resume | **Pause** stops pursuit and keeps progress. **Resume** continues a paused or blocked goal with a fresh iteration allowance and the same session. |
| Edit the objective | **Edit** opens the composer. **Save goal** applies your edit and **Cancel** discards it. Both restore your normal draft and attachments and keep the goal's state. |
| Remove the goal | **Clear** removes the goal and stops further continuation. A worker already running finishes its current work. |
| Stop the run | The ordinary **Stop** button pauses the goal with **Stopped** until you select **Resume**. |

A paused or blocked strip shows a short reason. Resolve missing input, provider access or a budget limit before resuming.

If the agent posted a question card, answer or dismiss it, then select **Resume**. Answering is an ordinary chat turn and does not resume the goal by itself.

You can configure the iteration cap and the instructions for goal pursuit.

| Location | Goal settings |
|---|---|
| Agent editor | **Goal max iterations** sets your personal cap. A blank **Default** allows completion-driven work up to 2,147,483,647 cycles. Budget limits still apply. |
| Instruction settings | Find **Goal judge instruction** and **Goal continuation template** in **Settings > Instructions**. |

Saved goals and instructions are encrypted under your Vault Password. After a restart, an active saved goal is paused with **App restarted** until you select Resume.

Incognito goals disappear with their chat. Working time excludes pauses and downtime.

## Work in a project

A project ties a chat to a folder on a connected computer, so file tools, shell commands and Git inspection run there.

### Add a project

1. Select **Add project**.
2. Choose a connected device. The operator can also choose the server. To connect a laptop, follow [Device nodes](references/user-guide-getting-started-device-nodes.md).
3. Enter a name of 1 to 100 characters and the absolute path of an existing folder on that device. Oscova does not create the folder.
4. Select the **+** beside the project to start a chat there, and choose an agent with coding tools. The **+** beside **General** starts a chat without a project.

Requirements:

- Regular users need the Projects permission from the operator, and the operator's project-shell permission to run commands.
- Install Git on the device to use **Changes**, and install the tools your repository needs in the selected execution environment.

The chat header shows **General** or the project and folder. Relative file and shell paths resolve against that folder. The agent keeps its other configured folders and private data.

Delegated agents receive the shared folders temporarily and keep their own tools, privacy restrictions and approval requirements. Approval cards name the requesting agent.

### Where commands run

Project commands use the operator's selected [execution environment](references/user-guide-settings-and-admin-execution.md) on the project's computer.

| Environment or file location | How it behaves |
|---|---|
| Host | Runs commands with the process's operating-system access. |
| Docker and Microsoft MXC | Install the plugin and prerequisites on the project device. An unavailable environment never falls back to Host. |
| Local-only | Blocks Host shell execution. File tools remain available when shell execution is disabled. |
| Server workspace | Make an explicit workspace request in a project chat to reach server files. The file tool reads server uploads through its workspace environment with read-only access. Attachments stay on the server. |
| Offline project | An offline project keeps its chat history, but new project actions wait until the same node reconnects. Requests never fall back to the server or replay interrupted writes. |

### Review files and repository changes

Open **Files** in Workspace to browse the project or another allowed folder. Selecting a folder changes the preview only.

**Changes** shows the whole repository, including edits made outside Oscova:

| Change type | Comparison |
|---|---|
| Staged | Last commit against the index. |
| Unstaged | Index against working files. |
| Untracked | File against empty text. |

- Select a changed file to read additions (`+`) and removals (`-`) in one column. New files appear under **Untracked**.
- Select **Refresh** to pick up external edits. Saving a file or finishing the parent run also refreshes the panels.
- Repository comparisons are read-only. Child transcript tabs keep the parent's project scope.

Repository review has the following limits.

| Display | Limit |
|---|---|
| Folder listing | 500 direct entries. |
| Text and each comparison side | 512 KiB and 5,000 lines. |
| Changed files | 2,000 entries within 2 MiB of status output. |

- Binary, oversized, conflicted and unsupported files show a status instead of a comparison.
- Supported: a repository whose `.git` directory sits inside the selected root. Unsupported for review: linked worktrees, submodules, external metadata, included Git configuration and files using filters such as Git LFS. An unused global LFS registration is fine, and files and coding still work.
- Missing Git or local objects produce an unavailable state. Nothing is downloaded.

### How projects are stored

- Project settings persist independently of chats, and a saved chat keeps its project association.
- Removing a project from its section menu keeps its files and chats, grouped as unavailable. Adding the same path later creates a new project without reassigning those chats.
- If a folder disappears or access changes, restore access or start a chat in an available project.
- Project chats are encrypted and need your unlocked Vault Password. Project names, paths, repository contents and Git data stay ordinary files. In Incognito, the chat stays in memory while the project catalog and file edits persist.

## Use the Workspace panel

Select **Open workspace** in the chat header. Files, artifacts and browser tabs share one tab strip above the viewer. Select **New tab** (+) for **Files**, **Changes**, **New browser tab** or an item under **Artifacts**.

Opening or focusing a browser tab can reveal the panel automatically.



The layout depends on the available space.

| Layout or control | How to use it |
|---|---|
| Chat and viewer | The standard panel shares the window with chat. **Enter full view** gives the viewer the conversation area, and **Return to chat** restores the split. On smaller screens the panel overlays the conversation. |
| File navigation | Wide previews show file navigation on the right. Drag the divider, or focus it and use the arrow keys. Narrow previews use **Back** to return to the file list. |
| Desktop dividers | On large desktop windows, drag the dividers beside chat to resize the conversation list and the panel. The browser remembers both widths on this device. |
| Sidebar toggle | The sidebar toggle below the app icon shows **Close sidebar** or **Show chats**. Settings navigation follows the same pattern with **Show settings navigation**. |

### Browse and open files

You can browse **Files** before sending a message. A General chat shows the selected agent's allowed folders, and a project chat starts at its project folder. Choose a root at the top of the list.

- Open a file from a reply, **Artifacts**, **Files** or another document. Each route selects the same tab and keeps your unsaved edits. The header shows the full path you can give the agent.
- Markdown links and images use the document's folder. For example, a link to `notes.md` in `/project/Trips/trip.md` opens `/project/Trips/notes.md`. You can also use the full path.
- Close a tab with **Close**. Closing the active tab selects another open document, or returns to folder browsing when none remain.
- Switching to Changes, refreshing or hiding the panel keeps open tabs and unsaved drafts. Arrow keys, Home and End move between document tabs.

Right-click a file or select its ellipsis button for the file menu:

| File action | What it does |
|---|---|
| **Add to chat** | Places a removable card above your unsent message showing the filename, workspace and path. After sending, the card stays beside your message and the file reference reaches the agent separately. The agent's existing access permissions still apply. |
| **Copy** | Offers the relative path, the absolute path on the owning device, or the filename. |
| **Download** | Saves the original bytes to the device running your browser, including files stored on another node. Editing that copy does not change the original. |

### Edit a workspace file

1. Open a writable text file through **Files** or **Artifacts** and select **Edit**. Markdown opens in rendered preview, and **Preview** renders unsaved changes while editing. Other text opens in the source editor.
2. **Save** appears once your draft differs from the loaded text. Typing never saves.
3. **Cancel** restores the loaded text, exits editing and keeps the file open.

Check the file location, encoding and size before saving.

| Requirement | Editing behavior |
|---|---|
| Location | Edits replace the file on its original computer. Node files need that node connected and authorized. |
| Encrypted text | Encrypted `.enc` text must decrypt with your unlocked vault and stays encrypted after saving. |
| Encoding and size | Text must be valid UTF-8 without NUL characters, within 512 KiB (524,288 bytes) and 5,000 lines, including decrypted text. The original byte-order mark and LF or CRLF line endings are preserved. |
| Draft lifetime | Drafts exist only in the open application. Save before closing or reloading. Your browser warns about unsaved changes. |

Closing a dirty tab, switching or creating a chat, selecting another agent, changing roots, leaving the page or deleting the selected chat asks **Save**, **Discard** or **Cancel**.

Every dirty file must save before the action continues. Discard continues without writing, and Cancel keeps the current scope.

If another writer changed the file, Save opens a conflict dialog.

**Overwrite with my edits** rechecks and replaces the latest version. **Reload latest** asks before discarding your edits, fetches the current file and cancels any pending close or navigation.

**Cancel** and failed reloads keep your draft. If a node disconnects or access changes, restore it and retry Save. A retry after an interrupted save can open the same conflict dialog.

### Inspect artifacts

**Artifacts** lists files the agent created, changed or linked in its replies, deduplicated by path and showing the current file rather than a saved copy.

A file link in a reply opens its document tab. Local image references display in the reply, and selecting one opens its preview. The conversation's file permissions still apply.

The same previews apply when you open a file from **Files**.

| Format | Preview |
|---|---|
| Markdown | Uses the same safe renderer as chat. |
| Plain text, source code, JSON, YAML, CSV, XML and similar text | Uses the source viewer. You can edit writable files. |
| Encrypted `.enc` text | Unlock your vault to preview or edit. Downloads stay encrypted. |
| PNG, JPG/JPEG, GIF and WebP | Opens as a read-only image. |
| PDF | Opens in the browser's PDF viewer. |
| Other workspace files, including files without an extension | Valid UTF-8 text opens as source. You can download binary files. |

Markdown and text previews are limited to 512 KiB (524,288 bytes) and 5,000 lines. Larger files remain downloadable.

In the preview header, **Copy** copies the text including unsaved edits. **Download artifact** saves the original file.

Creating or changing a file does not force Workspace open. Closing the panel or a tab does not remove files. If a file is moved, deleted or no longer permitted by the agent's workspace access, the preview stops serving it.

## Browse a website together

With the **Browser** plugin enabled, select **New browser tab** in Workspace, enter a URL or search phrase and press Enter.

Ordinary HTTP and HTTPS links in chat open here too. Modified clicks and your browser's link context menu keep their usual external behavior. If Browser is unavailable, chat links open externally.

The agent can list the chat's tabs, read a page, navigate the same tab, click, fill fields, choose options, scroll and transfer files. Ask it to use an existing tab to continue together.

You can also interact directly without an agent turn. Simultaneous input can interfere, so coordinate through chat. The violet pointer marks agent actions and fades after three seconds.

The following limits apply across browser tabs.

| Feature | Availability and limits |
|---|---|
| Live tabs | Each user can have eight live tabs across regular and Incognito chats. Close one before opening another at capacity. |
| File transfers | Website uploads accept up to eight files totalling 32 MiB. Agent file transfers follow the agent's folder permissions and the same 32 MiB limit. |
| Phone access | Phones can view the page. Interaction and sign-in need a desktop. |
| Navigation | Back and Forward use the selected tab's history. Popups open beside their opener and return there when closed. |

Files:

- Website file inputs open your device's file chooser when your browser permits it. Otherwise use the file-selection overlay.
- A **File ready** download has reached the Oscova host. Select **Save to device** to transfer it to the device you are using.

Regular and Incognito chats retain different website data.

| Data | What persists |
|---|---|
| Tab list | Regular chats remember tab titles, URLs and selection after a restart. Selecting a saved tab reloads its URL. Unsaved forms, scroll position and navigation history are not restored. |
| Managed website profile | Regular chats share your managed website profile. Cookies, site storage and site settings persist so website sign-ins survive. They are not encrypted with your Vault Password, and equivalent operating-system credential protection is not guaranteed. |
| History and caches | Browsing history, tab sessions and caches are deleted when the managed browser starts and stops. It never uses your personal desktop browser profile. |
| Incognito state | Each Incognito chat starts with separate temporary website state, discarded with that chat or when the browser stops. |

The managed browser runs on the Oscova host, so localhost addresses refer to that host. Chromium downloads on first use and needs internet access, disk space and its operating-system dependencies.

The page is streamed as images, so website screen-reader access, IME composition and native operating-system authentication dialogs are not supported.

Sign-in and safety:

- When sign-in or verification blocks progress, the agent should ask for help and end its turn. Complete the step, then send a message to continue.
- Google sign-in is unsupported in the tested configuration. Other websites and identity providers can also reject an automated browser.
- Offline and Local-only restrictions prevent agent browser use, including localhost pages. Manual browsing stays available.
- Browser actions run with the website account's authority. Confirmation before consequential actions is agent guidance, so review what you authorize.

## Bring other agents into the chat

### Consult another agent in this chat

1. In an existing chat, type `@` at the start of the composer and choose a custom agent you can access. Use the arrow keys with Enter or Tab, or select the name.
2. The composer shows a removable recipient token. Add your question and send it.
3. That agent answers this message. Your next unaddressed message goes back to the chat owner.

For example, ask Aaron to implement a page, then address Barry for design advice. Barry's answer and expandable tool activity appear under his name in the same transcript.

Address Barry again later and he keeps his earlier work and receives the discussion added since his last turn. Reopening a saved chat keeps this context. Incognito participant work disappears with the chat.

How consultation works:

| Consultation | How it works |
|---|---|
| History and uploads | The invited agent sees the shared chat history and earlier uploads in that chat. |
| Agent configuration | The invited agent uses its own model, tools, instructions, skills and context features. |
| Provider selection | Enable **Use chat model when joining another agent's chat** in the invited agent's editor to use the chat's provider for mentions. Otherwise the composer shows the invited agent's provider read-only. Sending or removing the recipient restores the owner's selection. |
| Permissions | The chat's privacy restrictions and approval rules still apply. The invited agent does not inherit the owner's private folder. |
| Follow-ups | If the active response belongs to another agent, your addressed follow-up waits in the queue. |
| Agent-to-agent requests | An agent with permission can consult an invited participant in this chat or a separate delegated conversation. Joining a chat grants no agent permission to call that participant. |
| Fresh context | A caller can request an answer without earlier discussion. This starts a fresh session and preserves the shared one. Text such as `@Barry` in a reply never invokes anyone. |

### Review delegated conversations and subagents

When an agent delegates work, expand **Agent conversations** under the open chat in the chat list. Each row shows the agent's name, the conversation name if supplied, and its status.

Select a row to read the exchange and tool activity. Choose **Back** to return to the parent chat and its draft. In an archived chat, the same list appears above the conversation.

| During delegation | What to expect |
|---|---|
| Naming conversations | The calling agent supplies a short task name when starting a copy of itself. For a named specialist, it can reuse a conversation name to continue that work or supply a new name for a separate conversation. |
| Subagent limits | A subagent is a separate instance of the chat owner with a fresh history. Up to four run at once. They cannot start further subagents or ask you questions. |
| Waiting | **Waiting for subagents** appears when the owner has nothing else to do. Turn off **Use subagents** in the owner's settings to prevent it from starting them. |
| Replying to the owner | Send messages or answer the owner's questions while it waits or resumes work after a subagent result. The owner receives the answer in the same run. |
| Child transcript | The child transcript is read-only. Use the parent chat to send messages, answer approvals or change run options. While the parent run is active, **Stop** cancels it and its running subagents. Failed delegated calls add no child turns. |

## Explore interactive visualizations

Ask something like "Can you help me see how a pendulum changes when I vary its length and mass?" The main agent includes the `visualize` skill and its companion tools by default and can build a self-contained interactive explanation inside its reply.

Other agents need the skill and the Visualization toolset selected in their settings.

The main agent also includes the `oscova-research` skill, which tells it how to answer `/research`: search and read sources, or ask a research agent it may call for cited findings, then write and link the report.

- Operate the sliders and buttons directly. Those interactions stay inside the visualization and send no chat messages.
- Ask for a change in a follow-up message to have the agent edit the saved document. Earlier appearances of the document show its latest contents.
- Switching chats or reopening a conversation restores saved positions. Controls initialize from the saved HTML, not your last slider values.
- Documents are encrypted with your vault and belong to the conversation. Branching copies them so edits in the new chat are independent. Incognito documents disappear with the chat.
- Ask the agent to delete a visualization using its file permissions. Its saved appearances then show **Visualization unavailable**, as does a missing or unreadable file.
- Visualizations cannot load external resources or call network APIs. They are disabled whenever your global or selected agent's Local-only setting applies, because a scriptable browser frame is not a complete network isolation boundary. Turning Local-only on removes active visualizations and keeps their encrypted files.

## Use voice

Find the voice controls near the message box.

| Control | What it does |
|---|---|
| Microphone | Dictates one message. |
| Speaker | Reads replies aloud. |
| **Start Live Voice** | Opens a hands-free conversation when the Live Voice plugin is enabled. [Live Voice setup](references/user-guide-getting-started-live-voice.md) |

All three need speech readiness. If they are disabled, check Speech settings for model downloads or provider configuration.

Enable the **Speech** tool for your agent to let it speak selected words, such as a brief takeaway beside a detailed written answer. It uses your saved Speech provider, voice and output destination even with **Read aloud** off, and leaves the button unchanged.

With **Read aloud** on, the written reply can also be spoken.

Earlier speech results do not replay when you reopen the chat. On a phone, tap the page if the browser blocks queued audio. Setup is in [Voice](references/user-guide-getting-started-voice.md).

## Branch a chat

Select **Branch in new chat** beside Copy below a completed text reply. Oscova opens an independent chat containing the conversation up to that reply. Branch is available when the source chat is idle and that reply still has retained context.

| In the branch | What carries over |
|---|---|
| Context | The child keeps the model context saved at that point, including tool history and summaries. Later messages and later compaction in the source are excluded. |
| Title | The title adds a number, such as **Project notes (2)**. Branches of a child keep the family title and take the next number. |
| Chat settings | The child keeps the source agent, project and Incognito mode. The provider is your current composer choice and can be changed. |
| Files and services | Conversation-owned attachments and retained tool outputs are copied. Project files, credentials and external services use their current state. |
| Link to source | **Continued from chat** marks the boundary after you send new messages or reload. Select it to open the source chat. Deleting the source leaves the child usable and changes the marker to the disabled **Source chat unavailable**. |

## Find and manage saved chats

Select **Archive** in a saved chat's row menu to put it away. [Find or restore an archived chat](references/user-guide-chat-and-agents-archived-chats.md).

### Browse the chat list

Chats are grouped under **Today**, **Yesterday**, **Previous 7 days** and **Older** in your local time. Search includes your active Incognito chats. Enter at least two characters after trimming spaces. Results match titles and visible messages. Each project section shows its closest matches first, without date grouping. Matching is case-insensitive and token-based, so partial words and typos may not match. On mobile, the list opens as a drawer.

Selecting a chat highlights it and loads its recent exchanges first. Returning to a loaded chat restores your reading position during the same browser connection.

At the top of the history, select **Load older messages** for an earlier batch. Older exchanges appear above your view without moving it, and **Start of conversation** replaces the button when no earlier history exists.

If loading fails, select the button again. Loading history does not shorten the agent's context or change its to-do list.

Hover a chat and use its row menu to rename or delete it. Rename accepts 1 to 120 characters whether automatic titles are on or off.

> **Caution:**
> Deleting a chat removes its saved conversation, staged attachments, artifact list and indexed chat-memory chunks. Files already written to a workspace remain. Export or copy important content first.

If a saved chat has an unsupported format, Oscova shows recovery guidance and keeps your current chat open. Use a compatible application or restore a compatible backup. The same applies when opening chats from notifications or **Continued from chat**.

### Ask the agent to find a chat

Ask an agent that has `chathistory__list` selected, "What is the title of the chat where we talked about Fall Guys?"

It searches words in your saved chat titles and visible messages across agents and projects while your Vault Password is unlocked, and returns titles, thread IDs, dates and matching excerpts. Incognito and other users' chats are excluded.

New main agents include the tool. For an existing or custom agent, select it under **Allowed Tools** and save. It is not pinned by default, and with Tool discovery on the agent finds it when needed.

Listing needs neither Enable Memory nor an embedding provider.

| Lookup | Result |
|---|---|
| List chats | The default page contains 10 chats (maximum 50). Each chat has at most one excerpt of up to 400 characters, timestamped in your time zone. Renaming a chat changes its separate last modification date. |
| Read messages | Ask "What did we decide in that chat?" An agent with `chathistory__read` reads numbered pages of up to 50 messages, each cut at 2,000 characters. Tool calls appear by name only, without arguments or results. |
| Filter by date | Both tools take an optional `since`, an ISO 8601 date and time with offset such as `2026-12-04T13:00:00+05:30`. List then returns only chats updated after it, and read returns only messages created after it. |

Chats with local-only agents stay hidden from runs that may use a cloud model. A local-only run, or local-only mode for the whole app, sees them.

Keyword matches can contain only some of the query words, so read the excerpts before choosing. The agent can fetch another page or look up a thread ID's current title. Listing leaves your current chat and unread indicators unchanged.

Listing finds chats, it does not return the full transcript. Reading indexed passages by meaning uses the memory tools, which depend on memory availability and index coverage. See [Chat memory](references/user-guide-chat-and-agents-chat-memory.md).

## Related articles

- [First-time setup](references/user-guide-getting-started-first-time-setup.md)
- [Main agent settings](references/user-guide-chat-and-agents-main-agent-settings.md)
- [Voice](references/user-guide-getting-started-voice.md)
- [Chat memory](references/user-guide-chat-and-agents-chat-memory.md)
- [Files](references/user-guide-knowledge-and-files-files.md)
- [Device nodes](references/user-guide-getting-started-device-nodes.md)
