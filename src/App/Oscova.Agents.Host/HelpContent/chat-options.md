# Chat options

Choose an agent, model and approval mode for this conversation. Changes apply immediately.

- Choose **Agent** before the first message if other agents exist. Existing chats show their agent.
- **Model Provider** lists configured providers and models.
- Invited agents use their own provider unless **Use chat model when joining another agent's chat** is on.
- **Approvals** starts on **Use agent policy**. New chats remember your last choice across projects. Incognito changes stay in that chat.
- Typing `/permissions auto` (or `default`, `reject`, `full`) changes this chat only. `/permissions` alone shows its mode.
- **Auto-approve** accepts requests, and **Auto-reject** declines them. Only the operator can choose **Full access**. Check the named machine first.
- **Session permissions** lists retained grants, agent and device when available. Revoke one or all to require approval again. Running requests keep their mode.

## Goals

Enter `/goal` for an objective or `/goal <objective>` to start directly. Starting posts no message and restores your draft. The strip shows progress and working time.

Pause, resume, edit or clear a goal. **Stop**, provider, budget and iteration limits pause pursuit. Fix the displayed reason, answer or dismiss questions, then select **Resume**.

> Goal checks use the selected model and add usage. Review the work because the model can misjudge it.

## Related

- [Table](dialog.chat-table.md)
- [Chat](dashboard.md)
