# Plugin context

Use `AgentPluginContext` to access Host capabilities from a plugin contribution factory. It supplies credential resolution, policy-guarded HTTP, logging, time-zone information, and tracked asset downloads. It also supplies the plugin deployment directory and Host-owned model storage root. The Host service provider stays private.

> **Note:**
> Toolset factories receive a user-scoped context. Model and speech provider factories receive a startup context with HTTP, logging, and tracked-download capabilities, but its credential resolver always returns `null`.

## Use the supplied capabilities

| Member | Capability |
|---|---|
| `ResolveAccessTokenAsync(providerId, account, cancellationToken)` | Resolves a usable token for an account declared by this plugin in the current user scope. Without `account` it is the user's personal account. A named account, 1 to 64 lowercase letters, digits or hyphens, is a separate sign-in of the same provider that the plugin chooses and names, such as a channel mailbox. Unsupported hosts return null. |
| `CredentialResolver` | Resolves only credential keys declared by this plugin's registered contributions in a user scope. Provider contexts expose no credential values. |
| `CreateHttpClient()` | Creates a Host-managed `HttpClient` subject to the current run policy. |
| `Services.CreateHttpMessageHandler()` | Creates a guarded HTTP handler for an SDK that builds its own client. |
| `Services.ToolOutputStore` | Saves a large tool result in the current run for later reading or searching. It returns no file when the host or run has no output store. Use `ToolOutput.LimitText` for bounded inline text. |
| `LoggerFactory` | Creates loggers that use the host logging pipeline. |
| `TimeProvider` and `UserTimeZone` | Supply current time and the user's selected time zone in a toolset context. |
| `PluginDirectory` | The read-only directory containing the current plugin's manifest and deployed files. |
| `ModelStorageDirectory` | The host-owned writable root under which providers can create their own model directory. |
| `EnsureDownloadAsync(...)` | Starts or joins a host-tracked asset download using the existing progress and cancellation services. |
| `UserDataDirectory` | The current user's data root, or null in a context without a user. |
| `UserSettings` | Optional current-user settings storage bound to the owning plugin, shared by runtime and settings components. |
| `UserSettingsDirectory` | The current user's settings directory, or null in a context without a user. |
| `InstallationSettings` | Optional owning-plugin installation settings. Runtime contexts allow reads and reject writes. |
| `PrivateDataDirectory` | Optional writable plugin directory on the execution device, separate from user storage. |
| `GetAllowedDirectories()` | Resolves the active invocation's authorized directories on its execution device. Read this during the tool call, not once during construction. |
| `Services.Encryption` | Optional-use text encryption for the current user and plugin. A custom host without this capability may throw `NotSupportedException` when it is requested. |

Register a factory in `IAgentPlugin.Configure` and pass only the capabilities the toolset needs:

```csharp
public void Configure(AgentPluginBuilder builder)
{
    builder.AddToolset(context => new NewsToolset(
        context.CredentialResolver,
        context.CreateHttpClient(),
        context.LoggerFactory.CreateLogger<NewsToolset>(),
        () => context.UserTimeZone));
}
```

Provider factories use the same context shape for host-managed HTTP and logging:

```csharp
builder.AddModelProvider(context => new ExampleModelProvider(
    context.CreateHttpClient(),
    context.LoggerFactory.CreateLogger<ExampleModelProvider>()));
```

Provider operations receive any selected plaintext API key through the existing `apiKey` parameter on the provider interface. Do not resolve user credentials in a provider factory.

Treat `PluginDirectory` as deployment content. Do not write models, settings, or caches beside plugin binaries. Create a provider-specific child directory under `ModelStorageDirectory` instead of inferring the host's application-data layout.

To download a missing asset:

1. Choose a fully qualified destination under `ModelStorageDirectory`. An invalid destination causes `ArgumentException` before the download starts.
2. Pass the stable operation ID, source URL, provider-owned destination, and cancellation token to `EnsureDownloadAsync(...)`. Oscova tracks progress and cancellation.

A direct call to `Services.EnsureDownloadAsync(...)` enforces the same destination requirements.

`UserTimeZone` resolves the current preference each time you read it. A long-lived toolset that formats user-facing timestamps should accept a `Func<TimeZoneInfo>` and invoke it when needed, as in the factory above. Capturing one `TimeZoneInfo` during construction would keep the old preference after the user changes it.

| Caller | HTTP transport |
| --- | --- |
| Plugin factory or handler | `CreateHttpClient()` enforces Host policy, including blocking public egress in a local-only task. |
| SDK that creates its own client | Use `Services.CreateHttpMessageHandler()` for the same guard. |
| Channel connection | Use its connection-owned vendor transport in `ChannelConnectionContext.Transport`. |

## Store private plugin data

Plugins own their file reads and writes. Use `UserDataDirectory` or `UserSettingsDirectory` when you want to store a file for the current user. Choose a distinct plugin-owned filename or subdirectory to avoid overwriting application files. These paths describe storage locations and do not restrict ordinary file IO.

1. Before saving private text, call `Services.Encryption.Encrypt(text)`.
2. After reading it back, call `Decrypt(ciphertext)`.

Both methods are synchronous and return a string. Oscova supplies the user and plugin identity. Your plugin neither receives a key nor passes a user ID.

The following method can be called from a user-scoped plugin contribution:

```csharp
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Oscova.Agents.Plugins;

public static async Task SavePrivateTextAsync(
    AgentPluginContext context, string text, CancellationToken cancellationToken = default)
{
    var root = context.UserDataDirectory
        ?? throw new InvalidOperationException("Plugin storage requires a user context.");
    var ciphertext = context.Services.Encryption.Encrypt(text);
    var directory = Path.Combine(root, "my-plugin");
    Directory.CreateDirectory(directory);
    await File.WriteAllTextAsync(Path.Combine(directory, "state.txt.enc"), ciphertext, cancellationToken)
        .ConfigureAwait(false);
}
```

Read the ciphertext using ordinary file IO, then pass that string to the same plugin's `Decrypt` method. Its purpose is a stable label bound to the plugin identity. Decryption requires the same user vault and plugin identity, including after a restart. Renaming the plugin ID changes that identity. Oscova keeps no ledger of encrypted output or plugin files.

| Encryption condition | Result |
| --- | --- |
| Unavailable user context | `InvalidOperationException` |
| Locked vault | `InvalidOperationException` identifying the Vault Password requirement |
| Damaged ciphertext or ciphertext from another user or plugin | `System.Security.Cryptography.CryptographicException` |

Decrypt returns plaintext or throws. It never returns null. A retained service checks the vault's lock state on each call.

Tool, task and channel contexts receive their user's paths and encryption identity. Startup model and speech provider contexts have null user paths, and attempting encryption or decryption there throws a user-context error.

The service is optional to use and does not encrypt arbitrary file writes automatically. It opens the plugin's own ciphertext, not the harness's settings files or another plugin's ciphertext. General encrypted-file readers use a different purpose and cannot open these plugin files. This capability does not sandbox trusted plugin code or restrict its ordinary file access.

## Follow contribution lifetimes

| Lifetime | Context and factories |
| --- | --- |
| Assembly load | The plugin entry point registers contribution factories once. |
| Startup | Oscova creates one provider context per loaded plugin and shares it among that plugin's provider factories. |
| User scope | Oscova creates one context per plugin for each user scope. The plugin's toolset factories share it. |

- Keep `AgentPluginContext` and toolset instances out of static state. Never share a context across users or plugins.
- Resolve credentials during the tool call to observe rotated or missing values.
- Keep factories quick. Avoid remote calls and background work.
- Retain only the supplied client, logger, resolver, or time-zone delegate the toolset needs.
- Implement `IAsyncDisposable` or `IDisposable` for resources a provider or toolset owns. Oscova releases it when its Host lifetime ends, or earlier if activation fails.

The context is a capability boundary, not a process or security boundary. Plugin code remains trusted in-process code and can use .NET APIs outside the context. Enabling a plugin therefore requires the same trust review described in [Plugin Manifest](references/developer-guide-plugins-manifest.md).

## Local diagnostic context

Implement `ILocalModelDiagnosticProvider` for a bounded, isolated model load and short inference. The child activates only the admitted installed provider with a sanitized, credential-free configuration.

| Diagnostic context | Access |
| --- | --- |
| Available | Paths, logging, and the clock |
| Unavailable | Network clients, downloads, OAuth, credentials, encryption, and user storage. Unsupported requests fail. |

Isolation contains native crashes. Trusted plugin code still runs without a sandbox.

Use `IModelHardwareProvider.GetHardwareProfile` for a side-effect-free placement description. Host inventory remains in the host, and estimates must not initialize a runtime. Configuration options persist facts chosen by the user, while detected hardware and diagnostic results remain transient.

## Resolve credentials safely

`IToolCredentialResolver` returns `null` for a missing credential or field. It also returns that value for a key outside the plugin's registered toolset and provider declarations. The resolver rejects undeclared keys before querying the store. Both overloads accept cancellation:

```csharp
Task<string?> ResolveAsync(
    string credentialKey,
    CancellationToken ct = default);

Task<string?> ResolveAsync(
    string credentialKey,
    string fieldName,
    CancellationToken ct = default);
```

Use the first overload for a single-field credential and the second for a named field. Never put resolved secret values in logs, exceptions, or tool results. Return a clear setup message when a required value is missing.

## Use a connected account

Declare the provider with `AddOAuthProvider`, then resolve a usable token at tool-call time:

```csharp
var token = await context.ResolveAccessTokenAsync("google", ct: cancellationToken)
    .ConfigureAwait(false);
```

The example uses Google Workspace. A Microsoft Graph tool requests its own `microsoft` provider ID through the same delegate.

- Oscova rejects another plugin's provider before reading credentials. It supplies only the current user's token. Callers cannot select a user or access a refresh token or shared app secret.
- A missing connection returns null. Cancellation and account-access failures propagate. The host enforces offline policy.
- Never log, return, or cache the token.

`ResolveAccessTokenAsync` delegates to the supplied `IAgentPluginServices`. A custom host implements that service and must enforce user and plugin ownership itself, returning null when account support is unavailable. Oscova's startup contexts return null for a provider owned by the plugin because no user token service is present. The application owns consent and refresh.

## Handle initialization failures

A toolset factory exception omits that contribution from the affected user's tool collection. Manifest loading is separate. Validate normal user setup, credentials, and remote availability when the tool runs, instead of throwing from the factory.

Use `LoggerFactory` for operational failures and include non-secret context such as the plugin, tool, credential key, or remote service. Pass the tool call's cancellation token to credential and network operations.

## Construct a context in tests

Tests and custom hosts can create a context directly. The constructor requires a credential resolver, guarded Host services, logger factory, time provider, and both fully qualified directory paths:

```csharp
var context = new AgentPluginContext(
    credentialResolver,
    pluginServices,
    loggerFactory,
    timeProvider,
    pluginDirectory,
    modelStorageDirectory);
```

The supplied `IAgentPluginServices` implementation must enforce account ownership and transport policy. There is no unguarded convenience constructor.

## Troubleshooting

| Symptom | Action |
| --- | --- |
| Credential always null | Check that a registered contribution declares the key directly. Verify the field name and resolve it at call time for the current user. |
| Requests blocked | Check the run's network policy and use `CreateHttpClient()` or `Services.CreateHttpMessageHandler()` for SDK transport. |
| Tool missing for one user | Check whether the factory throws while Oscova assembles that user's tool collection. |
| Times use the server zone | Use `context.UserTimeZone` in production toolsets. `TimeZoneInfo.Local` uses the server zone. |
| Tracked downloads unavailable | Use the full constructor in a custom host and supply its download operation. |

## Settings and execution contributions

| Contribution | Capabilities |
| --- | --- |
| Interactive settings factory | `PluginSettingsContext` provides authenticated, plugin-bound storage and UI operations. |
| Device runtime | Read-only `InstallationSettings` and writable `PrivateDataDirectory`. |

See [Compiled Plugin Settings](references/developer-guide-plugins-compiled-settings.md) for scope, authority, lifetime, and preview contracts.

## Related articles

- [Plugin Credentials](references/developer-guide-plugins-credentials.md)
- [Plugin Builder](references/developer-guide-plugins-plugin-builder.md)
- [Echo Plugin](references/developer-guide-examples-echo-plugin.md)
