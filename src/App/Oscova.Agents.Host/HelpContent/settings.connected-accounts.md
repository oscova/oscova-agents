# Connected Accounts

Connect Google or Microsoft so approved agent tools can use the services you authorize. OAuth asks you to approve selected access.

## Connect a provider

- Install and activate the optional account plugin. **Connect** requires **Available**. **Unavailable** means the operator must configure the OAuth app using **Manage providers**.
- The operator registers `<app address>/api/oauth/google/callback` or `<app address>/api/oauth/microsoft/callback` as the redirect URI. Shared provider secrets require the operator's Vault Password after restart.
- Select **Connect** and finish consent for the same provider in the signed-in session that started it. The callback returns to the open app address. The card shows the email if supplied.
- Connections belong to the signed-in user. Oscova encrypts and manages tokens, hides them from Credentials and refreshes expiring access with a usable refresh token. After restart, the connecting user must unlock their vault.
- Air-gapped runs block account tools because they use external services. Reselect older Microsoft tools in custom agents after activating the plugin.

## Disconnect

**Disconnect** removes the saved token. Revoke provider consent separately from the provider's security dashboard. Reconnect if tools report an expired or rejected token cannot refresh.

## Related

- [Credentials](settings.credentials.md) - store copied API keys and bot tokens.
