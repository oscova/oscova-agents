# .NET plugin manifest

Every .NET plugin needs `oscova-plugin.json`. Oscova Agents uses it to identify the plugin, its assembly (the compiled DLL) and its `IAgentPlugin` entry class.

## Manifest fields

Put `oscova-plugin.json` in the plugin directory. The loader searches recursively for that filename under the configured plugin root.

```json
{
  "id": "example.hello",
  "name": "Example Hello Tools",
  "version": "1.0.0",
  "frameworkVersionRange": "[5.8.0,6.0.0)",
  "assembly": "Example.Hello.dll",
  "entryType": "Example.Hello.MyAgentPlugin"
}
```

| Field | Required | Value |
|---|---|---|
| `id` | Yes | Stable, nonblank ID without `:`. |
| `name` | Yes | Nonblank display name. |
| `version` | Yes | Your plugin's nonblank release version. |
| `assembly` | Yes | Path to an existing assembly inside the manifest directory, relative to that directory. Manual installations can use a subdirectory. |
| `entryType` | Yes | Fully qualified name of the class that implements `IAgentPlugin`. |
| `frameworkVersionRange` | Yes | Range of supported framework releases. |
| `supportedRuntimeIdentifiers` | No | List of supported platforms. |
| `hardwareRequirements` | No | Hardware requirements for each supported platform. |
| `dependencyAssets` | No | [Extra files to keep from restored dependencies](references/developer-guide-plugins-nuget-plugin-package.md) during NuGet installation. Defaults to an empty array. |

Remove leading and trailing whitespace from `id`, `assembly` and `entryType`.

## Choose a framework range

Choose the supported `Oscova.Agents` range independently of your plugin's own release version. Set the minimum to the first release with every API your plugin uses, even within a major version.

| Range | Supported versions |
|---|---|
| `[5.8.0,6.0.0)` | From 5.8.0 up to, but excluding, 6.0.0. Includes later stable minor and patch releases of major 5. |
| `[5.8.0]` | Exactly 5.8.0. |
| `[5.8.0,)` | Version 5.8.0 and later, including later majors. Use only if you support them all. |

In NuGet version ranges, `[` includes the lower bound and `)` excludes the upper bound. The example targets major 5. Development minor releases can break APIs, so limit the range to releases you support.

Manual installations read the range without contacting a registry. Loading or execution can still fail within your declared range.

## Platform and hardware requirements

Omit `supportedRuntimeIdentifiers` to accept four runtime identifiers (RIDs), `win-x64`, `linux-x64`, `osx-x64` and `osx-arm64`. To exclude Intel Macs, use `"supportedRuntimeIdentifiers": ["win-x64", "linux-x64", "osx-arm64"]`.

The catalog lists unsupported plugins but rejects installation with a platform message before restoring dependencies. Oscova omits them from startup choices and skips loading them with a diagnostic.

| Hardware field or tag | Meaning |
|---|---|
| `hardwareRequirements` | Map each supported RID to a `backend` of `cpu`, `cuda`, `metal` or `managed`. For CUDA you can add a positive `cudaMajor`. |
| `"hardwareRequirements": { "win-x64": { "backend": "cuda", "cudaMajor": 13 } }` | Declares CUDA 13 for Windows x64. |
| `oscova-hardware.<rid>.<backend>` | Official packaging derives this tag from each edition's manifest, for example `oscova-hardware.win-x64.cuda`. |
| `oscova-hardware.<rid>.cuda<major>` | Official packaging adds this tag when the manifest declares a CUDA major, for example `oscova-hardware.win-x64.cuda13`. |

Match the tags to the manifest so the catalog can show requirements without downloading native files. Never infer requirements from package names or descriptions.

Hardware declarations neither detect hardware nor guarantee admission or execution. If metadata is missing, unknown or conflicting, advice stays unknown and you can still choose to install.

## Inspect and load plugins

Use `AgentPluginLoader` to inspect manifests or run plugin code. If you embed the loader, your host must check framework compatibility.

| Loader call | Behavior |
|---|---|
| `AgentPluginLoader.InspectDirectory(pluginRoot)` | Checks required manifest values and assembly paths without loading code. Returns one `AgentPluginInspection` per manifest, with an `AgentPluginLoadDiagnostic` if inspection fails. |
| `LoadDirectory(pluginRoot)` | Tries to load every valid plugin it discovers. |
| `LoadDirectory(pluginRoot, enabledPluginIds)` | Tries to load only valid plugins in the supplied set. |

An empty or missing root gives an empty result. If a search fails, `InspectDirectory` returns a directory diagnostic without throwing.

1. The loader sorts manifest paths and compares IDs without regard to case. It keeps the first valid manifest for each ID and skips later duplicates.
2. Before loading enabled plugins, Oscova checks their ranges against its bundled framework. An invalid or nonmatching range disables the plugin with a correction in Plugins settings.
3. The loader finds `entryType` in the declared assembly, checks that it implements `IAgentPlugin`, calls its public parameterless constructor and invokes `Configure`.

## Diagnose a loading error

The loader records an error for each failed plugin and continues loading other valid plugins.

| Symptom | What to check |
|---|---|
| Plugin missing from discovery | Check the manifest filename and directory. |
| Assembly missing | Copy the DLL to the manifest-relative `assembly` path. |
| Entry type missing or incompatible | Check the namespace-qualified class name in the declared assembly and the entry type requirement. |
| Missing public parameterless constructor | Give the `IAgentPlugin` class a public constructor with no parameters. |
| Plugin fails during loading | Read the diagnostic for an assembly-load, constructor or `Configure` exception. |

## Review a plugin before enabling it

As an administrator, review the package source, publisher, project and license before installation. Explicitly enable the plugin for the next host restart.

> **Warning:**
> .NET plugins run as trusted code inside the Oscova process, without a plugin sandbox. Manifest and package checks cover structure, paths, required fields and load compatibility. They cannot verify a code signature, the publisher's identity or reputation, or the assembly's safety or intent.
