# Chat from the command line

Run `oscova` for an interactive chat or `oscova ask` for a single question.

## Chat in the interactive gateway

The gateway starts the local Host and signs you in if necessary. On a new Windows computer it first asks [what the computer should run](references/user-guide-getting-started-cli-install.md). One thread stays open until you leave. The session card identifies the Host, user, agent, model and thread.

Type `/` to filter suggestions as you type. Slash commands work only inside the session.

| Command | What it does |
| --- | --- |
| `/help` | List the session commands and key bindings. |
| `/status` | Show the target host, the CLI login and host state. |
| `/agents` | Switch the current agent. |
| `/model` | Override the model provider for this session. |
| `/thread` | Switch to an existing thread. |
| `/new` | Start a fresh thread. |
| `/clear` | Clear the transcript. |
| `/quit` | Leave the gateway. |

| Key | What it does |
| --- | --- |
| Up and Down arrow | Recall earlier prompts from this session. Prompts are never saved to disk. |
| Tab | Complete the highlighted slash command in the suggestion list. |
| Left, Right, Home, End | Move the caret within the line. |
| Enter | Send the message. |
| Ctrl+C | Discard what is typed. On an empty line, leave the session. |
| Ctrl+D | Leave the session from an empty line. |

## Approve tools and read replies

Allow or deny tool requests in the gateway after reviewing the name and arguments.

Shell and skill-script requests include the execution target and full command arguments. Approval runs the entire skill script. Requests for input appear the same way.

Interactive colour terminals stream plain text, then redraw the completed reply with Markdown styling. Redirected and non-colour output stays plain.

## Ask an agent or manage threads

Run these commands outside the gateway.

| Command | What it does |
| --- | --- |
| `ask [PROMPT]` | Ask an agent. Omit the prompt to read it from standard input. |
| `threads list` | List chat threads, newest first. |
| `threads show <THREAD_ID>` | Show one thread's details. |
| `threads messages <THREAD_ID>` | Print the messages in one thread. |
| `threads new` | Start a new thread and print its ID. Add `--agent <AGENT_ID>` to pick the agent. |
| `threads rename <THREAD_ID> <TITLE>` | Give a thread a new title. |
| `threads delete <THREAD_ID>` | Delete one thread. |
| `threads clear` | Delete every thread. |

| `ask` option | Use |
| --- | --- |
| `--agent`, `--model` | Select the agent or model. |
| `--thread` | Select a thread. |
| `--continue` | Resume the most recently updated thread. |
| `--stream`, `--no-stream` | Turn streaming on or off. |
| `--timeout <SECONDS>` | Set the timeout in seconds. |
| `--jsonl` | Write machine events as JSON lines. |

## Related articles

- [Command-line examples](references/user-guide-getting-started-cli-examples.md)
- [Confirm destructive commands](references/user-guide-getting-started-cli-options.md)
- [Command line](references/user-guide-getting-started-command-line.md)
