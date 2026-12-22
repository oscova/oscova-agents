# Chat options

Choose an agent, model and approval mode for this conversation. Changes apply immediately.

- Choose **Agent** before the first message if other agents are available. Existing chats show their agent.
- **Model Provider** lists configured providers and models, showing a single selected provider as current.
- Invited agents use their own provider unless **Use chat model when joining another agent's chat** is on.
- **Approvals** starts on **Use agent policy**. New chats remember your last choice across projects. Incognito changes stay in that chat.
- Typing `/permissions auto` (or `default`, `reject`, `full`) changes this chat only. `/permissions` alone shows its mode.
- **Auto-approve** accepts requests automatically. **Auto-reject** declines them. Only the operator can choose **Full access**. Check the named machine first.
- **Session permissions** lists retained grants, agent and device when available. Revoke one or all to require approval again. An override can mark grants unused. Running requests keep their mode. A notice identifies differences.

## Goals

Enter `/goal` for an objective or `/goal <objective>` to start directly. Starting restores your ordinary draft without posting a message. The strip shows progress and elapsed working time.

Pause, resume, edit or clear a goal. **Stop**, provider, budget and iteration limits pause pursuit. Resolve the displayed reason before resuming. Answer or dismiss questions, then select **Resume**.

> Goal checks use the selected model and incur additional usage. Review the work because model judgments can be wrong.

## Related

- [Table](dialog.chat-table.md)
- [Chat](dashboard.md) - conversations and workspace controls.
