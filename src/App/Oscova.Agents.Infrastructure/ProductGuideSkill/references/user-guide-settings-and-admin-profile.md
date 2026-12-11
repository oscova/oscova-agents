# Profile

Open your user menu and select **Account**. Every signed-in user can change their full name, preferred name, email address, Account Password, Vault Password, duress credentials and profile picture. You can see your username here but cannot edit it.

> **Note:**
> Admin user management is separate and cannot reset your own password from the Administration screen.

## Account details

1. Edit **Full name**, **Preferred name** and **Email address**.
2. Select **Save changes**.

| Field | How Oscova uses it |
|---|---|
| **Full name** | Helps people recognize you in admin screens, profile menus and shared-agent context. |
| **Preferred name** | Tells agents what to call you when their instructions use your nickname. |
| **Email address** | Must be valid and unique to your account. |

## Change password

1. Enter **Current password**.
2. Enter **New password** and repeat it in **Confirm new password**.
3. Select **Save changes**.

Leave all password fields blank to change only your name or email. To change your password, enter the correct current password and match the new password and confirmation exactly.

Oscova processes account fields first. After a password error, reopen the dialog to see which name or email changes it saved before retrying.

Saving a new password or email address signs you out, so sign in again with the updated details.

Other browser tabs signed in to your account stop working within five minutes and ask you to sign in again when reloaded. Signing out in one tab has the same effect on your other tabs.

## Vault Password

The **Vault Password** unlocks your encrypted data: stored credentials, agent and task definitions, system prompts, user settings, personal context, encrypted files, memory, private notes, chats and task runs.

It is separate from your Account Password and must be 12 to 256 characters. You create it after first sign-in, before onboarding or other authenticated pages load.

> **Important:**
> Save the Vault Password somewhere safe. Oscova never stores it and cannot recover it.

To change it, choose **Change Vault Password**, enter the current password, then enter and confirm its replacement.

Oscova keeps the same underlying data-encryption key, so existing protected data is not rewritten.

| Credential | Purpose |
|---|---|
| Account Password | Signs you in. |
| Vault Password | Opens encrypted data. |
| Export Passphrase | Protects one backup. |
| CLI bearer token | Authenticates terminal commands. |

| Event | Effect on encrypted data |
|---|---|
| Log out | Your browser session ends. The running Host keeps its unlocked key so credential-backed background work can continue. |
| Restart | The Host clears unlocked keys and invalidates old browser and CLI sessions. Sign in and enter your Vault Password once to use encrypted data and enabled bots. |
| Environment restore | An imported environment keeps each user's wrapped encryption key. Each user enters their own Vault Password after restore before Oscova can open their protected credentials, chats or task runs. |
| Protected data cannot open | If Oscova accepts the Vault Password but cannot open protected data, access stays locked. Keep the original files and restore a compatible backup or use the application version that supports them. Resetting the password does not repair incompatible ciphertext. |

### Wrong-password waits

**Unlock** and the current-password field in **Change Vault Password** share one counter.

| Wrong guesses | Wait |
|---|---|
| First two | None |
| Third | 5 seconds |
| Further wrong guesses | 10, 20, 40, then at most 60 seconds |

During the countdown, Oscova disables the action and refuses even a correct password. When the wait ends, enter the password and select the action yourself.

Refreshing, reopening the dialog, signing out and back in, or restarting the Host preserves the escalation. Submissions during a wait neither increase the counter nor extend its deadline.

A successful verification resets it. Otherwise, the next wrong guess at least 15 minutes after the last evaluated wrong guess starts again at the first failure.

Account Password and Home PIN sign-in share a separate counter, so success at one gate does not reset the other.

## Duress credentials

A **duress password** or **duress PIN** opens an ordinary-looking sign-in and runs your saved deletion selection.

| Vault state | When deletion runs |
|---|---|
| Already unlocked in the Host | Immediately at sign-in. |
| Locked after a restart | If the Host restarted and the vault is locked, enter the Vault Password at the normal gate and deletion runs before the dashboard and files open. |
| Never unlocked | Nothing is deleted. Your application data stays inaccessible. |
| Deletion fails during unlock | The vault stays locked and the application does not open. |

> **Important:**
> Deletion is permanent. Recovery requires an earlier backup. Test only with disposable data.

1. Choose **Set duress credentials** in Profile.
2. Enter your Account Password and a separate duress password of 12 to 256 characters, with matching confirmation.
3. Optionally enter and confirm a duress PIN of 6 to 64 digits using only 0 to 9. Leading zeros count. The operator must first assign your ordinary sign-in PIN, and the two PINs must differ.
4. Choose any optional targets and save.

Choose which data to delete.

| Target | Effect |
|---|---|
| Conversations | **Delete all conversations** removes every conversation and its related stored data. |
| Custom agents | Selected custom agents are deleted. Shared agents cannot be selected. |
| Tasks | Selected tasks are deleted. Deleting an agent alone does not delete its tasks. |
| Workspaces | Selected workspaces are emptied, including any encrypted files inside. The workspace stays available, and the default workspace is never cleared. |
| Shared folder | The operator can also select **Empty the shared folder for every user**. It deletes the [shared folder](references/user-guide-knowledge-and-files-shared-folder.md) contents for every member and never blocks the sign-in. On Windows, it skips files another program holds open. |

These conditions apply to both duress credentials.

| Condition | Behavior |
|---|---|
| Sign-in mode | Setup is available in either sign-in mode, but PIN sign-in requires Home mode. Two-factor-enabled accounts cannot configure or use duress credentials or PIN sign-in. |
| Deletion scope | Both duress credentials use the same complete deletion selection. Vault data, stored credentials, tokens and unselected data remain. |
| Replacing credentials | The form always starts empty and never shows saved status or previous choices. Saving replaces both duress credentials and the entire selection. Leave both PIN fields empty to remove a previously configured duress PIN. The duress password stays required. |
| Ordinary PIN or password changes | Enter the duress password on the password sign-in screen, or the duress PIN on your Home profile's PIN screen. Clearing your ordinary PIN suspends both PIN sign-ins, and assigning a different ordinary PIN restores them. Account-password changes and operator resets preserve both duress credentials. |
| Changed targets and failures | A selected agent, task or workspace that is later deleted or renamed is already handled. Retained agents or tasks can create new files in a cleared workspace later. If deletion fails, sign-in is refused and a later retry can finish the remaining work. |
| Wrong credentials | Password and PIN attempts share one wait. After two immediate retries, the wait rises to 5, 10, 20, 40 and at most 60 seconds. Correct ordinary and duress credentials also wait. |
| Retry during a wait | Refreshing or switching methods cannot bypass the wait. Blocked submissions do not extend it. Existing sessions stay open. |
| Reset the wait | A completed sign-in resets escalation, as do 15 minutes without an evaluated wrong credential. |

The Account Password protects the integrity of the saved deletion selection. Missing or damaged records block ordinary password sign-in, so ask the operator to reset the account password to recover access.

Ordinary PIN sign-in has no such tamper protection.

A copied encrypted record can be attacked offline, a guessable duress PIN can reveal its configuration and deletion choices, and the online wait does not protect against offline guessing.

## Profile picture

1. Select **Change profile picture**.
2. Choose a built-in picture or upload your own PNG, JPEG or WebP file up to 2 MB.
3. Select **Use this picture**.

The gallery shows the current and selected picture before you apply it and saves on its own. **Save changes** applies only to account details and password fields.

Oscova validates the first bytes of an upload, not just the filename, so renaming an unsupported file to `.png` is still rejected. A rejected upload leaves the current picture in place.

For another error, close and reopen the gallery after the connection recovers, check the preview, then select the picture again.

## Troubleshooting

| Problem | Action |
|---|---|
| The image is rejected | Check the format and 2 MB size limit. |
| The built-in gallery is empty | Close and reopen it after checking the connection. |
| The picture does not change immediately | Wait for the success toast, then refresh the page. |
| Email save fails | Another account may already use that address. |
| Password save fails | Re-enter the current password and matching new-password fields. |
| Stored credentials remain unavailable after restart | Reopen Oscova and enter the Vault Password when prompted. |
| Normal sign-in reports invalid credentials after the duress record was edited or damaged | Ask an administrator to reset the account password. |

## Related articles

- [General settings](references/user-guide-settings-and-admin-general.md)
- [Users, roles and PIN](references/user-guide-settings-and-admin-users-roles-pin.md)
- [Operator setup](references/user-guide-settings-and-admin-operator-setup.md)
