# Reset environment

Move the current environment into a retained sibling directory and start again from Operator Setup. The retained directory is private and is not an encrypted backup. For a backup, create an export before resetting.

1. Finish important work and stop external writers.
2. Stop Avatar MCP with `oscova avatar mcp stop`.
3. Type `RESET` exactly to enable **Reset Environment**, or select **Cancel** to leave the environment in place.

Reset moves users, chats, settings, files, credentials, plugins, keys and the database. Models, voices, shared system logs, CLI files, the installed tool and Avatar files stay in place.

Oscova signs everyone out and reinstalls the default plugins. Use the current address for setup and reconfigure network settings for later restarts.

> If you are unsure whether Oscova accepted the reset, reopen Oscova and follow the reported offline recovery guidance. Do not retry the reset.

## Related

- [Backup](settings.import-export.md)
