### New

- Your agent can call you. Ask it to, or write the call into a task, then answer or decline on the card. Calls need the Live Voice plugin. For an agent you already have, first turn on `call__start` and `call__end` in its settings.

  ![A card saying the assistant is calling, with Decline and Answer](whats-new-voice-call.webp)

- Tasks can check for work before they run. Add a **Run only if** check, and a scheduled task with nothing to do is skipped before it calls your model. That saves tokens.

  ![A task with a Run only if check under its schedule](whats-new-run-only-if.webp)

- Keep names and other private text from your agents. List them as **Masked words** under **Settings > Accounts & Access > Privacy**. Agents see a replacement when they use Oscova's file tools, and your files keep the real text. Chat messages, attachments and shell commands are not covered.
- Type `/permissions` to see or change a chat's tool approvals, or `/resume` to reopen a recent chat. Both also work in Discord, Telegram, Slack direct messages, Gmail and Outlook.

  ![The /permissions and /resume commands in the message box](whats-new-chat-commands.webp)

- Install an agent plugin once, then choose which of your agents use it. Operators can also share a plugin with other users.
- Ask an agent in chat to import a skill from a folder or to use a plugin you have installed. For an agent you already have, first turn on `skillauthoring__import` and `agentplugin__assign` in its settings.
- Open the sidebar from its edge to see a name beside each icon.

  ![The sidebar with a name beside each icon](whats-new-sidebar-names.webp)

- See what changed in this window after each update. Open it again at any time from your account menu.

### Improved

- Shell commands and scripts now reach only the skills assigned to their agent. If a command relied on another skill, assign that skill to the agent.
- New chats start with the approval mode you last chose.
- Daily Memory, Dreaming and Night Shift skip a run when there is nothing new.
- Links in chat, **Artifacts** and **Files** open the same document in the Workspace, with its pictures and PDF previews.
- Your notification history is now encrypted when you unlock your vault.
- The Live Voice wake phrase is now "Hey Agent" by default. A phrase you saved stays the same.

### Fixed

- You can continue a chat after switching to another model provider.
- Replies keep going while file tools update their progress.
- A silent recording is no longer sent to your agent as a message.
- Long text and links wrap inside the chat, and the Tasks page fits smaller windows.
