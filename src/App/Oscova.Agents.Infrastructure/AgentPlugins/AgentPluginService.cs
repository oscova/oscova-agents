using Oscova.Agents.Workspace;
using Oscova.Agents.Core.Conversation;
using System.Collections.Concurrent;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Oscova.Agents.Core;
using Oscova.Agents.Core.AgentPlugins;
using Oscova.Agents.Core.ApiContracts.AgentPlugins;
using Oscova.Agents.Core.Auth;
using Oscova.Agents.Core.Interfaces;
using Oscova.Agents.Core.Mcp;
using Oscova.Agents.Core.Settings;
using Oscova.Agents.Definitions;
using Oscova.Agents.Hooks;
using Oscova.Agents.Infrastructure.Skills;
using Oscova.Agents.Infrastructure.Users;
using Oscova.Agents.Persistence;
using Oscova.Agents.Settings;
using Oscova.Agents.Skills;
using Oscova.Agents.Utils;

namespace Oscova.Agents.Infrastructure.AgentPlugins;

/// <summary>Installs agent plugins for each account as digest-named revisions, with installs and approvals in encrypted user settings.</summary>
public sealed class AgentPluginService(
    IAppSettingsRepository settings,
    IUserPermissionService permissions,
    SkillRegistrySettings sources,
    IUserDirectoryService directories,
    SkillGovernanceService sharing,
    UserServiceManager users,
    ExecutionPermissionRegistry executions,
    ILogger<AgentPluginService> logger) : IAgentPluginService
{
    public const string SettingsKey = "agent-plugins";
    public const string LocalMarketplace = "local";
    private static readonly YamlConverter Yaml = new();
    private static readonly string[] CatalogFiles = [".agents/plugins/marketplace.json", ".claude-plugin/marketplace.json"];

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ConcurrentDictionary<string, AgentPluginCatalog> _catalogs = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, AgentPluginPackage> _packages = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _revocations = new(StringComparer.Ordinal);

    private static string PublicationKey(string id) => $"plugin/shared/{id}";

    // Copy only source metadata. Each account starts with its own defaults and approvals.
    private static AgentPluginInstall CopySource(AgentPluginInstall source, Guid publicationId) => new()
    {
        Id = source.Id,
        Name = source.Name,
        Marketplace = source.Marketplace,
        Origin = source.Origin,
        CatalogUrl = source.CatalogUrl,
        SourcePath = source.SourcePath,
        SourceRef = source.SourceRef,
        PinnedRevision = source.PinnedRevision,
        Revision = source.Revision,
        Digest = source.Digest,
        Version = source.Version,
        Profile = source.Profile,
        PublicationId = publicationId
    };

    /// <inheritdoc />
    public async Task ShareAsync(string userId, string pluginId, bool enabled, bool confirmed, CancellationToken ct = default)
    {
        if (!await permissions.IsOperatorAsync(userId, ct).ConfigureAwait(false))
        {
            throw new UnauthorizedAccessException("Only the operator can publish agent plugins.");
        }

        var catalog = await LoadAsync(userId, ct).ConfigureAwait(false);
        var previous = sharing.Plugins.Values.FirstOrDefault(item => item.Source.Id == pluginId)?.Source;
        SharedAgentPlugin? publication = null;
        if (enabled)
        {
            var install = Find(catalog, pluginId);
            if (install.ProjectId is not null) { throw new InvalidOperationException("Project plugins cannot be shared."); }

            // Validate private edits before replacing the snapshot, including disabled and unassigned sources.
            var (root, package) = await ResolveRevisionAsync(userId, install, ct).ConfigureAwait(false);
            if (package is null) { throw new InvalidDataException("Review the plugin files before sharing this package."); }

            install = Find(_catalogs[userId], pluginId);
            if (sharing.Plugins.ContainsKey(install.Name) && previous is null)
            {
                throw new InvalidOperationException("Withdraw the previous plugin with this name before sharing another source.");
            }

            if (previous?.Digest == install.Digest) { return; }

            publication = new SharedAgentPlugin
            {
                Source = CopySource(install, previous?.PublicationId ?? Guid.NewGuid()),
                Archive = await SkillImportService.ExportDirectoryAsync(PackagesRoot(userId), root, ct).ConfigureAwait(false)
            };
        }
        else if (previous is null) { throw new InvalidOperationException("This plugin has not been published."); }

        // Only managed consumers can hold work or connections affected by this change.
        var affected = new Dictionary<UserServiceScope, string[]>();
        await executions.ChangeConfigurationAsync(() =>
        {
            var keys = new List<string> { PublicationKey(pluginId) };
            foreach (var (id, loaded) in _catalogs)
            {
                var install = loaded.Installs.FirstOrDefault(item => item.Id == pluginId && item.PublicationId.HasValue);
                if (install is null || !users.TryGetExistingScope(id, out var scope)) { continue; }

                affected[scope] = ServerKeys(scope, install);
                keys.AddRange(affected[scope]);
            }

            return keys;
        }, async () =>
        {
            await _gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                await sharing.SavePluginAsync((publication?.Source ?? previous!).Name, publication, ct).ConfigureAwait(false);
                foreach (var (scope, retired) in affected)
                {
                    CancelHandlers(scope.UserId, pluginId);
                    var mcp = scope.McpToolSettings;
                    mcp.PluginServers = [.. mcp.PluginServers.Where(server => !retired.Contains(mcp.GetResourceKey(server.Id)))];
                    scope.AppService.InvalidateAllCachedAgents();
                }
            }
            finally { _gate.Release(); }
        }, confirmed, ct).ConfigureAwait(false);
    }

    // Each name can be installed once. A personal copy also accounts for that publication.
    private bool NeedsDelivery(string userId, AgentPluginCatalog catalog) =>
        userId != sharing.OperatorId && (catalog.Installs.Any(item => !IsPublished(item)) ||
            catalog.Installs.Count(item => sharing.Plugins.ContainsKey(item.Name)) != sharing.Plugins.Count);

    // Work on an unlocked catalog under the existing gate. Scope creation can itself read the catalog.
    private async Task SynchronizeAsync(string userId, AgentPluginCatalog catalog, CancellationToken ct)
    {
        if (!NeedsDelivery(userId, catalog)) { return; }

        var changed = false;
        foreach (var install in catalog.Installs.Where(item => item.PublicationId.HasValue).ToArray())
        {
            if (sharing.Plugins.GetValueOrDefault(install.Name)?.Source.PublicationId == install.PublicationId) { continue; }

            RemoveInstall(userId, catalog, install);
            changed = true;
        }

        var replaced = new List<AgentPluginInstall>();
        foreach (var publication in sharing.Plugins.Values)
        {
            var source = publication.Source;
            var install = catalog.Installs.FirstOrDefault(item => item.Name == source.Name);
            if (install is not null && IsPublished(install)) { continue; }

            try
            {
                // A failed copy leaves the previous choices intact. IsPublished excludes stale code.
                using var archive = new MemoryStream(publication.Archive, writable: false);
                var staging = await ExtractAsync(userId, archive, exported: true, ct).ConfigureAwait(false);
                try
                {
                    var package = AgentPluginProfile.Load(staging);
                    if (ComputeDigest(staging) != source.Digest) { throw new InvalidDataException("The published package digest does not match."); }

                    var target = install ?? CopySource(source, source.PublicationId!.Value);
                    ApplyRevision(userId, catalog, target, staging, package, source.Digest);
                    target.Revision = source.Revision;
                    if (install is null) { catalog.Installs.Add(target); }
                    else { replaced.Add(target); }

                    changed = true;
                }
                finally { AgentPluginGitSource.TryDelete(staging); }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException)
            {
                logger.LogWarning("Cannot deliver agent plugin {PluginId} to user {UserId}. {ExceptionType}: {ExceptionStackTrace}",
                    source.Id, userId, ex.GetType().Name, ex.StackTrace);
            }
        }

        if (!changed) { return; }

        await settings.SaveSettingsAsync(userId, SettingsKey, Yaml.Serialize(catalog), ct).ConfigureAwait(false);
        foreach (var item in replaced) { RemovePreviousRevisions(userId, item.Id, item.Digest); }
    }

    private static void RequirePersonal(AgentPluginInstall install)
    {
        if (install.PublicationId.HasValue)
        {
            throw new UnauthorizedAccessException("This agent plugin is managed by the operator and is read-only.");
        }
    }

    /// <inheritdoc />
    public async Task RequireEditableAsync(string userId, string path, CancellationToken ct)
    {
        var root = PackagesRoot(userId);
        if (!PathHelper.IsPathWithinDirectory(path, root) && !PathHelper.IsPathWithinDirectory(root, path)) { return; }

        // Deleting a parent also removes the published files.
        var catalog = await LoadAsync(userId, ct).ConfigureAwait(false);
        foreach (var install in catalog.Installs)
        {
            var folder = Path.Combine(root, install.Id);
            if (PathHelper.IsPathWithinDirectory(path, folder) || PathHelper.IsPathWithinDirectory(folder, path))
            {
                RequirePersonal(install);
            }
        }
    }

    public async Task<AgentPluginSummary> InstallAsync(string userId, InstallAgentPluginRequest request, CancellationToken ct = default)
    {
        await permissions.RequireAsync(userId, UserPermissionKeys.InstallApprovedSkills, ct).ConfigureAwait(false);
        await ValidateProjectAsync(userId, request.ProjectId, ct).ConfigureAwait(false);
        var catalogOrigin = await RequireApprovedOriginAsync(userId, request.Marketplace, ct).ConfigureAwait(false);
        using var catalogSource = await AgentPluginGitSource.OpenAsync(catalogOrigin, ct).ConfigureAwait(false);
        var catalogCommit = catalogSource.Resolve(null, null);
        var catalog = CatalogFiles.Select(path => AgentPluginGitSource.ReadJson(catalogCommit, path)).FirstOrDefault(json => json is not null)
            ?? throw new InvalidDataException($"{catalogOrigin} has no .agents/plugins/marketplace.json or .claude-plugin/marketplace.json.");
        var marketplace = (string?)catalog["name"] ?? "";
        if (!SkillDiscoverer.IsValidName(marketplace)) { throw new InvalidDataException("The marketplace name must use lowercase letters, digits and hyphens."); }

        var entry = (catalog["plugins"] as JsonArray ?? []).FirstOrDefault(plugin => (string?)plugin?["name"] == request.Name)
            ?? throw new KeyNotFoundException($"Plugin {request.Name} is not listed in {catalogOrigin}.");
        var (origin, path, reference, catalogPin) = ResolveSource(entry["source"], catalogOrigin);
        using var packageSource = origin == catalogOrigin ? null
            : await AgentPluginGitSource.OpenAsync(await RequireApprovedOriginAsync(userId, origin, ct).ConfigureAwait(false), ct).ConfigureAwait(false);
        var commit = (packageSource ?? catalogSource).Resolve(reference, request.Revision ?? catalogPin);
        var staging = StagingFolder(userId);
        (packageSource ?? catalogSource).Stage(commit, path, staging, SkillImportLimits.MaxUncompressedZipSizeBytes);
        return await PublishAsync(userId, staging, request.Name, marketplace, request.ProjectId, request.AcceptHooks, install =>
        {
            install.Origin = origin;
            install.CatalogUrl = catalogOrigin;
            install.SourcePath = path;
            install.SourceRef = reference;
            install.PinnedRevision = request.Revision;
            install.Revision = commit.Sha;
        }, ct).ConfigureAwait(false);
    }

    public async Task<AgentPluginSummary> InstallLocalAsync(string userId, Stream archive, string? projectId, bool acceptHooks, CancellationToken ct = default)
    {
        await permissions.RequireAsync(userId, UserPermissionKeys.ManageCustomSkills, ct).ConfigureAwait(false);
        await ValidateProjectAsync(userId, projectId, ct).ConfigureAwait(false);
        var staging = await ExtractAsync(userId, archive, exported: false, ct).ConfigureAwait(false);

        // A local upload takes its name from the same manifest that will be published.
        return await PublishAsync(userId, staging, null, LocalMarketplace, projectId, acceptHooks,
            install => install.Origin = $"local:{install.Name}", ct).ConfigureAwait(false);
    }

    // Skill exports include the source directory as the first path segment.
    private async Task<string> ExtractAsync(string userId, Stream archive, bool exported, CancellationToken ct)
    {
        var staging = StagingFolder(userId);

        using (var zip = new ZipArchive(archive, ZipArchiveMode.Read))
        {
            await ZipArchiveExtractionPlan.ExtractAsync(ZipArchiveExtractionPlan.Create(zip, staging, SkillImportLimits.MaxUncompressedZipSizeBytes,
                entry => PathHelper.ToSlashSeparatedRelativePath(exported ? entry.FullName[(entry.FullName.IndexOf('/') + 1)..] : entry.FullName)), ct).ConfigureAwait(false);
        }

        return staging;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AgentPluginChoice>> GetChoicesAsync(string userId, CancellationToken ct = default)
    {
        var catalog = await LoadAsync(userId, ct).ConfigureAwait(false);
        var scope = await users.GetOrCreateScopeAsync(userId, ct).ConfigureAwait(false);
        var projects = scope.ProjectsSettings.Projects.ToDictionary(project => project.Id, project => project.Name);

        // Editors need only the catalog, even when an installed package is unavailable.
        return [.. catalog.Installs.Select(install => new AgentPluginChoice(install.Id, install.Name,
            install.ProjectId is { } id ? projects.GetValueOrDefault(id, id) : null, install.Enabled,
            SelectedAgents(scope, install).Select(agent => agent.Id).ToHashSet()))];
    }

    /// <inheritdoc />
    public async Task SelectAsync(string userId, AgentPluginSelection selection, CancellationToken ct = default)
    {
        var scope = await users.GetOrCreateScopeAsync(userId, ct).ConfigureAwait(false);

        if (await scope.AgentDefinitionStore.GetAgentAsync(userId, selection.AgentId, ct).ConfigureAwait(false) is null)
        {
            throw new KeyNotFoundException($"Agent {selection.AgentId} was not found.");
        }

        await UpdateCatalogAsync(userId, async catalog =>
        {
            // Check each permission and project once per save. Losing access must never prevent removal.
            var added = selection.Added.Select(id => Find(catalog, id)).ToArray();
            // Only a verified local copy of the current publication can bypass installation checks.
            foreach (var managed in added.Where(item => item.PublicationId.HasValue))
            {
                if (!IsCurrent(userId, managed)) { throw new InvalidOperationException("The managed plugin is unavailable. Refresh the plugin list."); }
            }

            var personal = added.Where(item => !item.PublicationId.HasValue).ToArray();
            var marketplace = personal.Where(install => install.CatalogUrl is not null).ToArray();
            if (personal.Any(install => install.CatalogUrl is null))
            {
                await permissions.RequireAsync(userId, UserPermissionKeys.ManageCustomSkills, ct).ConfigureAwait(false);
            }

            if (marketplace.Length > 0)
            {
                await permissions.RequireAsync(userId, UserPermissionKeys.InstallApprovedSkills, ct).ConfigureAwait(false);
                var isOperator = await permissions.IsOperatorAsync(userId, ct).ConfigureAwait(false);
                var origins = marketplace.SelectMany(install => new[] { install.CatalogUrl!, install.Origin });
                foreach (var origin in origins.Distinct())
                {
                    RequireApprovedOrigin(origin, isOperator);
                }
            }

            foreach (var projectId in added.Select(install => install.ProjectId).OfType<string>().Distinct())
            {
                await scope.ProjectAccess.AuthorizeAsync(projectId, ct).ConfigureAwait(false);
            }

            foreach (var install in added)
            {
                if (!install.AgentIds.Contains(selection.AgentId)) { install.AgentIds.Add(selection.AgentId); }
            }

            foreach (var id in selection.Removed) { Find(catalog, id).AgentIds.Remove(selection.AgentId); }
        }, ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AgentPluginSummary>> ListAsync(string userId, CancellationToken ct = default)
    {
        var catalog = await LoadCurrentAsync(userId, ct).ConfigureAwait(false);
        var access = await ReviewAccessAsync(userId, ct).ConfigureAwait(false);
        var rows = catalog.Installs.Select(install => Summarize(access, catalog, install)).ToList();

        // Keep withdrawal reachable without the source and surface a failed first delivery.
        var owner = userId == sharing.OperatorId;
        foreach (var entry in sharing.Plugins.Values)
        {
            var source = entry.Source;
            if (rows.Any(row => owner ? row.Id == source.Id : row.Name == source.Name)) { continue; }

            rows.Add(new AgentPluginSummary
            {
                Id = source.Id,
                Name = source.Name,
                Version = source.Version,
                PublicationOnly = true,
                IsShared = owner,
                SyncFailed = !owner
            });
        }

        return rows;
    }

    public async Task<AgentPluginSummary> InspectAsync(string userId, string pluginId, CancellationToken ct = default)
    {
        var catalog = await LoadCurrentAsync(userId, ct).ConfigureAwait(false);
        return Summarize(await ReviewAccessAsync(userId, ct).ConfigureAwait(false), catalog, Find(catalog, pluginId));
    }

    public async Task<AgentPluginUpdateResult> UpdateAsync(string userId, string pluginId, bool apply, CancellationToken ct = default)
    {
        var install = Find(await LoadAsync(userId, ct).ConfigureAwait(false), pluginId);

        RequirePersonal(install);
        if (install.Marketplace == LocalMarketplace)
        {
            throw new InvalidOperationException($"{pluginId} was uploaded. Install its directory or ZIP again to replace it.");
        }

        await permissions.RequireAsync(userId, UserPermissionKeys.InstallApprovedSkills, ct).ConfigureAwait(false);
        var origin = await RequireApprovedOriginAsync(userId, install.Origin, ct).ConfigureAwait(false);
        using var source = await AgentPluginGitSource.OpenAsync(origin, ct).ConfigureAwait(false);
        var commit = source.Resolve(install.SourceRef, install.PinnedRevision);
        var staging = StagingFolder(userId);
        source.Stage(commit, install.SourcePath, staging, SkillImportLimits.MaxUncompressedZipSizeBytes);
        var candidate = AgentPluginProfile.Load(staging);
        var digest = ComputeDigest(staging);
        var result = new AgentPluginUpdateResult
        {
            Id = install.Id,
            InstalledVersion = install.Version,
            CandidateVersion = candidate.Version,
            InstalledRevision = install.Revision,
            CandidateRevision = commit.Sha,
            // Updates also repair edited installations while they are disabled or unassigned.
            IsCurrent = digest == ReadDigest(PackageRoot(userId, install)),
            Hooks = [.. candidate.Handlers.Select(handler => $"{handler.Event}: {handler.Command}"),
                .. candidate.McpServers.Select(server => $"McpServer: {server.Name}")]
        };

        if (result.IsCurrent || !apply)
        {
            AgentPluginGitSource.TryDelete(staging);
            if (result.IsCurrent) { logger.LogDebug("Agent plugin {PluginId} is already current at {Revision}.", install.Id, commit.Sha); }

            return result;
        }

        await PublishAsync(userId, staging, install.Name, install.Marketplace, install.ProjectId, acceptHooks: false,
            updated => updated.Revision = commit.Sha, ct, candidate, digest).ConfigureAwait(false);
        result.Applied = true;
        return result;
    }

    public Task<AgentPluginSummary> SetEnabledAsync(string userId, string pluginId, bool enabled, CancellationToken ct = default) =>
        ChangeAsync(userId, pluginId, install => install.Enabled = enabled, ct);

    public async Task<AgentPluginSummary> SetComponentEnabledAsync(string userId, string pluginId, string component, bool enabled, CancellationToken ct = default)
    {
        var catalog = await LoadAsync(userId, ct).ConfigureAwait(false);
        var (_, package) = await ResolveRevisionAsync(userId, Find(catalog, pluginId), ct).ConfigureAwait(false);
        if (package is null) { throw new InvalidDataException("Repair the edited plugin before changing its components."); }

        return await ChangeAsync(userId, pluginId, install =>
        {
            var list = package.Skills.Any(skill => skill.Name == component) ? install.DisabledSkills
                : HasHook(package, component) ? install.DisabledHandlers
                : throw new ArgumentException($"component: {pluginId} has no skill or hook named {component}.");
            list.Remove(component);
            if (!enabled) { list.Add(component); }
        }, ct).ConfigureAwait(false);
    }

    public async Task UninstallAsync(string userId, string pluginId, CancellationToken ct = default)
    {
        await CloseMcpAndUpdateAsync(userId, pluginId, catalog =>
        {
            var install = Find(catalog, pluginId);
            RemoveInstall(userId, catalog, install);
        }, ct).ConfigureAwait(false);
        logger.LogInformation("Agent plugin {PluginId} uninstalled for user {UserId}.", pluginId, userId);
    }

    private void RemoveInstall(string userId, AgentPluginCatalog catalog, AgentPluginInstall install)
    {
        catalog.Installs.Remove(install);

        // Approvals stay retained so a reinstall of identical code can reuse them with --accept-hooks.
        foreach (var grant in catalog.Grants.Where(grant => grant.SameScope(install))) { grant.Retained = true; }

        _packages.TryRemove(PackageRoot(userId, install), out _);
        AgentPluginGitSource.TryDelete(Path.Combine(PackagesRoot(userId), install.Id));
    }

    public async Task<IReadOnlyList<AgentPluginHookSummary>> GetPendingHooksAsync(string userId, string agentId, string? projectId, CancellationToken ct = default)
    {
        var catalog = await LoadCurrentAsync(userId, ct).ConfigureAwait(false);
        var installs = InScope(catalog, agentId, projectId).ToArray();
        if (installs.Length == 0) { return []; }

        var access = await ReviewAccessAsync(userId, ct).ConfigureAwait(false);
        return [.. installs.SelectMany(install => Summarize(access, catalog, install).PendingReviews())
            .Where(row => row.AgentId == agentId)];
    }

    public async Task ApproveHooksAsync(string userId, IReadOnlyList<string> keys, CancellationToken ct = default)
    {
        var access = await ReviewAccessAsync(userId, ct).ConfigureAwait(false);
        await LoadCurrentAsync(userId, ct).ConfigureAwait(false);
        var approved = new List<AgentPluginGrant>();
        await UpdateCatalogAsync(userId, catalog =>
        {
            // Rebuild only current review rows under the lock. A stale key rejects the whole selection.
            var pending = catalog.Installs.Where(install => install.Enabled && install.AgentIds.Count > 0)
                .SelectMany(install => Summarize(access, catalog, install).PendingReviews())
                .ToDictionary(row => row.Key);

            foreach (var key in keys.Distinct())
            {
                if (!pending.TryGetValue(key, out var row))
                {
                    throw new InvalidOperationException("A hook changed after it was shown. Review hooks again.");
                }

                var install = Find(catalog, row.PluginId);
                var grant = new AgentPluginGrant
                {
                    PluginId = install.Id,
                    AgentId = row.AgentId,
                    ProjectId = install.ProjectId,
                    Origin = install.Origin,
                    Digest = install.Digest,
                    HandlerId = row.HandlerId
                };
                catalog.Grants = [.. catalog.Grants.Where(existing => !existing.Matches(install, row.AgentId, row.HandlerId)), grant];
                approved.Add(grant);
            }
        }, ct).ConfigureAwait(false);

        // Log approvals only after the entire batch has been saved.
        foreach (var grant in approved)
        {
            logger.LogInformation("Hook {HandlerId} of agent plugin {PluginId} at {Digest} approved for user {UserId}.",
                grant.HandlerId, grant.PluginId, grant.Digest, userId);
        }
    }

    public async Task RevokeHooksAsync(string userId, string pluginId, CancellationToken ct = default)
    {
        await CloseMcpAndUpdateAsync(userId, pluginId, catalog =>
        {
            var install = Find(catalog, pluginId);
            catalog.Grants = [.. catalog.Grants.Where(grant => !grant.SameScope(install))];
        }, ct, revokeOnly: true).ConfigureAwait(false);

        logger.LogInformation("Hook approvals of agent plugin {PluginId} revoked for user {UserId}.", pluginId, userId);
    }

    private void CancelHandlers(string userId, string pluginId)
    {
        if (_revocations.TryRemove(RevocationKey(userId, pluginId), out var revocation))
        {
            revocation.Cancel();
            revocation.Dispose();
        }
    }

    public async Task<IReadOnlyList<AgentPluginRunnableHandler>> ResolveHandlersAsync(
        string userId, string agentId, string? projectId, HookEventKind hookEvent, CancellationToken ct = default)
    {
        var catalog = await LoadAsync(userId, ct).ConfigureAwait(false);
        var handlers = new List<AgentPluginRunnableHandler>();

        foreach (var install in InScope(catalog, agentId, projectId))
        {
            // A skills-only package has no approved handler to check on each tool call.
            if (!ActiveGrants(catalog, install).Any(grant => grant.AgentId == agentId && !AgentPluginPackage.IsMcpComponent(grant.HandlerId)))
            {
                continue;
            }

            // A tool may still be editing this revision. Withhold execution without moving its grant.
            if (!IsCurrent(userId, install)) { continue; }

            var token = _revocations.GetOrAdd(RevocationKey(userId, install.Id), _ => new()).Token;

            var root = PackageRoot(userId, install);
            var package = ReadPackage(root);
            handlers.AddRange(package.Handlers
                .Where(handler => handler.Event == hookEvent && IsApproved(catalog, install, agentId, handler.Id))
                .Select(handler => new AgentPluginRunnableHandler(install, handler, package.Profile, root, DataFolder(userId, install), token)));
        }

        return handlers;
    }

    public async Task<AgentPackages> ResolvePackagesAsync(string userId, string agentId, string? projectId, CancellationToken ct = default)
    {
        var catalog = await LoadAsync(userId, ct).ConfigureAwait(false);
        var selected = InScope(catalog, agentId, projectId).ToArray();
        if (selected.Length == 0) { return new([], []); }

        var skills = new List<DiscoveredSkill>();
        var grants = new List<AllowedDirectory>();
        var result = new AgentPackages(skills, grants);
        var personalMode = (await permissions.GetGrantedAsync(userId, ct).ConfigureAwait(false)).Contains(UserPermissionKeys.ManageCustomSkills)
            ? WorkspaceAccessMode.ReadWrite : WorkspaceAccessMode.ReadOnly;

        // Disabling a component changes what runs, while selection grants the complete revision.
        foreach (var install in selected)
        {
            var (root, package) = await ResolveRevisionAsync(userId, install, ct).ConfigureAwait(false);
            if (install.PublicationId.HasValue && package is null) { continue; }

            // Capture the revision before the run receives its files or executable components.
            if (install.PublicationId.HasValue)
            {
                var key = PublicationKey(install.Id);
                var version = executions.GetConfigurationVersion(key);
                result.TrackUse += scope => scope.Track(executions, key, version);
            }

            var mode = install.PublicationId.HasValue ? WorkspaceAccessMode.ReadOnly : personalMode;
            grants.Add(new(root, install.Id, DirectorySourceKind.LocalPath, mode, $"/plugin-packages/{install.Id}"));
            grants.Add(new(DataFolder(userId, install), install.Id, DirectorySourceKind.LocalPath, WorkspaceAccessMode.ReadWrite, $"/plugin-data/{install.Id}"));

            // Keep invalid edits accessible for repair without exposing their components.
            if (package is null) { continue; }

            foreach (var skill in package.Skills.Where(skill => !install.DisabledSkills.Contains(skill.Name)))
            {
                skills.Add(new DiscoveredSkill
                {
                    Name = $"{install.Name}:{skill.Name}",
                    Description = skill.Description,
                    DirectoryPath = Path.Combine(root, skill.RelativePath)
                });
            }
        }

        return result;
    }

    public async Task<IReadOnlyList<string>> ResolveMcpServersAsync(string userId, string agentId, string? projectId, CancellationToken ct = default)
    {
        var catalog = await LoadAsync(userId, ct).ConfigureAwait(false);
        var servers = await RefreshMcpServersAsync(userId, catalog, ct).ConfigureAwait(false);
        var inScope = InScope(catalog, agentId, projectId).ToHashSet();
        return [.. servers.Where(server => inScope.Contains(server.Install) &&
            IsApproved(catalog, server.Install, agentId, server.HandlerId)).Select(server => server.Config.Id.ToString())];
    }

    public async Task<IReadOnlyList<HookContextEntry>> FilterEligibleAsync(string userId, string agentId, string? projectId, IReadOnlyList<HookContextEntry> entries, string? parentAgentId = null, CancellationToken ct = default)
    {
        if (entries.Count == 0) { return entries; }

        var catalog = await LoadAsync(userId, ct).ConfigureAwait(false);

        // Hash a revision once even when several retained entries use it.
        var revisions = new Dictionary<string, bool>(StringComparer.Ordinal);
        bool Current(AgentPluginInstall install)
        {
            if (!revisions.TryGetValue(install.Id, out var valid)) { revisions[install.Id] = valid = IsCurrent(userId, install); }

            return valid;
        }

        // Recheck each entry against the agent that issued it. A parent's grant applies only to SubagentStart.
        return [.. entries.Where(entry =>
        {
            var issuer = entry.Event == HookEventKind.SubagentStart ? parentAgentId ?? agentId : agentId;
            return InScope(catalog, issuer, projectId).Any(install => install.Id == entry.PackageId &&
                install.Origin == entry.Origin && install.Digest == entry.Revision &&
                IsApproved(catalog, install, issuer, entry.HandlerId) && Current(install));
        })];
    }

    // Personal and managed updates use the same package directory and approval identity.
    private void ApplyRevision(string userId, AgentPluginCatalog catalog, AgentPluginInstall published, string staging,
        AgentPluginPackage package, string digest)
    {
        // Repeating the same install publishes nothing new and keeps every user choice.
        var target = Path.Combine(PackagesRoot(userId), published.Id, digest);

        // An editable revision can still have its old digest as its folder name.
        if (Directory.Exists(target) && ComputeDigest(target) != digest)
        {
            Directory.Delete(target, recursive: true);
            _packages.TryRemove(target, out _);
        }

        if (!Directory.Exists(target))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            Directory.Move(staging, target);
            _packages[target] = package;
        }

        // Replacing an installed package requires fresh approval even when switching back to earlier code.
        if (published.Digest != "" && published.Digest != digest)
        {
            catalog.Grants = [.. catalog.Grants.Where(grant => !grant.SameScope(published) || grant.Digest != digest)];
        }

        published.Digest = digest;
        published.Version = package.Version;
        published.Profile = package.Profile;
    }

    private async Task<AgentPluginSummary> PublishAsync(string userId, string staging, string? name, string marketplace,
        string? projectId, bool acceptHooks, Action<AgentPluginInstall> apply, CancellationToken ct,
        AgentPluginPackage? package = null, string? digest = null, bool edited = false)
    {
        try
        {
            package ??= AgentPluginProfile.Load(staging);
            name ??= package.Name;
            if (package.Name != name) { throw new InvalidDataException($"The plugin manifest names {package.Name}, not {name}."); }

            digest ??= ComputeDigest(staging);
            var id = $"{name}@{marketplace}";
            AgentPluginInstall? published = null;
            var catalog = await CloseMcpAndUpdateAsync(userId, id, catalog =>
            {
                var install = catalog.Installs.FirstOrDefault(candidate => candidate.Id == id);

                // Skills use the plugin name across the user's catalog, regardless of agent or project.
                if (install is null && catalog.Installs.FirstOrDefault(candidate => candidate.Name == name) is { } existing)
                {
                    throw new InvalidOperationException($"{name} is already installed as {existing.Id}. Uninstall it before installing {id}.");
                }

                var previousOrigin = install?.Origin;
                published = install ?? new AgentPluginInstall { Id = id, Name = name, Marketplace = marketplace, ProjectId = projectId };
                apply(published);

                if (previousOrigin is not null && previousOrigin != published.Origin)
                {
                    throw new InvalidOperationException($"{id} is already installed from {previousOrigin}. Uninstall it first.");
                }

                ApplyRevision(userId, catalog, published, staging, package, digest);
                if (install is null) { catalog.Installs.Add(published); }

                foreach (var grant in catalog.Grants.Where(grant => acceptHooks && grant.Retained && grant.SameScope(published) && grant.Digest == digest))
                {
                    grant.Retained = false;
                }
            }, ct, digest, projectId).ConfigureAwait(false);
            logger.LogInformation("Agent plugin {PluginId} {Version} published at {Digest} for user {UserId}.", id, package.Version, digest, userId);
            return Summarize(await ReviewAccessAsync(userId, ct).ConfigureAwait(false), catalog, published!);
        }
        finally
        {
            // A failed refresh must leave the user's edited installation in place.
            if (!edited) { AgentPluginGitSource.TryDelete(staging); }
        }
    }

    // Resolve account permissions once for all packages in this request.
    private async Task<(UserServiceScope Scope, bool CanManage)> ReviewAccessAsync(string userId, CancellationToken ct)
    {
        var scope = await users.GetOrCreateScopeAsync(userId, ct).ConfigureAwait(false);
        return (scope, await scope.McpToolSettings.CanManageAsync(ct).ConfigureAwait(false));
    }

    // Editors and reviews show only selected agents still available to this account.
    private static IEnumerable<AgentDefinition> SelectedAgents(UserServiceScope scope, AgentPluginInstall install) =>
        scope.AppService.CustomAgentDefinitions.Prepend(scope.AppService.MainAgentDefinition)
            .Where(agent => install.AgentIds.Contains(agent.Id));

    private AgentPluginSummary Summarize((UserServiceScope Scope, bool CanManage) access, AgentPluginCatalog catalog, AgentPluginInstall install)
    {
        var (scope, canManage) = access;
        // An incomplete edit remains listed for repair, without any previously approved components.
        var publication = sharing.Plugins.GetValueOrDefault(install.Name)?.Source;
        var owner = scope.UserId == sharing.OperatorId;
        var current = IsCurrent(scope.UserId, install);
        var package = current ? ReadPackage(PackageRoot(scope.UserId, install))
            : new AgentPluginPackage(install.Name, install.Version, "", null, null, install.Profile, [], [], [],
                [new("Manifest", "Review the edited plugin files before using this package.")]);

        // A removed project still lists, by its ID, so its plugin can be found and uninstalled.
        var project = scope.ProjectsSettings.Projects.FirstOrDefault(candidate => candidate.Id == install.ProjectId);
        string Label(string names) => install.ProjectId is null ? names : $"{names} · {project?.Name ?? install.ProjectId}";
        var selected = SelectedAgents(scope, install).ToArray();
        var scopeLabel = Label(selected.Length == 0 ? "Unassigned" : string.Join(", ", selected.Select(agent => agent.Name)));

        AgentPluginHookSummary Row(string id, string eventName, string? matcher, string command, int timeout, string? reason,
            string? status = null, bool receivesPrompt = false) => new()
            {
                PluginId = install.Id,
                HandlerId = id,
                PluginName = package.Name,
                Source = install.Origin,
                Event = eventName,
                Matcher = matcher,
                Command = command,
                TimeoutSeconds = timeout,
                StatusMessage = status,
                Scope = scopeLabel,
                Device = Environment.MachineName,
                State = install.DisabledHandlers.Contains(id) ? "Disabled" : "Enabled",
                ReceivesPrompt = receivesPrompt,
                UnavailableReason = reason
            };

        // Each component has one package switch. Each selected agent has its own review.
        AgentPluginHookSummary[] hooks =
        [
            // Hooks run on the server's execution device, so a node-bound project never launches them.
            .. package.Handlers.Select(handler => Row(handler.Id, handler.Event.ToString(), handler.Matcher, handler.Command, handler.TimeoutSeconds,
                project?.NodeId is null ? null : "Plugin hooks do not run on projects that execute on a node.",
                handler.StatusMessage, handler.Event == HookEventKind.UserPromptSubmit)),
            .. package.McpServers.Select(server => Row(AgentPluginPackage.McpComponentId(server.Name), "McpServer", null,
                server.Endpoint ?? $"{server.Command} {string.Join(' ', server.Arguments ?? [])}", 0,
                McpUnavailableReason(server, canManage, !scope.McpToolSettings.UsesOperatorCatalog)))
        ];

        var reviews = selected.SelectMany(agent => hooks.Select(hook => hook with
        {
            AgentId = agent.Id,
            Scope = Label(agent.Name),
            Key = $"{install.PublicationId}|{install.Id}|{install.Origin}|{install.Digest}|{install.ProjectId}|{agent.Id}|{hook.HandlerId}",
            State = hook.State == "Disabled" ? "Disabled" : IsApproved(catalog, install, agent.Id, hook.HandlerId) ? "Approved" : "Pending",
            Change = catalog.Grants.Any(grant => grant.AgentId == agent.Id && grant.SameScope(install) && grant.HandlerId == hook.HandlerId) ? "Changed" : "New"
        }));

        return new AgentPluginSummary
        {
            IsShared = owner && publication?.Id == install.Id,
            IsManaged = install.PublicationId.HasValue,
            HasConflict = !owner && publication is not null && !install.PublicationId.HasValue,
            SyncFailed = install.PublicationId.HasValue && !current,
            Id = install.Id,
            Name = package.Name,
            Version = install.Version,
            Description = package.Description,
            Publisher = package.Publisher,
            Website = package.Website,
            Profile = install.Profile,
            Origin = install.Origin,
            CatalogUrl = install.CatalogUrl,
            Revision = install.Revision,
            PinnedRevision = install.PinnedRevision,
            AgentIds = [.. selected.Select(agent => agent.Id)],
            ProjectId = install.ProjectId,
            ProjectName = project?.Name ?? install.ProjectId,
            Scope = scopeLabel,
            Enabled = install.Enabled,
            Skills = package.Skills.Select(skill => new AgentPluginSkillSummary(skill.Name, skill.Description, !install.DisabledSkills.Contains(skill.Name))).ToArray(),
            Unsupported = package.Unsupported,
            UninstallCommand = install.PublicationId.HasValue ? "" : $"oscova plugins uninstall {install.Id}",
            Hooks = hooks,
            Reviews = [.. reviews]
        };
    }

    private async Task ValidateProjectAsync(string userId, string? projectId, CancellationToken ct)
    {
        if (projectId is null) { return; }

        var scope = await users.GetOrCreateScopeAsync(userId, ct).ConfigureAwait(false);
        await scope.ProjectAccess.AuthorizeAsync(projectId, ct).ConfigureAwait(false);
    }

    private async Task<string> RequireApprovedOriginAsync(string userId, string url, CancellationToken ct) =>
        RequireApprovedOrigin(url, await permissions.IsOperatorAsync(userId, ct).ConfigureAwait(false));

    // The operator installs from any GitHub repository. Other accounts install only from operator-approved skill sources.
    private string RequireApprovedOrigin(string url, bool isOperator)
    {
        var origin = AgentPluginGitSource.Canonicalize(url)
            ?? throw new ArgumentException("Use an HTTPS github.com repository URL such as https://github.com/owner/repo.");
        if (isOperator ||
            sources.Sources.Any(source => AgentPluginGitSource.Canonicalize($"https://github.com/{source.Owner}/{source.Repo}") == origin))
        {
            return origin;
        }

        logger.LogInformation("Agent plugin source {Origin} refused: not an operator-approved skill source.", origin);
        throw new UnauthorizedAccessException($"{origin} is not an approved source. Ask the operator to add it under Settings, Skills, Sources.");
    }

    // Catalog sources are a relative path, or an object naming a URL, GitHub repository or Git subdirectory.
    private static (string Origin, string Path, string? Ref, string? Pin) ResolveSource(JsonNode? source, string catalogOrigin)
    {
        if (source is JsonValue relative)
        {
            var path = ((string?)relative ?? "").Trim();
            path = path.StartsWith("./", StringComparison.Ordinal) ? path[2..] : path;
            return (catalogOrigin, path.TrimEnd('/'), null, null);
        }

        var url = (string?)source?["url"] ?? ((string?)source?["repo"] is { } repo ? $"https://github.com/{repo}" : null)
            ?? throw new InvalidDataException("The catalog entry has no supported source.");
        return (AgentPluginGitSource.Canonicalize(url) ?? throw new ArgumentException($"{url} is not an HTTPS github.com repository."),
            ((string?)source!["path"] ?? "").Trim('/'), (string?)source["ref"], (string?)source["sha"]);
    }

    private async Task<AgentPluginSummary> ChangeAsync(string userId, string pluginId, Action<AgentPluginInstall> change, CancellationToken ct)
    {
        var catalog = await UpdateCatalogAsync(userId, catalog => change(Find(catalog, pluginId)), ct).ConfigureAwait(false);
        logger.LogInformation("Agent plugin {PluginId} settings changed for user {UserId}.", pluginId, userId);
        return Summarize(await ReviewAccessAsync(userId, ct).ConfigureAwait(false), catalog, Find(catalog, pluginId));
    }

    private Task<AgentPluginCatalog> UpdateCatalogAsync(string userId, Action<AgentPluginCatalog> change, CancellationToken ct) =>
        UpdateCatalogAsync(userId, catalog =>
        {
            change(catalog);
            return Task.CompletedTask;
        }, ct);

    private async Task<AgentPluginCatalog> UpdateCatalogAsync(string userId, Func<AgentPluginCatalog, Task> change, CancellationToken ct)
    {
        await sharing.GetCatalogAsync(ct).ConfigureAwait(false);
        AgentPluginCatalog catalog;
        await _gate.WaitAsync(ct).ConfigureAwait(false);

        try
        {
            // Keep readers on the last saved snapshot until every change has passed validation.
            catalog = await ReadCatalogAsync(userId, ct).ConfigureAwait(false);
            await change(catalog).ConfigureAwait(false);
            await settings.SaveSettingsAsync(userId, SettingsKey, Yaml.Serialize(catalog), ct).ConfigureAwait(false);
            _catalogs[userId] = catalog;
        }
        finally { _gate.Release(); }

        // The MCP hub releases idle connections whose definition left this list, so busy calls finish first.
        await RefreshMcpServersAsync(userId, catalog, ct).ConfigureAwait(false);
        return catalog;
    }

    private async Task<AgentPluginCatalog> CloseMcpAndUpdateAsync(string userId, string pluginId, Action<AgentPluginCatalog> change,
        CancellationToken ct, string? incomingDigest = null, string? projectId = null, bool revokeOnly = false)
    {
        var scope = await users.GetOrCreateScopeAsync(userId, ct).ConfigureAwait(false);
        var catalog = await LoadAsync(userId, ct).ConfigureAwait(false);

        // Disconnect retiring servers before changing their package. Windows holds a running server's working directory open.
        await executions.ChangeConfigurationAsync(() =>
        {
            // Reject a project change before interrupting any calls. Omission keeps the current project.
            var install = _catalogs[userId].Installs.FirstOrDefault(candidate => candidate.Id == pluginId);
            if (install is null) { return []; }

            if (!revokeOnly) { RequirePersonal(install); }

            if (projectId is not null && projectId != install.ProjectId)
            {
                var project = scope.ProjectsSettings.Projects.FirstOrDefault(item => item.Id == install.ProjectId);
                throw new InvalidOperationException($"{pluginId} has scope {project?.Name ?? install.ProjectId ?? "all projects"}. Uninstall it and reinstall to change the project.");
            }

            if (install.Digest == incomingDigest && ComputeDigest(PackageRoot(userId, install)) == incomingDigest) { return []; }

            CancelHandlers(userId, pluginId);
            return ServerKeys(scope, install);
        }, async () =>
        {
            catalog = await UpdateCatalogAsync(userId, change, ct).ConfigureAwait(false);
            if (incomingDigest is null) { return; }

            // The saved catalog now points to the replacement, so its predecessors can be removed.
            RemovePreviousRevisions(userId, pluginId, incomingDigest);
        }, confirmed: true, ct).ConfigureAwait(false);

        return catalog;
    }

    // Only previously loaded servers can hold a connection to the retired revision.
    private string[] ServerKeys(UserServiceScope scope, AgentPluginInstall install) =>
        _packages.TryGetValue(PackageRoot(scope.UserId, install), out var previous)
            ? [.. previous.McpServers.Select(server => scope.McpToolSettings.GetResourceKey(McpServerId(scope.UserId, install, server.Name)))]
            : [];

    private void RemovePreviousRevisions(string userId, string pluginId, string incomingDigest)
    {
        foreach (var folder in Directory.EnumerateDirectories(Path.Combine(PackagesRoot(userId), pluginId)).Where(folder => Path.GetFileName(folder) != incomingDigest))
        {
            _packages.TryRemove(folder, out _);
            AgentPluginGitSource.TryDelete(folder);
        }
    }

    // An incomplete edit cannot authorize execution or prevent other installations from loading.
    private string? ReadDigest(string root)
    {
        try { return ComputeDigest(root); }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Plugin files unavailable. {ExceptionType}: {ExceptionStackTrace}", ex.GetType().Name, ex.StackTrace);
            return null;
        }
    }

    private bool IsCurrent(string userId, AgentPluginInstall install) =>
        IsPublished(install) && ReadDigest(PackageRoot(userId, install)) == install.Digest;

    // Retained callbacks must stop using a withdrawn or replaced snapshot before disk cleanup.
    private bool IsPublished(AgentPluginInstall install) =>
        !install.PublicationId.HasValue ||
        (sharing.Plugins.TryGetValue(install.Name, out var entry) &&
         entry.Source.PublicationId == install.PublicationId && entry.Source.Id == install.Id && entry.Source.Digest == install.Digest);

    // Publish completed edits during composition and review. Per-tool hooks keep the current mount stable.
    private async Task<(string Root, AgentPluginPackage? Package)> ResolveRevisionAsync(string userId, AgentPluginInstall install, CancellationToken ct)
    {
        var root = PackageRoot(userId, install);
        var digest = ReadDigest(root);
        // Only personal edits can become a new revision.
        if (digest is null || !IsPublished(install) || (install.PublicationId.HasValue && digest != install.Digest)) { return (root, null); }

        if (digest == install.Digest) { return (root, ReadPackage(root)); }

        try
        {
            var package = AgentPluginProfile.Load(root);
            await PublishAsync(userId, root, install.Name, install.Marketplace, install.ProjectId, false,
                _ => { }, ct, package, digest, edited: true).ConfigureAwait(false);
            return (PackageRoot(userId, Find(_catalogs[userId], install.Id)), package);
        }
        catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or IOException or ArgumentException)
        {
            logger.LogWarning("Edited plugin {PluginId} is unavailable. {ExceptionType}: {ExceptionStackTrace}",
                install.Id, ex.GetType().Name, ex.StackTrace);
            return (root, null);
        }
    }

    private async Task<AgentPluginCatalog> LoadCurrentAsync(string userId, CancellationToken ct)
    {
        var catalog = await LoadAsync(userId, ct).ConfigureAwait(false);

        // Only personal edits need a new revision. Summarize checks the published files before use.
        foreach (var install in catalog.Installs.Where(item => !item.PublicationId.HasValue && item.Enabled && item.AgentIds.Count > 0))
        {
            await ResolveRevisionAsync(userId, install, ct).ConfigureAwait(false);
        }

        return _catalogs[userId];
    }

    private async Task<AgentPluginCatalog> LoadAsync(string userId, CancellationToken ct)
    {
        if (_catalogs.TryGetValue(userId, out var cached) && !NeedsDelivery(userId, cached)) { return cached; }

        await sharing.GetCatalogAsync(ct).ConfigureAwait(false);
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_catalogs.TryGetValue(userId, out cached) && !NeedsDelivery(userId, cached)) { return cached; }

            return _catalogs[userId] = await ReadCatalogAsync(userId, ct).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    private async Task<AgentPluginCatalog> ReadCatalogAsync(string userId, CancellationToken ct)
    {
        var yaml = await settings.GetSettingsAsync(userId, SettingsKey, ct).ConfigureAwait(false);
        AgentPluginCatalog catalog = string.IsNullOrWhiteSpace(yaml) ? new() : Yaml.Deserialize<AgentPluginCatalog>(yaml) ?? new();

        // Both reads and edits start from the current publications under the catalog gate.
        await SynchronizeAsync(userId, catalog, ct).ConfigureAwait(false);
        return catalog;
    }

    private static IEnumerable<AgentPluginInstall> InScope(AgentPluginCatalog catalog, string agentId, string? projectId) =>
        catalog.Installs.Where(install => install.Enabled && install.AgentIds.Contains(agentId) && (install.ProjectId is null || install.ProjectId == projectId));

    private static bool HasHook(AgentPluginPackage package, string id) =>
        package.Handlers.Any(handler => handler.Id == id) || package.McpServers.Any(server => AgentPluginPackage.McpComponentId(server.Name) == id);

    /// <summary>Publishes the account's approved plugin MCP servers.</summary>
    private async Task<(AgentPluginInstall Install, string HandlerId, McpServerConfig Config)[]> RefreshMcpServersAsync(string userId, AgentPluginCatalog catalog, CancellationToken ct)
    {
        var mcp = (await users.GetOrCreateScopeAsync(userId, ct).ConfigureAwait(false)).McpToolSettings;
        var canManage = await mcp.CanManageAsync(ct).ConfigureAwait(false);
        // Unselected installations have no executable contribution to this account.
        var servers = catalog.Installs.Where(install => install.Enabled && install.AgentIds.Count > 0 &&
                ActiveGrants(catalog, install).Any(grant => AgentPluginPackage.IsMcpComponent(grant.HandlerId)) &&
                IsCurrent(userId, install))
            .SelectMany(install => ReadPackage(PackageRoot(userId, install)).McpServers
                .Where(server => install.AgentIds.Any(agent => IsApproved(catalog, install, agent, AgentPluginPackage.McpComponentId(server.Name))) &&
                    McpUnavailableReason(server, canManage, !mcp.UsesOperatorCatalog) is null)
                .Select(server => (Install: install, HandlerId: AgentPluginPackage.McpComponentId(server.Name), Config: ToMcpConfig(userId, install, server))))
            .ToArray();
        mcp.PluginServers = [.. servers.Select(server => server.Config)];
        return servers;
    }

    // The same rules as a personal MCP connection: the grant, and only the operator runs a program on the server.
    private static string? McpUnavailableReason(McpServerConfig server, bool canManage, bool isOperator) =>
        !canManage ? "Your account needs permission to manage personal MCP connections."
        : server.Command is not null && !isOperator ? "Only the operator can run a plugin's MCP program on the server."
        : null;

    // Package variables expand in the declaration, since MCP programs start without a shell.
    private McpServerConfig ToMcpConfig(string userId, AgentPluginInstall install, McpServerConfig server)
    {
        var root = PackageRoot(userId, install);
        var variables = AgentPluginProfile.Find(ReadPackage(root).Profile)!.BuildEnvironment(root, DataFolder(userId, install), null);
        string Expand(string value) => AgentPluginProfile.Expand(value, variables);
        var config = server.Clone();
        // A retained MCP function may be called again within the turn that edited its package.
        config.ValidatePackage = () =>
        {
            if (!IsCurrent(userId, install))
            {
                throw new InvalidOperationException("Plugin files changed. Review the new revision before running its server.");
            }
        };
        config.Id = McpServerId(userId, install, server.Name);
        config.Name = $"{install.Name}-{server.Name}";
        config.Endpoint = config.Endpoint is { } url ? Expand(url) : null;
        config.Command = config.Command is { } command ? Expand(command) : null;
        config.Arguments = config.Arguments?.Select(Expand).ToList();
        config.WorkingDirectory = config.WorkingDirectory is { } cwd ? Path.Combine(root, Expand(cwd)) : root;
        config.EnvironmentVariables = variables.ToDictionary(variable => variable.Key, string? (variable) => variable.Value);

        foreach (var (key, value) in server.EnvironmentVariables ?? new Dictionary<string, string?>())
        {
            config.EnvironmentVariables[key] = value is null ? null : Expand(value);
        }

        return config;
    }

    // A stable ID per install and server keeps one connection identity across revisions, as usage and audit records persist it.
    private static Guid McpServerId(string userId, AgentPluginInstall install, string serverName) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes($"{userId}/{install.Id}/{serverName}")).AsSpan(0, 16));

    // Only grants for selected agents and enabled components can require a package read.
    private static IEnumerable<AgentPluginGrant> ActiveGrants(AgentPluginCatalog catalog, AgentPluginInstall install) =>
        catalog.Grants.Where(grant => !grant.Retained && grant.SameScope(install) && grant.Digest == install.Digest &&
            install.AgentIds.Contains(grant.AgentId) && !install.DisabledHandlers.Contains(grant.HandlerId));

    private static bool IsApproved(AgentPluginCatalog catalog, AgentPluginInstall install, string agentId, string handlerId) =>
        ActiveGrants(catalog, install).Any(grant => grant.AgentId == agentId && grant.HandlerId == handlerId);

    private static AgentPluginInstall Find(AgentPluginCatalog catalog, string pluginId) =>
        catalog.Installs.FirstOrDefault(install => install.Id == pluginId)
        ?? throw new KeyNotFoundException($"Agent plugin {pluginId} is not installed. List plugins with 'oscova plugins list --type agent'.");

    private AgentPluginPackage ReadPackage(string root) =>
        _packages.GetOrAdd(root, AgentPluginProfile.Load);

    /// <summary>Hashes every relative path and file byte in a stable order.</summary>
    internal static string ComputeDigest(string root)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        // Hash only contained files from this revision, including edits made through the shell.
        var files = new WorkspaceFileAccess(() => [new(root, "Plugin", DirectorySourceKind.LocalPath, WorkspaceAccessMode.ReadOnly)]);
        foreach (var file in WorkspaceFileAccess.EnumeratePackageFiles(files, root)
            .Select(file => (Full: file, Relative: PathHelper.ToSlashSeparatedRelativePath(Path.GetRelativePath(root, file))))
            .OrderBy(file => file.Relative, StringComparer.Ordinal))
        {
            hash.AppendData(Encoding.UTF8.GetBytes(file.Relative + "\0"));
            using var input = files.OpenRead(file.Full);
            hash.AppendData(SHA256.HashData(input));
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset())[..16];
    }

    private static string RevocationKey(string userId, string pluginId) => $"{userId}/{pluginId}";
    // Only the package tree is replaced on update or removed on uninstall.
    private string PackagesRoot(string userId) => Path.Combine(directories.GetUserDirectoryPath(userId), UserFileNames.PluginPackagesDirectory);
    private string PackageRoot(string userId, AgentPluginInstall install) => Path.Combine(PackagesRoot(userId), install.Id, install.Digest);
    private string DataFolder(string userId, AgentPluginInstall install) =>
        Directory.CreateDirectory(Path.Combine(directories.GetUserDirectoryPath(userId), UserFileNames.PluginDataDirectory, install.Id)).FullName;
    private string StagingFolder(string userId) => Path.Combine(PackagesRoot(userId), ".staging", Guid.NewGuid().ToString("N"));
}
