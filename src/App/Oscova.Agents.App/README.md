# Oscova

The `oscova` command installs, starts and manages Oscova, a self-hosted AI agent OS. Chats, memory, instructions and settings are encrypted on disk under a Vault Password only you hold. It runs on Windows, macOS and Linux with local models such as Ollama, and needs the .NET SDK, version 10 or newer.

```bash
dotnet tool install --global Oscova.Agents.App
oscova start
```

Update with `dotnet tool update --global Oscova.Agents.App`. Install the Windows Avatar Engine with `oscova avatar install`. To remove Oscova, follow the [uninstall steps](https://oscova.ai/docs/articles/user-guide/getting-started/cli-install.html#uninstall-oscova).

Avatar MCP server: see [the docs](https://oscova.ai/docs/articles/avatar-engine/mcp-server.html).

Oscova is free and open source. The app is licensed under AGPL-3.0, with its source on the [`app` branch](https://github.com/oscova/oscova-agents/tree/app). The agent framework and official plugins are licensed under Apache-2.0. The official build includes a proprietary theme that AGPL-3.0 does not cover.

[Website](https://oscova.ai) · [Documentation](https://oscova.ai/docs/) · [Framework and plugins](https://github.com/oscova/oscova-agents)
