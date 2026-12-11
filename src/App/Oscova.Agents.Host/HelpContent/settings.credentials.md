# Credentials

Save API keys and tokens once, then select them in provider or integration settings. Credential rows adapt to the available width and form labelled groups on narrow screens.

## Add or edit

- Select **Add Credential** for a free-form entry or **Edit** for a built-in integration slot. Integration names are fixed and their rows cannot be deleted.
- Unlock your vault to use stored values. After restart, Oscova asks for your Vault Password. Scheduled tasks wait until the owner unlocks.
- Environment-variable references remain available while locked because Oscova stores only the name.
- **Set** confirms a stored value or a variable-name reference. A referenced variable can still lack a runtime value.
- Connected Accounts manages its tokens separately and hides them from this page.

## Rename or delete

- Renaming a credential updates user-scoped model, selected embedding and speech references.
- Remove listed model, embedding or speech references before choosing **Delete** for a free-form credential. Hook secrets do not block deletion.

## Related

- [Connected Accounts](settings.connected-accounts.md) - manage Google and Microsoft tokens.
- [Privacy](settings.privacy.md) - review redaction and offline limits.
- [Save credential](dialog.credential-editor.md)
