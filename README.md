<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/branding/oscova-silver.svg" />
    <img src="assets/branding/oscova-ink.svg" alt="Oscova logo" width="112" />
  </picture>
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

<p align="center">
  <a href="README.zh-CN.md">简体中文</a> ·
  <a href="README.ja.md">日本語</a> ·
  <a href="README.pt-BR.md">Português (Brasil)</a> ·
  <a href="README.es.md">Español</a>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/screenshots/oscova-avatar-and-chat-nightfall.webp" />
    <img src="assets/screenshots/oscova-avatar-and-chat-paper-lake.webp" alt="An Oscova Avatar Engine avatar beside the Oscova chat workspace" />
  </picture>
</p>

https://github.com/user-attachments/assets/aa69fee6-bbf9-42dd-b272-fce347194f89

<p align="center">
  <a href="https://youtu.be/K1Q4p3Ner5M">Watch the intro on YouTube</a>
</p>

## What is Oscova Agents?

Oscova Agents is a private AI agent OS: your agents' chats, memory, instructions and settings are encrypted under a Vault Password only you hold. An Egress Audit shows every call that leaves your machine. It runs on hardware you own, at home or in the office, with local models such as Ollama. On Windows, the free Oscova Avatar Engine app gives your agent a realistic 3D avatar that speaks on your screen.

Agents run as durable services. They keep working on scheduled tasks while you sleep and answer from any browser on your network. Each person in the household or office gets their own sign-in, agents, tasks and conversations, with roles and per-agent tool control.

## At a glance

| | |
|---|---|
| Encryption | AES-256-GCM under your Vault Password. On by default |
| Vector database | Encrypted, like everything else on disk |
| Leaves your machine by default | 2 version checks, every 6 hours. No telemetry and no crash reports |
| Models | 11 provider types. Local models run through Ollama, LM Studio, LLamaSharp (GGUF files) and Foundry Local, or any server with an OpenAI-compatible API |
| Voice | 5 speech engines, 2 of them fully offline: Whisper and Kokoro |
| Plugins and tools | 18 official plugins and 109 agent tools |
| Languages | 10 interface languages |
| Tests | 4,288 automated tests, including 228 end-to-end browser journeys |
| Documentation | 96 articles and 2,509 API reference pages |
| Platforms | Windows, macOS and Linux |

Figures checked on 18 December 2026.

## Encrypted under your Vault Password

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/readme/vault-dark.svg" />
    <img src="assets/readme/vault-light.svg" alt="Chats and task runs, memory and private notes, agents, tasks and instructions, settings and API keys, and the vector database are stored as ciphertext under a Vault Password only you hold. AES-256-GCM. On by default." width="880" />
  </picture>
</p>

Every agent's chats, tool calls, task runs and memory are encrypted on disk under your Vault Password. Agent and task definitions, settings and saved API keys are encrypted too. The vector database is encrypted too. Incognito chats never touch disk.

## What leaves your machine

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/readme/egress-dark.svg" />
    <img src="assets/readme/egress-light.svg" alt="Your browser talks to Oscova Agents on hardware you own, where agents, tasks, the encrypted vault, local models and offline speech run. By default only two version checks go out, every six hours. Plugin, skill and model downloads go out when you ask. Cloud models, Internet tools and channels go out only when you use them, and the Egress Audit lists each one." width="880" />
  </picture>
</p>

Local models are the default: Ollama, LM Studio, LLamaSharp, Foundry Local, or any server on your machine or network with an OpenAI-compatible API. Cloud providers are opt-in, and the Egress Audit lists every moment data left the machine. **Fetch models** can also download the public models.dev catalog. That request holds no account, key or chat. Oscova sends no usage statistics and no crash reports.

Check it yourself: [Verify that nothing leaves your machine](https://oscova.ai/docs/articles/user-guide/settings-and-admin/verify-nothing-leaves.html) gives the capture commands and the hosts you should see.

## What you can do with it

<table>
<tr>
<td width="33%" valign="top">
<img src="assets/readme/grid-egress-audit.webp" alt="The Egress Audit listing each outbound call with its agent and provider" /><br />
<b>See what leaves</b><br />
<sub>The Egress Audit lists each cloud model call, Internet tool call and channel reply, with the agent and provider.</sub>
</td>
<td width="33%" valign="top">
<img src="assets/readme/grid-tasks.webp" alt="The task list with each task's schedule, next run and last result" /><br />
<b>Let it work while you sleep</b><br />
<sub>Scheduled and triggered tasks: a morning research digest, an inbox triaged before you sit down, a daily plan.</sub>
</td>
<td width="33%" valign="top">
<img src="assets/readme/grid-chat.webp" alt="The Oscova chat workspace answering on a local model" /><br />
<b>Chat on local models</b><br />
<sub>The runtime keeps prompts lean, so small local models still do real work.</sub>
</td>
</tr>
<tr>
<td valign="top">
<img src="assets/readme/grid-avatar.webp" alt="The Oscova Avatar Engine window showing a realistic 3D avatar" /><br />
<b>Give any agent a face</b><br />
<sub>The Oscova Avatar Engine is a free Windows app that renders the avatar on your own PC and speaks replies with lip sync. <a href="https://oscova.ai/docs/articles/avatar-engine/ai-agent-avatar.html">Give OpenClaw, Hermes Agent or any MCP agent a 3D avatar</a>.</sub>
</td>
<td valign="top">
<img src="assets/readme/grid-session-inspector.webp" alt="The Session Inspector showing one agent run step by step" /><br />
<b>Read and edit everything</b><br />
<sub>The Session Inspector shows each run, and every system and runtime instruction can be read and changed.</sub>
</td>
<td valign="top">
<img src="assets/readme/grid-dashboard.webp" alt="The dashboard with token, cost, tool call and task run totals" /><br />
<b>Know what it used</b><br />
<sub>The dashboard totals tokens, estimated cost, tool calls and task runs.</sub>
</td>
</tr>
</table>

## Features

| Area | What you get |
|---|---|
| Models | Ollama, LM Studio, LLamaSharp (GGUF), Microsoft Foundry Local, any OpenAI-compatible server, and opt-in cloud providers |
| Voice | Offline Whisper recognition and Kokoro synthesis, plus optional DeepSeek, ElevenLabs and OpenAI speech |
| Avatar | Oscova Avatar Engine: a separate Windows app that renders realistic Unreal Engine avatars on your PC, with lip sync and subtitles. Browser streaming needs extra setup |
| Channels | Discord, Telegram and Slack private chats |
| Workspace | Gmail, Google Calendar and YouTube. Outlook mail and Microsoft To Do |
| Tools | Web and news search, a visible browser, MCP servers, skills and file tools |
| Execution | Docker sandboxing and Microsoft MXC operating-system containment for shell commands |
| Automation | Scheduled and triggered tasks, agent templates, notifications |

## Install Oscova on Windows, macOS or Linux

Oscova runs on Windows, macOS and Linux and needs the .NET SDK, version 10 or newer. The installer offers to install .NET 10 when it is needed. On Linux, automatic .NET setup uses `dnf` or `apt-get`, for example on Fedora and Ubuntu.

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

⭐ **Star and watch Oscova** so you never miss new avatars, plugins, framework changes and updates.

## From the first prototype to Olivia

![Six assistant faces in a row with their years: Prototype 6 in 2013, Syn Virtual Assistant in 2014, VA Framework 2.0 in 2020, VA Framework in 2021, Web Assistant in 2023 and Oscova Agents in 2026](assets/readme/avatar-history.webp)

Oscova Agents comes from one maker's long practice. Leslie Timmy's first public video of an assistant with a face is from 2013. Each face above is a real build from its year. [Read the story](https://oscova.ai/about.html).

## What is in this repository

Oscova is open source: the framework and plugins under Apache-2.0, the app under AGPL-3.0. The `main` branch holds the agent framework that Oscova is built on and its official plugins, updated with every release. The app's source is on the [`app` branch](https://github.com/oscova/oscova-agents/tree/app). The Oscova Avatar Engine is a free, closed-source Windows app.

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

Plugins compile against the `Oscova.Agents` package at the exact version in [Versions.props](Versions.props). Between releases `main` carries a development version such as `5.8.0-dev.3`, so pack the framework locally first:

```bash
dotnet pack src/Oscova.Agents -c Release -o artifacts/nuget
dotnet build Oscova.Agents.sln -c Release -p:RestoreAdditionalProjectSources="$(pwd)/artifacts/nuget"
```

On Windows, clone into a short path such as `C:\src` or enable long paths, because the build passes the 260-character path limit otherwise.

To build the latest release instead, check out its tag, for example `git checkout v4.0.0`.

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

Copyright © 2026 oscova.ai

The framework and plugins are licensed under [Apache-2.0](LICENSE). The app, published under `src/App/` on the `app` branch, is licensed under AGPL-3.0 with a plugin exception: plugins built only against the Apache-2.0 framework are not covered by the AGPL. The official build uses a proprietary theme that is not included in this repository. The Oscova Avatar Engine is distributed separately as a free binary.
