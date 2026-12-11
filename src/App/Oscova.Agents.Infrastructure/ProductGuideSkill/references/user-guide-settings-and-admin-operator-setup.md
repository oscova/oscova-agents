# Operator setup

A fresh installation opens Operator Setup while its user database is empty. Create the installation's single operator here, or restore an encrypted backup before creating any accounts.

> **Note:**
> A bootstrap screen is a one-time setup screen. Operator Setup is rendered by the app shell only while the user database is empty. It is not a normal route you open later.

## Create the operator

| Form field | What to enter |
|---|---|
| **Full name** | Display name shown in the app. |
| **Preferred name** | Required name agents use when addressing you. |
| **Email** | Valid account email address. |
| **Username** | Unique sign-in name of at least 3 characters. Uppercase letters become lowercase as you type. |
| **Password** | At least 6 characters. |
| **Confirm password** | Enter the same password again. |

1. Fill in the account fields and select **Create operator**.
2. Look for the creation confirmation on the login page. Oscova assigns fixed **Operator** access, provisions workspace files and records the account as the host owner. It also attempts to write the first local CLI token.
3. Sign in and create your separate Vault Password before onboarding. Save it somewhere safe. Oscova cannot recover it.

> **Note:**
> The operator can manage users, backups, network settings and other restricted areas. The operator role cannot be changed in the normal Administration screen.

## Restore a backup instead

Select **Restore backup** if you have an exported Oscova environment.

| Restore requirement | Value |
|---|---|
| Archive | A `.oscb` file, up to 500 MB. |
| Passphrase | The exact passphrase used for export. |
| Destination | A fresh installation with no users in its database. |

After you select **Restore backup**, Oscova validates the backup, stages the restore, starts a replacement process and stops the current process.

Keep the browser window open until the restart completes. If a terminal login flow was waiting during the restore, the restarted host asks for a fresh login.

> **Note:**
> A `.oscb` file is an encrypted Oscova Backup file. Its expanded contents are limited to 2 GB. It contains restorable app data, but not local models, voices or the shared system log folder. Per-user logs are included with user data.

## Troubleshooting

| Message or problem | Action |
|---|---|
| Passwords do not match | Re-enter both password fields. |
| Username or email already exists | A user is already present. Sign in instead of using setup. |
| Only `.oscb` backup files are supported | Choose the exported backup file, not an extracted zip or database file. |
| Restore is only available on a fresh install | Remove or replace the existing app data before restoring. |
| Incorrect passphrase or corrupted backup | Confirm the passphrase and verify the backup file was not truncated. |
| Backup is too large | Use a `.oscb` file within the 500 MB upload limit. |
| Restart does not complete | Keep the browser open while it polls for the replacement host, then reopen the normal login page. |

> **Important:**
> Do not delete production users just to show Operator Setup unless you have a verified backup and understand the data loss.

## Related articles

- [First-time setup](references/user-guide-getting-started-first-time-setup.md)
- [Users, roles and PIN](references/user-guide-settings-and-admin-users-roles-pin.md)
- [Profile](references/user-guide-settings-and-admin-profile.md)
