# Shared agents

Shared agents let admins and moderators make one configured agent available to other users while each user keeps private personal context.

## Share an agent

1. Open the custom agent's editor as an admin or moderator.
2. Turn on **Share with all users**.
3. Leave the allowed-user selection empty to share with everyone, or select specific users to restrict it.

| Who can edit | Available action |
|---|---|
| Admins and moderators | Edit the shared definition. |
| Other users | **Customize** opens only the personal context editor. You cannot change tools, instructions, model providers or file access here. |

Sharing controls visibility, not ownership of every setting. A shared agent runs with the saved shared definition, and users who cannot manage shared agents cannot delete it or change its runtime surface.

## Personal context

Personal context is text stored for one user and one shared agent.

Use it for preferred names, output style, team names, recurring repositories, responsibilities or other stable context.

| Personal context | What to check |
|---|---|
| System instruction | The shared agent's system instruction must include `{{ user_context }}`. Without that variable, the context is saved but not injected. |
| Scope | Personal context is per user. It is not a global edit to the shared agent. |
| Saving | Select **Save** in the Customize view before returning to the agent list. Changes are not saved automatically. |
| Secrets | Do not put secrets, passwords or API keys in personal context. Use Credentials settings for secrets. |
| Removed user | If an administrator removes a user from the allowed list, that user's saved personal context for the agent is removed. |

## Permissions and tools

Sharing gives the selected users access to the configured agent. They keep their own account rights. Review tools, workspaces, model provider, memory, skills and exposed agent tools before sharing. The called agent uses the permissions saved on its shared definition.

> **Caution:**
> If a shared agent has write-capable tools or writable directories, allowed users can ask it to change files or services within its configured policies. Review shared host-folder grants particularly carefully.

| Resource | Whose access applies |
|---|---|
| Owner's sign-ins | Sharing the definition does not copy the owner's credentials or connected accounts. |
| Model provider | Provider lookup uses the running user's available catalog, which includes the operator's shared providers and any permitted personal providers. Shared provider calls use the provider owner's credentials and budget. |
| Unavailable provider override | If a saved provider override is unavailable, the agent falls back to the running user's default provider. |
| Connected services | Connected-service tools use the running user's own connected accounts. |

## When to share

Share a standardized assistant for support triage, release notes, operations summaries or internal knowledge. Keep experimental and personal agents private until their instructions and tool access are stable.

Use user restrictions when the shared agent contains team-specific knowledge or workspace access.

Keep credentials in the credential store and grant the narrowest tool access that works.

## Related articles

- [Custom agents](references/user-guide-chat-and-agents-custom-agents.md)
- [Main agent settings](references/user-guide-chat-and-agents-main-agent-settings.md)
- [Tool governance](references/user-guide-concepts-tool-governance.md)
