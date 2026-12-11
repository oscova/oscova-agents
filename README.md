<p align="center">
  <img src="assets/branding/oscova-logo.svg" alt="Oscova logo" width="112" />
</p>

<h1 align="center">Oscova Agents: Private AI Agent OS, Encrypted Under Your Password</h1>

<p align="center">
  <strong>Private AI agents. Encrypted by default.</strong><br />
  For home and office, on hardware you own.
</p>

<p align="center">
  <a href="https://www.nuget.org/packages/Oscova.Agents.App"><img alt="Oscova CLI on NuGet" src="https://img.shields.io/nuget/v/Oscova.Agents.App?label=oscova%20cli" /></a>
  <a href="https://www.nuget.org/packages/Oscova.Agents"><img alt="Oscova.Agents on NuGet" src="https://img.shields.io/nuget/v/Oscova.Agents?label=framework" /></a>
  <a href="LICENSE"><img alt="Apache-2.0 license" src="https://img.shields.io/badge/license-Apache--2.0-blue" /></a>
</p>

<p align="center">
  <a href="https://oscova.ai">Website</a> ·
  <a href="https://oscova.ai/docs/">Documentation</a>
</p>

> ⭐ **Star and watch Oscova so you never miss what's new:**
> - **New avatars** for the Oscova Avatar Engine, the free 3D avatar app that gives your agent, or your own app, a face
> - **New plugins** for channels, tools, speech and models
> - **Framework changes** that plugin builders need to know about
> - **Regular updates** to the agent OS itself

https://github.com/user-attachments/assets/aa69fee6-bbf9-42dd-b272-fce347194f89

<p align="center">
  <a href="https://youtu.be/K1Q4p3Ner5M">Watch the intro on YouTube</a>
</p>

![An Oscova Avatar Engine avatar beside the Oscova chat workspace](assets/screenshots/oscova-avatar-and-chat.webp)

## What is Oscova Agents?

Oscova Agents is a private AI agent OS: your agents' chats, memory, instructions and settings are encrypted under a Vault Password only you hold. An Egress Audit shows every call that leaves your machine. It runs on hardware you own, at home or in the office, with local models such as Ollama. On Windows, the free Oscova Avatar Engine app gives your agent a realistic 3D avatar that speaks on your screen.

Agents run as durable services. They keep working on scheduled tasks while you sleep and answer from any browser on your network.

- **A realistic 3D face for any agent.** The Oscova Avatar Engine is a free Windows app that renders the avatar on your own PC and speaks your agent's replies with lip sync. [Give OpenClaw, Hermes Agent or any MCP agent a 3D avatar](https://oscova.ai/docs/articles/avatar-engine/ai-agent-avatar.html).
- **Confidential by design.** Every agent's chats, tool calls, task runs and memory are encrypted on disk under your Vault Password. Incognito chats never touch disk.
- **Local by default.** Run local models such as Ollama, LLamaSharp and Foundry Local. Cloud providers are opt-in, and the Egress Audit lists every moment data left the machine.
- **No telemetry.** Oscova sends no usage statistics and no crash reports.
- **Token-frugal.** The runtime keeps prompts lean, so small local models still do real work.
- **Yours to edit.** Every system and runtime instruction can be read and changed.
- **One box for the household or office.** Each person gets their own sign-in, agents, tasks and conversations, with roles and per-agent tool control.

## Features

| Area | What you get |
|---|---|
| Models | Ollama, LLamaSharp (GGUF), Microsoft Foundry Local, and opt-in cloud providers |
| Voice | Offline Whisper recognition and Kokoro synthesis, plus optional DeepSeek, ElevenLabs and OpenAI speech |
| Avatar | Oscova Avatar Engine: a separate Windows app that renders realistic Unreal Engine avatars on your PC, with lip sync and subtitles. Browser streaming needs extra setup |
| Channels | Discord, Telegram and Slack private chats |
| Workspace | Gmail, Google Calendar and YouTube. Outlook mail and Microsoft To Do |
| Tools | Web and news search, a visible browser, MCP servers, skills and file tools |
| Execution | Docker sandboxing and Microsoft MXC operating-system containment for shell commands |
| Automation | Scheduled and triggered tasks, agent templates, notifications |

## Install Oscova on Windows, macOS or Linux

Oscova runs on Windows, macOS and Linux and needs the .NET 10 SDK. The installer offers to install .NET 10 when it is needed. Automatic .NET setup on Linux currently supports Ubuntu 24.04 and 26.04.

**Windows (PowerShell)**

```powershell
irm https://oscova.ai/install.ps1 | iex
```

**macOS and Linux**

```bash
curl -fsSL https://oscova.ai/install.sh | bash
```

Or install the `oscova` CLI directly with .NET:

```bash
dotnet tool install --global Oscova.Agents.App
```

Then start Oscova:

```bash
oscova start
```

The Avatar Engine currently runs on Windows. Install it with `oscova avatar install`. Update Oscova with `dotnet tool update --global Oscova.Agents.App`.

See the [documentation](https://oscova.ai/docs/) for setup, agents, tasks, privacy and administration.

## What is in this repository

Oscova is open source: the framework and plugins under Apache-2.0, the app under AGPL-3.0. The `main` branch holds the agent framework that Oscova is built on and its official plugins, updated with every release. The app's source follows on the [`app` branch](https://github.com/oscova/oscova-agents/tree/app), sometimes a while after a release. The Oscova Avatar Engine is a free, closed-source Windows app.

Every release passes thousands of automated tests, run internally, including end-to-end browser tests.

| Project | Purpose |
|---|---|
| [Oscova.Agents](src/Oscova.Agents/README.md) | Agent framework and plugin contract, built on the Microsoft Agent Framework |
| [Agent Templates](src/Plugins/Oscova.Agents.Plugins.AgentTemplates/README.md) | Editable starter agents for research, writing, planning and email |
| [Browser](src/Plugins/Oscova.Agents.Plugins.Browser/README.md) | Visible browser navigation, page reading and interaction |
| [Discord](src/Plugins/Oscova.Agents.Plugins.Discord/README.md), [Telegram](src/Plugins/Oscova.Agents.Plugins.Telegram/README.md), [Slack](src/Plugins/Oscova.Agents.Plugins.Slack/README.md) | Chat channel transports |
| [Docker](src/Plugins/Oscova.Agents.Plugins.Docker/README.md) | Docker execution for shell commands |
| [Microsoft MXC](src/Plugins/Oscova.Agents.Plugins.Mxc/README.md) | Native operating-system containment for shell commands |
| [DeepSeek](src/Plugins/Oscova.Agents.Plugins.DeepSeek/README.md), [ElevenLabs](src/Plugins/Oscova.Agents.Plugins.ElevenLabs/README.md), [OpenAI](src/Plugins/Oscova.Agents.Plugins.OpenAI/README.md) | Cloud speech recognition and synthesis |
| [Foundry Local](src/Plugins/Oscova.Agents.Plugins.FoundryLocal/README.md) | Microsoft Foundry Local model discovery and inference |
| [LLamaSharp](src/Plugins/Oscova.Agents.Plugins.LlamaSharp/README.md) | Local GGUF inference |
| [Live Voice](src/Plugins/Oscova.Agents.Plugins.LiveVoice/README.md) | Wake phrases and interruptible voice conversations |
| [Local Speech Recognition](src/Plugins/Oscova.Agents.Plugins.LocalSpeechRecognition/README.md) | Offline Whisper recognition |
| [Local Speech Synthesis](src/Plugins/Oscova.Agents.Plugins.LocalSpeechSynthesis/README.md) | Offline Kokoro synthesis |
| [Google Workspace](src/Plugins/Oscova.Agents.Plugins.GoogleWorkspace/README.md) | Gmail, Google Calendar and YouTube tools |
| [Microsoft Graph](src/Plugins/Oscova.Agents.Plugins.MicrosoftGraph/README.md) | Outlook mail and Microsoft To Do tools |
| [Web](src/Plugins/Oscova.Agents.Plugins.Web/README.md) | Web and news search |

## Build a .NET plugin

Plugins are NuGet packages that Oscova installs, enables and loads at runtime.

- Start from the [Echo sample plugin](tests/Oscova.Agents.Plugins.Echo/README.md), the smallest complete plugin.
- Follow [Build your first plugin](https://oscova.ai/docs/articles/developer-guide/plugins/first-plugin.html) in the developer guide.
- Preview plugin settings components with [the settings preview sample](samples/Oscova.Agents.PluginSettingsPreview/README.md).

## Build from source

Plugins compile against the `Oscova.Agents` package at the exact version in [Versions.props](Versions.props). Between releases `main` carries a development version such as `5.2.0-dev.1`, so pack the framework locally first:

```bash
dotnet pack src/Oscova.Agents -c Release -o artifacts/nuget
dotnet build Oscova.Agents.sln -c Release -p:RestoreAdditionalProjectSources="$(pwd)/artifacts/nuget"
```

On Windows, clone into a short path such as `C:\src` or enable long paths, because the build passes the 260-character path limit otherwise.

To build the latest release instead, check out its tag, for example `git checkout v3.4.1`.

To build and run the full app, check out the `app` branch (`git checkout app`). After the build, start it from the checkout and open http://localhost:11317:

```bash
dotnet run --project src/App/Oscova.Agents.Host --launch-profile http
```

## Report a bug or request a feature

Open a [new issue](https://github.com/oscova/oscova-agents/issues/new/choose) and choose **Bug report** or **Feature request**. Each form asks for what we need, such as your Oscova version (`oscova version`), operating system and the steps to reproduce. Bugs and ideas for the application, CLI and Avatar Engine are welcome here too.

Pull requests are accepted from collaborators only. See [CONTRIBUTING.md](CONTRIBUTING.md). If you would like to suggest a change, open an issue to discuss it first.

## Security

Please report vulnerabilities privately. See [SECURITY.md](SECURITY.md).

## License

The framework and plugins are licensed under [Apache-2.0](LICENSE). The app, published under `src/App/` on the `app` branch, is licensed under AGPL-3.0 with a plugin exception: plugins built only against the Apache-2.0 framework are not covered by the AGPL. The official build uses a proprietary theme that is not included in this repository. The Oscova Avatar Engine is distributed separately as a free binary.

The official `Oscova.Agents.App` NuGet packages ship under their `EULA.txt` until their version's source is published on the `app` branch. From then on, `src/App/LICENSE` applies.
