using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Oscova.Agents.Conversations;
using Oscova.Agents.Core;
using Oscova.Agents.Core.ApiContracts.Common;
using Oscova.Agents.Core.Conversation;
using Oscova.Agents.Core.Interfaces;
using Oscova.Agents.Core.Notifications;
using Oscova.Agents.Core.Settings;
using Oscova.Agents.Core.Tasks;
using Oscova.Agents.Core.ToolGovernance;
using Oscova.Agents.FileBackups;
using Oscova.Agents.Infrastructure.AgentPlugins;
using Oscova.Agents.Infrastructure.Conversations;
using Oscova.Agents.Infrastructure.Library;
using Oscova.Agents.Infrastructure.Memory;
using Oscova.Agents.Infrastructure.Tasks;
using Oscova.Agents.Infrastructure.Toolsets;
using Oscova.Agents.Llm;
using Oscova.Agents.Policies;
using Oscova.Agents.Secrets;
using Oscova.Agents.Settings;
using Oscova.Agents.Tasks;
using Oscova.Agents.Utils;
using YamlDotNet.RepresentationModel;

namespace Oscova.Agents.Infrastructure.Users;

/// <summary>
/// Converts a user's plaintext record files from display names to ids once, at the first unlock after the upgrade,
/// then grants the main agent the shared folder once.
/// </summary>
/// <remarks>
/// Names can only be matched to ids from the user's decrypted catalogs, so the step waits for the vault key.
/// Each store rewrites its own file under its write gate, because runs may write as soon as the key is available.
/// </remarks>
public sealed class RecordFormatMigration(
    IAppSettingsRepository settingsRepository,
    ILoggerFactory loggerFactory,
    IAgentCatalog agentCatalog,
    IEgressAuditStore egressAuditStore,
    IMetricsEventStore metricsEventStore,
    INotificationInbox notificationInbox,
    IToolQuotaUsageStore toolQuotaUsageStore,
    IUserPermissionService permissions,
    IUserDirectoryService userDirectories,
    IUserFileBackupService fileBackups,
    IContentProtector protector,
    ILogger<RecordFormatMigration> logger)
{
    private const int IdsOnlyVersion = 1;
    private const int SharedFolderGrantVersion = 2;
    private const int ModelProviderOptionsVersion = 3;

    private const int ChatArchiveVersion = 4;
    private const int MergedDreamingVersion = 5;
    private const int StandardFilePurposeVersion = 6;
    private const int ChatToolLearningVersion = 7;
    private const int AutoArchiveVersion = 8;
    private const int KnowledgeToolsVersion = 9;
    private const int EncryptedInboxVersion = 10;
    private const int PluginStorageVersion = 11;
    private const int PluginSelectionVersion = 12;
    private const int PackageToolsVersion = 13;
    private const int RunConditionVersion = 14;
    private const int AnthropicOutputLimitVersion = 15;
    private const int ReasoningEffortNamesVersion = 16;

    // Folder key of the retired Reflection task, kept only to remove it from older installs.
    private const string RetiredReflectionTask = "reflection";

    // Retired memory prompt and to-do folder, kept only to move older installs to the knowledge folder.
    private const string RetiredMemoryPrompt = "prompts/memory-system.md.enc";
    private const string RetiredBacklogDirectory = "backlog";

    private static readonly string[] KnowledgeTools =
    [
        ToolNaming.BuildToolsetQualifiedName<KnowledgeToolset>(nameof(KnowledgeToolset.FindAsync)),
        ToolNaming.BuildToolsetQualifiedName<KnowledgeToolset>(nameof(KnowledgeToolset.ReadAsync)),
        ToolNaming.BuildToolsetQualifiedName<KnowledgeToolset>(nameof(KnowledgeToolset.SaveAsync)),
        ToolNaming.BuildToolsetQualifiedName<KnowledgeToolset>(nameof(KnowledgeToolset.DeleteAsync))
    ];

    // The 14 retired memory, notes and to-do tools, kept only to map older agents, tasks and policies to the knowledge tools.
    private static readonly Dictionary<string, string> RetiredKnowledgeTools = new(StringComparer.OrdinalIgnoreCase)
    {
        ["memory__find"] = KnowledgeTools[0],
        ["memory__read"] = KnowledgeTools[1],
        ["memory__read_daily"] = KnowledgeTools[1],
        ["memory__save"] = KnowledgeTools[2],
        ["memory__save_daily"] = KnowledgeTools[2],
        ["memory__forget"] = KnowledgeTools[3],
        ["notes__find"] = KnowledgeTools[0],
        ["notes__read"] = KnowledgeTools[1],
        ["notes__save"] = KnowledgeTools[2],
        ["notes__forget"] = KnowledgeTools[3],
        ["backlog__list"] = KnowledgeTools[0],
        ["backlog__save"] = KnowledgeTools[2],
        ["backlog__complete"] = KnowledgeTools[2],
        ["backlog__remove"] = KnowledgeTools[3]
    };

    /// <summary>Runs each pending step once; a failure is logged and retried at the next unlock.</summary>
    public async Task<bool> RunAsync(UserServiceScope scope, CancellationToken ct = default)
    {
        var settings = new RecordFormatSettings(settingsRepository, scope.UserId, loggerFactory);
        try
        {
            await settings.LoadAsync().ConfigureAwait(false);
            if (settings.Version < IdsOnlyVersion)
            {
                await ConvertNamesToIdsAsync(scope, ct).ConfigureAwait(false);
                settings.Version = IdsOnlyVersion;
                await settings.SaveAsync().ConfigureAwait(false);
            }

            if (settings.Version < SharedFolderGrantVersion)
            {
                // The shared folder permission still decides whether the main agent's grant applies.
                scope.AppService.MainAgentDefinition.IsSharedFolderEnabled = true;
                await scope.AppService.SaveMainAgentAsync().ConfigureAwait(false);
                settings.Version = SharedFolderGrantVersion;
                await settings.SaveAsync().ConfigureAwait(false);
            }

            if (settings.Version < ModelProviderOptionsVersion)
            {
                // The owning store rewrites only personal definitions and preserves encrypted storage.
                await scope.ModelProviderSettings.SaveAsync().ConfigureAwait(false);
                settings.Version = ModelProviderOptionsVersion;
                await settings.SaveAsync().ConfigureAwait(false);
            }

            if (settings.Version < ChatArchiveVersion)
            {
                // Older encrypted summaries already encode an active chat by omitting its archive date.
                await scope.ChatThreadRepository.GetThreadsAsync(scope.UserId, ct).ConfigureAwait(false);
                settings.Version = ChatArchiveVersion;
                await settings.SaveAsync().ConfigureAwait(false);
            }

            if (settings.Version < MergedDreamingVersion)
            {
                // Dreaming keeps the agent's lessons now, so Reflection goes with its run history.
                var tasks = await scope.AgentTaskRepository.GetTasksByUserAsync(scope.UserId, ct).ConfigureAwait(false);
                foreach (var reflection in tasks.Where(task => task.InstructionSource == RetiredReflectionTask))
                {
                    await scope.TaskManagementService.DeleteAsync(reflection.Id, ct).ConfigureAwait(false);
                }

                settings.Version = MergedDreamingVersion;
                await settings.SaveAsync().ConfigureAwait(false);
            }

            if (settings.Version < StandardFilePurposeVersion)
            {
                // Managed .enc files move to the standard purpose so every encrypted-file reader can open them.
                await ((AgentTaskRepository)scope.AgentTaskRepository).MigrateSessionPurposeAsync(scope.UserId, ct).ConfigureAwait(false);
                await ((ChatThreadRepository)((BrowserChatThreadRepository)scope.ChatThreadRepository).Inner)
                    .MigrateSessionPurposeAsync(scope.UserId, ct).ConfigureAwait(false);
                if (scope.BrowserWorkspace is { } browser) { await browser.MigrateStatePurposeAsync(ct).ConfigureAwait(false); }

                await ((LibraryIndexingService)scope.LibraryIndexingService).MigrateManifestPurposeAsync(ct).ConfigureAwait(false);
                await ((ChatMemoryService)scope.ChatMemoryService).MigrateManifestPurposeAsync(ct).ConfigureAwait(false);
                settings.Version = StandardFilePurposeVersion;
                await settings.SaveAsync().ConfigureAwait(false);
            }

            if (settings.Version < ChatToolLearningVersion)
            {
                await ResetLearningTasksAsync(scope, ct).ConfigureAwait(false);
                settings.Version = ChatToolLearningVersion;
                await settings.SaveAsync().ConfigureAwait(false);
            }

            if (settings.Version < AutoArchiveVersion)
            {
                // Older encrypted rows deserialize as manual with no restore date. Validate them before enabling maintenance.
                await scope.ChatThreadRepository.GetThreadsAsync(scope.UserId, ct).ConfigureAwait(false);
                await scope.UiSettings.SaveAsync().ConfigureAwait(false);
                settings.Version = AutoArchiveVersion;
                await settings.SaveAsync().ConfigureAwait(false);
            }

            if (settings.Version < KnowledgeToolsVersion)
            {
                await MoveToKnowledgeFolderAsync(scope, ct).ConfigureAwait(false);
                settings.Version = KnowledgeToolsVersion;
                await settings.SaveAsync().ConfigureAwait(false);
            }

            if (settings.Version < EncryptedInboxVersion)
            {
                notificationInbox.EncryptForUser(scope.UserId);
                settings.Version = EncryptedInboxVersion;
                await settings.SaveAsync().ConfigureAwait(false);
            }

            if (settings.Version < PluginStorageVersion)
            {
                // Data can outlive an uninstalled package. Move each tree independently so a retry skips completed moves.
                var home = userDirectories.GetUserDirectoryPath(scope.UserId);
                MovePluginFolder(home, Path.Combine(UserFileNames.SkillsDirectory, ".plugins"), UserFileNames.PluginPackagesDirectory);
                MovePluginFolder(home, "plugin-data", UserFileNames.PluginDataDirectory);
                settings.Version = PluginStorageVersion;
                await settings.SaveAsync().ConfigureAwait(false);
            }

            if (settings.Version < PluginSelectionVersion)
            {
                await MigratePluginSelectionsAsync(scope.UserId, ct).ConfigureAwait(false);
                settings.Version = PluginSelectionVersion;
                await settings.SaveAsync().ConfigureAwait(false);
            }

            // Add only the new selections once so a later unlock respects manual removal.
            if (settings.Version < PackageToolsVersion)
            {
                var main = await scope.AgentDefinitionStore.GetMainAgentAsync(scope.UserId, ct).ConfigureAwait(false);
                if (main is not null)
                {
                    var tools = new[] { SkillAuthoringToolset.ImportToolName, AgentPluginToolset.AssignToolName };
                    var missing = tools.Except(main.AllowedToolNames, StringComparer.OrdinalIgnoreCase).ToArray();
                    if (missing.Length > 0)
                    {
                        main.AllowedToolNames = [.. main.AllowedToolNames, .. missing];
                        await scope.AgentDefinitionStore.SaveAgentAsync(scope.UserId, main, ct).ConfigureAwait(false);
                    }
                }

                settings.Version = PackageToolsVersion;
                await settings.SaveAsync().ConfigureAwait(false);
            }

            if (settings.Version < RunConditionVersion)
            {
                await AdoptRunConditionsAsync(scope, ct).ConfigureAwait(false);
                settings.Version = RunConditionVersion;
                await settings.SaveAsync().ConfigureAwait(false);
            }

            // Earlier Anthropic presets saved an 8192-token limit that cut long replies. Blank uses the model's own maximum.
            if (settings.Version < AnthropicOutputLimitVersion)
            {
                var limited = scope.ModelProviderSettings.OwnedProviders
                    .Where(provider => provider.Type == ModelProviderKeys.Anthropic && provider.ChatOptions.MaxOutputTokens == 8192)
                    .ToList();
                if (limited.Count > 0)
                {
                    limited.ForEach(provider => provider.ChatOptions.MaxOutputTokens = null);
                    await scope.ModelProviderSettings.SaveAsync().ConfigureAwait(false);
                }

                settings.Version = AnthropicOutputLimitVersion;
                await settings.SaveAsync().ConfigureAwait(false);
            }

            if (settings.Version < ReasoningEffortNamesVersion)
            {
                foreach (var provider in scope.ModelProviderSettings.OwnedProviders) { UseProviderEffortName(provider); }

                await scope.ModelProviderSettings.SaveAsync().ConfigureAwait(false);
                settings.Version = ReasoningEffortNamesVersion;
                await settings.SaveAsync().ConfigureAwait(false);
            }

            return true;
        }
        catch (Exception ex)
        {
            // Failing here would fail the unlock, so the step logs and stays pending for the next unlock.
            logger.LogError(ex, "Record format upgrade to version {Version} failed for user {UserId}.", settings.Version + 1, scope.UserId);
            return false;
        }
    }

    // Saves the provider's own level name, so every provider keeps sending the effort it sent before the upgrade.
    private static void UseProviderEffortName(ModelProviderConfig provider)
    {
        provider.ReasoningEffort = (provider.ReasoningEffort, provider.Type) switch
        {
            ("ExtraHigh", ModelProviderKeys.DeepSeek) => "max",
            ("ExtraHigh", _) => "xhigh",
            // These types sent medium for a ticked provider without a saved level.
            (null, ModelProviderKeys.OpenAI or ModelProviderKeys.Groq or ModelProviderKeys.OpenRouter or ModelProviderKeys.NvidiaNim
                or ModelProviderKeys.OpenAICompatible) when provider.SupportsThinking => "medium",
            var (saved, _) => saved?.ToLowerInvariant()
        };

        // These types sent a saved level even with the checkbox clear. A level now needs the checkbox.
        provider.SupportsThinking |= provider.ReasoningEffort is not null
            && provider.Type is ModelProviderKeys.OpenAI or ModelProviderKeys.Anthropic or ModelProviderKeys.Google;
    }

    // Daily Memory and Dreaming now read chats with tools, so both take the new default instruction and tools.
    private static async Task ResetLearningTasksAsync(UserServiceScope scope, CancellationToken ct)
    {
        foreach (var task in await scope.AgentTaskRepository.GetTasksByUserAsync(scope.UserId, ct).ConfigureAwait(false))
        {
            if (!ResetLearningScope(task)) { continue; }

            task.InstructionMode = InstructionSelection.Default;
            task.Instruction = string.Empty;
            await scope.AgentTaskRepository.SaveTaskAsync(task, ct).ConfigureAwait(false);
        }
    }

    // Gives a learning task the current reserved tools and returns whether the task is one.
    // A task that uses its agent's settings keeps them; a task with its own scope keeps its Local-only choice.
    private static bool ResetLearningScope(AgentTaskDefinition task)
    {
        var runScope = task.InstructionSource switch
        {
            WellKnownTasks.DailyMemory => ReservedTaskRunScopes.DailyMemory(),
            WellKnownTasks.Dreaming => ReservedTaskRunScopes.Dreaming(),
            _ => null
        };
        if (runScope is null) { return false; }

        if (task.RunScope is not null)
        {
            runScope.IsLocalOnly = task.RunScope.IsLocalOnly;
            task.RunScope = runScope;
        }

        return true;
    }

    // Saved task files are never reseeded, so the seeded tasks adopt their run condition here once.
    // The learning tasks also drop the tools their instruction no longer calls, and the main agent
    // that can author tasks gets the lookup its task tools point to. A later removal of either is kept.
    private static async Task AdoptRunConditionsAsync(UserServiceScope scope, CancellationToken ct)
    {
        foreach (var task in await scope.AgentTaskRepository.GetTasksByUserAsync(scope.UserId, ct).ConfigureAwait(false))
        {
            if (ReservedTaskRunScopes.RunCondition(task.InstructionSource) is not { } condition) { continue; }

            task.RunCondition = condition;
            ResetLearningScope(task);
            await scope.AgentTaskRepository.SaveTaskAsync(task, ct).ConfigureAwait(false);
        }

        var main = await scope.AgentDefinitionStore.GetMainAgentAsync(scope.UserId, ct).ConfigureAwait(false);
        var create = ToolNaming.BuildToolsetQualifiedName<AgentTaskToolset>(nameof(AgentTaskToolset.CreateTaskAsync));
        var lookup = ToolNaming.BuildToolsetQualifiedName<TemplateToolset>(nameof(TemplateToolset.ListAsync));
        if (main?.AllowedToolNames.Contains(create, StringComparer.OrdinalIgnoreCase) != true ||
            main.AllowedToolNames.Contains(lookup, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        main.AllowedToolNames = [.. main.AllowedToolNames, lookup];
        // The lookup stays visible wherever task creation is, so a small model reaches it without a tool search.
        if (main.PinnedToolNames.Contains(create, StringComparer.OrdinalIgnoreCase)) { main.PinnedToolNames = [.. main.PinnedToolNames, lookup]; }

        await scope.AgentDefinitionStore.SaveAgentAsync(scope.UserId, main, ct).ConfigureAwait(false);
    }

    // Memory and to-dos move into the knowledge workspace, and agents, tasks and prompts move to the knowledge tools.
    private async Task MoveToKnowledgeFolderAsync(UserServiceScope scope, CancellationToken ct)
    {
        var userRoot = userDirectories.GetUserDirectoryPath(scope.UserId);
        var knowledge = Path.Combine(UserFileNames.WorkspaceDirectory, UserFileNames.KnowledgeWorkspaceDirectory);

        // The chat and Library search indexes stay. SQLite keeps -wal and -shm files beside vectors.db.
        MoveFolder(userRoot, UserFileNames.MemoryDirectory, Path.Combine(knowledge, UserFileNames.MemoryDirectory),
            name => name.StartsWith("vectors.db", StringComparison.OrdinalIgnoreCase) ||
                name.Equals(UserFileNames.LibraryIndexManifestFile, StringComparison.OrdinalIgnoreCase) ||
                name.Equals("chat-memory-index.json.enc", StringComparison.OrdinalIgnoreCase));
        MoveFolder(userRoot, RetiredBacklogDirectory, Path.Combine(knowledge, RetiredBacklogDirectory), _ => false);

        foreach (var agent in await scope.AgentDefinitionStore.GetAllAgentsAsync(scope.UserId, ct).ConfigureAwait(false))
        {
            // A shared agent owned by another user is migrated by its owner, and saving it here would throw.
            if (!string.Equals(agent.OwnerUserId, scope.UserId, StringComparison.OrdinalIgnoreCase)) { continue; }

            var grant = agent.IsMain || agent.IsMemoryEnabled || HasBacklogTool(agent.AllowedToolNames);
            agent.AllowedToolNames = MapToolNames(agent.AllowedToolNames, grant);
            agent.PinnedToolNames = MapToolNames(agent.PinnedToolNames, grant);
            agent.ToolPolicies = MapToolPolicies(agent.ToolPolicies);
            agent.AllowedWorkspaces = AddKnowledgeWorkspace(agent.AllowedWorkspaces, grant);
            await scope.AgentDefinitionStore.SaveAgentAsync(scope.UserId, agent, ct).ConfigureAwait(false);
        }

        foreach (var task in await scope.AgentTaskRepository.GetTasksByUserAsync(scope.UserId, ct).ConfigureAwait(false))
        {
            var reserved = task.InstructionSource switch
            {
                WellKnownTasks.DailyMemory => ReservedTaskRunScopes.DailyMemory(),
                WellKnownTasks.Dreaming => ReservedTaskRunScopes.Dreaming(),
                WellKnownTasks.NightShift => ReservedTaskRunScopes.NightShift(),
                WellKnownTasks.MorningBrief => ReservedTaskRunScopes.MorningBrief(),
                _ => null
            };
            if (reserved is not null)
            {
                // A replaced instruction names the retired tools, so it switches to the default and keeps its text for the user.
                if (task.InstructionMode == InstructionSelection.Replace) { task.InstructionMode = InstructionSelection.Default; }

                if (task.RunScope is not null)
                {
                    reserved.IsLocalOnly = task.RunScope.IsLocalOnly;
                    task.RunScope = reserved;
                }
            }
            else if (task.RunScope is { } runScope)
            {
                var grant = runScope.IsMemoryEnabled || HasBacklogTool(runScope.AllowedToolNames);
                runScope.AllowedToolNames = MapToolNames(runScope.AllowedToolNames, grant);
                runScope.PinnedToolNames = MapToolNames(runScope.PinnedToolNames, grant);
                runScope.ToolPolicies = MapToolPolicies(runScope.ToolPolicies);
                runScope.AllowedWorkspaces = AddKnowledgeWorkspace(runScope.AllowedWorkspaces, grant);
            }
            else
            {
                continue;
            }

            await scope.AgentTaskRepository.SaveTaskAsync(task, ct).ConfigureAwait(false);
        }

        // A replaced environment prompt lacks the knowledge guidance, so it switches to the default and keeps its text.
        if (userDirectories.FileExists(scope.UserId, PromptFileNames.EnvironmentPrompt))
        {
            var (mode, content) = PromptInstructionRecord.Parse(await userDirectories
                .ReadFileTextForRuntimeAsync(scope.UserId, PromptFileNames.EnvironmentPrompt, ct).ConfigureAwait(false));
            if (mode == InstructionSelection.Replace)
            {
                await userDirectories.WriteFileTextAsync(scope.UserId, PromptFileNames.EnvironmentPrompt, protector.Protect(scope.UserId,
                    EncryptedFileContent.ProtectionPurpose, PromptInstructionRecord.Format(InstructionSelection.Default, content))).ConfigureAwait(false);
            }
        }

        if (userDirectories.FileExists(scope.UserId, RetiredMemoryPrompt))
        {
            await fileBackups.CaptureBeforeMutationAsync(scope.UserId, RetiredMemoryPrompt, ct).ConfigureAwait(false);
            await userDirectories.DeleteFileAsync(scope.UserId, RetiredMemoryPrompt).ConfigureAwait(false);
        }

        await scope.AppService.ReloadAgentDefinitionsAsync().ConfigureAwait(false);
        scope.AppService.InvalidateAllCachedAgents();
    }

    // Only installs change. Each approval still names the one agent it authorizes.
    private async Task MigratePluginSelectionsAsync(string userId, CancellationToken ct)
    {
        var yaml = await settingsRepository.GetSettingsAsync(userId, AgentPluginService.SettingsKey, ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(yaml)) { return; }

        var catalog = new YamlStream();
        catalog.Load(new StringReader(yaml));
        var installs = (YamlSequenceNode)catalog.Documents[0].RootNode["installs"];
        var changed = false;

        foreach (YamlMappingNode install in installs)
        {
            // A retry after saving the catalog must keep later selections, including an empty list.
            if (!install.Children.TryGetValue("agent_id", out var agent)) { continue; }

            install.Children.Remove("agent_id");
            install.Add("agent_ids", new YamlSequenceNode(agent));
            changed = true;
        }

        if (!changed) { return; }

        using var writer = new StringWriter();
        catalog.Save(writer, assignAnchors: false);
        await settingsRepository.SaveSettingsAsync(userId, AgentPluginService.SettingsKey, writer.ToString(), ct).ConfigureAwait(false);
    }

    private static void MovePluginFolder(string home, string from, string to)
    {
        var source = Path.Combine(home, from);
        if (!Directory.Exists(source)) { return; }

        var destination = Path.Combine(home, to);
        if (PathHelper.HasSymlinkInPath(source, home) || PathHelper.HasSymlinkInPath(destination, home))
        {
            throw new IOException("Plugin storage cannot be moved through a symbolic link.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        Directory.Move(source, destination);
    }

    // Moves each file with its file history, keeping its bytes. Files already moved by an interrupted run are gone from the source.
    private static void MoveFolder(string userRoot, string from, string to, Func<string, bool> stays)
    {
        var source = Path.Combine(userRoot, from);
        if (!Directory.Exists(source)) { return; }

        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories).ToList())
        {
            var name = Path.GetFileName(file);
            if (stays(name)) { continue; }

            var parent = Path.GetDirectoryName(Path.GetRelativePath(source, file)) ?? string.Empty;
            MoveFile(file, Path.Combine(userRoot, to, parent, name));
            var history = Path.Combine(userRoot, UserFileNames.FileHistoryDirectory, from, parent);
            if (!Directory.Exists(history)) { continue; }

            foreach (var backup in Directory.EnumerateFiles(history, name + ".*.bak").ToList())
            {
                MoveFile(backup, Path.Combine(userRoot, UserFileNames.FileHistoryDirectory, to, parent, Path.GetFileName(backup)));
            }
        }

        // Folders the move emptied are deleted deepest first, so no empty old folder stays in Files.
        var folders = Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories).OrderByDescending(path => path.Length).ToList();
        foreach (var folder in folders.Append(source))
        {
            if (!Directory.EnumerateFileSystemEntries(folder).Any()) { Directory.Delete(folder); }
        }
    }

    private static void MoveFile(string from, string to)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        File.Move(from, to);
    }

    private static bool HasBacklogTool(IEnumerable<string> toolNames) =>
        toolNames.Any(name => name.StartsWith("backlog__", StringComparison.OrdinalIgnoreCase));

    private static List<string> MapToolNames(IEnumerable<string> toolNames, bool grant) =>
        toolNames.Select(name => RetiredKnowledgeTools.GetValueOrDefault(name, name)).Concat(grant ? KnowledgeTools : [])
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    // Where two retired tools map to one knowledge tool, the strictest approval wins.
    private static List<AgentToolPolicy> MapToolPolicies(IEnumerable<AgentToolPolicy> policies) =>
        policies.Select(policy => new AgentToolPolicy
        {
            ToolName = RetiredKnowledgeTools.GetValueOrDefault(policy.ToolName, policy.ToolName),
            ApprovalMode = policy.ApprovalMode
        })
            .GroupBy(policy => policy.ToolName, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.MaxBy(policy => policy.ApprovalMode switch
            {
                ToolApprovalMode.Deny => 3,
                ToolApprovalMode.RequireApproval => 2,
                ToolApprovalMode.Default => 1,
                _ => 0
            })!)
            .ToList();

    private static List<string> AddKnowledgeWorkspace(IEnumerable<string> workspaces, bool grant) =>
        workspaces.Concat(grant ? [UserFileNames.KnowledgeWorkspaceDirectory] : []).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    private async Task ConvertNamesToIdsAsync(UserServiceScope scope, CancellationToken ct)
    {
        var names = NameIndex.Create(scope, agentCatalog);
        await egressAuditStore.RewriteLinesAsync(scope.UserId, line => RewriteLine(line, names.RewriteEgress), ct).ConfigureAwait(false);
        await metricsEventStore.RewriteLinesAsync(scope.UserId, line => RewriteLine(line, names.RewriteMetrics), ct).ConfigureAwait(false);
        await notificationInbox.RewriteForUserAsync(scope.UserId, names.RewriteNotification, ct).ConfigureAwait(false);
        await toolQuotaUsageStore.EncryptPlaintextAsync(scope.UserId, ct).ConfigureAwait(false);

        // Mirrored host warnings and errors can name other users' agents and providers, which only their catalogs could convert.
        if (await permissions.IsOperatorAsync(scope.UserId, ct).ConfigureAwait(false))
        {
            await notificationInbox.RemoveSystemAsync(NotificationKind.SystemWarning, ct).ConfigureAwait(false);
            await notificationInbox.RemoveSystemAsync(NotificationKind.SystemError, ct).ConfigureAwait(false);
        }
    }

    private static string RewriteLine(string line, Action<JsonObject> rewrite)
    {
        JsonObject? record;
        try
        {
            record = JsonNode.Parse(line) as JsonObject;
        }
        catch (JsonException)
        {
            return line;
        }

        if (record is null) { return line; }

        rewrite(record);
        return record.ToJsonString();
    }

    /// <summary>Builds a function that replaces each name in a text with its id.</summary>
    /// <remarks>One pass over the original text, so an inserted id is never matched again and an existing id is never split.</remarks>
    internal static Func<string, string> CreateNameReplacer(IEnumerable<(string Name, string Id)> names)
    {
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, id) in names.Where(entry => !string.IsNullOrWhiteSpace(entry.Name)))
        {
            ids.TryAdd(name, id);
        }

        if (ids.Count == 0) { return text => text; }

        // An id matches itself first; longer names come first, so a name that contains another is replaced whole.
        var alternatives = ids.Keys.OrderByDescending(name => name.Length).Select(Regex.Escape).Prepend(UserLabelMap.GuidPatternText);
        var pattern = new Regex(string.Join('|', alternatives), RegexOptions.None, TimeSpan.FromSeconds(1));
        return text => pattern.Replace(text, match => ids.GetValueOrDefault(match.Value, match.Value));
    }

    /// <summary>Matches the display names earlier versions wrote to the user's current ids.</summary>
    private sealed class NameIndex
    {
        private readonly Dictionary<string, string?> _agentsByName;
        private readonly Dictionary<string, string?> _agentsByCallableName;
        private readonly IReadOnlyList<(string Prefix, string Id)> _mcpServerPrefixes;
        private readonly Func<string, string> _replaceNames;
        private readonly IReadOnlySet<string> _installedToolNames;

        private NameIndex(
            Dictionary<string, string?> agentsByName,
            Dictionary<string, string?> agentsByCallableName,
            IReadOnlyList<(string Prefix, string Id)> mcpServerPrefixes,
            Func<string, string> replaceNames,
            IReadOnlySet<string> installedToolNames)
        {
            _agentsByName = agentsByName;
            _agentsByCallableName = agentsByCallableName;
            _mcpServerPrefixes = mcpServerPrefixes;
            _replaceNames = replaceNames;
            _installedToolNames = installedToolNames;
        }

        public static NameIndex Create(UserServiceScope scope, IAgentCatalog agentCatalog)
        {
            var main = scope.AppService.MainAgentDefinition;
            var ownAgents = agentCatalog.GetPersonalEntriesForUser(scope.UserId)
                .Select(entry => (Id: entry.AgentId, entry.Name))
                .Append((Id: main.Id, main.Name))
                .DistinctBy(agent => agent.Id)
                .ToList();
            var sharedAgents = agentCatalog.GetSharedEntries().Select(entry => (Id: entry.AgentId, entry.Name)).ToList();

            // Own agents win over shared ones; a name that stays ambiguous maps to no agent.
            var agentsByName = new Dictionary<string, string?>(StringComparer.Ordinal);
            var agentsByCallableName = new Dictionary<string, string?>(StringComparer.Ordinal);
            foreach (var tier in new[] { ownAgents, sharedAgents })
            {
                AddTier(agentsByName, tier.Select(agent => (agent.Name, agent.Id)));
                AddTier(agentsByCallableName, tier.Select(agent => (AgentCallableName.Normalize(agent.Name), agent.Id)));
            }

            var mcpServers = scope.McpToolSettings.GetAvailable();
            var mcpServerPrefixes = mcpServers
                .Select(server => (Prefix: ToolNaming.NormalizeQualifier(server.Name) + ToolNaming.WireSeparator, Id: server.Id.ToString()))
                .Where(server => server.Prefix.Length > ToolNaming.WireSeparator.Length)
                .OrderByDescending(server => server.Prefix.Length)
                .ToList();

            var replaceNames = CreateNameReplacer(scope.ModelProviderSettings.ModelProviderConfigs
                .Select(config => (config.Name, Id: config.Id.ToString()))
                .Concat(mcpServers.Select(server => (server.Name, Id: server.Id.ToString()))));

            // Retired knowledge tools were built in when their metrics were written, so their rows keep the name.
            return new NameIndex(agentsByName, agentsByCallableName, mcpServerPrefixes, replaceNames,
                scope.CrewService.GetBuiltInToolNames().Concat(RetiredKnowledgeTools.Keys).ToHashSet());
        }

        public void RewriteEgress(JsonObject record)
        {
            MoveAgentName(record);
            record.Remove("ProviderName");
            record.Remove("ThreadTitle");
            record.Remove("TaskName");

            if (record["McpServerId"] is null && record["ToolName"]?.GetValue<string>() is { } toolName)
            {
                var (plainName, mcpServerId, _) = MatchTool(toolName);
                SetOrRemove(record, "ToolName", plainName);
                SetOrRemove(record, "McpServerId", mcpServerId);
            }
        }

        public void RewriteMetrics(JsonObject metricsEvent)
        {
            foreach (var usage in (metricsEvent["Usage"] as JsonArray ?? []).OfType<JsonObject>())
            {
                MoveAgentName(usage);
                usage.Remove("ProviderName");
            }

            foreach (var tool in (metricsEvent["Tools"] as JsonArray ?? []).OfType<JsonObject>())
            {
                if (tool["McpServerId"] is not null || tool["AgentId"] is not null || tool["ToolName"]?.GetValue<string>() is not { } toolName)
                {
                    continue;
                }

                // Tool rows keep their counts; a name that matches nothing becomes empty and reads as unknown.
                var (plainName, mcpServerId, agentId) = MatchTool(toolName);
                tool["ToolName"] = plainName ?? string.Empty;
                SetOrRemove(tool, "McpServerId", mcpServerId);
                SetOrRemove(tool, "AgentId", agentId);
            }
        }

        public NotificationEntry RewriteNotification(NotificationEntry entry) =>
            entry with { Title = _replaceNames(entry.Title), Body = _replaceNames(entry.Body) };

        private void MoveAgentName(JsonObject record)
        {
            var agentName = record["AgentName"]?.GetValue<string>();
            record.Remove("AgentName");
            if (string.IsNullOrEmpty(agentName) || record["AgentId"] is not null) { return; }

            record["AgentId"] = agentName is MetricsEventBuilder.IncognitoBucket or MetricsEventBuilder.BackgroundBucket or UsageLedger.PrimaryBucket
                ? agentName
                : _agentsByName.GetValueOrDefault(agentName) ?? RecordLabelKeys.DeletedAgent;
        }

        // An MCP tool splits into its server id and plain name, an agent called as a tool maps to its id,
        // an installed tool keeps its name, and anything else is dropped.
        private (string? PlainName, string? McpServerId, string? AgentId) MatchTool(string toolName)
        {
            foreach (var (prefix, id) in _mcpServerPrefixes)
            {
                if (toolName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && toolName.Length > prefix.Length)
                {
                    return (toolName[prefix.Length..], id, null);
                }
            }

            if (_agentsByCallableName.GetValueOrDefault(toolName) is { } agentId)
            {
                return (null, null, agentId);
            }

            return _installedToolNames.Contains(toolName) ? (toolName, null, null) : (null, null, null);
        }

        private static void AddTier(Dictionary<string, string?> target, IEnumerable<(string Name, string Id)> tier)
        {
            foreach (var group in tier.Where(agent => !string.IsNullOrEmpty(agent.Name)).GroupBy(agent => agent.Name, StringComparer.Ordinal))
            {
                target.TryAdd(group.Key, group.Select(agent => agent.Id).Distinct().Count() == 1 ? group.First().Id : null);
            }
        }

        private static void SetOrRemove(JsonObject record, string property, string? value)
        {
            if (value is null)
            {
                record.Remove(property);
            }
            else
            {
                record[property] = value;
            }
        }
    }
}
