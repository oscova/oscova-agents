# Compiled plugin settings

A plugin can supply an independent settings page or a compiled component in an existing host slot. An independent page owns its configuration, validation and storage. A model-provider panel edits the host's unsaved provider draft and uses its atomic encrypted save.

Oscova supplies navigation, authenticated capabilities, optional storage services, dialogs, and the installed theme.

## Register a component

1. Create a .NET 10 Razor class library with `Microsoft.AspNetCore.App` and a compile-only reference to the matching `Oscova.Agents` package.
2. Register the component through `AgentPluginBuilder.AddSettingsPanel(AgentSettingsContribution)`.
3. Choose a panel ID with one or more lowercase ASCII letters, digits or hyphens. It must be unique within your plugin. Other plugins can use the same ID.

| Destination | Association | Placement |
|---|---|---|
| `PluginSettingsSlots.Page` | `null` | An independent page within its declared host settings category |
| `PluginSettingsSlots.ExecutionEnvironment` | Your registered execution provider ID | The selected provider's region in Execution settings |
| `PluginSettingsSlots.SpeechRecognition` | Your admitted recognition provider type | The selected provider's controls in Speech settings |
| `PluginSettingsSlots.SpeechSynthesis` | Your admitted synthesis provider type | The selected provider's controls in Speech settings |
| `PluginSettingsSlots.ModelProvider` | Your admitted model provider type | Advanced options in the provider editor |

Independent pages require `PluginSettingsPage` metadata. Inline panels require an owned association and reject page metadata.

Use a concrete Blazor `IComponent` component with a public `[Parameter]` named `Context`. The factory result must be assignable to that parameter. You can supply a typed plugin-owned context.

```csharp
builder.AddSettingsPanel(new(
    "settings", PluginSettingsSlots.Page, null,
    typeof(EchoChannelSettingsComponent), context => context,
    PluginSettingsAccess.CurrentUser)
{
    Page = new("workspace", "Echo", "Plugin-owned settings.")
});
```

`PluginSettingsPage` includes optional title and description localization keys and an embedded SVG resource name. Existing `Help` and `RelatedHelp` declarations remain on the panel. Help-topic IDs share a plugin-wide namespace, so use distinct IDs for different help content across your pages.

Oscova supports these category identifiers. Other hosts decide which identifiers they support.

| Category ID | Current Oscova label |
|---|---|
| `workspace` | Preferences |
| `intelligence` | Agents & AI |
| `connections` | Accounts & Access |
| `channels` | Channels |
| `data` | Files & Backup |

Independent pages use `/settings/{categorySlug}/plugins/{pluginId}/{panelId}`, with plugin and panel identities encoded as URL segments. The registry resolves only admitted pages and their declared category. Labels can change independently of category identity. Built-in entries precede plugin pages, which are ordered by plugin ID and panel ID.

Unknown destinations or categories, duplicate identities, foreign associations, invalid component types and context mismatches produce diagnostics. Other valid contributions remain available. Channels explicitly register a settings page when they need one. A runtime-only channel receives no generated form.

## Use the authenticated context

`PluginSettingsContext` provides the plugin identity, optional inline target identity, and `AgentPluginContext`. It also supplies optional bound `Settings`, limited `Ui` operations, current access admission, and offline state.

Page routes and host operations check vault access, plugin activation, and current-user or operator access. Compiled plugins run trusted .NET code. These capabilities cannot isolate arbitrary plugin IO.

You choose where and how to persist your model. `AgentPluginContext.UserDataDirectory`, `UserSettingsDirectory` and `PrivateDataDirectory` supply contextual locations. `UserSettings` optionally exposes the same current-user plugin namespace to both the page and runtime. No serializer, filename, extension, storage root or encryption policy is mandatory for a plugin.

Use only ASCII letters, digits, and hyphens for local keys in the supplied `Settings` and `UserSettings` stores. Both bind the user and plugin namespace and recheck admission on reads and writes.

| Store or file | Access and storage |
| --- | --- |
| Current-user bound settings | Oscova encrypts them. |
| Operator-panel `Settings` | Uses shared installation storage and checks current operator authority. |
| Runtime `InstallationSettings` | Permits owning-plugin reads and rejects writes. |
| Docker configuration | Shared nonsecret Dockerfile configuration and generated build inputs stay in plaintext. |

`Services.Encryption` supplies optional current-user, plugin-bound encryption. Official per-user channel plugins choose encrypted YAML in the user settings folder. Their bot tokens continue in declared credential storage. Echo's independent page deliberately saves its own plaintext text file to demonstrate that using the supplied store is optional.

| UI operation | Result |
| --- | --- |
| `Ui.EditTextAsync(title, load, save, helpTopic)` | Opens the existing editor with your callbacks. |
| `Ui.ConfirmAsync(title, message)` | Requests confirmation. |
| `Ui.Notify(message, kind)` | Reports a semantic notification. |

You can call these operations without a private Host component or service-provider reference.

Retain a `RegisterOperation` registration for long device operations to receive authority-change cancellation. Release subscriptions and owned resources when your component closes. The renderer disposes disposable context values. Closing a page does not stop an independently running channel.

## Edit a model provider

Expose optional checkboxes through `IModelProvider.BooleanOptions`:

1. Return a `ModelProviderBooleanOption` with the option key and the label and help keys from your plugin's registered resources.
2. The editor writes `ModelProviderBooleanOption.EnabledValue` for a checked option and removes the key when cleared.
3. Call `IsEnabled(config)` when configuring the provider request. If your provider validates options, accept the declared Boolean keys alongside other options.

Describe each model you return from `IModelProvider.GetAvailableModelsAsync` so the editor can fill its settings:

| `ModelDescriptor` property | Effect in the editor |
| --- | --- |
| `SupportsThinking`, `SupportsImages`, `ContextWindowSize` | Fill the matching controls when the user chooses the model. Null leaves the control as it is. |
| `ReasoningEffortLevels` | Fills the **Reasoning effort** list. Use your provider's own level names. Null means unknown and offers only **Default**. An empty list means the model has no levels and hides the list. |

The chosen name arrives unchanged in `ModelProviderConfig.ReasoningEffort`, and null means **Default**. Send it only when `SupportsThinking` is true, and let `ChatOptions.Reasoning.Effort` on a single call take precedence.

If your provider is listed in the public models.dev catalog, return its entry name from `IModelProvider.ModelCatalogId`. The host then fills the properties you leave null, except in Offline mode and for local endpoints.

Register a `ModelProvider` panel with the owned provider's `Type` and `PluginSettingsAccess.CurrentUser`. Only the successfully admitted runtime contribution can supply that provider's panel. Shared consumers cannot edit the owner's options.

1. Call `PluginSettingsContext.GetModelProviderSettings()` for the current `PluginModelProviderSettingsContext`.
2. Edit `Draft.Options`, then await `ChangedAsync()` to refresh validation and estimates. Read `FieldErrors` for current validation messages.
3. Keep options in the draft without a separate storage write.

**Save** persists options with the owner's encrypted provider record. **Cancel** discards edits, **Duplicate** clones them, and changing provider type clears them.

Implement `IModelProviderConfiguration.ValidateConfiguration` for side-effect-free option validation and `ReleaseConfigurationAsync` to retire per-definition resources after the host drains executions. Do not initialize native models from rendering or validation. Import `Microsoft.AspNetCore.Components.Web` in Razor controls so event directives bind to their handlers. Localize labels and errors through the plugin's `UseResources<T>()` registration.

## Edit a speech provider

Register a panel for each speech capability your plugin supplies. Use the provider's `Type` as its association and `PluginSettingsAccess.CurrentUser` as its access scope. The host admits only panels whose associated runtime provider belongs to your plugin, separately for recognition and synthesis.

Call `PluginSettingsContext.GetSpeechSettings()` from the component to obtain the current `PluginSpeechSettingsContext`. It supplies the unsaved `Draft`, default model, saved credential choices without secret values, available voices, and voice readiness.

1. Update the draft's credential or model and call `ChangedAsync()` to refresh the page.
2. Use `SelectVoiceAsync(voiceId)` for voice changes.
3. Choose **Save speech settings** to commit the drafts through the host's user settings storage.

`ModelDownload` is available only for a selected, saved provider with local model assets. It exposes readiness, progress, Start, Cancel and a disposable status subscription. Recheck `RequireAccessAsync` before invoking download actions and dispose subscriptions when your component closes. The host retains download admission and lifecycle.

Keep provider-specific fields and `UseResources<T>()` localization in your plugin. The official OpenAI, ElevenLabs, and local speech plugins reuse linked plugin-side controls with their own compiled components and resources.

- Speech execution receives a resolved credential only for the current call. Declare a credential if the host does not supply the one your provider needs.
- Changes to the synthesis draft refresh voice discovery with the unsaved configuration. The host controls **Save**.

## Control an owned channel

Resolve `IPluginChannelControl` through `PluginSettingsContext.ResolveChannelAsync(channelId, cancellationToken)`. The channel must be declared by the same plugin. The capability exposes observed status, available agent choices, agent validation, Start, Stop, applying independently saved configuration and coordinated Save/application.

Resolve `IPluginAccountControl` through `PluginSettingsContext.ResolveAccountAsync(providerId, account, cancellationToken)` to sign one named account in and out. Your plugin must declare the OAuth provider.

| Operation | Effect |
| --- | --- |
| `GetStatusAsync` | Reports whether the provider's OAuth app is set up and the account is connected. |
| `SignIn` | Opens the provider's consent and returns to the current page. |
| `SignOutAsync` | Deletes only that account's token. |

The plugin reads the token separately with `ResolveAccessTokenAsync(providerId, account)`.

`SaveAsync(agentId, persist, cancellationToken)` validates the agent and runs your asynchronous persistence callback under the channel's lifecycle gate. The callback receives whether the channel is running and requires complete configuration. Combine this with your draft's startup intent when validating. The callback owns model validation, serialization and atomic persistence. It must not reenter channel-control operations while the gate is held.

| Channel event | Effect |
| --- | --- |
| Persistence fails | The old durable model and active connection remain. |
| Write succeeds | A running channel reloads its plugin snapshot before **Stop** and replacement. A stopped channel stays stopped. |
| Reload fails | The host reports saved-but-not-applied and keeps the old connection. |
| Restart fails | The host reports restart failure separately from save success. |
| **Start** | Loads fresh, validated configuration. |

Observed status and Stop do not read configuration. Keep those actions available independently of settings initialization so a corrupt file does not prevent shutdown. Save unsaved edits before enabling Start.

1. Call `SubscribeAsync(observer, cancellationToken)` for a disposable current-user subscription. Both admission and notification delivery recheck authority.
2. The observer receives complete immutable status. Enqueue a Blazor dispatcher update and return immediately. Avoid blocking or reentering channel controls.
3. Use the supplied payload without querying status again. Dispose the subscription and ignore pending dispatcher updates after navigation.

## Use the installed appearance

Use classes from the installed Host theme. The contract includes no stylesheet, script, asset bundle, or runtime class scanner.

- Register localization with `UseResources<T>()`.
- The Host resolves embedded SVG and Markdown help within its existing validation and resource limits.
- A missing optional icon uses the generic settings icon.

Run `samples/Oscova.Agents.PluginSettingsPreview` in the public `Oscova.Agents` repository for appearance checks in light and dark themes. Its sample runtime is separate from installed-host authorization, persistence and real external connectivity.

## Register execution behavior

Register device execution with `AddExecutionProvider(AgentExecutionContribution)`. Supply a stable nonempty ID, presentation metadata, explicit capabilities, and a runtime factory.

| Selection | Behavior |
| --- | --- |
| ID | Case-insensitive. `host` is reserved. |
| Null operator selection | Disables execution. The selection applies to every account. |
| Unavailable provider | Reports an error. The Host does not run a fallback command. |

Implement `CheckAvailabilityAsync(ExecutionAvailabilityRequest, CancellationToken)` to check prerequisites on the executing device. Selection and the authoritative **Save** both call it.

1. Use the effective network permission and sanitized environment from the request.
2. Return `ExecutionAvailabilityResult` with availability, actionable fallback text, and an optional plugin localization key.

A connected node checks locally before advertising readiness. Never probe in the provider constructor or install dependencies during a check.

`ExecutionEnvironmentDefinition` declares host-path use, offline support, node support and optional explicit Host-command support. The provider implements `IExecutionEnvironmentProvider`. Each session exposes the existing Microsoft `ShellExecutor`, script-path mapping, foreground recovery and backend background jobs. The Host retains command admission, approval, run ownership, public job IDs, byte limits and permission cancellation. Returning false from recovery requests session replacement.

`AddContainerLauncher(AgentContainerLaunchContribution)` supplies the single containerized stdio MCP launch role. Its launcher returns standard process values after readiness. MCP transport and process ownership remain with Oscova. Multiple admitted launchers make that role unavailable. There is no load-order selection or native fallback.

Oscova creates one runtime per active device catalog. Registration makes no process probes. A plugin can share that runtime through execution, container launch, and panel factories.

Set node support only for capabilities that work with device-local state. Nodes prepare the exact plugin package through the existing installer. Installation excludes operator Dockerfiles, credentials, and private runtime settings.

| Event | Preparation lifecycle |
| --- | --- |
| Configuration change | Oscova blocks new work. `IExecutionEnvironmentProvider.StopAsync()` cancels and awaits shared preparation. The provider must support reuse after re-enablement. |
| Ordinary run cancellation | May stop only that run's wait for shared preparation. |
| Provider deactivation | Stop preparation itself, including on connected nodes, before the settings change completes. |
| Node disconnects | Device-local preparation stops automatically. |
| Final disposal | The runtime's resources are released. |

Background handles complete `IExecutionBackgroundJob.Completion` when their command ends, without waiting for another tool call. The registry then releases permission and configuration ownership and retains at most 25 completed jobs. Backends release completed process resources while preserving their final status and buffered output.

## Related articles

- [Plugin Builder](references/developer-guide-plugins-plugin-builder.md)
- [Plugin Context](references/developer-guide-plugins-context.md)
- [Echo Plugin](references/developer-guide-examples-echo-plugin.md)
- [Execution settings](references/user-guide-settings-and-admin-execution.md)
