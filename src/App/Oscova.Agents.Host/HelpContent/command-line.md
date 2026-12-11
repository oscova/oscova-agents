# Command Line

The `oscova` terminal tool ships with the Host. Use it to control the Host, ask agents questions and inspect services.

## Sign in separately

Run `oscova login` for terminal access. Your browser, CLI and local Host controls have separate identities. `oscova whoami` shows all three, while `oscova doctor` says what to run when one is missing. Restart invalidates browser cookies and CLI tokens. Run `oscova login` again. Browser approval waits for vault setup or unlock.

## Find your way around

`oscova --help` lists commands. `oscova <command> --help` explains one. Global flags include `--json` (machine-readable), `--quiet`, `--no-color` and `--no-interactive`.

## Chat from the terminal

Run `oscova` alone for chat. A dim line above input identifies host, agent, model and thread. Answer approvals and input cards there.

## Everyday commands

- `oscova start --detach` leaves the ready Host running. Updating or reinstalling preserves your environment. Startup reports version changes without a reset prompt.
- Connect a project device with `oscova node --host <server-url> --name <device-name>`. Reuse its `--host` for that server.
- `oscova logs read --level Error` reads Host errors. Review agent plugin hooks in chat or **Settings > Plugins** before they run.

> `avatar uninstall` immediately stops and removes the local Engine without confirmation.

## Related

- [Agent Tasks](agent-tasks.md) - tasks for `oscova tasks`.
- [Application Logs](logs-dialog.md) - files read by `oscova logs`.
