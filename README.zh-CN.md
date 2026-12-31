<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/branding/oscova-silver.svg" />
    <img src="assets/branding/oscova-ink.svg" alt="Oscova 标志" width="112" />
  </picture>
</p>

<h1 align="center">Oscova Agents：注重隐私的 AI 智能体操作系统，用你的密码加密</h1>

<p align="center">
  <strong>注重隐私的 AI 智能体，默认加密。</strong><br />
  适合家庭和办公室，运行在你自己的设备上。
</p>

<p align="center">
  <a href="README.md">English</a> ·
  <strong>简体中文</strong> ·
  <a href="README.ja.md">日本語</a> ·
  <a href="README.pt-BR.md">Português (Brasil)</a> ·
  <a href="README.es.md">Español</a>
</p>

<p align="center">
  <a href="https://oscova.ai">网站</a> ·
  <a href="https://oscova.ai/docs/">文档（英文）</a>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/screenshots/oscova-avatar-and-chat-nightfall.webp" />
    <img src="assets/screenshots/oscova-avatar-and-chat-paper-lake.webp" alt="Oscova 聊天工作区旁的 Oscova Avatar Engine 虚拟形象" />
  </picture>
</p>

<p align="center">
  <a href="https://youtu.be/K1Q4p3Ner5M">在 YouTube 上观看介绍视频（英文）</a>
</p>

本页是英文 README 的简短译文。如有出入，以[英文 README](README.md) 为准。

## Oscova Agents 是什么？

Oscova Agents 是一个注重隐私的 AI 智能体操作系统：智能体的对话、记忆、指令和设置，都用只有你自己掌握的 Vault Password 加密。Egress Audit 会列出从你电脑发出的每一次外部调用。Oscova Agents 运行在你自己的设备上，放在家中或办公室都可以，可通过 Ollama 等运行本地模型。在 Windows 上，免费的 Oscova Avatar Engine 应用为你的智能体提供一个逼真的 3D 虚拟形象，在你的屏幕上开口说话。

智能体作为服务持续运行。你睡觉时，它们仍会执行定时任务；你可以在自己网络内的任意浏览器中收到它们的回复。家庭或办公室里的每个人都有自己的登录账号、智能体、任务和对话，支持角色设置，也能分别控制每个智能体可用的工具。

## 用你的 Vault Password 加密

每个智能体的对话、工具调用记录、任务运行记录和记忆，都在磁盘上用你的 Vault Password 加密。智能体和任务的定义、设置以及保存的 API 密钥也同样加密。向量数据库也同样加密。Incognito 对话从不落盘。

## 哪些数据会离开你的电脑

默认使用本地模型：Ollama、LM Studio、LLamaSharp、Foundry Local，或者你的电脑或网络中任何提供 OpenAI 兼容 API 的服务器。云端模型服务需由你主动启用，Egress Audit 会列出每次向外发送数据的记录。**Fetch models** 还可能下载公开的 models.dev 目录，该请求不包含账户、密钥或对话内容。Oscova 不发送使用统计，也不发送崩溃报告。

想自己核实，可以参阅[验证没有数据离开你的电脑](https://oscova.ai/docs/articles/user-guide/settings-and-admin/verify-nothing-leaves.html)（英文），其中给出了抓包命令和你应该看到的主机。

## 在 Windows、macOS 或 Linux 上安装 Oscova

Oscova 运行在 Windows、macOS 和 Linux 上，需要 .NET SDK 10 或更高版本。需要时，安装程序会提示为你安装 .NET 10。界面支持简体中文。

**Windows（PowerShell）**

```powershell
irm https://oscova.ai/install.ps1 | iex
```

**macOS 和 Linux**

```bash
curl -fsSL https://oscova.ai/install.sh | bash
```

或者直接用 .NET 安装 `oscova` 命令行工具：

```bash
dotnet tool install --global Oscova.Agents.App
```

然后启动 Oscova：

```bash
oscova start
```

Avatar Engine 目前在 Windows 上运行，用 `oscova avatar install` 安装。

安装设置、智能体、任务、隐私和管理等内容，请参阅[文档](https://oscova.ai/docs/)（英文）。完整的功能列表、插件和构建步骤见[英文 README](README.md)。

⭐ **给 Oscova 仓库点个 Star，并通过 Watch 订阅通知**，不错过新的虚拟形象、插件、框架变更和更新。

Oscova Agents 是开源的。
