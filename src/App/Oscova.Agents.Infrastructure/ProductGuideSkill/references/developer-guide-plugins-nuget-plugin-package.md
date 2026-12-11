# NuGet plugin packages

Publish an `OscovaPlugin` NuGet package for online installation. Oscova Agents selects the newest compatible stable release.

## Publish the supported range

Choose the [framework range your plugin supports](references/developer-guide-plugins-dotnet-plugin-manifest.md). Generate `frameworkVersionRange` in `oscova-plugin.json` and the `Oscova.Agents` dependency in the NuGet manifest (`.nuspec`) from that value.

Inside `<metadata>`, retain the target group's other dependencies.

```xml
<dependencies>
  <group targetFramework="net10.0">
    <dependency id="Oscova.Agents" version="[4.0.0,5.0.0)" />
  </group>
</dependencies>
```

| Check | Which declaration Oscova uses |
|---|---|
| Update selection | Only the `Oscova.Agents` dependency range in NuGet registration metadata. Oscova can check it before downloading the archive. |
| Installation | The JSON range must include the running framework and equal the published range. Installation rejects missing, blank, malformed or nonmatching declarations. |
| Activation | Oscova checks the [installed manifest against its framework](references/developer-guide-plugins-dotnet-plugin-manifest.md). An unknown range has no override. |

Keep your reproducible compile reference separate. A private reference alone cannot publish the dependency range. Verify both declarations agree in the built package.

## Package structure

Use these limits for the package you publish.

| Package item | Requirement |
|---|---|
| Package size | 25 MB maximum. |
| Manifest | `oscova-plugin.json` at the package root. |
| Manifest ID | A folder-safe ID beneath the plugin root, without a leading `.`. |
| Entry assembly | A filename without a directory, selected by NuGet as a `net10.0` runtime asset. |
| Dependencies | Publish ordinary managed, native and resource dependencies for the host's runtime identifier (RID). |

This project fragment follows the layout of the shipped plugins.

```xml
<PropertyGroup>
  <TargetFramework>net10.0</TargetFramework>
  <EnableDynamicLoading>true</EnableDynamicLoading>
  <PackageType>OscovaPlugin</PackageType>
</PropertyGroup>

<ItemGroup>
  <PackageReference Include="Humanizer.Core" Version="3.0.10" />
  <None Include="oscova-plugin.json"
        Pack="true"
        PackagePath="\" />
</ItemGroup>
```

## Files the installer keeps

The installer restores the NuGet dependency graph for `net10.0` and the current supported RID. Packages with native assets have the same size and structure limits.

| Files in the package | Installed layout |
|---|---|
| Manifest and assemblies | The manifest, entry assembly and NuGet-selected managed, native and resource assets. |
| Root-package native files | Put files for `win-x64`, `linux-x64`, `osx-x64` and `osx-arm64` under `runtimes/{rid}/native/...`. The installer preserves the selected RID's relative paths. |
| Native variants | Files with the same name can occupy different subdirectories, such as `runtimes/{rid}/native/{variant}/{native-file}`. |
| Ordinary dependency packages | Native assets and `content/**` stay in the dependency's installed directory. Declare other dependency files explicitly. |
| Root-package content | The installer ignores it. |

Manual installs allow other layouts if the running .NET 10 host can load the assembly and its dependencies.

## Retain additional dependency files

The installer never runs package build targets. If a dependency uses them to copy files from a custom directory, declare those files in the full manifest's `dependencyAssets`.

This Microsoft.Playwright example keeps the shared driver files, licence and host-specific files.

```json
{
  "dependencyAssets": [
    { "packageId": "Microsoft.Playwright", "path": ".playwright/package/" },
    { "packageId": "Microsoft.Playwright", "path": ".playwright/node/LICENSE" },
    { "packageId": "Microsoft.Playwright", "path": ".playwright/node/win32_x64/", "rid": "win-x64" },
    { "packageId": "Microsoft.Playwright", "path": ".playwright/node/linux-x64/", "rid": "linux-x64" },
    { "packageId": "Microsoft.Playwright", "path": ".playwright/node/darwin-x64/", "rid": "osx-x64" },
    { "packageId": "Microsoft.Playwright", "path": ".playwright/node/darwin-arm64/", "rid": "osx-arm64" }
  ]
}
```

| Entry field | Value |
|---|---|
| `packageId` | Required ID of a restored dependency, matched case-insensitively. Exclude the root package. This field cannot select a version or download another package. |
| `path` | Required exact file path or directory ending in `/`. Use forward slashes, relative to the package, without `.` or `..` segments. Matching is case-sensitive, without wildcards. |
| `rid` | Optional `win-x64`, `linux-x64`, `osx-x64` or `osx-arm64`. Omit for shared files. The installer skips entries for another supported platform. |

- Files keep their relative paths under the installed dependency. Overlapping entries copy each source once.
- Installation fails if a dependency is missing, no files match, a path is invalid or a platform identifier is unsupported.
- Path containment and installed-size limits apply.
- Retaining a script does not execute it. Supply the executable permissions its runtime needs.
- Manual folder installation ignores these declarations, so copy the complete runtime layout yourself.

## Update an installed plugin

Keep the manifest ID stable across releases and publish a complete package. An online install for an existing ID stages the replacement without overwriting the loaded assembly. Plugins have no hot reload.

| Situation | What happens |
|---|---|
| Next startup | Oscova promotes the staged package before loading plugins and keeps the saved activation choice. |
| Another NuGet package claims the same ID | An administrator must confirm the exact installed package and manifest ID to replace. |
| Two installs or updates compete for one pending destination | The second gets a conflict with no replacement action. |
| Application update | Oscova checks installed NuGet packages that support the host platform and have a readable package version on record. For each package with newer compatible stable releases, Oscova tries the newest one once. Success preserves the activation choice. |
| Direct `dotnet tool update` | If normal startup detects a change from the saved app version, it can run the same package update check before checking framework compatibility. |

If a plugin remains incompatible, Oscova disables it and keeps its package, files, settings and data. Plugins settings and the update result show the reason.

To use a disabled plugin again, install a compatible release and explicitly enable it.

## Uninstall a plugin

Uninstall requires an inactive plugin with its next-startup toggle off.

> **Warning:**
> Uninstall removes the installed package, any staged update, and the plugin's credentials and connected-account tokens across all users. Oscova retains plugin-created data and settings.

## Diagnose a package error

| Symptom | What to check |
|---|---|
| Unsupported NuGet package | Check the `OscovaPlugin` package type, root manifest and selected entry assembly. |
| Dependency restore fails | Publish every ordinary dependency and all supported-RID runtime assets to NuGet.org. The installer rejects dependencies on another `OscovaPlugin` package. |
