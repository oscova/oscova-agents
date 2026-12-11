# Connected-account providers

As the operator, you set up one shared sign-in app per provider. Each user then connects their own account.

1. If the provider is missing, enable its account plugin, save the plugin settings and restart Oscova.
2. Register Oscova with the provider (for example, Google or Microsoft).
3. The first time you save the app's **Client ID**, you must also enter its **Client Secret**. If Oscova already stores the secret, leave that field blank to keep it.
4. Create or unlock your vault before saving a secret. Unlock it again after a restart so Oscova can use the stored secret.
5. Select the provider's save button, such as **Save Google**. Edits to other providers stay in the dialog until you save them separately.

> Clearing **Client ID** and saving disables the provider and deletes its saved credentials, including the client secret.

## Related

- [Administration](admin.md)
- [Connected Accounts](settings.connected-accounts.md)
