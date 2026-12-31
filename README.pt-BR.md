<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/branding/oscova-silver.svg" />
    <img src="assets/branding/oscova-ink.svg" alt="Logotipo do Oscova" width="112" />
  </picture>
</p>

<h1 align="center">Oscova Agents: sistema operacional privado para agentes de IA, criptografado com a sua senha</h1>

<p align="center">
  <strong>Agentes de IA privados. Criptografados por padrão.</strong><br />
  Para casa e escritório, no seu próprio hardware.
</p>

<p align="center">
  <a href="README.md">English</a> ·
  <a href="README.zh-CN.md">简体中文</a> ·
  <a href="README.ja.md">日本語</a> ·
  <strong>Português (Brasil)</strong> ·
  <a href="README.es.md">Español</a>
</p>

<p align="center">
  <a href="https://oscova.ai">Site</a> ·
  <a href="https://oscova.ai/docs/">Documentação (em inglês)</a>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/screenshots/oscova-avatar-and-chat-nightfall.webp" />
    <img src="assets/screenshots/oscova-avatar-and-chat-paper-lake.webp" alt="Um avatar do Oscova Avatar Engine ao lado do espaço de conversa do Oscova" />
  </picture>
</p>

<p align="center">
  <a href="https://youtu.be/K1Q4p3Ner5M">Assista à apresentação no YouTube (em inglês)</a>
</p>

Esta página é uma tradução resumida do README em inglês. Se houver divergências entre as versões, vale o [README em inglês](README.md).

## O que é o Oscova Agents?

O Oscova Agents é um sistema operacional privado para agentes de IA: as conversas, a memória, as instruções e as configurações dos seus agentes são criptografadas com uma Vault Password que só você tem. O Egress Audit mostra cada chamada que sai da sua máquina. O Oscova Agents roda no seu próprio hardware, em casa ou no escritório, com modelos locais executados pelo Ollama, entre outros. No Windows, o aplicativo gratuito Oscova Avatar Engine dá ao seu agente um avatar 3D realista que fala na sua tela.

Os agentes continuam rodando como serviços de longa duração. Eles executam tarefas agendadas enquanto você dorme, e você pode receber as respostas em qualquer navegador da sua rede. Cada pessoa da casa ou do escritório tem seu próprio login, seus agentes, tarefas e conversas, com papéis e controle de ferramentas por agente.

## Criptografado com a sua Vault Password

As conversas, as chamadas de ferramentas, as execuções de tarefas e a memória de cada agente são criptografadas em disco com a sua Vault Password. As definições de agentes e tarefas, as configurações e as chaves de API salvas também são criptografadas. O banco de dados vetorial também é criptografado. As conversas Incognito nunca são gravadas em disco.

## O que sai da sua máquina

Os modelos locais são o padrão: Ollama, LM Studio, LLamaSharp, Foundry Local ou qualquer servidor na sua máquina ou rede com uma API compatível com a da OpenAI. Os provedores de nuvem só são usados se você os ativar, e o Egress Audit lista todas as vezes em que dados saíram da máquina. O **Fetch models** também pode baixar o catálogo público do models.dev. Essa solicitação não inclui contas, chaves nem conversas. O Oscova não envia estatísticas de uso nem relatórios de falhas.

Confira você mesmo: [Confirme que nenhum dado sai da sua máquina](https://oscova.ai/docs/articles/user-guide/settings-and-admin/verify-nothing-leaves.html) (em inglês) traz os comandos de captura e os hosts que você deve ver.

## Instale o Oscova no Windows, macOS ou Linux

O Oscova roda no Windows, macOS e Linux e precisa do SDK do .NET, versão 10 ou mais recente. O instalador oferece a opção de instalar o .NET 10 quando necessário. A interface está disponível em português do Brasil.

**Windows (PowerShell)**

```powershell
irm https://oscova.ai/install.ps1 | iex
```

**macOS e Linux**

```bash
curl -fsSL https://oscova.ai/install.sh | bash
```

Ou instale a CLI `oscova` diretamente com o .NET:

```bash
dotnet tool install --global Oscova.Agents.App
```

Depois, inicie o Oscova:

```bash
oscova start
```

O Avatar Engine roda atualmente no Windows. Instale-o com `oscova avatar install`.

Consulte a [documentação](https://oscova.ai/docs/) (em inglês) para saber mais sobre a configuração inicial, os agentes, as tarefas, a privacidade e a administração. A lista completa de recursos, os plugins e os passos de compilação estão no [README em inglês](README.md).

⭐ **Dê uma estrela ao repositório do Oscova e ative as notificações em Watch** para não perder novos avatares, plugins, mudanças no framework e atualizações.

O Oscova Agents é de código aberto.
