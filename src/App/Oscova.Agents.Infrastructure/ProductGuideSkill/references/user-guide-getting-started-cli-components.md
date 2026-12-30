# Manage agent capabilities from a terminal

Inspect agents, test models, install plugins and manage skills on an Oscova Host.

## Inspect agents and models

Use the provider ID to test or inspect a saved provider.

| Command | What it does |
| --- | --- |
| `agents list` | List every agent with its model and source. |
| `models list` | List the models available to agents. |
| `models test <PROVIDER_ID>` | Check a saved provider. LLamaSharp loads the model in isolation and runs one token of inference. Your other chat providers receive one short message, which the provider bills. Shared and embedding providers get a connection check. |
| `models local` | List the local model files installed on the host. |
| `models available <PROVIDER_ID>` | List the models one provider offers. |

## Read a model diagnostic

`models test <PROVIDER_ID> --json` writes one result. Fields include `outcome`, `reason`, `testKind`, elapsed/load/inference timings, `cleanupConfirmed` and observed runtime evidence.

| Exit code | Diagnostic outcome |
| --- | --- |
| 0 | Passed |
| 1 | Failed |
| 2 | Skipped |
| 3 | Timed out |
| 130 | Cancelled |

Local diagnostics allow 60 seconds plus up to five seconds for cleanup. Connectivity alone cannot confirm GPU execution. Investigate unconfirmed cleanup before another test.

## Manage plugins

Choose the install command for the plugin source. Manage installed plugins by ID.

| Command | Result |
| --- | --- |
| `plugins install <NAME> --marketplace <URL>` | Install a marketplace plugin for your account. Select it in each agent's definition and save. Add `--project <PROJECT>` to restrict the scope or `--revision <COMMIT>` to pin a commit. |
| `plugins install <FOLDER_OR_ZIP>` | Install an unassigned plugin from a local folder or ZIP. This requires permission to manage custom skills. |
| `plugins install <PACKAGE_ID> --source nuget` | Install a .NET plugin as an administrator. Run `plugins enable <PLUGIN_ID>` followed by `restart`. If another package of the same plugin is installed, such as its CPU edition, the command asks before it replaces that package. Add `--yes` to skip the question. |
| `plugins list` | Show installed plugins with their type and status. A note after the status names a .NET plugin change that waits for a restart. Filter with `--type agent` or `--type dotnet`. |
| `plugins inspect <PLUGIN_ID>` | Show a plugin's source, scope, skills and hooks. |
| `plugins update <PLUGIN_ID>` | Update an agent plugin. Add `--check` to report available changes. Changed hooks wait for review. |
| `plugins enable <PLUGIN_ID>` / `plugins disable <PLUGIN_ID>` | Turn a plugin on or off. Restart after a .NET plugin change. |
| `plugins uninstall <PLUGIN_ID>` | Remove the plugin. Uninstalling an agent plugin preserves its plugin data. |

## Manage skills

Use the skill name when removing one.

| Command | Result |
| --- | --- |
| `skills list` | List installed skills. |
| `skills import <FILE>` | Import a skill package from a local file. |
| `skills remove <SKILL_NAME>` | Uninstall a skill. |

## Related articles

- [Plugins](references/user-guide-settings-and-admin-plugins.md)
- [Confirm destructive commands](references/user-guide-getting-started-cli-options.md)
- [Command line](references/user-guide-getting-started-command-line.md)
