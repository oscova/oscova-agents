# Sign in from the command line

Authorize a terminal with `oscova login`. You approve the CLI login in your browser.

## Sign in from a terminal

1. Run `oscova login` and open the browser link in the **Sign in** card. The link includes the approval code.
2. Sign in to the browser if prompted. Create or unlock your vault to reach **Approve CLI access**. You can also sign out from the vault prompt.
3. Select **Approve** to authorize the terminal. If you signed out or changed your password in another tab, **Approve** signs the approval tab out. Sign in again and reopen the link.

Run `oscova login` again if the code expires.

| Command | Result |
| --- | --- |
| `login` | Sign this CLI in to an Oscova Host. |
| `logout` | Revoke and remove this CLI login. The result names the Host you were signed in to. It also names the Host that commands use next, if a login is saved for it. |
| `whoami` | Show CLI login and local control state, with a reminder about browser sign-in. |

## How the three sign-ins work

The three credentials work independently. `oscova whoami` describes them. `oscova doctor` suggests commands for missing credentials.

| Credential | Where it applies |
| --- | --- |
| Browser cookie | Signs you in to the web UI. A terminal cannot use this cookie. |
| CLI bearer token | `oscova login` saves it in `~/.oscova/auth.json`. Commands that require a CLI login use it when contacting the Host API. |
| Local runtime control token | The Host writes it to `~/.oscova/runtime.json` when it starts on this computer. Local `start`, `stop` and `restart` work without a CLI login. |

Browser cookies and CLI bearer tokens last for one Host process. After `oscova restart` or any other restart, the Host rejects its old token. `status`, `whoami` and `doctor` then show the CLI login as expired, and commands that need it ask you to run `oscova login` again. CLI login removes the stale entry and offers browser approval again.

## Related articles

- [Restore a backup on a fresh installation](references/user-guide-getting-started-cli-environment.md)
- [Choose the target Host](references/user-guide-getting-started-cli-options.md)
- [Command line](references/user-guide-getting-started-command-line.md)
