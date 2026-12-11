# Connected accounts

Connect your Google or Microsoft account to give approved tools permission to use its services. Each connection belongs to one Oscova user. That user's Vault Password protects it with encryption.

> **Note:**
> OAuth is the sign-in flow where an external provider, such as Google or Microsoft, asks whether Oscova may access selected services for your account.

## Supported providers

Active providers appear in alphabetical order.

| Provider | Services | Optional plugin |
|---|---|---|
| **Google** | Gmail, Calendar and YouTube | Google Workspace |
| **Microsoft** | Outlook and Microsoft To Do | Microsoft Graph |

Each provider card shows **Available**, **Unavailable**, **Connected as** or **Not connected**. **Connect** is disabled when the provider is unavailable.



Disabling or removing either account plugin removes that provider's card, operator fields and tools after restart. Enable or reinstall it through **Plugins** to restore the provider.

- Google and Microsoft remain independent. Installation does not connect an account or grant tools to an agent.
- Other active plugins can contribute account cards and app credential fields through the same screens.

## Configure the OAuth app as an administrator

Before users can connect personal accounts, an administrator must save the shared Google or Microsoft OAuth app's client ID and client secret in the admin OAuth provider card.

1. Create the OAuth app at Google or Microsoft. [Set up the Google and Microsoft OAuth apps](references/user-guide-connections-oauth-app-setup.md) walks through both consoles.
2. Register the Oscova app address followed by `/api/oauth/google/callback` or `/api/oauth/microsoft/callback` as the redirect URI. For example, an Oscova opened at `http://localhost:11417` registers `http://localhost:11417/api/oauth/google/callback` for Google. Register one redirect URI for each address users open Oscova from.
3. Save the client ID and client secret in the admin OAuth provider card. The first save requires both. Later saves may leave the secret blank to keep the stored secret.

Clearing the client ID removes that provider app configuration and disables the provider. Users cannot repair this from Connected Accounts.

Connected Accounts stores user tokens. General API keys are separate.

| Credential | Who protects it |
|---|---|
| User token | The signed-in user's credential store encrypts it. The Credentials page hides this managed entry. |
| Shared OAuth client ID and secret | The system configuration belongs to the administrator. The operator who saved the credentials protects them. Another account cannot adopt an existing shared secret. |

After a Host restart, each protection owner must sign in and unlock before their credentials are available.

## Connect an account

1. Open **Settings > Accounts & Access > Connected Accounts**.
2. Select **Connect** on an available provider.
3. Complete the provider sign-in and consent flow.
4. Return to Oscova and confirm the card shows the connected account.

| Provider | Permissions requested |
|---|---|
| Google | Offline access to refresh tokens between tool calls. OpenID profile and email, Gmail read, modify and send, Calendar read-only and YouTube read-only. |
| Microsoft | OpenID profile and email, `offline_access`, Microsoft Graph mail read, modify and send, Microsoft To Do read and write, and basic user profile lookup. |

The callback must complete in the same signed-in Oscova session that started the flow. Oscova checks the one-time OAuth state value and verifies the initiating user and provider before it exchanges the authorization code.

Oscova builds the callback from the address used to open the app. Use an app address that the same browser can return to after provider consent. A stale host name, reverse-proxy address or inaccessible callback URL can prevent completion.

Connected-account tools call Google or Microsoft over the network. They are external egress and are blocked in an offline run. Oscova refreshes expiring access tokens when a refresh token is available.

## Disconnect an account

Select **Disconnect** to remove Oscova's saved token for that provider. The card returns to **Not connected**.

Disconnecting stops future tool calls from using the saved connection. It does not delete your external account.

To revoke consent at the provider, use that provider's security or app-permissions dashboard.

## Troubleshooting

| Problem | Action |
|---|---|
| Google or Microsoft is missing | Enable or install its account plugin in **Plugins**, save activation settings and restart Oscova. |
| Existing Google or Microsoft tool selections stopped working after the plugin upgrade | Reselect those tools in the agent editor. Their qualified names now include the plugin identity. |
| Connect is disabled | Ask an administrator to configure the provider's OAuth app. |
| The browser returns an error | Retry from the same signed-in Oscova session that started the flow. |
| The provider reports a redirect URI mismatch | Ask an administrator to register the callback address for the app address you opened, as described in Configure the OAuth app as an administrator. |
| Provider not configured | Ask an administrator to save the provider client ID and client secret. An administrator sees a **Manage providers** link that opens the admin OAuth provider card. |
| Invalid state or missing code | Start the connection again from the Connected Accounts card. |
| The connected email is missing | The provider did not return an email. The token can still be saved. |
| A tool still cannot access the service | Confirm the active agent is allowed to use that tool and that the provider granted the required scopes. |
| A previously connected tool asks you to reconnect | The refresh token may be missing, expired or rejected. Disconnect and complete the connection flow again. |
| The connection is unavailable after Oscova restarted | Enter your Vault Password when prompted before reconnecting. |
| Disconnect fails | Retry after refreshing the settings page. Unsupported provider names are rejected. |
| A different user needs access | That user must connect their own account. OAuth tokens are scoped to the signed-in Oscova user. |

## Related articles

- [Set up the Google and Microsoft OAuth apps](references/user-guide-connections-oauth-app-setup.md)
- [Email channels](references/user-guide-connections-email-channels.md)
- [Credentials](references/user-guide-settings-and-admin-credentials.md)
- [Tool governance](references/user-guide-concepts-tool-governance.md)
- [MCP servers](references/user-guide-connections-mcp-servers.md)
