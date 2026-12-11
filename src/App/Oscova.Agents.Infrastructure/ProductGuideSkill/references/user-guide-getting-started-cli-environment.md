# Manage the Oscova environment

The Oscova environment contains the data your Host uses. Locate it before moving an installation, backing it up or starting over.

## Find the environment directory

A CLI-managed Host stores its database, users, agents, settings, files, plugins, credentials and logs in `.oscova/app_data` under your user profile. Tool updates and uninstall preserve this directory.

| Installation | Directory selection |
| --- | --- |
| CLI-managed Host | `OSCOVA_APP_DATA_DIR` selects another environment. Use a nonblank absolute or relative path. |
| Development or published Host started directly | Defaults to `app_data` beside the application. Set `OSCOVA_APP_DATA_DIR` to share the CLI environment. |

An older environment may use a different data format. Check the release notes and create an encrypted backup before updating.

## Transfer data from an older tool package

A local CLI Host refuses startup if an older global tool contains `app_data/app.db` or an `app_data/users` directory. Transfer these before `dotnet tool update`, `dotnet tool uninstall` or deleting the package.

1. Locate the old package's `app_data`, its resolved absolute model paths and any explicit `ConnectionStrings__DefaultConnection` value.
2. Finish active work. Stop the Oscova Host and Avatar MCP, then confirm both processes have exited.
3. Cold-copy the entire `app_data` to an empty `.oscova/app_data` under your user profile. Never merge it with an existing environment.
4. Keep the source. Persist `OSCOVA_APP_DATA_DIR` as the copied absolute path for the account or process that starts Oscova.
5. Check any external database, then start the old version against the copy. Confirm both resolved paths are outside the package.
6. Sign in and open the vault with its password. Check agents, settings, plugins, credentials, a representative user file and model paths. Export an encrypted environment backup.
7. Update or uninstall the old tool. You can remove the override if the copy is in the usual `.oscova/app_data` directory.

An external `ConnectionStrings__DefaultConnection` database is outside the app-data copy. Secure it while Oscova is stopped.

| Database location | What to preserve |
| --- | --- |
| Database already in permanent storage | Keep it there and verify the resolved path. Sign-in alone could still be reading the old database. |
| SQLite file inside the package | Copy the database and its SQLite sidecar files to an empty permanent destination. Keep the source and point the connection setting at the copied absolute path. |
| SQLite URI or non-file source | Use that storage system's backup procedure. |

## Export or restore a backup

An administrator can export a passphrase-protected backup. You can restore without a CLI login only on a fresh installation with a running Host and no user account yet.

| Command | Effect |
| --- | --- |
| `environment export` | Write a backup protected by an Export Passphrase. |
| `environment restore --file <PATH>` | Stage the backup on the fresh installation and restart its Host. Restore accepts only the current format and rejects unversioned or unsupported snapshots before activation. |
| `--passphrase` | Supply the Export Passphrase. An interactive prompt reads it without echoing when you omit the option. You must supply it with `--no-interactive` or `--json`. |

The Export Passphrase protects the `.oscb` archive independently of your Vault Password.

## Recover an interrupted activation

Stop the Host for exclusive access. Run `oscova environment recover --yes` with the exact app-data path in the startup error.

# Windows

```powershell
$env:OSCOVA_APP_DATA_DIR = 'C:\Users\you\.oscova\app_data'
oscova environment recover --yes
```

# macOS and Linux

```bash
OSCOVA_APP_DATA_DIR='/home/you/.oscova/app_data' oscova environment recover --yes
```

***


Recovery moves the failed candidate under `_pending` and restores the retained previous environment. Keep the original backup and passphrase until you can sign in, open your vault with its password and verify agents, settings, chats and files.

## Reset the selected Host

As an administrator, run `oscova environment reset` to start Operator Setup with fresh data and retain the previous environment. Select the Host with `--host`.

1. Finish important work and stop Avatar MCP and every external writer before using `--yes`.
2. Review the selected Host, the app-data path, what moves, what stays and the preparation warning. Confirm the reset.
3. The retained-data path stays visible until the replacement Host responds. Only **Environment ready** confirms verified completion.
4. Reopen the same address if the CLI reports acceptance without verified completion. Do not retry. If startup reports an interruption, follow Recover an interrupted activation using the exact `OSCOVA_APP_DATA_DIR` from the error.

| After a reset | What changes |
| --- | --- |
| Retained data | The Host moves the database, users, chats, settings, files, credentials, plugins, keys and other reset-owned data into a private, dated sibling directory. This directory is unencrypted and cannot be imported as an `.oscb` backup. |
| Data left in place | Models, voices, system logs, CLI configuration, installed tool files, Avatar files and external user folders stay in place. |
| Replacement Host | It creates a fresh database, downloads the default plugins again and opens Operator Setup at the same address. |
| Sign-in | All earlier browser cookies and CLI bearer tokens become invalid. The invoking CLI removes only the old bearer entry for that Host. |
| Later restarts | Fresh network settings apply unless the original start command supplied explicit binding options. |

Oscova refuses reset for an external database, unsafe linked storage or a pending environment operation. Storage must also be separate from CLI, Avatar, update and application files.

## Erase local data

`oscova environment erase` is available only in the CLI.

> **Caution:**
> Erase permanently removes the local state Oscova manages and keeps no recovery copy.

1. Review the target directories. The first confirmation defaults to No.
2. Confirm, then enter the literal `ERASE`. For automation, supply both confirmations.

```text
oscova environment erase --yes --confirm ERASE --no-interactive
```

| During erase | What happens |
| --- | --- |
| Stop processes | Oscova stops the local Host, Avatar MCP and managed Avatar Engine, then verifies all three stopped. |
| Remove directories | It removes `.oscova`, the selected external Oscova environment and its recognized reset copies, and the Windows Avatar Engine's saved state. |
| Remove contents | Erasure includes accounts, credentials, keys, agents, files and models in those directories, update recovery files and the installed Avatar. The next `oscova start` creates an empty environment. |
| Keep other files | The .NET tool, unrelated workspaces, backups exported elsewhere, shared caches, Unreal project files and unselected custom environments remain in place. |
| Refused targets | Oscova refuses linked paths, protected locations, unowned external directories and external database overrides. Finish or stop any active startup or update first. |
| Incomplete erase | Read the remaining paths. The Host stays stopped. Resolve the cause, review the preview and confirm a retry. |

## Related articles

- [Save CLI preferences](references/user-guide-getting-started-cli-options.md)
- [Update Oscova Agents](references/user-guide-getting-started-cli-update.md)
- [Command line](references/user-guide-getting-started-command-line.md)
