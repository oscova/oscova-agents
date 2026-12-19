# Build your first plugin

Oscova discovers plugin manifests for administration. At startup it loads only valid plugins an administrator explicitly enabled, as trusted in-process .NET contributions.

> **Note:**
> In-process means the plugin code runs inside the Oscova application process. It is not sandboxed, so install only plugins you trust.



## Prerequisites

Before you start, check that you have:

- The .NET 10 SDK.
- A reproducible `Oscova.Agents` package reference and a declared supported framework range.
- Administrator access to enable the installed plugin.

## Create the project

Create a .NET 10 class library. This project configuration supports local development and excludes Oscova's framework assembly from the plugin package:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <EnableDynamicLoading>true</EnableDynamicLoading>
    <IsPackable>true</IsPackable>
    <PackageId>Example.Hello</PackageId>
    <Version>1.0.0</Version>
    <PackageType>OscovaPlugin</PackageType>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Oscova.Agents" Version="5.7.0"
                      ExcludeAssets="runtime" PrivateAssets="all" />
  </ItemGroup>

  <ItemGroup>
    <None Include="oscova-plugin.json" Pack="true" PackagePath="\">
      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
      <CopyToPublishDirectory>PreserveNewest</CopyToPublishDirectory>
    </None>
  </ItemGroup>
</Project>
```

The app and the framework have separate version numbers. For example, Oscova 4.0.0 includes framework 5.7.0. To find yours, run `oscova version` while Oscova is running and read the **Framework** row.

Set the package version above to the framework package you build against. A plugin compiled against an incompatible framework contract may fail to load.

## Implement the entry point

Every plugin entry type implements `IAgentPlugin`. The entry point must have a public parameterless constructor because the loader creates it with `Activator.CreateInstance`.

```csharp
using System.ComponentModel;
using Oscova.Agents;
using Oscova.Agents.Plugins;

namespace Example.Hello;

public sealed class MyAgentPlugin : IAgentPlugin
{
    public void Configure(AgentPluginBuilder builder)
    {
        builder.AddToolset(context => new MyToolset(() => context.UserTimeZone));
    }
}

public sealed class MyToolset(Func<TimeZoneInfo> userTimeZoneResolver) : IAgentToolset
{
    [DisplayName("say_hello")]
    [AgentTool]
    [Description("Returns a friendly greeting with the user's local time.")]
    public string SayHello(string name)
    {
        var localTime = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, userTimeZoneResolver());
        return $"Hello, {name}. Your local time is {localTime:t}.";
    }
}
```

At startup, register the `AddToolset` factory. Oscova invokes it later for each user scope.

- Use its `AgentPluginContext` for credentials, guarded HTTP clients, logging, and the user's time zone.
- Mark public tool methods with `[AgentTool]`. Only marked methods are exposed.
- Do not reach into the host dependency-injection container.

Keep `Configure` and the toolset factory cheap and synchronous. Neither API accepts a cancellation token. Do not block on asynchronous work, call remote services, read credentials, or start background work while the plugin is loading. Tool methods can perform cancellable asynchronous work when the tool contract requires it.

`AgentPluginBuilder` also supports `AddModelProvider`, `AddSpeechRecognitionProvider`, and `AddSpeechSynthesisProvider`. Start with one toolset. Add provider contributions only when the plugin implements the corresponding public provider interface.

## Add the manifest

Add `oscova-plugin.json` to the project root. The project file above copies it beside the built assembly and places it at the package root.

```json
{
  "id": "example.hello",
  "name": "Example Hello Tools",
  "version": "1.0.0",
  "frameworkVersionRange": "[5.7.0,6.0.0)",
  "assembly": "Example.Hello.dll",
  "entryType": "Example.Hello.MyAgentPlugin"
}
```

| Manifest value | Requirement |
| --- | --- |
| Assembly path | Relative to the manifest directory and contained within it. |
| `entryType` | Fully qualified name of the public class that implements `IAgentPlugin`. |

Follow [Plugin Manifest](references/developer-guide-plugins-nuget-plugin-package.md) to publish the same supported range as the package's `Oscova.Agents` dependency. The exact compile reference above is separate from that supported range. The example major-5 range applies only if you support all those releases. Development releases can break APIs in minor versions, so narrow your range to the releases you have verified.

## Build and install locally

Build the plugin:

```console
dotnet build -c Release
```

| Installation | Plugin discovery directory |
| --- | --- |
| CLI-managed | `.oscova/app_data/plugins` under the user profile. |
| Host started directly from a development or published application | Package-relative `app_data/plugins` by default. |
| Either, with `OSCOVA_APP_DATA_DIR` set | The `plugins` directory beneath the explicit root. |

```text
<effective-app-data>/
  plugins/
    example.hello/
      oscova-plugin.json
      Example.Hello.dll
      other-plugin-dependencies.dll
```

Copy the manifest, plugin assembly, dependency metadata, and plugin-private dependencies from the build output. Keep dependency files at the paths described by the generated dependency metadata.

1. After copying the files, open **Settings** > **Agents & AI** > **Plugins** as an administrator.
2. Review the manifest details and turn on **Load On Next Restart**.
3. Save the change and restart the host.

Plugin files are discovered before they are enabled. A newly installed third-party plugin remains inactive until an administrator saves the activation choice and restarts. Official components provisioned by Oscova during startup are enabled automatically after a successful first installation.

## Understand the activation boundary

At startup, Oscova:

1. Validates the discovered manifests and filters them against the saved activation list.
2. Loads each enabled assembly, creates its `IAgentPlugin` entry point, and calls `Configure`.
3. Keeps successful contributions loaded for the life of the host process.

Installing files, enabling or disabling a plugin, or replacing its assembly does not change the running process. Save the activation choice and restart the host. Oscova does not hot-unload or hot-reload plugins. Online updates to an installed plugin are staged for the next startup and preserve the saved activation choice.

## Package for online install

If you publish through the online plugin browser, package the plugin as a NuGet package with package type `OscovaPlugin`. The installer expects `oscova-plugin.json` at the package root and the declared assembly as a selected `net10.0` runtime asset. Ordinary `PackageReference` dependencies such as `Humanizer.Core` stay in the NuGet dependency graph.

The installer selects the latest compatible stable version from NuGet.org and writes the loadable component into one plugin directory.

| Package input | Installer behavior |
| --- | --- |
| Managed, native, and resource dependencies | Restores dependencies for the current supported RID. |
| Ordinary dependency files under `content/**` | Copies files into that dependency's package directory. |
| Root-package content, `contentFiles/**`, analyzers, build assets, tools, and scripts | Ignores these inputs. Package build targets never execute. |
| Dependency on another Oscova plugin | Unsupported. |
| Requested plugin package | Must be 25 MB or smaller. |

For this example, add `Example.Hello.nuspec` beside the project. The private compile reference does not export a framework dependency, so this package manifest declares the supported range:

```xml
<?xml version="1.0"?>
<package>
  <metadata>
    <id>Example.Hello</id>
    <version>1.0.0</version>
    <authors>Example developer</authors>
    <description>Example greeting tools for Oscova.</description>
    <packageTypes><packageType name="OscovaPlugin" /></packageTypes>
    <dependencies>
      <group targetFramework="net10.0">
        <dependency id="Oscova.Agents" version="$frameworkVersionRange$" />
      </group>
    </dependencies>
  </metadata>
  <files>
    <file src="oscova-plugin.json" target="" />
    <file src="bin/Release/net10.0/Example.Hello.dll" target="lib/net10.0" />
  </files>
</package>
```

Build and pack from PowerShell. Read the range from the JSON manifest so both declarations use one value. Escaping its comma prevents MSBuild from splitting the property argument:

```powershell
dotnet build -c Release
$range = (Get-Content oscova-plugin.json -Raw | ConvertFrom-Json).frameworkVersionRange
$escapedRange = $range.Replace(',', '%2C')
dotnet pack -c Release --no-build -p:NuspecFile=Example.Hello.nuspec "-p:NuspecProperties=frameworkVersionRange=$escapedRange"
```

If your plugin adds ordinary package dependencies, include them in the same dependency group. Inspect the built package before publishing and confirm its framework dependency matches `frameworkVersionRange`.

See [Plugin Settings](references/user-guide-settings-and-admin-plugins.md) for the complete package shape and administration workflow.

## Validate the plugin

Check the plugin before distribution:

1. Verify the manifest's presence and match `assembly` and `entryType` to the build output.
2. Check that the public entry type implements `IAgentPlugin` and has a public parameterless constructor.
3. Place all plugin-private dependencies in a clean test plugin root.
4. Confirm the plugin appears as valid in administration before enabling it.
5. Check that it becomes active only after you save **Load On Next Restart** and restart.
6. Confirm the reflected tools use the qualified names you intend to expose to agents.

## Troubleshooting

**The plugin is installed but inactive**

Installation only makes the plugin discoverable. Enable **Load On Next Restart**, save, and restart the host.

**The manifest is invalid**

Check that every required value is present, the assembly path is relative and contained within the plugin folder, and the named assembly exists. Duplicate plugin IDs are compared without regard to case. Only one can be loaded.

**The plugin fails to load**

Read the administration diagnostic, then check:

- `entryType` names a public `IAgentPlugin` implementation with a public parameterless constructor.
- The installation contains all required plugin-private dependencies.
- `frameworkVersionRange` includes the Host framework version.

If the constructor or `Configure` throws, Oscova skips that plugin and continues loading other valid plugins.

**The plugin is active but its toolset is missing**

Check the runtime logs for a toolset-construction failure, then verify credentials and other user-scoped inputs used by the factory. A failing factory skips that contribution for the affected user without unloading the plugin. Active tools must also be made available through the agent's tool configuration.

**A rebuilt plugin still behaves like the old version**

Replace the complete plugin output, stop the running host, and restart it. Plugin load contexts remain active for the process lifetime.

## Settings and execution contributions

1. Create a .NET 10 Razor class library for the compiled settings UI.
2. Keep the compile-only framework package reference and add `Microsoft.AspNetCore.App`.
3. Reuse the Echo channel component and the [Compiled Plugin Settings](references/developer-guide-plugins-compiled-settings.md) authoring contract.

The standalone preview uses the installed Host styles unchanged.

## Related articles

- [Echo Plugin](references/developer-guide-examples-echo-plugin.md)
- [Manifest](references/developer-guide-plugins-manifest.md)
- [Plugin Builder](references/developer-guide-plugins-plugin-builder.md)
- [IAgentPlugin](references/developer-guide-plugins-iagent-plugin.md)
