# Duress credentials

Set an alternate sign-in password or PIN for permanent deletion of selected private data.

## Choose data

The form starts empty and hides saved choices. Select conversations, private agents, tasks or workspace contents. Selected folders remain. The default workspace is unavailable.

The operator can empty everyone's shared folder. Windows skips files another program holds open.

## Set credentials

1. Confirm **Account password**. Enter a different **Duress password** (12 to 256 characters) and confirm it.
2. An optional duress PIN needs matching entries (6 to 64 digits) and a different, existing ordinary PIN. Leave both fields blank to remove the duress PIN.
3. **Save duress credentials** replaces both credentials and all deletion choices. **Cancel** keeps the saved policy.

Two-factor authentication prevents duress sign-in. Clearing the ordinary PIN suspends PIN sign-in. Account-password changes preserve duress credentials. A damaged duress record needs an operator password reset.

Duress sign-in deletes data after vault unlock. After restart, deletion waits for you to unlock the vault. Already-deleted targets are skipped. Deletion failure blocks sign-in.

> Keep an earlier backup. Other sessions stay open. Retained agents or tasks may recreate files. Unselected data, stored credentials, tokens and the vault remain.

## Related

- [Your Profile](profile.md)
