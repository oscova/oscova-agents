using Oscova.Agents.Core.AgentPlugins;
using Oscova.Agents.Core.ApiContracts.Agents;

using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Tools.Shell;
using Microsoft.Extensions.AI;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Oscova.Agents.Collections;
using Oscova.Agents.Browsing;
using Oscova.Agents.Core.Auth;
using Oscova.Agents.Core.Harness;
using Oscova.Agents.Core.Hooks;
using Oscova.Agents.Hooks;
using Oscova.Agents.Core.Interfaces;
using Oscova.Agents.Core.Projects;
using Oscova.Agents.Core.Settings;
using Oscova.Agents.Execution;
using Oscova.Agents.Skills;
using Oscova.Agents.Tasks;
using Oscova.Agents.Toolsets;
using Oscova.Agents.Definitions;
using Oscova.Agents.Llm;
using Oscova.Agents.Providers;
using Oscova.Agents.Runtime;
using Oscova.Agents.Templating;
using Oscova.Agents.Utils;
using Oscova.Agents.Workspace;
using OscovaSummarizingChatReducer = Oscova.Agents.Reducers.SummarizingChatReducer;

#pragma warning disable MAAI001

namespace Oscova.Agents.Core.Conversation;

/// <summary>
/// Adapts host-owned user context, skills, and memory services into the framework agent orchestrator.
/// </summary>
public partial class AgentCompositionService(
    IUserDirectoryService userDirectoryService,
    IUserInstructionVariablesProvider userInstructionVariablesProvider,
    ExecutionSettings executionSettings,
    PrivacySettings privacySettings,
    ISharedAgentPersonalContextRepository sharedAgentContextRepository,
    RunContextAccessor runContextAccessor,
    IAgentOrchestrator agentOrchestrator,
    IEnumerable<ToolsetRegistration> toolsets,
    IAgentDefinitionRepository agentDefinitions,
    ProjectAccessService projectAccess,
    ToolApprovalRunLoop approvalLoop,
    ProjectToolRouter projectTools,
    NodeProjectExecutor nodeProjects,
    IUserPermissionService permissions,
    RunSkillScript? skillScriptRunner = null,
    AgentToolCollection? memoryTools = null,
    IReadOnlyList<AITool>? libraryTools = null,
    IAgentPluginService? agentPlugins = null,
    IAgentRuntimeHookService? runtimeHooks = null)
{
    /// <summary>Returns the past-chat search tool identities available to task scope validation.</summary>
    public IReadOnlyList<string> MemoryToolNames => memoryTools?.Select(tool => tool.Name).ToArray() ?? [];

    /// <summary>Gets or sets the user's clock and encrypted-file reader for template functions in prompts and task instructions.</summary>
    public PromptTemplateContext TemplateContext { get; set; } = new(TimeProvider.System);

    private const string AgentPrivateLabel = UserFileNames.AgentPrivateDirectory;
    private const string SharedFolderLabel = "shared";

    /// <summary>Returns the executing account's operator-managed copies.</summary>
    public Func<CancellationToken, Task<IReadOnlyList<string>>>? ReadOnlySkillsAsync { get; set; }

    /// <summary>Grants only installed selections, using the same account and project as skill discovery.</summary>
    public async Task<AgentPackages> ResolvePackagesAsync(string userId, AgentDefinition definition, string? projectId, CancellationToken ct)
    {
        var plugins = agentPlugins is null ? new AgentPackages([], []) :
            await agentPlugins.ResolvePackagesAsync(userId, definition.Id, projectId, ct).ConfigureAwait(false);
        if (definition.AllowedSkillNames.Count == 0) { return plugins; }

        var assigned = definition.AllowedSkillNames.ToHashSet(SkillDiscoverer.NameComparer);
        var personal = new SkillDiscoverer().Discover(userDirectoryService.GetSkillsDirectoryPath(userId))
            .Where(skill => assigned.Contains(skill.Name)).ToArray();
        var canEdit = (await permissions.GetGrantedAsync(userId, ct).ConfigureAwait(false)).Contains(UserPermissionKeys.ManageCustomSkills);
        var managed = canEdit && ReadOnlySkillsAsync is not null ? await ReadOnlySkillsAsync(ct).ConfigureAwait(false) : [];
        var grants = personal.Select(skill => new AllowedDirectory(skill.DirectoryPath, skill.Name, DirectorySourceKind.LocalPath,
            canEdit && !managed.Contains(skill.Name, SkillDiscoverer.NameComparer) ? WorkspaceAccessMode.ReadWrite : WorkspaceAccessMode.ReadOnly,
            $"/skills/{skill.Name}"));

        return plugins with { Skills = [.. personal, .. plugins.Skills], Directories = [.. grants, .. plugins.Directories] };
    }

    public AgentToolCollection Tools => agentOrchestrator.Tools;

    // Microsoft.Agents.AI exposes no constants for its todo tool names.
    private static readonly string[] TodoToolNames = ["todos_add", "todos_complete", "todos_get_all", "todos_get_remaining", "todos_remove"];

    /// <summary>
    /// Returns every built-in and plugin tool name, including the tools context providers add per run.
    /// MCP tools and agents called as tools are left out, since their names come from user-chosen names.
    /// </summary>
    public IReadOnlySet<string> GetBuiltInToolNames()
    {
        var tools = Tools;
        return tools.Where(tool => tools.GetExternalToolMetadata(tool.Name) is null)
            .Select(tool => tool.Name)
            .Concat(MemoryToolNames)
            .Concat(libraryTools?.Select(tool => tool.Name) ?? [])
            .Concat(TodoToolNames)
            .Concat([
                ToolSearchProvider.SearchToolName,
                AgentAsToolProvider.StartToolName, AgentAsToolProvider.StatusToolName, AgentAsToolProvider.MessageToolName,
                AgentAsToolProvider.InterruptToolName, AgentAsToolProvider.ContinueToolName,
                AgentSkillsProvider.LoadSkillToolName, AgentSkillsProvider.ReadSkillResourceToolName, AgentSkillsProvider.RunSkillScriptToolName
            ])
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Resolves current registered tool names when composing an instruction.</summary>
    public Func<IReadOnlyDictionary<string, string>> ToolVariables { get; set; } = () => EnvironmentContextProvider.ShellToolNames;

    /// <summary>Gets or sets the browser binding shared with this user's workspace.</summary>
    public BrowserWorkspaceService? BrowserWorkspace { get; set; }

    /// <summary>Gets or sets the current instruction defaults bound to this user's active contributions.</summary>
    public IReadOnlyDictionary<string, string> InstructionDefaults { get; set; } =
        new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Returns a managed agent's retained default or its bound host persona.</summary>
    public string? GetAgentInstructionDefault(AgentDefinition definition)
        => definition.InstructionSource is null ? null
            : definition.DefaultInstruction ?? InstructionDefaults.GetValueOrDefault(definition.InstructionSource);

    private IReadOnlyList<string> BrowserToolNames => toolsets.Where(registration => registration.Toolset is IBrowserCapability)
        .SelectMany(registration => ToolNaming.GetToolsetQualifiedNames(registration.Toolset.GetType(), registration.Origin)).ToArray();

    private IReadOnlyList<string> ShellToolNames => toolsets.Where(registration => ProjectToolRouter.IsShellToolset(registration.Toolset.GetType()))
        .SelectMany(registration => ToolNaming.GetToolsetQualifiedNames(registration.Toolset.GetType(), registration.Origin)).ToArray();

    /// <summary>Resolves account-owned external tools for the current execution environment.</summary>
    public Func<AgentToolCollection, RunContext?, CancellationToken, IReadOnlyCollection<string>?, Task<AgentToolCollection?>>? ResolveRuntimeToolsAsync { get; set; }

    public AIAgentCollection AIAgents => agentOrchestrator.AIAgents;

    /// <summary>Captures the current publication version for an assigned, operator-managed skill.</summary>
    public CaptureSkillUse? CaptureManagedSkillUse { get; set; }
    public IExecutionEnvironmentCatalog? ExecutionEnvironments { get; set; }
    public IReadOnlyList<string> NotificationChannels { get; set; } = [];
    private string? ExecutionProviderId => runContextAccessor.Current is { } run ? run.ExecutionProviderId : executionSettings.ProviderId;

    /// <summary>Rebuilds tools with their execution routing and original governance metadata intact.</summary>
    public void SyncTools(IReadOnlyList<AIFunction> mcpTools,
        IReadOnlyDictionary<string, ExternalToolMetadata> mcpMetadata)
    {
        IEnumerable<ToolsetRegistration> availableToolsets =
            ExecutionEnvironments?.Find(ExecutionProviderId)?.AllowsHostCommand == true
                ? toolsets
                : toolsets.Where(registration => registration.Toolset is not HostShellToolset);
        agentOrchestrator.SyncTools(availableToolsets, mcpTools, mcpMetadata, tool => projectTools.Decorate(tool, privacySettings));
    }

    private ToolGovernanceSettings? _toolGovernance;

    /// <summary>Applies per-user governance metadata to the selected tool collection.</summary>
    public void ApplyToolGovernance(ToolGovernanceSettings settings, AgentToolCollection? collection = null)
    {
        _toolGovernance = settings;
        var tools = collection ?? Tools;
        foreach (var tool in tools)
        {
            var networkScope = settings.Find(tool.Name)?.NetworkScopeOverride
                ?? tools.GetDeclaredNetworkScope(tool.Name);
            tools.TrySetNetworkScope(tool.Name, networkScope);
        }
    }

    /// <summary>
    /// Removes a single cached agent so it will be rebuilt on next access.
    /// </summary>
    public void EvictAgent(string agentId) => agentOrchestrator.EvictAgent(agentId);

    /// <summary>
    /// Removes all cached agents while preserving the current tool collection.
    /// </summary>
    public void InvalidateAllAgents() => agentOrchestrator.InvalidateAllAgents();

    /// <summary>
    /// Discards all cached tools and agents, forcing a full rebuild on next access.
    /// </summary>
    public void InvalidateAll() => agentOrchestrator.InvalidateAll();

    /// <summary>
    /// Returns a cached agent or builds a new one with the full context-provider pipeline.
    /// </summary>
    public async Task<ChatClientAgent> GetOrCreateAgentAsync(
        string userId,
        AgentDefinition agentDefinition,
        IReadOnlyList<AgentDefinition> availableAgentDefinitions,
        Func<AgentDefinition, CancellationToken, Task<IChatClient>> chatClientFactory,
        Func<ChatClientBuilder, ChatClientBuilder>? configureBuilder = null,
        Action<ChatClientAgentOptions>? configureOptions = null,
        IEnumerable<AIContextProvider>? extraProviders = null,
        bool bypassRequestedAgentCache = false,
        Func<AgentDefinition, ModelProviderConfig?>? modelProviderResolver = null,
        TaskRunSurface? taskRunSurface = null,
        Func<AgentDefinition, ChatClientBuilder, ChatClientBuilder>? configureAgentBuilder = null,
        Func<AgentDefinition, ModelProviderConfig?>? chatReducerProviderResolver = null)
    {
        IReadOnlyList<AllowedDirectory>? activeRunDirectories = taskRunSurface?.Directories;
        // Context providers and tool exposure must inherit the initiating agent's offline posture.
        bool activeRunAirGapped = privacySettings.IsLocalOnly || agentDefinition.IsLocalOnly || runContextAccessor.Current?.AirGapped == true;
        IReadOnlyList<AllowedDirectory> ResolveDirectories(AgentDefinition definition)
        {
            if (runContextAccessor.Current is { } invocation &&
                string.Equals(invocation.CurrentAgentId, definition.Id, StringComparison.Ordinal))
            {
                return invocation.AllowedDirectories;
            }

            return activeRunDirectories is not null &&
                   string.Equals(definition.Id, agentDefinition.Id, StringComparison.Ordinal)
                ? activeRunDirectories
                : ResolveAllowedDirectories(userId, definition);
        }

        var compatibleAgentDefinitions = availableAgentDefinitions
            .Prepend(agentDefinition)
            .DistinctBy(candidate => candidate.Id)
            .ToList();

        var recoveryInstructions = await ReadPromptInstructionAsync(userId, PromptFileNames.ToolFailureRecoveryPrompt)
            .ConfigureAwait(false) ?? ToolFailureMiddleware.DefaultRecoveryInstructions;

        // Exposed children share this tool snapshot, unrelated available agents do not require its connections.
        var requiredAgents = new List<AgentDefinition> { agentDefinition };
        for (var index = 0; index < requiredAgents.Count; index++)
        {
            foreach (var child in compatibleAgentDefinitions.Where(candidate => candidate.IsExposedAsTool &&
                         requiredAgents[index].AgentToolIds.Contains(candidate.Id)))
            {
                if (!requiredAgents.Contains(child)) { requiredAgents.Add(child); }
            }
        }

        var requiredTools = requiredAgents.SelectMany(agent => agent.AllowedToolNames.Concat(agent.PinnedToolNames))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        // Resolve this agent's approved plugin servers before the hub builds the run's tool list.
        var pluginServerIds = agentPlugins is null || string.IsNullOrEmpty(userId) ? [] : await agentPlugins.ResolveMcpServersAsync(
            userId, agentDefinition.Id, runContextAccessor.Current?.ProjectId,
            runContextAccessor.Current?.ConfigurationScope?.Token ?? CancellationToken.None).ConfigureAwait(false);
        if (runContextAccessor.Current is { } pluginRun) { pluginRun.PluginMcpServerIds = pluginServerIds; }

        var runtimeTools = ResolveRuntimeToolsAsync is null ? null :
            await ResolveRuntimeToolsAsync(agentOrchestrator.Tools, runContextAccessor.Current,
                runContextAccessor.Current?.ConfigurationScope?.Token ?? CancellationToken.None,
                requiredTools).ConfigureAwait(false);
        if (runtimeTools is not null && _toolGovernance is not null) { ApplyToolGovernance(_toolGovernance, runtimeTools); }

        Func<CancellationToken, Task<ChatClientAgent>>? createSelfWorker = null;
        var request = new AgentBuildRequest(
            chatClientFactory,
            agentDefinition,
            compatibleAgentDefinitions,
            async (definition, cancellationToken) =>
                await CreateProvidersAsync(
                    userId,
                    definition,
                    agentDefinition.Id,
                    activeRunAirGapped,
                    extraProviders,
                    cancellationToken,
                    activeRunDirectories,
                    compatibleAgentDefinitions, runtimeTools, createSelfWorker,
                    taskScopeApplied: taskRunSurface?.IsScopeApplied == true).ConfigureAwait(false),
            ResolveDirectories,
            configureBuilder,
            configureOptions,
            bypassRequestedAgentCache || taskRunSurface?.IsScopeApplied == true,
            async (definition, chatClient, cancellationToken) => await CreateChatReducerAsync(
                    userId,
                    definition,
                    chatClient,
                    (chatReducerProviderResolver ?? modelProviderResolver)?.Invoke(definition),
                    cancellationToken)
                .ConfigureAwait(false),
            runtimeTools is null ? configureAgentBuilder : (definition, builder) => configureAgentBuilder?.Invoke(definition, builder) ?? builder,
            builder =>
            {
                var reported = builder.UseToolFailureReporting(recoveryInstructions);
                return agentPlugins is null ? reported : reported.UseAIContextProviders(new PluginContextProvider(agentPlugins, userId, runContextAccessor));
            },
            definition => modelProviderResolver?.Invoke(definition)?.ChatOptions);

        if (agentDefinition.IsSubagentDelegationEnabled)
        {
            // A worker keeps the parent's identity, model, tools, image analysis and tool hooks, with fresh history.
            // It drops run observers, parent-bound extra providers and delegation, and skips rebuilding exposed agents.
            var workerDefinition = JsonSerializer.Deserialize<AgentDefinition>(JsonSerializer.Serialize(agentDefinition))!;
            workerDefinition.AgentToolIds.Clear();
            var workerRequest = request with
            {
                AgentDefinition = workerDefinition,
                ContextProviderFactory = async (definition, cancellationToken) =>
                    await CreateProvidersAsync(
                        userId,
                        definition,
                        agentDefinition.Id,
                        activeRunAirGapped,
                        extraProviders?.OfType<VisionToolProvider>().ToList(),
                        cancellationToken,
                        activeRunDirectories,
                        compatibleAgentDefinitions, runtimeTools, worker: true,
                        taskScopeApplied: taskRunSurface?.IsScopeApplied == true).ConfigureAwait(false),
                ConfigureBuilder = null,
                ConfigureOptions = null,
                BypassRequestedAgentCache = true
            };
            createSelfWorker = cancellationToken => agentOrchestrator.GetOrCreateAgentAsync(workerRequest, cancellationToken);
        }

        return await agentOrchestrator.GetOrCreateAgentAsync(request).ConfigureAwait(false);
    }

    /// <summary>
    /// Renders the instructions the active agent would receive from its context providers.
    /// </summary>
    public async Task<string> PreviewInstructionsAsync(
        string userId,
        AgentDefinition agentDefinition,
        CancellationToken cancellationToken = default)
    {
        var preview = await PreviewContextAsync(
            userId,
            agentDefinition,
            messages: null,
            extraProviders: null,
            invokingAgent: null,
            previewSession: null,
            cancellationToken).ConfigureAwait(false);

        return preview.Instructions;
    }

    /// <summary>
    /// Renders the context providers the active agent would receive without issuing a model request.
    /// </summary>
    public async Task<AgentContextPreview> PreviewContextAsync(
        string userId,
        AgentDefinition agentDefinition,
        IEnumerable<ChatMessage>? messages,
        IEnumerable<AIContextProvider>? extraProviders,
        AIAgent? invokingAgent,
        AgentSession? previewSession,
        CancellationToken cancellationToken = default)
    {
        // Preview declares the runtime subagent tools and guidance, but never starts a worker.
        await using var previewWork = new DelegatedWorkState(CancellationToken.None);
        var providers = await CreateProvidersAsync(
            userId,
            agentDefinition,
            agentDefinition.Id,
            privacySettings.IsLocalOnly || agentDefinition.IsLocalOnly || runContextAccessor.Current?.AirGapped == true,
            extraProviders,
            cancellationToken,
            createSelfWorker: agentDefinition.IsSubagentDelegationEnabled
                ? static _ => Task.FromException<ChatClientAgent>(new InvalidOperationException("Instruction preview never starts subagents."))
                : null,
            resolveWork: () => previewWork).ConfigureAwait(false);

        return await AgentInstructionPreviewRenderer.RenderContextAsync(
            providers,
            messages,
            invokingAgent,
            previewSession,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Builds the reusable local input estimate for an unsaved agent configuration.</summary>
    public async Task<AgentInstructionPreview> PreviewUsageAsync(
        string userId,
        AgentDefinition definition,
        IEnumerable<AIContextProvider>? extraProviders = null,
        AIAgent? invokingAgent = null,
        CancellationToken cancellationToken = default)
    {
        // A fresh provider pass excludes tools unlocked by an existing conversation.
        var preview = await PreviewContextAsync(
            userId, definition, messages: null, extraProviders, invokingAgent,
            previewSession: null, cancellationToken).ConfigureAwait(false);
        var tools = new List<AgentContextTool>();
        foreach (var contribution in preview.ToolContributions)
        {
            AddTools(contribution.InitialTools, contribution.Source, isDeferred: false);
            AddTools(contribution.DeferredTools, contribution.Source, isDeferred: true);
        }

        var instructionTokens = ContextWindowTokenEstimator.EstimateText(preview.Instructions);
        var messageTokens = ContextWindowTokenEstimator.EstimateMessages(preview.Messages);
        var toolTokens = ContextWindowTokenEstimator.EstimateTools(preview.Tools);
        return new AgentInstructionPreview
        {
            AgentId = definition.Id,
            Instructions = preview.Instructions,
            InstructionTokens = instructionTokens,
            MessageTokens = messageTokens,
            ToolTokens = toolTokens,
            EstimatedInputTokens = instructionTokens + messageTokens + toolTokens,
            ToolAssemblyAdjustmentTokens = toolTokens - tools.Where(tool => !tool.IsDeferred).Sum(tool => tool.EstimatedTokens),
            Contributions = preview.Contributions,
            Tools = tools,
            GeneratedAt = DateTimeOffset.UtcNow
        };

        void AddTools(IEnumerable<AITool> declarations, string source, bool isDeferred)
        {
            foreach (var tool in declarations)
            {
                tools.Add(new AgentContextTool
                {
                    Source = source,
                    ServerName = Tools.GetServerName(tool.Name),
                    Name = tool.Name,
                    Description = tool.Description ?? string.Empty,
                    JsonSchema = tool is AIFunctionDeclaration function ? function.JsonSchema.ToString() : string.Empty,
                    EstimatedTokens = ContextWindowTokenEstimator.EstimateTools([tool]),
                    IsDeferred = isDeferred
                });
            }
        }
    }

    private async Task<IReadOnlyList<AIContextProvider>> CreateProvidersAsync(
            string userId,
            AgentDefinition definition,
            string activeAgentId,
            bool activeRunAirGapped,
            IEnumerable<AIContextProvider>? extraProviders,
            CancellationToken cancellationToken,
            IReadOnlyList<AllowedDirectory>? activeRunDirectories = null,
            IReadOnlyList<AgentDefinition>? buildDefinitions = null,
            AgentToolCollection? runtimeTools = null,
            Func<CancellationToken, Task<ChatClientAgent>>? createSelfWorker = null,
            bool worker = false,
            Func<DelegatedWorkState?>? resolveWork = null,
            bool taskScopeApplied = false)
    {
        resolveWork ??= () => runContextAccessor.Current?.DelegatedWork;
        var isActiveAgent = string.Equals(definition.Id, activeAgentId, StringComparison.Ordinal);
        // Only the owner can tick the agent's tools, and a task scope replaces that selection for its agent.
        var listDisabledTools = !(taskScopeApplied && isActiveAgent) && (definition.IsMain ||
            (!string.IsNullOrEmpty(userId) && string.Equals(definition.OwnerUserId, userId, StringComparison.Ordinal)));
        var hasWebApprovalRoute = runContextAccessor.Current?.ExecutionKind == RunExecutionKind.WebChat &&
            buildDefinitions is not null;
        // A non-web worker has no approval route, so it keeps the restrictions of a delegated agent.
        bool suppressApprovalTools = (!isActiveAgent || worker) && !hasWebApprovalRoute;
        Func<IReadOnlyList<AllowedDirectory>> workspaceResolver = () =>
            runContextAccessor.Current is { } invocation &&
            string.Equals(invocation.CurrentAgentId, definition.Id, StringComparison.Ordinal)
                ? invocation.AllowedDirectories
                : isActiveAgent && activeRunDirectories is not null
                    ? activeRunDirectories
                    : ResolveAllowedDirectories(userId, definition);
        var airGapped = activeRunAirGapped || definition.IsLocalOnly;
        var toolResolver = new AgentToolResolver(
            runtimeTools ?? agentOrchestrator.Tools,
            definition.ToolPolicies,
            airGapped,
            suppressApprovalTools);
        var toolSearchInstructions = await ReadPromptInstructionAsync(userId, PromptFileNames.ToolSearchPrompt).ConfigureAwait(false);
        // Offer shell tools only when the account can run them, instead of failing at execution.
        var shellGranted = string.IsNullOrEmpty(userId) || await projectTools.IsShellGrantedAsync(
            userId, runContextAccessor.Current?.ProjectId is not null, cancellationToken).ConfigureAwait(false);
        // Only the active agent offers same-agent subagents. Workers get no delegation provider.
        createSelfWorker = isActiveAgent ? createSelfWorker : null;
        var delegates = !worker && (definition.AgentToolIds.Count > 0 || createSelfWorker is not null);
        var providers = new List<AIContextProvider>
            {
                await CreateEnvironmentProviderAsync(userId, definition, workspaceResolver).ConfigureAwait(false),
                BuildToolExposureProvider(definition, toolResolver, airGapped, toolSearchInstructions, isActiveAgent,
                    suppressApprovalTools, runtimeTools, shellGranted, worker, delegates, listDisabledTools),
                CreateInstructionProvider(userId, definition, workspaceResolver)
            };

        if (!airGapped && BrowserWorkspace is { IsAvailable: true } browser &&
            definition.AllowedToolNames.Intersect(BrowserToolNames, StringComparer.OrdinalIgnoreCase).Any(name => toolResolver.Resolve(name) is not null))
        {
            providers.Add(new BrowserContextProvider(browser,
                await ReadPromptInstructionAsync(userId, PromptFileNames.BrowserUsePrompt).ConfigureAwait(false)
                    ?? throw new InvalidOperationException("The browser instruction contribution is unavailable."), runContextAccessor));
        }

        if (delegates)
        {
            var instructions = createSelfWorker is null ? null
                : await ReadPromptInstructionAsync(userId, PromptFileNames.SubagentsPrompt).ConfigureAwait(false)
                    ?? AgentAsToolProvider.DefaultInstructions;
            providers.Add(buildDefinitions is not null
                ? new ApprovingAgentAsToolProvider(definition, buildDefinitions, agentOrchestrator.AIAgents,
                    this, agentDefinitions, projectAccess, privacySettings, runContextAccessor, approvalLoop, createSelfWorker)
                { Instructions = instructions }
                : new AgentAsToolProvider(definition.AgentToolIds, agentOrchestrator.AIAgents,
                    resolveWork, definition.Id, createSelfWorker)
                { Instructions = instructions });
        }

        // Delegates get their own folders. Only the active agent gets skill instructions and tools.
        if (isActiveAgent && !string.IsNullOrEmpty(userId))
        {
            var home = userDirectoryService.GetUserDirectoryPath(userId);
            var prompt = await ReadPromptInstructionAsync(userId, PromptFileNames.SkillsPrompt).ConfigureAwait(false);
            providers.Add(new AssignedSkillsProvider(async ct =>
            {
                var run = runContextAccessor.Current;
                var packages = run?.Packages ?? await ResolvePackagesAsync(userId, definition, run?.ProjectId, ct).ConfigureAwait(false);
                if (packages.Skills.Count == 0) { return new AIContext(); }

                return await AssignedSkillsProvider.CreateContextAsync(home, packages.Skills, prompt,
                    ExecutionProviderId is not null && !suppressApprovalTools, suppressApprovalTools,
                    skillScriptRunner, CaptureManagedSkillUse, ct).ConfigureAwait(false);
            }));
        }

        if (isActiveAgent && definition.IsMemoryEnabled && !string.IsNullOrEmpty(userId) && memoryTools is not null)
        {
            // The memory switch hands out past-chat search only. Saved knowledge is an ordinary folder.
            // Explicit task selections narrow the search tools.
            var selectedMemoryToolNames = memoryTools.Select(tool => tool.Name)
                .Where(name => definition.AllowedToolNames.Contains(name, StringComparer.OrdinalIgnoreCase)).ToList();
            providers.Add(new AgentToolProvider(
                selectedMemoryToolNames.Count > 0 ? selectedMemoryToolNames : memoryTools.Select(tool => tool.Name),
                memoryTools, definition.ToolPolicies, airGapped, suppressApprovalTools));
        }

        if (isActiveAgent && !string.IsNullOrEmpty(userId))
        {
            var libraryRoot = userDirectoryService.GetWorkspaceDirectoryPath(
                userId,
                UserFileNames.LibraryWorkspaceDirectory);
            // The resolved Library grant is the single switch for its prompt and managed tools.
            var libraryDirectory = workspaceResolver().FirstOrDefault(directory =>
                string.Equals(
                    directory.Label,
                    UserFileNames.LibraryWorkspaceDirectory,
                    StringComparison.OrdinalIgnoreCase) &&
                directory.Kind == DirectorySourceKind.LocalPath &&
                PathHelper.ArePathsEqual(directory.Value, libraryRoot));
            if (libraryDirectory is not null)
            {
                var availableLibraryTools = (libraryTools ?? [])
                    .ToList();
                var libraryProvider = new LibraryContextProvider(
                    PathHelper.ResolveToAgentPath(libraryDirectory.Value, [libraryDirectory]),
                    availableLibraryTools)
                { TemplateContext = TemplateContext.ForTools(definition.AllowedToolNames) };
                var libraryPrompt = await ReadPromptInstructionAsync(
                    userId,
                    PromptFileNames.LibraryPrompt).ConfigureAwait(false);
                if (libraryPrompt is not null)
                {
                    libraryProvider.SystemPrompt = libraryPrompt;
                }

                providers.Add(libraryProvider);
            }
        }

        if (isActiveAgent && definition.IsTodoEnabled)
        {
            providers.Add(new OmitEmptyTodoListProvider(new TodoProvider(new TodoProviderOptions
            {
                Instructions = await ReadPromptInstructionAsync(userId, PromptFileNames.TodoProviderPrompt)
                    .ConfigureAwait(false)
            })));
        }

        if (isActiveAgent && extraProviders is not null)
        {
            providers.AddRange(extraProviders);
        }

        return providers;
    }

    /// <summary>Returns the skill tool's not-found error for a skill script that cannot run, or null to ask the user.</summary>
    public string? FindMissingSkillScript(string userId, string skillName, string scriptName)
    {
        // Approval checks the same selection and relative name the active provider advertised.
        var skill = runContextAccessor.Current?.Packages?.Skills.FirstOrDefault(s => s.Name == skillName);
        if (skill is null) { return $"Error: Skill '{skillName}' not found."; }

        var root = UserFileNames.SkillRoot(userDirectoryService.GetUserDirectoryPath(userId), skillName);
        return ExecutionProviderId is not null && AssignedSkillsProvider.Files(root, skill, scripts: true).Any(file => file.Name == scriptName)
            ? null : $"Error: Script '{scriptName}' not found in skill '{skillName}'.";
    }

    /// <summary>Creates the configured conversation reducer for one user and resolved model.</summary>
    public async Task<OscovaSummarizingChatReducer> CreateChatReducerAsync(
        string userId,
        AgentDefinition definition,
        IChatClient chatClient,
        ModelProviderConfig? modelProviderConfig,
        CancellationToken cancellationToken)
    {
        // Budget follows the resolved model's context window; unknown sizes keep the default.
        var budget = OscovaSummarizingChatReducer.DeriveHistoryBudget(
            modelProviderConfig?.ContextWindowSize ?? 0,
            modelProviderConfig?.ChatOptions.MaxOutputTokens);
        var reducer = new OscovaSummarizingChatReducer(chatClient, budget) { TemplateContext = TemplateContext.ForTools(definition.AllowedToolNames) };
        // Reducers outlive runs on cached agents, so the signal is read from the active run at call time.
        reducer.OnHistorySummarized += () => runContextAccessor.Current?.HistorySummarizedSignal?.MarkSummarized();
        reducer.OnBeforeCompaction = ct => DispatchCompactionHooksAsync(userId, definition.Id, null, HookEventKind.PreCompact, "auto", null, ct);
        reducer.OnAfterCompaction = ct => DispatchCompactionHooksAsync(userId, definition.Id, null, HookEventKind.PostCompact, "auto", AIAgent.CurrentRunContext?.Session, ct);
        if (string.IsNullOrWhiteSpace(userId) ||
            !userDirectoryService.FileExists(userId, PromptFileNames.CompactionPrompt))
        {
            return reducer;
        }

        cancellationToken.ThrowIfCancellationRequested();
        reducer.SummarizationPrompt = await ReadPromptInstructionAsync(userId, PromptFileNames.CompactionPrompt, cancellationToken)
            .ConfigureAwait(false) ?? OscovaSummarizingChatReducer.DefaultSummarizationPrompt;

        return reducer;
    }

    /// <summary>Runs PreCompact before a reduction, or PostCompact then SessionStart <c>compact</c>, whose context replaces the stored plugin context.</summary>
    public async Task DispatchCompactionHooksAsync(string userId, string agentId, string? chatThreadId, HookEventKind hookEvent, string trigger, AgentSession? session, CancellationToken ct)
    {
        if (runtimeHooks is null || runContextAccessor.Current is not { } run) { return; }

        var context = new LifecycleHookContext
        {
            Event = hookEvent,
            UserId = userId,
            AgentId = agentId,
            ChatThreadId = chatThreadId ?? run.ExecutionId,
            Source = trigger
        };
        var dispatched = await runtimeHooks.DispatchLifecycleAsync(context, ct).ConfigureAwait(false);
        if (hookEvent != HookEventKind.PostCompact || session is null) { return; }

        var started = await runtimeHooks.DispatchLifecycleAsync(context with { Event = HookEventKind.SessionStart, Source = "compact" }, ct).ConfigureAwait(false);
        PluginContextState.Replace(session, [.. dispatched.Context, .. started.Context]);
    }

    /// <summary>Runs SubagentStart once per child session, before its first model call, and stores the context in that session.</summary>
    public async Task StartPluginChildAsync(string userId, string parentAgentId, AgentDefinition child, AgentSession session, CancellationToken ct)
    {
        if (runtimeHooks is null || PluginContextState.Exists(session) || runContextAccessor.Current is not { } run) { return; }

        var started = await runtimeHooks.DispatchLifecycleAsync(new LifecycleHookContext
        {
            Event = HookEventKind.SubagentStart,
            UserId = userId,
            AgentId = parentAgentId,
            ChatThreadId = run.ExecutionId,
            ChildAgentId = child.Id,
            ChildAgentName = child.Name
        }, ct).ConfigureAwait(false);
        PluginContextState.Append(session, started.Context);
    }

    private AIContextProvider BuildToolExposureProvider(
        AgentDefinition definition,
        AgentToolResolver resolver,
        bool airGapped,
        string? toolSearchInstructions,
        bool isActiveAgent,
        bool suppressApprovalRequiredTools = false,
        AgentToolCollection? runtimeTools = null,
        bool shellGranted = true,
        bool worker = false,
        bool delegates = false,
        bool listDisabledTools = false)
    {
        IEnumerable<string> ExcludeUnavailable(IEnumerable<string> names)
        {
            // Filter before policy resolution so a child Auto Approve override cannot restore Host Shell.
            // Unattended tasks never get host commands, matching the task tool catalog.
            if (suppressApprovalRequiredTools || runContextAccessor.Current?.ExecutionKind == RunExecutionKind.TaskRun)
            {
                names = names.Where(name => !string.Equals(name, HostShellToolset.QualifiedToolName, StringComparison.OrdinalIgnoreCase));
            }

            if (worker || runContextAccessor.Current?.QuestionAgentId != definition.Id)
            {
                names = names.Where(name => !string.Equals(name, UserQuestions.QualifiedToolName, StringComparison.OrdinalIgnoreCase));
            }

            if (airGapped || BrowserWorkspace?.IsAvailable != true || runContextAccessor.Current?.ExecutionKind != RunExecutionKind.WebChat)
            { names = names.Except(BrowserToolNames, StringComparer.OrdinalIgnoreCase); }

            if (!shellGranted)
            { names = names.Except(ShellToolNames, StringComparer.OrdinalIgnoreCase); }

            return names;
        }

        var tools = runtimeTools ?? agentOrchestrator.Tools;
        // Delegates share the tool snapshot. A saved name cannot transfer the caller's plugin approval.
        var ids = runContextAccessor.Current?.PluginMcpServerIds;
        var pluginTools = tools.Where(tool => ids?.Contains(tools.GetExternalToolMetadata(tool.Name)?.ServerId) == true).Select(tool => tool.Name);
        var allowedToolNames = ExcludeUnavailable(isActiveAgent ? definition.AllowedToolNames.Union(pluginTools, StringComparer.OrdinalIgnoreCase)
            : definition.AllowedToolNames.Except(pluginTools, StringComparer.OrdinalIgnoreCase));

        // Delegation instructions promise the wait tool, so it stays selected and visible with them.
        IEnumerable<string> pinnedToolNames = definition.PinnedToolNames;
        if (delegates)
        {
            allowedToolNames = allowedToolNames.Union([WaitToolset.QualifiedToolName], StringComparer.OrdinalIgnoreCase);
            pinnedToolNames = pinnedToolNames.Union([WaitToolset.QualifiedToolName], StringComparer.OrdinalIgnoreCase);
        }

        if (definition.IsToolSearchEnabled)
        {
            // Only unchecked tools that this run could expose once checked, so the hint names a fix that works.
            var disabledToolNames = listDisabledTools
                ? ExcludeUnavailable(tools.Select(tool => tool.Name)
                        .Except(definition.AllowedToolNames, StringComparer.OrdinalIgnoreCase)
                        .Except(allowedToolNames, StringComparer.OrdinalIgnoreCase))
                    .Where(name => resolver.Resolve(name) is AIFunction)
                    .ToList()
                : [];

            return new ToolSearchProvider(
                allowedToolNames,
                pinnedToolNames,
                tools,
                resolver,
                new LexicalToolSearchStrategy(),
                toolSearchInstructions,
                disabledToolNames);
        }

        // Tool exposure stays separate from workspace enforcement; the path policy runs in middleware.
        return new AgentToolProvider(
            allowedToolNames,
            tools,
            definition.ToolPolicies,
            airGapped,
            suppressApprovalRequiredTools);
    }

    /// <summary>Resolves a topic's mode and body before any caller renders its variables.</summary>
    public async Task<string?> ReadPromptInstructionAsync(string userId, string promptPath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userId)) { return null; }

        var instruction = await userDirectoryService.ReadPromptInstructionAsync(userId, promptPath,
            InstructionDefaults.GetValueOrDefault(promptPath), ct).ConfigureAwait(false);

        if (instruction is null || !ToolReference().IsMatch(instruction)) { return instruction; }

        // Resolve picker tokens before individual providers insert history, skills or other content.
        var names = ToolVariables();
        return ToolReference().Replace(instruction, match => names.GetValueOrDefault(Regex.Unescape(match.Groups["key"].Value), string.Empty));
    }

    [GeneratedRegex("""\{\{\s*tools(?:\.(?<key>\w+)|\["(?<key>(?:[\w-]|\\u[0-9a-fA-F]{4})+)"\])\s*\}\}""", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ToolReference();

    private async Task<AIContextProvider> CreateEnvironmentProviderAsync(
        string userId, AgentDefinition agentDefinition, Func<IReadOnlyList<AllowedDirectory>> workspaceResolver)
    {
        var provider = EnvironmentContextProvider.FromWorkspaceResolver(workspaceResolver);
        // A prompt may call only the registered functions whose tools this agent already has.
        provider.TemplateContext = TemplateContext.ForTools(agentDefinition.AllowedToolNames);
        provider.ToolVariables = ToolVariables();
        RuntimeEnvironmentInfo hostEnvironment = await CreateHostRuntimeEnvironmentInfoAsync(workspaceResolver).ConfigureAwait(false);
        provider.HostEnvironment = hostEnvironment;
        provider.NotificationChannels = NotificationChannels;
        provider.RuntimeEnvironment = ExecutionEnvironments?.Find(ExecutionProviderId) is { } definition
            ? new RuntimeEnvironmentInfo(
                Os: definition.Os,
                Architecture: RuntimeInformation.OSArchitecture.ToString(),
                Shell: definition.Id == "host" ? hostEnvironment.Shell : definition.Shell,
                PathSeparator: definition.UsesHostPaths ? hostEnvironment.PathSeparator : "/",
                WorkingDirectory: definition.UsesHostPaths ? hostEnvironment.WorkingDirectory : PathHelper.ResolveWorkingDirectoryAgentPath(workspaceResolver()) ?? "not available",
                HomeDirectory: definition.HomeDirectory ?? (definition.UsesHostPaths ? hostEnvironment.HomeDirectory : "not available"),
                TempDirectory: definition.TempDirectory ?? (definition.UsesHostPaths ? hostEnvironment.TempDirectory : "not available"),
                UsesHostPaths: definition.UsesHostPaths)
            : ExecutionProviderId is null ? hostEnvironment
                : new RuntimeEnvironmentInfo("unavailable", hostEnvironment.Architecture, "unavailable", "/",
                    "not available", "not available", "not available", UsesHostPaths: false);
        if (!string.IsNullOrWhiteSpace(userId))
        {
            provider.SystemPrompt = await ReadPromptInstructionAsync(userId, PromptFileNames.EnvironmentPrompt)
                .ConfigureAwait(false) ?? EnvironmentPromptDefaults.DefaultInstructions;
        }

        return new ProjectEnvironmentContextProvider(provider, runContextAccessor, projectAccess, nodeProjects, workspaceResolver);
    }

    private static async Task<RuntimeEnvironmentInfo> CreateHostRuntimeEnvironmentInfoAsync(
        Func<IReadOnlyList<AllowedDirectory>> workspaceResolver)
    {
        await using var shell = new LocalShellExecutor(new LocalShellExecutorOptions { Mode = ShellMode.Persistent });
        var directories = workspaceResolver();
        return new(RuntimeInformation.OSDescription, RuntimeInformation.OSArchitecture.ToString(),
            shell.ResolvedShellBinary, Path.DirectorySeparatorChar.ToString(),
            PathHelper.ResolveWorkingDirectoryHostPath(directories) ?? directories.FirstOrDefault()?.Value ?? "not available",
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Path.GetTempPath(), UsesHostPaths: true);
    }

    private AgentPersonalContextProvider CreateInstructionProvider(string userId, AgentDefinition agentDefinition,
        Func<IReadOnlyList<AllowedDirectory>> workspaceResolver)
    {
        return new AgentPersonalContextProvider(
            agentDefinition.InstructionSource is null ? agentDefinition.SystemInstruction
                : InstructionSelection.Select(agentDefinition.InstructionMode, agentDefinition.SystemInstruction,
                    GetAgentInstructionDefault(agentDefinition)),
            async cancellationToken =>
            {
                var variables = await userInstructionVariablesProvider.GetVariablesAsync(userId, cancellationToken).ConfigureAwait(false);
                var userContext = string.Empty;

                // File-backed personal context is only supported for shared agents.
                if (agentDefinition.IsShared)
                {
                    userContext = await sharedAgentContextRepository.GetAsync(userId, agentDefinition, cancellationToken).ConfigureAwait(false);
                }

                var now = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, variables.TimeZone);
                return new
                {
                    tools = ToolVariables(),
                    agent_name = agentDefinition.Name,
                    current_time = now.ToString("HH:mm"),
                    user_name = variables.UserName,
                    user_nickname = variables.UserNickname,
                    user_username = variables.UserUserName,
                    user_email = variables.UserEmail,
                    user_timezone = variables.TimeZone.Id,
                    user_context = userContext
                };
            })
        {
            TemplateContext = TemplateContext.ForTools(agentDefinition.AllowedToolNames) with { AllowedDirectories = workspaceResolver }
        };
    }

    public IReadOnlyList<AllowedDirectory> ResolveAllowedDirectories(
        string userId,
        AgentDefinition agentDefinition,
        IReadOnlyList<AllowedDirectory>? standardRunDirectories = null, AgentPackages? packages = null)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return [];
        }

        var directories = new List<AllowedDirectory>();

        foreach (string workspaceName in OrderDefaultFirst(agentDefinition.AllowedWorkspaces))
        {
            string workspacePath = userDirectoryService.GetWorkspaceDirectoryPath(userId, workspaceName);
            // Library sources are user-managed through Files; agents may read but never mutate them.
            WorkspaceAccessMode accessMode = string.Equals(
                workspaceName,
                UserFileNames.LibraryWorkspaceDirectory,
                StringComparison.OrdinalIgnoreCase)
                ? WorkspaceAccessMode.ReadOnly
                : WorkspaceAccessMode.ReadWrite;
            directories.Add(new AllowedDirectory(
                workspacePath,
                workspaceName,
                DirectorySourceKind.LocalPath,
                accessMode,
                AgentPath: PathHelper.ToWorkspaceAgentPath(workspaceName)));
        }

        string? dataPath = userDirectoryService.GetAgentPrivateDirectoryPath(agentDefinition.Id);
        if (!string.IsNullOrWhiteSpace(dataPath))
        {
            directories.Add(new AllowedDirectory(
                dataPath,
                AgentPrivateLabel,
                DirectorySourceKind.LocalPath,
                WorkspaceAccessMode.ReadWrite,
                AgentPath: PathHelper.SelfAgentPath));
        }

        // The shared folder needs the agent's opt-in and the owner's permission. Grants resolve synchronously,
        // and the permission service never resumes on a captured context.
        if (agentDefinition.IsSharedFolderEnabled &&
            permissions.GetGrantedAsync(userId).GetAwaiter().GetResult().Contains(UserPermissionKeys.SharedFolder))
        {
            directories.Add(new AllowedDirectory(
                userDirectoryService.GetSharedDirectoryPath(),
                SharedFolderLabel,
                DirectorySourceKind.LocalPath,
                WorkspaceAccessMode.ReadWrite,
                AgentPath: PathHelper.SharedAgentPath));
        }

        IEnumerable<AllowedDirectory> runDirectories = standardRunDirectories
            ?? runContextAccessor.Current?.StandardRunDirectories
            ?? [];
        foreach (var directory in runDirectories)
        {
            var grant = directory;
            if (PathHelper.TryGetContainingDirectory(grant.Value, directories, out var configured) &&
                configured?.AccessMode == WorkspaceAccessMode.ReadOnly)
            {
                if (grant.IsWorkingDirectory)
                {
                    throw new UnauthorizedAccessException("The selected project is read-only for this agent.");
                }

                grant = grant with { AccessMode = WorkspaceAccessMode.ReadOnly };
            }

            var duplicate = directories.FindIndex(existing => PathHelper.ArePathsEqual(existing.Value, grant.Value) &&
                existing.AgentPath != PathHelper.SelfAgentPath);
            if (duplicate >= 0)
            {
                var existing = directories[duplicate];
                directories[duplicate] = existing with
                {
                    AccessMode = existing.AccessMode == WorkspaceAccessMode.ReadOnly ? existing.AccessMode : grant.AccessMode,
                    IsWorkingDirectory = existing.IsWorkingDirectory || grant.IsWorkingDirectory
                };
                continue;
            }

            var label = grant.Label;
            var alias = grant.AgentPath ?? PathHelper.ToExtraMountAgentPath(label);
            for (var suffix = 2; directories.Any(existing => existing.AgentPath == alias); suffix++)
            {
                label = $"{grant.Label}-{suffix}";
                alias = PathHelper.ToExtraMountAgentPath(label);
            }

            directories.Add(grant with { Label = label, AgentPath = alias });
        }

        // Package roots are always scoped to this agent, including when a parent supplies other grants.
        if (packages is not null) { directories.AddRange(packages.Directories); }

        ValidateAgentPathCollisions(directories);
        if (directories.Any(directory => directory.IsWorkingDirectory))
        {
            _ = PathHelper.ResolveWorkingDirectoryHostPath(directories);
        }

        return directories;
    }

    /// <summary>Combines a child's configured access with its parent's shared roots, excluding private data.</summary>
    public IReadOnlyList<AllowedDirectory> ResolveDelegatedDirectories(
        string userId, AgentDefinition child, IReadOnlyList<AllowedDirectory> parentDirectories, AgentPackages? packages = null) =>
        ResolveAllowedDirectories(userId, child, parentDirectories.Where(directory =>
            directory.AgentPath != PathHelper.SelfAgentPath && !PathHelper.IsPackagePath(directory.AgentPath)).ToArray(), packages);

    /// <summary>Rejects aliases that duplicate another alias or conflict with a native grant.</summary>
    private static void ValidateAgentPathCollisions(IReadOnlyList<AllowedDirectory> directories)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var directory in directories)
        {
            if (string.IsNullOrWhiteSpace(directory.AgentPath))
            {
                continue;
            }

            string alias = PathHelper.ToSlashSeparatedRelativePath(directory.AgentPath).TrimEnd('/');
            if (!seen.Add(alias))
            {
                throw new InvalidOperationException($"More than one folder resolves to agent path '{alias}'. Use unique labels.");
            }

            if (!Path.IsPathFullyQualified(alias))
            {
                continue;
            }

            string aliasRoot = Path.GetFullPath(alias);
            foreach (AllowedDirectory candidate in directories.Where(static item => item.Kind == DirectorySourceKind.LocalPath))
            {
                string candidateRoot = Path.GetFullPath(candidate.Value);
                string? overlapRoot = PathHelper.IsPathWithinDirectory(candidateRoot, aliasRoot)
                    ? candidateRoot
                    : PathHelper.IsPathWithinDirectory(aliasRoot, candidateRoot)
                        ? aliasRoot
                        : null;
                if (overlapRoot is null)
                {
                    continue;
                }

                string mapped = Path.GetFullPath(Path.Combine(
                    directory.Value,
                    Path.GetRelativePath(aliasRoot, overlapRoot)));
                if (!PathHelper.ArePathsEqual(mapped, overlapRoot))
                {
                    throw new InvalidOperationException(
                        $"Folder '{directory.Label}' uses agent path '{alias}', which conflicts with folder '{candidate.Label}' at '{candidate.Value}'. Choose a different physical folder.");
                }
            }
        }
    }

    private static IEnumerable<string> OrderDefaultFirst(IEnumerable<string> workspaceNames)
    {
        return workspaceNames
            .Where(static name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(static name => string.Equals(name, UserFileNames.DefaultWorkspaceDirectory, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(static name => name, StringComparer.OrdinalIgnoreCase);
    }
}

#pragma warning restore MAAI001
