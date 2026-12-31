<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/branding/oscova-silver.svg" />
    <img src="assets/branding/oscova-ink.svg" alt="Logotipo de Oscova" width="112" />
  </picture>
</p>

<h1 align="center">Oscova Agents: sistema operativo privado para agentes de IA, cifrado con tu contraseña</h1>

<p align="center">
  <strong>Agentes de IA privados. Cifrados por defecto.</strong><br />
  Para casa y para la oficina, en tu propio hardware.
</p>

<p align="center">
  <a href="README.md">English</a> ·
  <a href="README.zh-CN.md">简体中文</a> ·
  <a href="README.ja.md">日本語</a> ·
  <a href="README.pt-BR.md">Português (Brasil)</a> ·
  <strong>Español</strong>
</p>

<p align="center">
  <a href="https://oscova.ai">Sitio web</a> ·
  <a href="https://oscova.ai/docs/">Documentación (en inglés)</a>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/screenshots/oscova-avatar-and-chat-nightfall.webp" />
    <img src="assets/screenshots/oscova-avatar-and-chat-paper-lake.webp" alt="Un avatar de Oscova Avatar Engine junto al espacio de chat de Oscova" />
  </picture>
</p>

<p align="center">
  <a href="https://youtu.be/K1Q4p3Ner5M">Mira la presentación en YouTube (en inglés)</a>
</p>

Esta página es una traducción resumida del README en inglés. En caso de discrepancia, prevalece el [README en inglés](README.md).

## ¿Qué es Oscova Agents?

Oscova Agents es un sistema operativo privado para agentes de IA: las conversaciones, la memoria, las instrucciones y los ajustes de tus agentes se cifran con una Vault Password que solo tú tienes. El Egress Audit muestra cada llamada que sale de tu equipo. Oscova Agents funciona en tu propio hardware, en casa o en la oficina, con modelos locales a través de Ollama, entre otros. En Windows, la aplicación gratuita Oscova Avatar Engine le da a tu agente un avatar 3D realista que habla en tu pantalla.

Los agentes se ejecutan como servicios de larga duración. Siguen trabajando en tareas programadas mientras duermes, y puedes recibir sus respuestas en cualquier navegador de tu red. Cada persona de la casa o de la oficina accede con su propia cuenta y tiene sus agentes, tareas y conversaciones, con roles y control de herramientas por agente.

## Cifrado con tu Vault Password

Las conversaciones, las llamadas a herramientas, las ejecuciones de tareas y la memoria de cada agente se cifran en disco con tu Vault Password. Las definiciones de agentes y tareas, los ajustes y las claves de API guardadas también se cifran. La base de datos vectorial también se cifra. Las conversaciones Incognito nunca se escriben en disco.

## Qué sale de tu equipo

Los modelos locales son la opción por defecto: Ollama, LM Studio, LLamaSharp, Foundry Local o cualquier servidor de tu equipo o de tu red con una API compatible con la de OpenAI. Los proveedores en la nube solo se usan si tú los activas, y el Egress Audit muestra cada ocasión en que se enviaron datos fuera del equipo. **Fetch models** también puede descargar el catálogo público de models.dev. Esa solicitud no incluye cuentas, claves ni chats. Oscova no envía estadísticas de uso ni informes de fallos.

Compruébalo tú mismo: [Verifica que nada sale de tu equipo](https://oscova.ai/docs/articles/user-guide/settings-and-admin/verify-nothing-leaves.html) (en inglés) incluye los comandos de captura y los hosts que deberías ver.

## Instala Oscova en Windows, macOS o Linux

Oscova funciona en Windows, macOS y Linux y necesita el SDK de .NET, versión 10 o posterior. El instalador ofrece instalar .NET 10 cuando hace falta. La interfaz está disponible en español.

**Windows (PowerShell)**

```powershell
irm https://oscova.ai/install.ps1 | iex
```

**macOS y Linux**

```bash
curl -fsSL https://oscova.ai/install.sh | bash
```

O instala la CLI `oscova` directamente con .NET:

```bash
dotnet tool install --global Oscova.Agents.App
```

Después, inicia Oscova:

```bash
oscova start
```

Avatar Engine funciona actualmente en Windows. Instálalo con `oscova avatar install`.

Consulta la [documentación](https://oscova.ai/docs/) (en inglés) sobre la configuración, los agentes, las tareas, la privacidad y la administración. La lista completa de funciones, los plugins y los pasos de compilación están en el [README en inglés](README.md).

⭐ **Dale una estrella al repositorio de Oscova y activa las notificaciones con Watch** para no perderte nuevos avatares, plugins, cambios en el framework y actualizaciones.

Oscova Agents es de código abierto.
