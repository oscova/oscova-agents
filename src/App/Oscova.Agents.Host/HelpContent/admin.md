# Administration

Manage installation sign-in and user access. The directory groups email under each identity, with roles, PIN status and actions visible in labelled groups on narrow screens.

## Set installation access

- **Standard** uses username and password. **Home** uses profile selection and PIN, requires an operator PIN and keeps password sign-in available.
- Wrong password and PIN attempts share a countdown, and correct credentials also wait for it to end. Existing sessions stay open.
- **Manage providers** configures shared apps for active account providers, including Google Workspace and Microsoft Graph when their plugins are active. **Manage GitHub token** opens optional skill-search settings.

## Manage users

Select **Create user** in **User Directory** or edit a row's profile, password and PIN. The sole **Operator** cannot change their role or delete their account here.

Vault Password locking does not pause ordinary scheduled tasks. Work that requires a locked vault is skipped or stays unavailable.

> Confirming deletion removes the whole user folder and shared secrets protected by that account's key. A busy database preserves the account for retry. A cleanup warning means deletion left files behind. See server logs.

## Related

- [Your Profile](profile.md) - change your own password and picture.
- [Create user](dialog.create-user.md)
- [Edit user](dialog.edit-user.md)
- [Connected-account providers](dialog.oauth-providers.md)
- [GitHub skill search token](dialog.git-hub-skill-search.md)
