# Plugins

Install an agent plugin once for your account and choose which agents can use it. .NET plugins apply to the installation.

| Plugin type | Scope | Who manages it |
|---|---|---|
| Agent plugins | Package skills, command hooks and MCP servers in Oscova, Codex or Claude plugin format. Changes apply on the agent's next turn. | Each user manages their own under **Settings > Plugins**. |
| .NET plugins | Add local speech, model providers, messaging channels, execution environments and agent tools for every user. | Only administrators. An enabled plugin runs trusted code in the application process. |

> **Note:**
> Installing .NET plugin files only makes a plugin visible. Enabling it controls whether it may load after the next restart.



## Agent plugins

Install an agent plugin with the `oscova` command line, signed in to the host:

```
oscova plugins install <NAME> --marketplace <GITHUB_URL>
```

| Install option | Value or effect |
|---|---|
| `<NAME>` | Plugin name in the publisher's marketplace. |
| `<GITHUB_URL>` | HTTPS GitHub repository containing the marketplace. |
| `--project <PROJECT>` | Limits every selected agent to one project's chats. Reinstalling without this option keeps the limit. |
| `--revision <COMMIT>` | Pins one commit. `oscova plugins update` keeps the pin. |

Installing from a marketplace needs permission to install approved skills. The operator can install from any GitHub marketplace. Other users can install only from GitHub repositories the operator lists under **Settings > Skills > Sources**.

For a plugin on your computer, pass its folder or ZIP instead of a name: `oscova plugins install <FOLDER_OR_ZIP>`. This needs custom-skill management.

The operator can turn on **Share with users** in **Settings > Plugins** for a plugin without a project restriction. Everyone can read every file in the published package. Edits stay private until the operator clicks **Update for users**.

You can select a plugin marked **Managed by operator** without installation rights. Your copy is read-only. Your choices, approvals and plugin data belong to your account. If you already have a plugin with that name, your copy takes precedence. Turning sharing off removes the managed copy and its selections but keeps your data.

A fresh installation starts unassigned. To change the source or project restriction, uninstall the plugin and install it again.

1. In **Settings**, open **Main Agent** or choose an agent under **Agents**. For a shared agent you can't edit, click **Customize**.
2. Under **Agent plugins**, select the plugin and click **Save**. Each user chooses plugins separately, even for a shared agent.
3. Type `/` in the agent's next chat message to see enabled skills for the current project. Select a skill, add arguments and press **Send**.

Agents you select share one copy of the package and its data. Clear the checkbox and save to stop one agent using it from the next turn.

Plugin MCP servers provide tools after you approve their **McpServer** rows. Connecting requires permission to manage personal MCP connections. Only the operator can run a plugin's MCP program on the server.

### Review hooks

A hook runs a plugin command for an event such as a session start or a submitted message. Hooks need approval in the web app before they run.

1. Select **Review hooks** in the chat composer when it shows a pending count. You can also review hooks under **Settings > Plugins**.
2. Check the agent, project, event, command and access for each row. Approval applies only to that agent and scope.
3. Choose **Allow selected** or **Allow all**.

- Installing changed plugin code replaces the old version immediately. Only hooks you approve for the installed version can run.
- `--accept-hooks` reuses an earlier web approval only for the exact same plugin code and scope. It never creates a new approval, and an agent cannot approve hooks.
- Hooks run on the project's execution device with the plugin's own data folder. Hooks on a project bound to a node do not run, and **View plugin details** shows why.
- While a hook runs, the chat shows its status text.
- Context a hook adds is sent with each model request and never saved into chat history. The session inspector's **Plugin context** section shows it.

### Manage installed agent plugins

In **Settings > Plugins**, **Agents / Project** shows which agents use each plugin and where. **Hooks** shows the number of bundled hooks and MCP servers before assignment. Once you select an agent, it shows review requests or the number of approvals. Turning off **Enabled** keeps your selections.

| Action | Effect |
|---|---|
| **View plugin details** | Each skill, hook or MCP switch applies to all selected agents. |
| **Revoke approval** | Stops running hook processes, closes the plugin's MCP connections and returns everything to review. |
| **Update** | Fetches the marketplace's newest revision. |
| **Uninstall** | Removes the plugin and its selections from your account. You keep your data and retained approvals. |
| Turn off **Share with users** | Withdraws the plugin from other accounts. Uninstalling your own copy leaves it shared. |

## Automatic and optional plugins

On a clean environment, startup installs Agent Templates, Web, Browser and MXC, in that order. Interactive startup then shows one checklist of the optional plugins that support your platform, all unchecked. Foundry Local is excluded from startup setup.

Unattended startup installs the four defaults and leaves optional choices for a later interactive start. Unchecked plugins can be installed later through **Find plugins online**.

| Plugin or capability | Installation and configuration |
|---|---|
| Local speech | On Windows x64 and Linux x64, select CPU (default) or NVIDIA CUDA for each local speech capability. Install NVIDIA prerequisites separately. macOS uses CPU. |
| **Oscova OpenAI** (`Oscova.Agents.Plugins.OpenAI`) | Provides hosted speech recognition and synthesis. Enable it, restart and select OpenAI in Speech settings. Both can reuse your saved OpenAI model credential. OpenAI model support works without this plugin. |
| **Oscova DeepSeek** (`Oscova.Agents.Plugins.DeepSeek`) | Adds dictation and spoken replies. Enable it, restart and select DeepSeek in [Speech settings](references/user-guide-getting-started-voice.md). Both can use your saved DeepSeek chat credential. |
| **Oscova ElevenLabs** (`Oscova.Agents.Plugins.ElevenLabs`) | Provides hosted speech recognition and synthesis with one user-owned API key. Enable it, restart and select the credential and an account voice in [Speech settings](references/user-guide-getting-started-voice.md). Both use ElevenLabs credits. |
| Discord, Telegram and Slack | Each optional plugin adds a page under **Settings > Channels**. Activation and channel configuration save separately. Disabling or uninstalling removes the page after restart and keeps the configuration. |
| Google Workspace and Microsoft Graph | Each optional plugin adds sign-in and tools for its own accounts. Connect each one in [Connected accounts](references/user-guide-connections-connected-accounts.md). Removing one leaves the other available after restart. |
| Browser | Browser is installed by default and supplies the managed browser in the chat Workspace. Chromium starts on demand and downloads on first use. See [browsing in chat](references/user-guide-chat-and-agents-main-agent-chat.md). |
| Live Voice | Enable the optional Live Voice plugin and restart. Under Preferences, select your providers in Speech and download a wake model in Live Voice. Start Live Voice from the chat header. |
| Docker | The optional Docker plugin adds an environment and operator image panel under [Execution](references/user-guide-settings-and-admin-execution.md) and supplies containerized STDIO launching. Install and enable it, then restart. |
| Foundry Local | Foundry Local is excluded from startup setup. |

Installed defaults keep your activation choice and selected edition. A package you selected explicitly through an install or update is preserved on later starts, including a newer compatible release.

If that choice becomes incompatible, Oscova tries the reviewed release for the same official package edition. A plugin without a compatible release is disabled before it executes, keeps its files, settings, models and data, and its row explains why it cannot load.

Startup shows selected package rows with progress, processed counts and a final result. `--quiet` and `--json` suppress this feedback. Failed installations continue startup and keep diagnostic details in application logs.

After a direct .NET tool update, the next startup installs newer compatible releases of installed plugins without asking, including during unattended startup.

During a UI application update, the update dialog lists the plugin updates it installs. The completed result appears after sign-in and Vault unlock, with **Open Plugins** when a preserved plugin needs attention.

## Plugins on project devices

After an enabled plugin loads on the server, its compatible project tools prepare automatically on connected project devices with the same package version and runtime dependencies.

The activation choice controls availability, with no separate device toggle.

- The installed plugin row lists devices that are preparing, ready or unavailable.
- Setup problems create an operator notification with a **Retry** action. Correct the problem, then retry. Tools stay unavailable on that device until preparation succeeds.
- Only toolsets whose author declares node support run this way. Server integrations, credentials and the operator's private files are not copied to user devices.
- Native plugin code runs with the node process's operating-system permissions. Selecting **Docker** isolates shell commands and skill scripts, not native plugin code.

## Install plugins online

Model plugins can declare hardware requirements. The catalog, installed row and Details show these separately from detected hardware and **Active** or restart status.

A detected GPU does not prove that native runtime libraries load. Unknown requirements or an unavailable check still allow an explicit installation choice.

Catalog advice reads package metadata without downloading native payloads.

LLamaSharp offers base and NVIDIA CUDA editions with the same plugin identity. Base uses CPU on Windows, Linux and Intel macOS, and Metal on Apple Silicon. CUDA targets Windows and Linux x64 with CUDA 13.

Use the existing replacement flow and restart, then run **Test** on a saved Local provider to verify inference and any observed offload. Foundry Local selects its own runtime, so its placement remains managed.

1. Select **Find plugins online**, enter a package name or search term and select **Search**. Oscova searches NuGet.org for packages with the `OscovaPlugin` package type.
2. Review the publisher, project, license and package in **Details**. A **Verified** badge appears only when NuGet marks the result verified. Oscova's validation checks package structure, not signatures or reputation. Neither it nor the badge proves the code is safe.
3. Select **Install or update**. The button shows **Installing...** while Oscova downloads and validates the package, then **Installed** when it is ready. If the install fails, the error appears below the row and the button changes to **Retry**.
4. Enable the new **Inactive** plugin and restart Oscova Agents.

Oscova checks the release, manifest and package size before installation.

| Check | Requirements |
|---|---|
| Release | The newest stable release whose declared framework range supports your Oscova version. Oscova skips missing, malformed or incompatible ranges. |
| Unavailable result | The result stays listed with a disabled button. Look for **Requires a newer Oscova**, **Not compatible with this Oscova** or **Prerelease only** beside the name. |
| Package contents | The expected plugin package type, a root `oscova-plugin.json` manifest and a declared plugin assembly selected for .NET 10. The installed manifest must agree with the published framework dependency range. |
| Package size | Up to 25 MB. NuGet restores managed, native and resource dependencies separately for your operating system and processor. Temporary downloads can be much larger than the installed files. |

Plugins that do not support your platform can still appear in the online results. Selecting **Install or update** shows **This plugin is not available on this platform.** before downloading its dependencies.

If installation fails, Oscova removes the partial staging directory. After a successful install, the plugin loads from its installed files and no longer needs the feed.

## Update an installed plugin

1. Find the package again through **Find plugins online** and select **Install or update**. Oscova stages the newest compatible stable version separately while the current plugin keeps running.
2. Confirm **Load On Next Restart**, save any activation changes and restart. Startup applies the staged replacement before loading plugins and keeps your activation choice.

| Update state | What happens |
|---|---|
| Pending update | Only one pending install or update per plugin is allowed. The row shows **After restart** with the incoming name and version, including same-version package editions. |
| Capitalization change | A change in a plugin ID's capitalization still updates the same plugin. |
| Different package owner | Oscova shows both identities when another package claims an installed ID. Choose **Replace plugin** only to change owners. A pending-update conflict has no replacement action, so finish the pending update restart first. |
| Staged replacement fails | If a valid staged replacement cannot be moved into place, Oscova restores the previous installation and retries on a later startup. An invalid staged package is discarded. Check application logs and download again if the expected version does not appear. |

## Install local speech and switch editions

Install either local speech capability or both.

| Capability | Package | macOS support |
|---|---|---|
| Whisper recognition | `Oscova.Agents.Plugins.LocalSpeechRecognition` | Intel and Apple Silicon. |
| Kokoro synthesis | `Oscova.Agents.Plugins.LocalSpeechSynthesis` | Apple Silicon. |

For NVIDIA acceleration on Windows x64 or Linux x64:

1. Prepare the [CUDA prerequisites](references/user-guide-getting-started-voice.md).
2. Search for `Oscova.Agents.Plugins.LocalSpeechRecognition.Cuda` or `Oscova.Agents.Plugins.LocalSpeechSynthesis.Cuda` and select **Install or update**. In a terminal, run `oscova plugins install <PACKAGE_ID> --source nuget` with that package ID and confirm the replacement.
3. Confirm **Load On Next Restart** when needed, save and restart the host completely.

Each capability's CPU and CUDA editions share one plugin ID, so activation, models and voice settings are kept.

To return to CPU, install the package without `.Cuda` and restart. Finish a pending replacement before selecting another edition.

Native libraries cannot switch inside a running process, and a CUDA initialization failure does not roll back the edition. Dependency downloads, model files, extraction space and NVIDIA prerequisites are separate from the small plugin archive.

## Enable a plugin

1. Review the plugin row and its details dialog.
2. Turn on **Load On Next Restart** for plugins you trust.
3. Select **Save Plugin Settings**.
4. Restart Oscova Agents when the warning appears.

**Reset** discards unsaved toggle changes.

**Search plugins** filters the installed list by name, ID or version.

## Uninstall a plugin

1. Turn off **Load On Next Restart** and select **Save Plugin Settings**.
2. If the plugin is **Active**, restart Oscova Agents and return to Plugins.
3. Select **Uninstall** and confirm.

> **Note:**
> Uninstall removes the installed package, any staged update and that plugin's credentials and connected-account tokens for all users. Other credentials and the data and settings the plugin created are kept. An uninstalled default is not restored automatically. Install it again from **Find plugins online**.

## Statuses and details

| Status | Meaning |
|---|---|
| **Inactive** | Installed but not running in this session. |
| **Active** | Loaded when the current host process started. This confirms loading, not that native GPU inference is ready. |
| **Load failed** | Enabled at startup but could not load. |
| **Invalid manifest** | The `oscova-plugin.json` or referenced assembly failed validation. |
| **Not available on this platform** | The plugin has no package for this operating system, for example after you import an environment from another machine. Updates skip it. To remove it, turn it off, save and restart if it is still enabled, then select **Uninstall**. |

The restart warning appears when the saved allowlist differs from startup or a validated replacement is pending.

The information button shows the name, plugin ID, version, assembly, entry type, current status, next-start setting and any diagnostic message. Diagnostics explain failures and are not a security review.

## Troubleshooting

| Problem | Cause or action |
|---|---|
| No installed plugins were found | Confirm plugin folders are under the configured `app_data/plugins` directory. |
| A plugin stays inactive after enabling | Restart Oscova Agents after saving. |
| Save Plugin Settings fails | Only installed plugins with valid manifests can be enabled. |
| Online install reports a conflict | An install or update for that plugin is in progress or awaiting restart. Restart first. |
| Online install says the package is unsupported | Confirm it declares `OscovaPlugin`, includes a root `oscova-plugin.json` and exposes the declared assembly as a .NET 10 runtime asset. |
| A dependency cannot be restored | Confirm every package dependency and current-platform runtime asset is on NuGet.org. Plugin-to-plugin dependencies are not supported. |
| Online install says the package is too large | The package exceeds the 25 MB limit. |
| Online search fails | NuGet.org could not be reached or returned an upstream error. |

## Related articles

- [Build your first plugin](references/developer-guide-plugins-first-plugin.md)
- [Plugin manifest](references/developer-guide-plugins-manifest.md)
- [Included tools](references/user-guide-concepts-included-tools.md)
- [Tool governance](references/user-guide-concepts-tool-governance.md)
- [Execution](references/user-guide-settings-and-admin-execution.md)
