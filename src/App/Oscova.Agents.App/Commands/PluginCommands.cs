using System.ComponentModel;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using Oscova.Agents.App.Cli;
using Oscova.Agents.Core.ApiContracts.AgentPlugins;
using Oscova.Agents.Core.ApiContracts.Plugins;
using Oscova.Agents.Core.ApiContracts.Plugins.Registry;
using Oscova.Agents.Core.Settings;
using Oscova.Agents.Host.Constants;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Oscova.Agents.App.Commands;

public sealed class PluginInstallSettings : OscovaCommandSettings
{
    [CommandArgument(0, "<PLUGIN>")]
    [Description("Agent plugin name with --marketplace.\nOr a local plugin folder or ZIP.\nOr a .NET plugin package ID with --source nuget.")]
    public string Plugin { get; init; } = string.Empty;

    [CommandOption("--marketplace <URL>")]
    [Description("HTTPS GitHub repository of the marketplace that lists the agent plugin.")]
    public string? Marketplace { get; init; }

    [CommandOption("--source <SOURCE>")]
    [Description("nuget: install a .NET plugin package. Omit for agent plugins.")]
    public string? Source { get; init; }

    [CommandOption("--revision <COMMIT>")]
    [Description("Commit to pin the agent plugin to. Update keeps the pin.")]
    public string? Revision { get; init; }

    [CommandOption("--project <PROJECT>")]
    [Description("Project name or ID that limits the agent plugin. Omit to keep the current restriction on reinstall.")]
    public string? Project { get; init; }

    [CommandOption("--accept-hooks")]
    [Description("Reuse an earlier web approval of this exact plugin code and scope. Never creates a new approval.")]
    public bool AcceptHooks { get; init; }

    [CommandOption("--yes")]
    [Description("Replace the installed package of the same .NET plugin without asking for confirmation.")]
    public bool Yes { get; init; }
}

public class PluginIdSettings : OscovaCommandSettings
{
    [CommandArgument(0, "<PLUGIN_ID>")]
    [Description("Agent plugin ID (name@marketplace) or .NET plugin ID from 'oscova plugins list'.")]
    public string PluginId { get; init; } = string.Empty;
}

public sealed class PluginUninstallSettings : PluginIdSettings
{
    [CommandOption("--yes")]
    [Description("Uninstall without asking for confirmation.")]
    public bool Yes { get; init; }
}

public sealed class PluginUpdateSettings : PluginIdSettings
{
    [CommandOption("--check")]
    [Description("Only report whether a newer revision is available.")]
    public bool Check { get; init; }
}

public sealed class PluginListSettings : OscovaCommandSettings
{
    [CommandOption("--type <TYPE>")]
    [Description("agent or dotnet. Omit to list both; .NET plugins are listed for admins only.")]
    public string? Type { get; init; }
}

/// <summary>Shared lookups and output for both plugin types. An ID with @ is an agent plugin.</summary>
internal static class PluginCli
{
    public static bool IsAgentPlugin(string id) => id.Contains('@');

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response, string operation, CancellationToken ct)
    {
        await CliHttpErrors.EnsureSuccessAsync(response, operation, ct).ConfigureAwait(false);
        return await response.Content.ReadFromJsonAsync<T>(CliJson.Options, ct).ConfigureAwait(false)
            ?? throw new CliExitException(1, $"{operation}: the host returned an empty result.");
    }

    /// <summary>Reads the server's .NET plugins and the named one, failing with exit code 4 when it is not installed.</summary>
    public static async Task<(PluginSettingsSummary Summary, PluginSettingsEntry Entry)> ReadDotnetAsync(HttpClient client, string pluginId, CancellationToken ct)
    {
        using var response = await client.GetAsync(ApiRoutes.PluginSettings.Configuration, ct).ConfigureAwait(false);
        var summary = await ReadAsync<PluginSettingsSummary>(response, "Reading .NET plugins", ct).ConfigureAwait(false);
        return (summary, summary.Plugins.FirstOrDefault(plugin => string.Equals(plugin.Id, pluginId, StringComparison.OrdinalIgnoreCase))
            ?? throw new CliExitException(4, $"No .NET plugin '{pluginId}'. List plugins with 'oscova plugins list'."));
    }

    public static string ReviewUrl(HttpClient client) => new Uri(client.BaseAddress!, ApiRoutes.AgentPlugins.ReviewPage).ToString();

    /// <summary>Writes the receipt every agent plugin change returns, including what waits for review.</summary>
    public static async Task WriteReceiptAsync(HttpClient client, OscovaCommandSettings settings, string title, AgentPluginSummary plugin, CancellationToken ct)
    {
        if (settings.Json)
        {
            await CliOutput.WriteJsonAsync(plugin, ct).ConfigureAwait(false);
            return;
        }

        var pending = plugin.PendingReviews().Count();
        CliRender.KeyValue(title,
        [
            ("ID", plugin.Id),
            ("Type", "agent plugin"),
            ("Version", plugin.Version),
            ("Source", plugin.Revision is { } revision ? $"{plugin.Origin} @ {revision[..12]}" : plugin.Origin),
            ("Scope", plugin.Scope),
            ("Status", plugin.Enabled ? "enabled" : "disabled"),
            ("Skills", plugin.Skills.Count.ToString()),
            ("Hooks", plugin.Hooks.Count.ToString()),
            ("Pending agent reviews", pending.ToString()),
            ("Uninstall", plugin.UninstallCommand)
        ]);
        WriteComponents(plugin);

        // A receipt must distinguish installation from an agent's next-turn access.
        if (plugin.AgentIds.Count == 0) { CliRender.Success("Unassigned. Select this plugin in an agent's definition and save."); }
        else if (plugin.Enabled) { CliRender.Success("Changes apply on each selected agent's next turn."); }

        if (pending > 0)
        {
            CliRender.Warning($"Hooks run only after a person approves them in the signed-in web app: {ReviewUrl(client)}");
        }
    }

    /// <summary>Writes the hooks table, then a warning per component this host does not run.</summary>
    public static void WriteComponents(AgentPluginSummary plugin)
    {
        if (plugin.Hooks.Count > 0)
        {
            var table = CliRender.Table("Event", "Matcher", "Command", "Scope", "State");

            // A handler has one review per selected agent.
            var rows = plugin.Reviews.Count == 0 ? plugin.Hooks : plugin.Reviews;
            foreach (var hook in rows)
            {
                table.AddRow(CliRender.Identifier(hook.Event), CliRender.Value(hook.Matcher ?? "*"), CliRender.Value(hook.Command), CliRender.Value(hook.Scope), CliRender.Status(hook.State));
            }

            CliRender.Separator(plugin.Reviews.Count == 0 ? $"Hooks ({rows.Count})" : $"Agent reviews ({rows.Count})");
            AnsiConsole.Write(table);
        }

        foreach (var unsupported in plugin.Unsupported) { CliRender.Warning($"Not supported: {unsupported.Component}. {unsupported.Reason}"); }
    }
}

/// <summary>Installs an agent plugin for the account, or a .NET plugin package for the server.</summary>
public sealed class PluginsInstallCommand(CliHostResolver resolver, HostApiClient apiClient) : HostCommandBase<PluginInstallSettings>(resolver, apiClient)
{
    protected override async Task<int> RunAsync(HttpClient client, PluginInstallSettings settings, CancellationToken cancellationToken)
    {
        if (string.Equals(settings.Source, "nuget", StringComparison.OrdinalIgnoreCase))
        {
            return await InstallDotnetAsync(client, settings, cancellationToken).ConfigureAwait(false);
        }

        if (settings.Source is not null) { throw new CliExitException(4, "--source: use nuget for .NET plugins, or omit it for agent plugins."); }

        var projectId = await SelectProjectAsync(client, settings, cancellationToken).ConfigureAwait(false);

        using var response = await CliRender.StatusAsync($"Installing {settings.Plugin}...", settings, async () =>
        {
            if (settings.Marketplace is not null)
            {
                return await client.PostAsJsonAsync(ApiRoutes.AgentPlugins.Install, new InstallAgentPluginRequest
                {
                    Name = settings.Plugin,
                    Marketplace = settings.Marketplace,
                    Revision = settings.Revision,
                    ProjectId = projectId,
                    AcceptHooks = settings.AcceptHooks
                }, CliJson.Options, cancellationToken).ConfigureAwait(false);
            }

            return await PostLocalAsync(client, settings, projectId, cancellationToken).ConfigureAwait(false);
        }).ConfigureAwait(false);
        var plugin = await PluginCli.ReadAsync<AgentPluginSummary>(response, "Installing agent plugin", cancellationToken).ConfigureAwait(false);
        await PluginCli.WriteReceiptAsync(client, settings, "Agent plugin installed", plugin, cancellationToken).ConfigureAwait(false);
        return 0;
    }

    // The host never reads a client path: a folder is zipped here and uploaded like a ZIP.
    private static async Task<HttpResponseMessage> PostLocalAsync(HttpClient client, PluginInstallSettings settings, string? projectId, CancellationToken ct)
    {
        Stream archive = Directory.Exists(settings.Plugin) ? new MemoryStream()
            : File.Exists(settings.Plugin) ? File.OpenRead(settings.Plugin)
            : throw new CliExitException(4, $"No folder or ZIP at '{settings.Plugin}'. Pass --marketplace <URL> to install by name.");

        if (archive is MemoryStream folder)
        {
            ZipFile.CreateFromDirectory(settings.Plugin, folder);
            folder.Position = 0;
        }

        using var content = new MultipartFormDataContent
        {
            { new StreamContent(archive), "file", Path.GetFileName(Path.TrimEndingDirectorySeparator(settings.Plugin)) + ".zip" },
            { new StringContent(settings.AcceptHooks.ToString()), "acceptHooks" }
        };
        if (projectId is not null) { content.Add(new StringContent(projectId), "projectId"); }

        return await client.PostAsync(ApiRoutes.AgentPlugins.InstallLocal, content, ct).ConfigureAwait(false);
    }

    // The host refuses to replace another package until the user confirms it, then the same request names that package.
    private static async Task<int> InstallDotnetAsync(HttpClient client, PluginInstallSettings settings, CancellationToken ct, PluginInstallFailure? replacement = null)
    {
        var request = new InstallRemotePluginRequest
        {
            PackageId = settings.Plugin,
            ReplacePluginId = replacement?.PluginId,
            ReplacePackageId = replacement is null ? null : replacement.PackageId ?? string.Empty
        };
        using var response = await CliRender.StatusAsync($"Installing {settings.Plugin}...", settings,
            () => client.PostAsJsonAsync(ApiRoutes.PluginRegistry.Install, request, CliJson.Options, ct)).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.Conflict &&
            await response.Content.ReadFromJsonAsync<PluginInstallFailure>(CliJson.Options, ct).ConfigureAwait(false) is { Code: PluginInstallFailure.ReplacementRequired } installed)
        {
            CliRender.ConfirmDestructive(settings, settings.Yes,
                $"'{installed.PackageId ?? installed.PluginId}' will be replaced by '{settings.Plugin}'. The plugin keeps its settings and credentials.");
            return await InstallDotnetAsync(client, settings, ct, installed).ConfigureAwait(false);
        }

        var pluginId = await PluginCli.ReadAsync<string>(response, "Installing .NET plugin", ct).ConfigureAwait(false);

        if (settings.Json)
        {
            await CliOutput.WriteJsonAsync(new { pluginId, type = "dotnet", restartRequired = true }, ct).ConfigureAwait(false);
            return 0;
        }

        CliRender.Success($"Installed .NET plugin {pluginId}. It stays off until enabled, unless it was already on.");
        CliRender.KeyValue("Next steps", [("Enable", $"oscova plugins enable {pluginId}"), ("Load it", "oscova restart")]);
        return 0;
    }

    // Only an explicit project needs a lookup. With no option the server preserves an existing restriction.
    private static async Task<string?> SelectProjectAsync(HttpClient client, PluginInstallSettings settings, CancellationToken ct)
    {
        if (settings.Project is null) { return null; }

        var projects = await client.GetFromJsonAsync<List<ProjectDefinition>>(ApiRoutes.Projects.Catalog, CliJson.Options, ct).ConfigureAwait(false) ?? [];

        return projects.FirstOrDefault(project => string.Equals(project.Id, settings.Project, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(project.Name, settings.Project, StringComparison.OrdinalIgnoreCase))?.Id
            ?? throw new CliExitException(4, $"--project: no project '{settings.Project}'.");
    }
}

/// <summary>Lists agent plugins and, for admins, .NET plugins with a Type column.</summary>
public sealed class PluginsListCommand(CliHostResolver resolver, HostApiClient apiClient) : HostCommandBase<PluginListSettings>(resolver, apiClient)
{
    protected override async Task<int> RunAsync(HttpClient client, PluginListSettings settings, CancellationToken cancellationToken)
    {
        if (settings.Type is not (null or "agent" or "dotnet")) { throw new CliExitException(4, "--type: use agent or dotnet."); }

        var rows = new List<PluginRow>();

        if (settings.Type is null or "agent")
        {
            var agentPlugins = await client.GetFromJsonAsync<List<AgentPluginSummary>>(ApiRoutes.AgentPlugins.Base, CliJson.Options, cancellationToken).ConfigureAwait(false) ?? [];

            // Settings keeps a publication row even when this account has no installed copy.
            rows.AddRange(agentPlugins.Where(plugin => !plugin.PublicationOnly)
                .Select(plugin => new PluginRow(plugin.Id, plugin.Name, "agent", plugin.Version, plugin.Enabled ? "enabled" : "disabled", plugin.Scope)));
        }

        if (settings.Type is null or "dotnet")
        {
            using var response = await client.GetAsync(ApiRoutes.PluginSettings.Configuration, cancellationToken).ConfigureAwait(false);

            // A regular user's combined list simply has no .NET plugins. Asking for them still reports the refusal.
            if (settings.Type is not null || response.StatusCode != HttpStatusCode.Forbidden)
            {
                var summary = await PluginCli.ReadAsync<PluginSettingsSummary>(response, "Reading .NET plugins", cancellationToken).ConfigureAwait(false);
                rows.AddRange(summary.Plugins.Select(plugin => new PluginRow(plugin.Id ?? "", plugin.Name ?? "", "dotnet", plugin.Version ?? "",
                    plugin.Status + DescribeRestart(plugin), "server")));
            }
        }

        if (settings.Json)
        {
            await CliOutput.WriteJsonAsync(rows, cancellationToken).ConfigureAwait(false);
            return 0;
        }

        if (rows.Count == 0)
        {
            AnsiConsole.Write(CliRender.Card("Plugins (0)", new Text("No plugins are installed.", CliTheme.Label), CliTheme.AccentDim));
            return 0;
        }

        var table = CliRender.Table("ID", "Name", "Type", "Version", "Status", "Scope");

        foreach (var row in rows)
        {
            table.AddRow(CliRender.Identifier(row.Id), CliRender.Value(row.Name), CliRender.Value(row.Type), CliRender.Value(row.Version),
                CliRender.Status(row.Status), CliRender.Value(row.Scope));
        }

        CliRender.Separator($"Plugins ({rows.Count})");
        AnsiConsole.Write(table);
        return 0;
    }

    // A plugin that a restart leaves as it is needs no note.
    private static string DescribeRestart(PluginSettingsEntry plugin) => plugin switch
    {
        { LoadOnNextRestart: false, EnabledAtStartup: true } => ", off next restart",
        { LoadOnNextRestart: true, PendingVersion: not null } => ", update loads next restart",
        { LoadOnNextRestart: true, EnabledAtStartup: false } => ", loads next restart",
        _ => ""
    };

    public sealed record PluginRow(string Id, string Name, string Type, string Version, string Status, string Scope);
}

/// <summary>Shows one plugin's source, scope, skills, hooks and unsupported parts.</summary>
public sealed class PluginsInspectCommand(CliHostResolver resolver, HostApiClient apiClient) : HostCommandBase<PluginIdSettings>(resolver, apiClient)
{
    protected override async Task<int> RunAsync(HttpClient client, PluginIdSettings settings, CancellationToken cancellationToken)
    {
        if (!PluginCli.IsAgentPlugin(settings.PluginId))
        {
            var (_, entry) = await PluginCli.ReadDotnetAsync(client, settings.PluginId, cancellationToken).ConfigureAwait(false);
            if (settings.Json) { await CliOutput.WriteJsonAsync(entry, cancellationToken).ConfigureAwait(false); return 0; }

            CliRender.KeyValue(".NET plugin", [("ID", entry.Id ?? ""), ("Name", entry.Name ?? ""), ("Version", entry.Version ?? ""),
                ("Status", entry.Status.ToString()), ("Loads next restart", entry.LoadOnNextRestart ? "yes" : "no")]);
            return 0;
        }

        using var response = await client.GetAsync(ApiRoutes.AgentPlugins.Plugin(settings.PluginId), cancellationToken).ConfigureAwait(false);
        var plugin = await PluginCli.ReadAsync<AgentPluginSummary>(response, "Reading agent plugin", cancellationToken).ConfigureAwait(false);
        if (settings.Json) { await CliOutput.WriteJsonAsync(plugin, cancellationToken).ConfigureAwait(false); return 0; }

        CliRender.KeyValue(plugin.Name,
        [
            ("ID", plugin.Id), ("Type", "agent plugin"), ("Version", plugin.Version), ("Description", plugin.Description),
            ("Publisher", plugin.Publisher ?? "-"), ("Website", plugin.Website ?? "-"), ("Profile", plugin.Profile),
            ("Marketplace", plugin.CatalogUrl ?? "-"), ("Source", $"{plugin.Origin} @ {plugin.Revision}"),
            ("Pinned", plugin.PinnedRevision ?? "no, update follows the marketplace"), ("Scope", plugin.Scope),
            ("Status", plugin.Enabled ? "enabled" : "disabled"), ("Uninstall", plugin.UninstallCommand)
        ]);

        if (plugin.Skills.Count > 0)
        {
            var skills = CliRender.Table("Skill", "Description", "Enabled");

            foreach (var skill in plugin.Skills)
            {
                skills.AddRow(CliRender.Identifier(skill.Name), CliRender.Value(skill.Description), CliRender.State(skill.Enabled ? "yes" : "no", skill.Enabled));
            }

            CliRender.Separator($"Skills ({plugin.Skills.Count})");
            AnsiConsole.Write(skills);
        }

        PluginCli.WriteComponents(plugin);

        CliRender.Separator();
        AnsiConsole.Write(new Text("Move a pin: install again with --revision <commit>. Replace a local plugin: install its folder or ZIP again.", CliTheme.Label));
        AnsiConsole.WriteLine();
        return 0;
    }
}

/// <summary>Publishes the agent plugin's newer revision, or only reports it with --check.</summary>
public sealed class PluginsUpdateCommand(CliHostResolver resolver, HostApiClient apiClient) : HostCommandBase<PluginUpdateSettings>(resolver, apiClient)
{
    protected override async Task<int> RunAsync(HttpClient client, PluginUpdateSettings settings, CancellationToken cancellationToken)
    {
        if (!PluginCli.IsAgentPlugin(settings.PluginId)) { throw new CliExitException(4, ".NET plugins update with 'oscova update'."); }

        using var response = await CliRender.StatusAsync($"Checking {settings.PluginId}...", settings,
            () => client.PostAsync(ApiRoutes.AgentPlugins.Update(settings.PluginId, !settings.Check), null, cancellationToken)).ConfigureAwait(false);
        var result = await PluginCli.ReadAsync<AgentPluginUpdateResult>(response, "Updating agent plugin", cancellationToken).ConfigureAwait(false);
        if (settings.Json) { await CliOutput.WriteJsonAsync(result, cancellationToken).ConfigureAwait(false); return 0; }

        CliRender.KeyValue(result.Id,
        [
            ("Installed", $"{result.InstalledVersion} @ {result.InstalledRevision}"),
            ("Candidate", $"{result.CandidateVersion} @ {result.CandidateRevision}"),
            ("Hooks and MCP servers", result.Hooks.Count == 0 ? "none" : string.Join(", ", result.Hooks))
        ]);
        if (result.IsCurrent) { CliRender.Success("Already current."); }
        else if (result.Applied) { CliRender.Success("Updated. The new revision is installed."); }
        else { CliRender.Warning($"A newer revision is available. Apply it with 'oscova plugins update {result.Id}'."); }

        if (result.Applied && result.Hooks.Count > 0)
        {
            CliRender.Warning($"Review permissions for the new revision in the signed-in web app: {PluginCli.ReviewUrl(client)}");
        }

        return 0;
    }
}

/// <summary>Turns a plugin on or off. Agent plugins change on the next turn, .NET plugins after a restart.</summary>
public abstract class PluginsSetEnabledCommand(CliHostResolver resolver, HostApiClient apiClient, bool enabled) : HostCommandBase<PluginIdSettings>(resolver, apiClient)
{
    protected override async Task<int> RunAsync(HttpClient client, PluginIdSettings settings, CancellationToken cancellationToken)
    {
        var verb = enabled ? "Enabled" : "Disabled";

        if (PluginCli.IsAgentPlugin(settings.PluginId))
        {
            using var response = await client.PutAsync(ApiRoutes.AgentPlugins.Enabled(settings.PluginId, enabled), null, cancellationToken).ConfigureAwait(false);
            var plugin = await PluginCli.ReadAsync<AgentPluginSummary>(response, enabled ? "Enabling agent plugin" : "Disabling agent plugin", cancellationToken).ConfigureAwait(false);
            await PluginCli.WriteReceiptAsync(client, settings, $"Agent plugin {verb.ToLowerInvariant()}", plugin, cancellationToken).ConfigureAwait(false);
            return 0;
        }

        var (summary, _) = await PluginCli.ReadDotnetAsync(client, settings.PluginId, cancellationToken).ConfigureAwait(false);

        var ids = summary.Plugins.Where(plugin => plugin.LoadOnNextRestart).Select(plugin => plugin.Id!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (enabled) { ids.Add(settings.PluginId); } else { ids.Remove(settings.PluginId); }

        using var save = await client.PutAsJsonAsync(ApiRoutes.PluginSettings.Configuration,
            new UpdatePluginSettingsRequest { EnabledPluginIds = [.. ids] }, CliJson.Options, cancellationToken).ConfigureAwait(false);
        await CliHttpErrors.EnsureSuccessAsync(save, "Saving .NET plugins", cancellationToken).ConfigureAwait(false);

        if (settings.Json)
        {
            await CliOutput.WriteJsonAsync(new { pluginId = settings.PluginId, enabled, restartRequired = true }, cancellationToken).ConfigureAwait(false);
            return 0;
        }

        CliRender.Success($"{verb} .NET plugin {settings.PluginId}. Run 'oscova restart' to apply it.");
        return 0;
    }
}

public sealed class PluginsEnableCommand(CliHostResolver resolver, HostApiClient apiClient) : PluginsSetEnabledCommand(resolver, apiClient, true);

public sealed class PluginsDisableCommand(CliHostResolver resolver, HostApiClient apiClient) : PluginsSetEnabledCommand(resolver, apiClient, false);

/// <summary>Removes a plugin. Agent plugins keep their user data and approvals, while .NET plugins must be disabled and restarted first.</summary>
public sealed class PluginsUninstallCommand(CliHostResolver resolver, HostApiClient apiClient) : HostCommandBase<PluginUninstallSettings>(resolver, apiClient)
{
    protected override async Task<int> RunAsync(HttpClient client, PluginUninstallSettings settings, CancellationToken cancellationToken)
    {
        var agent = PluginCli.IsAgentPlugin(settings.PluginId);
        CliRender.ConfirmDestructive(settings, settings.Yes, agent
            ? $"Agent plugin '{settings.PluginId}' will be removed with its skills and hooks. Its plugin data stays."
            : $".NET plugin '{settings.PluginId}' will be deleted from the server.");

        using var response = await CliRender.StatusAsync($"Uninstalling {settings.PluginId}...", settings,
            () => client.DeleteAsync(agent ? ApiRoutes.AgentPlugins.Plugin(settings.PluginId) : ApiRoutes.PluginSettings.Uninstall(settings.PluginId), cancellationToken)).ConfigureAwait(false);
        await CliHttpErrors.EnsureSuccessAsync(response, "Uninstalling plugin", cancellationToken).ConfigureAwait(false);

        if (settings.Json)
        {
            await CliOutput.WriteJsonAsync(new { success = true, pluginId = settings.PluginId }, cancellationToken).ConfigureAwait(false);
            return 0;
        }

        CliRender.Success($"Uninstalled {settings.PluginId}.");
        return 0;
    }
}
