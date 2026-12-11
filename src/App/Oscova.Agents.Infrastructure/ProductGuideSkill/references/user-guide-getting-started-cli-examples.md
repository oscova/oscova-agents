# Command-line examples

Copy these `oscova` commands into your terminal. The JSON examples require `jq`.

## Start a Host and sign in

Start the Host in the background, then authorize the terminal.

```bash
oscova start --detach
oscova login
```

## Continue a chat

Ask an initial question, then continue the same conversation.

```bash
oscova ask "what is on my calendar today"
oscova ask "and tomorrow" --continue
```

## Read a scheduled task's result

List your tasks, trigger the one you want and read its recent runs. Substitute your own task ID.

```bash
oscova tasks list
oscova tasks trigger 4f1c9a2e-....
oscova tasks runs 4f1c9a2e-.... --limit 5
```

## Pipe JSON into another tool

The first command prints thread IDs. The second counts the entries in the returned page of error logs.

```bash
oscova threads list --json | jq -r '.[].id'
oscova logs read --level Error --json | jq '.entries | length'
```

## Diagnose a CLI problem

Check the environment when a command fails.

```bash
oscova doctor
```

## Related articles

- [Chat from the command line](references/user-guide-getting-started-cli-chat.md)
- [Manage Host services from a terminal](references/user-guide-getting-started-cli-services.md)
- [Command line](references/user-guide-getting-started-command-line.md)
