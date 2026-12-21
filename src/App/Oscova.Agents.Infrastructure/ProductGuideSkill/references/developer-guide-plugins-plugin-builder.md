# Plugin builder

Use `AgentPluginBuilder` inside `IAgentPlugin.Configure` to declare the toolset and provider factories an enabled plugin contributes to Oscova.

> **Note:**
> The builder records registrations. It does not create toolsets, start providers, resolve credentials, or call remote services while `Configure` runs.



## Supported registrations

Use `AgentPluginBuilder` to register runtime and display contributions.

| Method | Type requirement | What the builder stores |
| --- | --- | --- |
| `AddToolset<TToolset>(Func<AgentPluginContext, TToolset>, bool supportsNodeExecution = false)` | `TToolset` is a class implementing `IAgentToolset` | The toolset type, factory and optional node support |
| `AddModelProvider<TProvider>(Func<AgentPluginContext, TProvider>)` | `TProvider` is a class implementing `IModelProvider` | The provider type and factory |
| `AddSpeechRecognitionProvider<TProvider>(Func<AgentPluginContext, TProvider>)` | `TProvider` is a class implementing `ISpeechRecognitionProvider` | The provider type and factory |
| `AddSpeechSynthesisProvider<TProvider>(Func<AgentPluginContext, TProvider>)` | `TProvider` is a class implementing `ISpeechSynthesisProvider` | The provider type and factory |
| `AddChannel(IAgentChannel)` | The channel implements `IAgentChannel` | Channel metadata, validation, and a connection factory |
| `AddOAuthProvider(definition)` | `OAuthProviderDefinition` | Account metadata, endpoints, scopes, identity reader, and its app credential |
| `AddCredential(declaration)` | `CredentialDeclaration` | A structured credential slot |
| `AddAgentTemplate(definition)` | `AgentTemplateDefinition` | Content, requested tools and an optional picture hint |
| `AddInstruction(key, label, defaultInstruction)` | A unique lowercase key, label and default Markdown | An instruction default data contribution |
| `AddTask(key, definitionFactory)` and its single-handler overloads | A unique safe task key and a definition factory | Task defaults with at most one execution handler factory |
| `AddTemplateFunction(name, description, example, requiredTools, factory)` | A unique `lower_snake_case` name and a factory that returns the function | A function for prompt templates and task run conditions |
| `UseResources<TResource>()` | A resource marker in the plugin assembly | The plugin's display-string family |
| `AddSettingsPanel(contribution)` | `AgentSettingsContribution` | A compiled component for an independent settings page or an owned inline slot |
| `AddExecutionProvider(contribution)` | `AgentExecutionContribution` | Device execution metadata and a runtime factory |
| `AddContainerLauncher(contribution)` | `AgentContainerLaunchContribution` | A factory for the containerized MCP process-launch role |

Each method returns the same builder. You can chain registrations:

```csharp
using System.ComponentModel;
using Oscova.Agents;
using Oscova.Agents.Plugins;

public sealed class ExampleAgentPlugin : IAgentPlugin
{
    public void Configure(AgentPluginBuilder builder)
    {
        builder.AddToolset(_ => new ExampleToolset());
    }
}

public sealed class ExampleToolset : IAgentToolset
{
    [AgentTool]
    [DisplayName("example_echo")]
    [Description("Returns the supplied text unchanged.")]
    public static string Echo(string text)
    {
        return text;
    }
}
```

For a plugin that implements a provider interface, chain `AddModelProvider`, `AddSpeechRecognitionProvider`, or `AddSpeechSynthesisProvider` after `AddToolset`.

- Use the declaration methods for channels, accounts, and credentials. Google Workspace and Microsoft Graph each register their account declaration and vendor toolsets this way.
- Register settings pages through the compiled component contract.
- The builder has no registration for middleware, background services, HTTP routes, or arbitrary host services.

## Toolset lifecycle and naming

Pass a non-null factory to `AddToolset`. Oscova calls it once per user scope with that user's `AgentPluginContext`. The factory must return a non-null toolset. Multiple runs can share it, so keep run-specific state inside each method call.

For node execution:

1. Set `supportsNodeExecution: true` only if the toolset can execute on a project device without server services or credentials.
2. Call `context.GetAllowedDirectories()` during each invocation. Enforce those directories with the framework's file-access helpers. Never cache invocation directories in the factory.
3. Enable the plugin to make compatible toolsets eligible for automatic deployment.

> **Caution:**
> Declaring node support does not sandbox native plugin code.

Return a new toolset when it depends on credentials, HTTP clients, logging, or the user's time zone. Do not cache the context, resolver, or toolset in static state. Treat clients returned by `CreateHttpClient` as host-managed and do not dispose them from the toolset.

Plugin tool methods use the same reflection contract as built-in toolsets:

| Tool metadata | Reflection behavior |
| --- | --- |
| `[AgentTool]` | Only marked public methods become tools. Helpers and accessors stay private to the toolset. |
| `[DisplayName]` | Supplies the base tool name. The default is the method name. |
| `[Description]`, `[ToolPolicy]`, `[ToolNetworkScope]` | Supply optional metadata. |
| Approval | Defaults to `ToolApprovalMode.Default`. |
| Network scope | Defaults to `NetworkScope.None`. |

Oscova builds the qualified wire name from the plugin manifest ID, toolset owner, and tool name, in that order. It normalizes each segment. The owner is the nonblank class-level `[DisplayName]`, or the class name with a trailing `Toolset` removed.

For example, plugin `acme.search`, class `ExampleToolset` without a class display name, and method display name `search_records` produce `acme_search__example__search_records`. Use `ToolNaming.GetToolsetOwner` to derive the owner in code.

## Provider lifecycle

The three provider methods register factories. Oscova calls them at startup and shares the resulting providers across users.

- Factories in one plugin receive the same `AgentPluginContext`. Each plugin gets a different context.
- Use `CreateHttpClient` and `LoggerFactory` for supported host capabilities. The provider context excludes user credential values.

Keep contributed providers stateless and thread-safe. Runtime calls receive provider configuration, the selected plaintext API key, and cancellation through the corresponding public provider interface.

Implement `IModelDownloadProvider` when the provider SDK manages model acquisition. Oscova then shows **Download model** beside the typed Model ID. Catalog fetching works independently.

| Download operation | Provider or dialog behavior |
| --- | --- |
| `DownloadModelAsync` | Receives a `ModelProviderConfig` snapshot, optional `IProgress<ModelDownloadProgress>`, and cancellation. Use the snapshot's endpoint and model ID. |
| Progress | Report `Percent` for the current transfer or leave it null for indeterminate progress. Optionally supply `Status` text. The dialog displays progress. |
| Completion | Complete the task only after acquisition succeeds. Preserve useful provider exceptions so the dialog can return errors to the calling screen. |
| Cancellation | **Cancel** and the dialog header's close action cancel the operation token. |
| Storage | The provider manages model storage. |

Return `true` from `IModelProvider.DefaultIsLocalEndpoint` only when the provider is local by design. A saved endpoint-scope choice still takes precedence.

A successfully activated provider can implement `IAsyncDisposable` or `IDisposable`. Oscova disposes owned providers during host shutdown and releases rejected providers during activation. Plugins still cannot register background services or arbitrary shutdown callbacks.

Choose a stable, unique `Type` for each model, recognition, or synthesis provider. A built-in speech provider takes precedence over a plugin with the same `Type`. Among speech plugins, Oscova keeps the first registration for a `Type` and warns the operator about each dropped implementation by name.

### Speech routing

`SpeechRecognitionRouter` and `SpeechSynthesisRouter` select the registered provider whose `Type` exactly matches the supplied `SpeechProviderConfig`.

1. The host selects the configuration and supplies the resolved API key, offline requirement, download URL, and session input for the operation.
2. If the operation requires offline access, the router rejects non-local endpoints before calling the provider.

`SpeechProviderKeys` is a non-exhaustive set of well-known identifiers, not an allowlist. Choose a stable, unique type for your plugin provider and register it through the builder. It routes without adding a framework constant.

| Speech metadata | Where to supply it |
| --- | --- |
| `DefaultModel` | Both speech provider interfaces expose a nullable default model. |
| `DefaultVoiceId` | Synthesis also exposes a nullable default voice. |

Return your runtime fallback values so hosts can seed configuration and display defaults. Return `null` when there is no default. Existing implementations must implement these getters when you rebuild against this framework contract.

## Channel registration and lifecycle

A channel plugin implements `IAgentChannel` and declares its runtime title, optional display keys, embedded icon and help, required credential keys and notification support. Settings pages are separate compiled component contributions. See [Compiled plugin settings](references/developer-guide-plugins-compiled-settings.md) for page registration and lifecycle controls.

```csharp
builder.UseResources<PluginText>()
    .AddCredential(DiscordChannel.Credential)
    .AddChannel(new DiscordChannel());
```

Registration makes no network calls. In `ReadConfigurationAsync(context, requireComplete, cancellationToken)`:

1. Read and validate your plugin's saved model. Startup inspection permits incomplete settings for disabled channels. Require complete settings if the snapshot enables startup. Actual Start requires complete configuration.
2. Return an immutable `ChannelRuntimeConfiguration` with startup intent, optional agent ID and a connection factory. Capture one consistent private configuration snapshot in the factory.

The host uses these values without locating or parsing your files.

The factory receives `ChannelConnectionContext` with an `IChannelEventSink` and a connection-owned HTTP transport. The captured model stays private to the plugin.

| Connection responsibility | Implementation |
| --- | --- |
| Lifecycle and delivery | Implement `StartAsync`, `StopAsync`, `SendNotificationAsync`, `SendFileAsync`, and `DisposeAsync` on `IChannelConnection`. |
| File uploads | `SendFileAsync` uploads one file to the configured recipient. It receives a file name and a seekable stream of known length, positioned at its start. The host owns the stream until the call completes. The plugin may dispose it. |
| Errors | Throw with a message the agent can act on, such as a missing permission. Keep tokens out of the message. |
| Cleanup | Honor cancellation. Release SDK resources and event subscriptions on disposal. |
| Credentials | `AddCredential` adds declared credentials to the allowlist. Keep official bot tokens in the declared credential store. |

1. Normalize incoming messages as `ChannelMessage` values with sender identity and `IsBot`. Authorize the sender before calling the Host sink.
2. Supply attachment metadata with lazy, cancellable stream openers. Never supply application filesystem paths.
3. Set the optional `SendFileAsync` callback if the service supports file uploads to the same conversation. Use the same stream contract. Without the callback, a file reply asks the agent to name a channel.

The sink returns after admission. The SDK can deliver later replies while an agent turn waits. The application manages the admitted turn's typing lease and enforces agent, approval, and attachment policies.

Register the plugin's display resources:

1. Register a marker with `UseResources<TResource>()`. Keep it in the plugin's root namespace and place the `PluginText.resx` family under `Resources`.
2. Set `<EmbeddedResourceUseDependentUponConvention>false</EmbeddedResourceUseDependentUponConvention>` when the marker source sits beside the resource files. This includes `Resources` in the embedded name.
3. Declare channel help and SVG icons as embedded resources.

The Host resolves strings for the current user and falls back to the plugin's neutral text. It reads only active declarations, renders Markdown with its safe help renderer, and uses SVG silhouettes that inherit the current theme color.

| Save or activation event | Result |
| --- | --- |
| Successful save | The host persists configuration first, then restarts an existing connection. A stopped channel stays stopped. |
| Persistence failure | The host skips the restart. |
| Restart failure | Saved values remain intact. |
| Plugin enablement or removal | The change takes effect after restart. |

## Account registration

Call `AddOAuthProvider` with an `OAuthProviderDefinition` to publish an account provider and its app credential together. Register the credential only through this call.

Supply display text, HTTPS endpoints, scopes, optional authorization parameters, and a pure `ReadConnectedEmail` JSON reader. Registration must perform no network or credential work.

The Google Workspace plugin uses this registration alongside its three toolset factories. Oscova renders account cards and the operator credential editor from the declaration. The application handles consent, encrypted storage, refresh, and user isolation. Account declarations supply text and fields. Separate settings contributions can supply compiled UI components. See [Plugin Credentials](references/developer-guide-plugins-credentials.md) for the supported fields and validation contract.

## Ordering and duplicates

A new builder starts with empty collections. It appends valid registrations in call order and exposes them through read-only lists:

- `Toolsets`
- `ModelProviders`
- `SpeechRecognitionProviders`
- `SpeechSynthesisProviders`
- `Channels`
- `OAuthProviders`
- `Credentials`
- `AgentTemplates`
- `Tasks`
- `Instructions`
- `TemplateFunctions`
- `SettingsPanels`
- `ExecutionProviders`
- `ContainerLaunchers`

Register each contribution once. Task keys, channel IDs and template function names must be unique. A function name that a built-in or an earlier plugin already registered is rejected with a load diagnostic.

- Invalid declarations produce diagnostics. Valid declarations before and after them remain available.
- Repeated toolsets can produce duplicate qualified tool names. Oscova rejects duplicates and keeps the earlier tool.
- The Host retains the first accepted provider type and disposes rejected provider instances.

## Failure behavior

| Failure | Outcome |
| --- | --- |
| Invalid individual declaration | Oscova records a load diagnostic and continues with later registrations. |
| Null toolset from a factory | Tool publication fails because the factory cannot supply a valid toolset. |
| `Configure` throws | Oscova skips the plugin and records a load diagnostic. |
| Toolset factory throws for one user scope | Oscova skips that contribution for the user and logs the failure. |
| Provider factory throws or returns null | Oscova skips the provider and logs the failure. |
| Factory or provider construction throws | Oscova isolates the failure and tries later contributions. |
| Invalid reflected metadata or duplicate qualified tool names | Tool publication fails. These errors occur outside user setup. |

Keep expected setup failures, such as a missing credential or unavailable remote service, inside the tool or provider operation. Return actionable guidance for user-correctable failures and honor the supplied cancellation token.

The builder has no arbitrary background-service registration. A channel connection owns only its transport resources through `IAsyncDisposable`. Do not start resources during `Configure`.

## Settings and execution contributions

These contributions use the same loaded plugin catalog:

| Registration | Contribution |
| --- | --- |
| `AddSettingsPanel(AgentSettingsContribution)` | An independent settings page or an owned execution, speech recognition, or speech synthesis panel. Channel plugins declare independent pages. |
| `AddExecutionProvider(AgentExecutionContribution)` | Device execution metadata and a runtime factory. |
| `AddContainerLauncher(AgentContainerLaunchContribution)` | The containerized MCP process role. |

See [Compiled Plugin Settings](references/developer-guide-plugins-compiled-settings.md).

## Related articles

- [IAgentPlugin](references/developer-guide-plugins-iagent-plugin.md)
- [Plugin Context](references/developer-guide-plugins-context.md)
- [Plugin Credentials](references/developer-guide-plugins-credentials.md)
- [Toolsets](references/developer-guide-toolsets-toolsets.md)

## Instruction defaults

Use `AddInstruction("browser-use", "Browser Instruction", defaultMarkdown)` to declare a default instruction. The Browser plugin supplies its existing instruction topic this way.

| Declaration | Requirement or behavior |
| --- | --- |
| Key | Use lowercase ASCII letters, digits, and hyphens. Keys must be unique within the plugin. |
| Label and default text | Supply nonempty values for both. |
| Loaded instructions | Read contributions through `LoadedAgentPlugin.Instructions`. During user-scope composition, the Host qualifies each key with the plugin ID and binds the current defaults. |

This declaration supplies data. The Host owns user modes, encrypted files, editing, and consumption. `AddAgentTemplate` and `AddTask` remain the creation paths for starter agents and provisioned tasks. Installed starter agents retain their last supplied default when a plugin disappears. Available template updates refresh that default while preserving the user's mode, custom text, and other settings.

## Template functions

Use `AddTemplateFunction` to add a function that prompt templates and [task run conditions](references/user-guide-automation-task-run-conditions.md) can call. Oscova lists it in the task editor and in the agent's `template__list` lookup, so no documentation or UI edit is needed.

```csharp
builder.AddTemplateFunction(
    "is_weekend",
    "True on Saturday and Sunday in the server's local time.",
    "is_weekend()",
    [],
    _ => new Func<bool>(() => DateTime.Now.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday));
```

| Input | Requirement or behavior |
| --- | --- |
| Name | Use `lower_snake_case`. Start with `has_` for presence, `is_` for state or `uses_` for behavior when the function returns true or false. |
| Description and example | Supply both. The example is the expression the editor inserts, so it must run as written. |
| Required tools | The qualified tool names an agent or task must already have. Without them the function is neither offered nor callable. |
| Factory | Called once for each user with the plugin context. Return a delegate. Its parameter names and return type become the signature Oscova shows. |

A function that returns `bool` or `Task<bool>` is usable in a run condition. Any registered function is usable in a prompt template through `{{ ... }}`. A condition passes literal arguments, a flat object of text values (received as `IDictionary<string, object>`) or a registered value such as `task_since`.

Check folder access inside the function and throw when the caller may not read a location. A thrown error fails the task run. Returning `false` for an unreadable location would let a negated check pass. Keep network calls out of functions used in prompts, because [context providers](references/developer-guide-runtime-context-providers.md) render prompts on every turn.

## Task contributions

Use `AddTask` to supply initial task settings and, when needed, one execution handler factory. The host owns scheduling, user edits and run history. Your definition factory returns a fresh `AgentTaskDefinition` for each user. The host assigns its user, agent, identity and creation time.

```csharp
builder.AddTask(
    "daily-check",
    context => new AgentTaskDefinition
    {
        Name = "Daily check",
        Instruction = "Review the day's notes and report anything needing attention.",
        Schedule = new TaskSchedule
        {
            Kind = TaskScheduleKind.Cron,
            CronExpression = "0 9 * * *",
            TimeZoneId = context.UserTimeZone.Id
        }
    });
```

Use a unique plugin key containing lowercase ASCII letters, digits, or hyphens. Registration sets the saved task's permanent identity.

> **Warning:**
> Renaming a key in a later release leaves tasks seeded under the old key without their plugin.

A release can add, change, or remove a handler. Existing tasks pick up that change after restart.

| Overload or setting | Use |
| --- | --- |
| Defaults only | Supply task defaults without a handler. |
| `deterministicHandlerFactory` | Supply an `IDeterministicTaskHandler`. |
| `agentHandlerFactory` | Supply an `IAgentTaskHandler`. |
| `usesTaskInstruction` | Required for either handler overload. Set `true` when execution uses the selected instruction. With `false`, task tools explain why instruction edits are unavailable. |

The factory receives the user's `AgentPluginContext` under the task's privacy policy and creates a fresh handler per run. The Host disposes handlers that implement `IAsyncDisposable` or `IDisposable`.

| Task event | Effect |
| --- | --- |
| User provisioning | The host seeds defaults only for missing tasks. It preserves existing settings. |
| Plugin disabled | After restart, tasks and history remain. Tasks record **Skipped** with a reason in every instruction mode until the plugin returns. |
| Seeded task deleted | Deletion removes the saved instance. A later provisioning pass may recreate it while the plugin is active. |

Either handler can throw `AgentTaskSkippedException` from `Oscova.Agents.Tasks` to report an expected skip. Supply a localization key and a fallback reason. Its optional `priority` defaults to `NotificationPriority.Normal` from `Oscova.Agents.Notifications`. Select `Low` for a particular skip that should reach the inbox without an arrival toast:

```csharp
using Oscova.Agents.Notifications;
using Oscova.Agents.Tasks;

throw new AgentTaskSkippedException(
    "DailyCheck.SetupRequired",
    "Configure the daily check before running this task.",
    NotificationPriority.Low);
```

The run records **Skipped** and its reason. Oscova retains the existing task/run-linked **Needs attention** notification at either priority. Low affects the arrival toast, while sounds and muting follow the user's settings. Exceptions representing actual failures keep the ordinary error notification. Lower priority at the specific prerequisite check rather than applying it to every exception.
