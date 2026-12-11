# Plugin credentials

Use `CredentialSlotAttribute` to publish a single-field API-key slot for a registered plugin toolset or provider. Toolsets resolve the current user's value through `IToolCredentialResolver`. Model and speech providers receive the resolved value through their provider interface.

> **Note:**
> A credential declaration describes what users can configure. It never contains the secret itself.

Speech providers can reuse a host-declared credential:

1. The host resolves the authenticated user's selected `SpeechProviderConfig.CredentialKey`.
2. The provider operation receives the resolved string as its nullable `apiKey` argument. Local providers accept and ignore the same argument.

The provider factory receives no user key.

The OpenAI speech plugin reuses the host's `openai` declaration. It neither calls `AddCredential` nor looks up the host key directly. Declaration-scoped resolver lookup and host-supplied provider arguments are separate paths.

Plugins run as trusted code in the host process. The receiving provider can access the resolved key. Keep it out of shared provider state, persistent storage, logs, and tool results.

## Declare a credential slot

Apply one `CredentialSlotAttribute` directly to a toolset, model provider, speech recognition provider, or speech synthesis provider class that the plugin registers:

```csharp
using System.ComponentModel;
using Oscova.Agents;
using Oscova.Agents.Credentials;

[CredentialSlot(
    Key = "example-api",
    Label = "Example API",
    Description = "API key used by the Example tools.",
    EnvVariable = "EXAMPLE_API_KEY")]
public sealed class ExampleToolset(
    IToolCredentialResolver credentialResolver) : IAgentToolset
{
    public const string CredentialKey = "example-api";

    [DisplayName("example_check_configuration")]
    [AgentTool]
    [Description("Checks whether the Example API credential is available.")]
    public async Task<string> CheckConfigurationAsync(
        CancellationToken cancellationToken = default)
    {
        var apiKey = await credentialResolver
            .ResolveAsync(CredentialKey, cancellationToken)
            .ConfigureAwait(false);

        return string.IsNullOrWhiteSpace(apiKey)
            ? "Example API is not configured. Add the Example API credential in Settings > Accounts & Access > Credentials."
            : "Example API is configured.";
    }
}
```

The declaration is discovered only when the plugin is enabled and the declaring type is registered. An attribute on an unrelated class is ignored.

The properties are:

| Property | What to supply |
| --- | --- |
| `Key` | A short, stable, lowercase lookup key specific to the service. |
| `Label` | The name shown in **Credentials**. |
| `Description` | One line of setup guidance. |
| `EnvVariable` | An optional environment-variable name to suggest to the user. |

`Key`, `Label`, and `Description` must contain non-whitespace text. An invalid slot is reported as a diagnostic without hiding other valid plugin slots.

Each attribute declaration creates one required, secret field named `apiKey` in the current user's credential scope. `CredentialSlotAttribute` does not support custom fields or multiple fields.

## Keys and duplicate declarations

Oscova trims and lowercases credential keys, then matches them within the declaring plugin's namespace. Contributions in one plugin can share a key. The same local key in another plugin or the Host refers to a separate stored value.

Do not rely on declaration scan order. The first valid declaration within one plugin supplies the label, description, and suggested environment variable for a shared local key.

Avoid accidental collisions. If several contributions share a credential, define the key once as a constant and use identical metadata on every declaration.

## Declare structured fields

Use `AgentPluginBuilder.AddCredential` for channels or other contributions with custom field names or multiple values.

1. Pass a `CredentialDeclaration` from `Oscova.Agents.Credentials` with a stable key, label, and scope.
2. Supply named `CredentialFieldDefinition` entries. For each field, specify whether it is required and whether it is secret. You can suggest an environment-variable name.

The declaration contains metadata only.

For example, the Discord plugin declares `discord-bot` with one required secret field named `botToken`. Its connection resolves that field through its user-scoped `AgentPluginContext`. The same declaration drives the existing credential editor, without adding plugin UI or storing secret values in channel settings.



## Declare a connected account

Use `AddOAuthProvider` with `OAuthProviderDefinition`. It registers both the account declaration and its `AppCredential`. Oscova supports one connected account per provider per user.

- Set a unique lowercase `Id` containing only ASCII letters, digits, or hyphens, plus a nonempty `DisplayName`. `Services` supplies the card subtitle and `Description` supplies setup guidance. Text is rendered as text.
- Set absolute HTTPS `AuthorizationEndpoint`, `TokenEndpoint`, and `UserInfoEndpoint` values without embedded credentials or fragments. Supply nonempty `Scopes` and a pure `ReadConnectedEmail` delegate. The delegate reads the provided `JsonElement` during the call and returns an email or null.
- Set `AppCredential.Key` to `oauth-provider:{id}`, a nonempty label, and `CredentialScope.System`. Supply exactly two required fields: `OAuthProviderDefinition.ClientIdField` as non-secret and `OAuthProviderDefinition.ClientSecretField` as secret.
- Optional `AuthorizationParameters` cannot override `client_id`, `client_secret`, `redirect_uri`, `response_type`, `scope`, or `state`.
- Duplicate or invalid declarations are rejected. The first persisted plugin owner of a provider ID keeps that identity across restarts and secret clearing. Another plugin cannot claim it.

The operator configures the shared client ID and secret. Each user connects through **Connected Accounts**. Oscova owns consent, encrypted tokens, expiry, refresh, and local disconnect. Plugins resolve only usable access tokens through [Plugin Context](references/developer-guide-plugins-context.md). The general credential resolver denies managed `oauth:` entries even if a plugin declares their keys.

| Plugin action | Stored credentials and connected-account tokens |
| --- | --- |
| Disable | Retains both. |
| Uninstall | Removes both for all users of that plugin. Other plugin and Host namespaces remain intact. |
| Refresh the same package | Keeps its namespace. |

This contract supports the existing authorization-code flow. It does not provide device-code flows, API-key account cards, multiple accounts, or cross-plugin account sharing.

## Resolve a toolset credential

Keep the resolver supplied through `AgentPluginContext` and resolve the credential when an operation runs:

```csharp
var apiKey = await credentialResolver
    .ResolveAsync(ExampleToolset.CredentialKey, cancellationToken)
    .ConfigureAwait(false);
```

For a declared plugin slot, the single-field overload is the normal choice. The named-field overload is equivalent when called with `"apiKey"`:

```csharp
var apiKey = await credentialResolver.ResolveAsync(
    CredentialKey,
    "apiKey",
    cancellationToken);
```

Use exact, case-sensitive field names. The resolver normalizes credential keys.

- A missing credential, field, stored value, referenced environment variable, or unlocked user key for a stored value returns `null`.
- Treat a locked credential as missing setup.
- Cancellation and unexpected storage failures can propagate to the caller.

## Receive a provider credential

| Stage | Credential access |
| --- | --- |
| Provider factory | Receives `AgentPluginContext` for HTTP and logging, without user credential values. |
| Model or speech configuration | Oscova resolves the selected credential for the current user. |
| Provider operation | Receives the plaintext in `string? apiKey` when it needs credentials. |

The attribute publishes the slot but does not automatically select it in a provider configuration. Treat a null or blank `apiKey` as missing setup and follow the failure contract of the corresponding `IModelProvider`, `ISpeechRecognitionProvider`, or `ISpeechSynthesisProvider` method.

## Storage and trust boundaries

Attribute-declared slots belong to the current user. Structured declarations can also request system scope for supported shared configuration.

| Secret source | Storage and availability |
| --- | --- |
| Stored secret | Oscova encrypts the value through the user's vault and never displays it again. After restart, the value stays unavailable until the user unlocks with their Vault Password. |
| Environment variable | The slot stores only the variable name. The resolver reads its value from the Oscova host process at call time, even while the vault is locked. |

Only the operator can reference the server's environment variables, including through shared system credentials. A regular user must store a personal credential value. An unauthorized environment lookup throws `UnauthorizedAccessException` instead of returning a secret or treating the variable as missing.

The resolver returns plaintext to the trusted plugin operation. Keep that value in the smallest possible scope:

- Do not store it in plugin files, settings, static fields, or long-lived caches.
- Do not include it in tool arguments, results, exceptions, URLs, or logs.
- Send it only to the intended service, preferably in an authorization header.
- Resolve it again on the next operation so user rotation takes effect.

The supported toolset resolver accepts only keys declared directly by that plugin through registered toolset/provider attributes or `AddCredential`. Requests for other keys return `null` without reading credential storage. This prevents accidental cross-plugin access through the framework context, but it is not hostile-code isolation. Plugins remain trusted in-process code, so administrators must install only plugins they trust.

Oscova applies redaction to known user secrets and secret-shaped tool arguments at execution boundaries, but redaction is defense in depth. It does not make logging or returning a secret safe.

## Failure guidance

| Failure | Action |
| --- | --- |
| Missing value | Name the slot and direct the user to **Settings > Accounts & Access > Credentials**. |
| Unset environment variable | Ask the user to verify the variable in the host process environment. |
| Unauthorized provider response | Explain that the configured credential is invalid or expired. Omit the response body. |
| Cancellation | Allow `OperationCanceledException` to propagate. |
| Remote or parse failure | Log the service and operation. Keep the credential value out of logs. |

## Related articles

- [Plugin Context](references/developer-guide-plugins-context.md)
- [Plugin Builder](references/developer-guide-plugins-plugin-builder.md)
- [Toolsets](references/developer-guide-toolsets-toolsets.md)
- [Credentials](references/user-guide-settings-and-admin-credentials.md)
