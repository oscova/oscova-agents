# Privacy

Turn on offline mode to keep your agent runs on local resources. It blocks public egress for your runs. Other users and the host network keep their own settings.

> **Note:**
> Egress means data leaving the machine or local network for an outside service.

## Turn on offline mode

1. Open **Settings > Accounts & Access > Privacy**.
2. Enable **Keep agent runs offline**.
3. Select **Save Privacy Settings**. **Reset** discards an unsaved draft.



Saving rebuilds cached agents and applies the policy to later runs.

| Surface | Offline behavior |
| --- | --- |
| Model providers | Providers classified as cloud are rejected before credential lookup |
| Tools | Tools classified as **Internet** are not exposed to the agent |
| Host-managed HTTP | Requests to public endpoints are rejected during the run |
| Public HTTP MCP | Public server calls and connection attempts are blocked |
| Embeddings | Cloud-backed memory and Library search and indexing are blocked |
| Speech | Cloud speech recognition and synthesis providers are blocked |
| Shell | Host execution is rejected. Isolated environments, including Docker and Microsoft MXC, deny network access |

Local model providers, local tools, loopback services and LAN endpoints remain available when their own configuration allows them.

> **Important:**
> Offline mode is an agent-run policy, not a host-wide network switch. Settings operations and explicitly enabled external channel transports have their own behavior.

## Hide text from agents

**Masked words** keep text such as a person's name away from the model when an agent works with your files. The agent reads a replacement, and your files keep the real text.

1. Open **Settings > Accounts & Access > Privacy**.
2. Under **Masked words**, select **Add word**.
3. Enter the exact text in **Text to hide**.
4. Enter what agents see in **Replace with**, or select **Generate** for a short random code.
5. Select **Save**, then **Save Privacy Settings**.

| When the agent | What happens |
|---|---|
| Reads, searches or lists files, or extracts text from a PDF | Each match shows the replacement, including in file names. |
| Writes, edits or patches a file | The replacement it wrote is saved as the real text. |

Each entry needs its own text and its own replacement. Matching is exact and case-sensitive. Use a replacement that does not appear in your files, because every occurrence of it is written back as the real text.

> **Important:**
> Masked words cover the built-in file tools, including encrypted files and files on a paired device. Text you type in chat, attachments, images, shell commands and plugin or MCP tools are sent as they are.

## Sign out an idle browser

**Automatic sign-out** ends this browser profile's session after a period without human activity.

1. Open **Settings > Accounts & Access > Privacy**.
2. Under **Automatic sign-out**, choose **Off**, **5 minutes**, **15 minutes** or **30 minutes**.
3. Select **Save Privacy Settings**.

| Idle sign-out | What counts |
|---|---|
| Human activity | Mouse, touch, keyboard, scrolling and message submission reset the idle clock. Agent responses, streaming, text-to-speech, microphone listening, scheduled work and connected-channel traffic do not. |
| Shared clock | Tabs for the same user in one browser profile share activity and the timeout. Different profiles, devices and users have independent clocks. |
| At sign-out | Ordinary logout clears the browser session and discards incognito chats. The Host keeps its unlocked data key and retained user scope. Agent tasks and ordinary detached work continue. |

## Read the live effect

Turn on the draft toggle to see **Live effect**.

| Indicator | Meaning |
|---|---|
| **Internet** | The number of currently known Internet-classified tools disabled by the policy. |
| **Cloud providers blocked** | Configured model providers classified as cloud. |
| **Local network** | A reminder that loopback and LAN endpoints remain available. |
| **Redaction** | Saved-secret masking is always on. |
| **Connected channels** | Discord, Telegram and Slack remain external transports when enabled. |

The count and provider list cover the current configuration. Other external actions are possible. Cloud speech and channel traffic are outside these counts.

Saved secret values are masked in agent logs, approval details and captured request data. Redaction cannot be disabled from this page.

## Understand connected channels

Discord, Telegram and Slack connect to their own external servers for polling, gateway or Socket Mode traffic, approvals and replies.

Offline mode does not stop those bot connections, but local-only runs do not download attachments from these channels.

| Channel behavior | How privacy applies |
|---|---|
| Incoming message | Messages received through a channel run the selected agent under the user's global and agent-level local-only policy. Model, embedding, speech, shell and tool execution can stay local while the channel transport remains external. |
| Agent selection | Choose any agent you can use for Discord, Telegram or Slack. Your user key encrypts the conversation. Unlock your Vault Password before using the connection. If the agent is deleted or you lose access, your main agent handles the next message. |
| File uploads | An agent with `notification__send_file` can upload a workspace file to a running channel, also in Offline mode and for **Local only** agents, the same as a text reply. See [Send files to Telegram, Discord or Slack](references/user-guide-connections-send-files.md). |
| Audit coverage | Every message and file sent to a connected channel appears in the Egress Audit. Inbound gateway, polling and attachment transport stay outside that ledger because they bring data into Oscova rather than sending run data out. |

To disconnect a transport now, select **Stop Bot** in the Discord, Telegram or Slack settings.

If it must stay stopped after the next Host restart, also turn off **Connect at startup** and select **Save Settings**.

## Keep one agent local only

Use agent-level **Local only** when one agent must stay local while the user's other agents may use public services.

1. Open **Settings > Agents**.
2. Edit the agent.
3. Enable **Local only**.
4. Save the agent.

The same provider, tool, embedding, speech and shell restrictions apply to this agent's runs.

Global Offline mode and an agent's **Local only** setting combine as a ceiling, so the stricter one always applies. An agent cannot disable the user's global Offline policy. A delegated agent also keeps the initiating run's offline restrictions.

## Encrypted conversations

Encryption protects stored conversations, task runs, memory and private notes for every agent.

**Local only** controls whether the run can send data to cloud providers or internet tools. These are independent controls, and both need your Vault Password unlocked before an agent runs.

| Event | Vault behavior |
|---|---|
| Logout and restart | Logging out leaves the unlocked key in the running Host so background tasks can continue. Restarting the Host locks it, and Oscova asks for the Vault Password before loading authenticated content. |
| Scheduled work after restart | Tasks keep their enabled state and wait for the owner to unlock the Vault Password. Locked attempts invoke no handler, tool or hook and create no run record. After unlocking, the scheduler resumes. |
| Task notifications | Task outcome notifications use generic in-app messages without result or error content. |

## Protect your files on disk

Your Vault Password encrypts what Oscova stores about you. Files you work with stay as normal files so the shell, your editor and other tools can open them.

| Stored encrypted with your Vault Password | Stored as plain files, and why |
| --- | --- |
| Conversations and their index | Your account record and the wrapped vault key: needed to sign you in before the vault is unlocked |
| Agent definitions, tasks and task runs | Workspace files, project folders, Library folders and chat attachments: the shell, your editor and other tools read them |
| Memory, notes and the to-do list | Logs, metrics, notifications and the egress audit: operational records that hold no conversation text |
| Prompt customizations and your settings | Help, built-in skills, plugin files, downloaded models and seed images: shipped content, the same for every user |
| Session state | Profile pictures, including ones you upload, and wallpapers: image files served to the browser |

The [Verify that nothing leaves your machine](references/user-guide-settings-and-admin-verify-nothing-leaves.md) article shows how to confirm on your own disk that a phrase you typed in chat is not readable without the vault.

Turn on disk encryption to protect plain files if your computer is lost or stolen.

| Operating system | Disk encryption |
|---|---|
| Windows | BitLocker or Device Encryption |
| macOS | FileVault |
| Linux | LUKS |

To encrypt one text file, create it in **Files** with an `.enc` extension, such as `notes.md.enc`.

## Classify provider endpoints

Automatic classification uses address and provider type.

| Endpoint | Classification |
|---|---|
| Loopback, private LAN or link-local address | Local |
| Hostname with only local resolved addresses | Local |
| Public, unresolved or mixed local/public DNS results | Cloud |
| Built-in local provider type | Local |

For a proxy or gateway that automatic detection classifies incorrectly, edit the provider and set **Endpoint scope**:

| Endpoint scope | Effect |
|---|---|
| **Auto-detect** | Uses the provider type and endpoint. |
| **Treat as local** | Allows the provider in local-only runs. Use it only when you control the endpoint and know traffic stays on an approved local or LAN route. |
| **Treat as cloud** | Blocks the provider in local-only runs. |

Tool network classification is managed separately under **Settings > Tools**. A tool marked **Can reach network** is not removed by the Internet-tool filter, so classify tools according to their real purpose.

## Troubleshooting

| Problem | Action |
|---|---|
| **No provider is available** | Configure a local provider or correct its **Endpoint scope**. |
| **A LAN provider is blocked** | Confirm every DNS result is local, or choose **Treat as local** after verification. |
| **A cloud credential error appears** | Confirm the run is using the intended local provider. Cloud providers should be blocked first. |
| **An Internet tool is missing** | Turn off the applicable local-only policy or use a local alternative. |
| **A public HTTP MCP server is unavailable** | Public MCP traffic is blocked during an offline run. |
| **Memory search or indexing fails** | Select a local embedding provider. |
| **Speech fails** | Select a local speech provider or leave local-only mode. |
| **Host shell fails** | Select an execution provider that supports offline isolation, such as Docker. |
| **Discord, Telegram or Slack still sends traffic** | Stop that channel. Offline mode does not disable its transport. |

## Related articles

- [Tool governance](references/user-guide-concepts-tool-governance.md)
- [Model providers](references/user-guide-concepts-model-providers.md)
- [Network](references/user-guide-settings-and-admin-network.md)
- [Egress Audit](references/user-guide-monitoring-egress-audit.md)
- [Verify that nothing leaves your machine](references/user-guide-settings-and-admin-verify-nothing-leaves.md)
- [Connected accounts](references/user-guide-connections-connected-accounts.md)
