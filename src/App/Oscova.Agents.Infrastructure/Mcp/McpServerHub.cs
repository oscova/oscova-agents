using Oscova.Agents.Core.Auth;
using Oscova.Agents.Core.Nodes;
using Oscova.Agents.Core.Projects;
using Oscova.Agents.Core.Settings;
using Oscova.Agents.Collections;

using Microsoft.Extensions.AI;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Oscova.Agents.Core.Conversation;
using Oscova.Agents.Core;
using Oscova.Agents.Core.Interfaces;
using Oscova.Agents.Core.Mcp;
using Oscova.Agents.Execution;
using Oscova.Agents.Harness;
using Oscova.Agents.Infrastructure.Plugins;
using Oscova.Agents.Toolsets;
using Oscova.Agents.Runtime;
using Oscova.Agents.Utils;
using Oscova.Agents.Workspace;

namespace Oscova.Agents.Infrastructure.Mcp;

public sealed class McpServerHub : IMcpServerHub
{
    /// <summary>The MCP function property holding its <see cref="ExternalToolMetadata"/>, which a run keeps after the server's tools are removed.</summary>
    public const string ToolMetadataProperty = "oscova.mcpTool";

    private readonly ILogger<McpServerHub> _logger;
    private readonly IElicitationRouter _elicitationRouter;
    private readonly RunContextAccessor _runContextAccessor;
    private readonly string _userId;
    private readonly IUserDirectoryService _userDirectoryService;
    private readonly IExecutionEnvironmentCatalog _executionEnvironments;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IToolOutputStore _outputStore;
    private readonly TimeSpan _stdioShutdownTimeout;
    private readonly Lock _clientLock = new();

    private readonly Dictionary<Guid, McpClient> _clients = [];
    private readonly Dictionary<Guid, List<AIFunction>> _serverTools = [];
    private readonly List<AIFunction> _tools = [];
    private readonly Dictionary<string, ExternalToolMetadata> _toolMetadata =
        new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<AIFunction> Tools
    {
        get
        {
            lock (_clientLock)
            {
                return _tools.Concat(_projectHubs.Values.SelectMany(hub => hub.Tools))
                    .DistinctBy(tool => tool.Name, StringComparer.OrdinalIgnoreCase).ToArray();
            }
        }
    }

    public IReadOnlyDictionary<string, ExternalToolMetadata> ToolMetadata
    {
        get
        {
            lock (_clientLock)
            {
                return _toolMetadata.Concat(_projectHubs.Values.SelectMany(hub => hub.ToolMetadata))
                    .DistinctBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
            }
        }
    }

    /// <inheritdoc />
    public Action? ToolCollectionChanged { get; set; }

    public McpServerHub(
        ILogger<McpServerHub> logger,
        IElicitationRouter elicitationRouter,
        RunContextAccessor runContextAccessor,
        string userId,
        IUserDirectoryService userDirectoryService,
        IExecutionEnvironmentCatalog executionEnvironments,
        IHttpClientFactory httpClientFactory,
        IToolOutputStore outputStore,
        TimeSpan stdioShutdownTimeout)
    {
        _logger = logger;
        _elicitationRouter = elicitationRouter;
        _runContextAccessor = runContextAccessor;
        _userId = userId;
        _userDirectoryService = userDirectoryService;
        _executionEnvironments = executionEnvironments;
        _httpClientFactory = httpClientFactory;
        _outputStore = outputStore;
        _stdioShutdownTimeout = stdioShutdownTimeout;

    }

    private async ValueTask<ElicitResult> HandleElicitationAsync(
        ConnectionCalls calls, ElicitRequestParams? requestParams, CancellationToken token)
    {
        var call = Volatile.Read(ref calls.Current);
        if (requestParams is null || call?.Context is null || call.Token.IsCancellationRequested)
        {
            return new ElicitResult { Action = "cancel" };
        }

        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token, call.Token);
        try
        {
            var result = await _elicitationRouter.RouteElicitationAsync(
                requestParams, call.Context, cancellation.Token).ConfigureAwait(false);
            cancellation.Token.ThrowIfCancellationRequested();
            return ReferenceEquals(call, Volatile.Read(ref calls.Current))
                ? result : new ElicitResult { Action = "cancel" };
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            return new ElicitResult { Action = "cancel" };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MCP input routing failed for user {UserId}.", _userId);
            return new ElicitResult { Action = "cancel" };
        }
    }

    private readonly SemaphoreSlim _connectionGate = new(1, 1);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, McpServerHub> _projectHubs = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, ConnectionCalls> _calls = [];
    private readonly Dictionary<Guid, Attempt> _attempts = [];
    private readonly CancellationTokenSource _stopping = new();
    private McpToolSettings? _settings;
    private ExecutionPermissionRegistry? _executions;
    private IUserPermissionService? _permissions;
    private INodeDispatcher? _nodes;
    private ProjectAccessService? _projects;
    private ILoggerFactory? _logs;
    private ProjectDefinition? _project;
    private bool _airGapped;
    private Task? _reaper;

    /// <summary>Connects retained MCP processes to the existing account and execution-policy owners.</summary>
    public void BindGovernance(McpToolSettings settings, ExecutionPermissionRegistry executions,
        IUserPermissionService permissions, INodeDispatcher nodes, ProjectAccessService projects, ILoggerFactory logs)
    {
        _settings = settings;
        _executions = executions;
        _permissions = permissions;
        _nodes = nodes;
        _projects = projects;
        _logs = logs;
        executions.ConfigurationChanged += ConfigurationChangedAsync;
        executions.Changed += PermissionsChangedAsync;
        _reaper = ReapIdleAsync();
    }

    /// <summary>Builds one conversation's MCP view from the listed tools without replacing another project's tools.</summary>
    public async Task<AgentToolCollection?> GetRunToolsAsync(AgentToolCollection baseline, RunContext? run, CancellationToken ct,
        IReadOnlyCollection<string>? requiredToolNames = null)
    {
        if (_settings is null || _settings.GetAvailable().Count == 0) { return null; }

        if (run is not null && run.UserId != _userId) { throw new UnauthorizedAccessException("MCP account mismatch."); }

        var project = run?.ProjectId is { } id ? await _projects!.AuthorizeAsync(id, ct).ConfigureAwait(false) : null;
        var key = $"{project?.Id ?? "workspace"}/{run?.AirGapped == true}";
        McpServerHub? hub;
        await _connectionGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            // A replaced plugin revision's server goes here, so its tool names never collide with the new one.
            await ReleaseIdleAsync(ct).ConfigureAwait(false);

            if (!_projectHubs.TryGetValue(key, out hub))
            {
                hub = new McpServerHub(_logger, _elicitationRouter, _runContextAccessor, _userId,
                    _userDirectoryService, _executionEnvironments, _httpClientFactory, _outputStore, _stdioShutdownTimeout)
                {
                    _settings = _settings,
                    _executions = _executions,
                    _permissions = _permissions,
                    _nodes = _nodes,
                    _projects = _projects,
                    _logs = _logs,
                    _project = project,
                    _airGapped = run?.AirGapped == true,
                    ToolCollectionChanged = () => ToolCollectionChanged?.Invoke()
                };
                _projectHubs[key] = hub;
            }
        }
        finally { _connectionGate.Release(); }

        // Discovery callbacks replace the baseline, so retain selected tools' supplying identities first.
        var requiredTools = requiredToolNames?.Select(name => (
            Name: name,
            ServerId: baseline.GetExternalToolMetadata(name)?.ServerId)).ToArray() ?? [];

        // A listed tool needs the same agent and project approval as a connected one.
        var servers = _settings.GetAvailable().Where(server => hub.CanUse(server) &&
            (!IsPluginServer(server.Id) || run?.PluginMcpServerIds?.Contains(server.Id.ToString()) == true)).ToArray();

        await ListAsync(hub, servers, requiredTools, ct).ConfigureAwait(false);

        var tools = baseline.Clone();
        // Only published MCP functions belong to this hub, including hashed wire names.
        var mcpNames = ToolMetadata.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var tool in tools.ToArray())
        {
            if (mcpNames.Contains(tool.Name)) { tools.Remove(tool); }
        }

        // Copy only this run's servers while their tools and metadata are still paired.
        lock (hub._clientLock)
        {
            foreach (var server in servers)
            {
                if (!hub._serverTools.TryGetValue(server.Id, out var functions)) { continue; }

                foreach (var tool in functions)
                {
                    var metadata = hub._toolMetadata[tool.Name];
                    tools.Add(tool, metadata.ServerName, metadata.OriginalName, metadata.NetworkScope, metadata.ServerId);
                }
            }
        }

        // A selected tool whose server has no list yet stays in the run, and a call to it answers with the reason.
        foreach (var tool in requiredTools)
        {
            if (tools.Find(tool.Name) is null &&
                servers.FirstOrDefault(server => !hub.IsListed(server.Id) && Supplies(server, tool)) is { } server)
            {
                // The stand-in carries its server's identity, so a call to it is recorded like a call to the real tool.
                var metadata = new ExternalToolMetadata(server.Name, ToolNaming.SplitQualifiedName(tool.Name).Tool, server.NetworkScope, server.Id.ToString());
                tools.Add(AIFunctionFactory.Create(string () => throw Unavailable(server.Name), new AIFunctionFactoryOptions
                {
                    Name = tool.Name,
                    Description = Unavailable(server.Name).Message,
                    AdditionalProperties = new Dictionary<string, object?> { [ToolMetadataProperty] = metadata }
                }), metadata.ServerName, metadata.OriginalName, metadata.NetworkScope, metadata.ServerId);
            }
        }

        return tools;
    }

    /// <summary>Starts listing the run's servers that have no list yet, and gives the run's hub the account's lists.</summary>
    private async Task ListAsync(McpServerHub hub, McpServerConfig[] servers,
        (string Name, string? ServerId)[] requiredTools, CancellationToken ct)
    {
        // A server without a list is listed by the first hub that may reach it, and the build does not wait for the result.
        // A local-only run's own hub lists, so the run never starts a connection that may leave the machine.
        var attempts = servers.Where(server => !hub.IsListed(server.Id) && !IsListed(server.Id))
            .Select(server => (Server: server, Attempt: (CanUse(server) && !hub._airGapped ? this : hub).Connect(server))).ToArray();
        foreach (var (server, attempt) in attempts)
        {
            // Only a first attempt is waited for, and only for a server this agent uses through a ticked tool
            // or an approved plugin: 5 seconds from its start.
            var wait = attempt.Started + TimeSpan.FromSeconds(5) - DateTimeOffset.UtcNow;
            if (attempt.Failures == 0 && wait > TimeSpan.Zero &&
                (IsPluginServer(server.Id) || requiredTools.Any(tool => Supplies(server, tool))))
            {
                try { await attempt.Task.WaitAsync(wait, ct).ConfigureAwait(false); }
                catch (TimeoutException) { }
            }
        }

        foreach (var server in servers)
        {
            // The run's hub takes the account's list once, also under concurrent builds, and connects only when a tool is called.
            lock (_clientLock)
            {
                lock (hub._clientLock)
                {
                    if (_calls.TryGetValue(server.Id, out var calls) && !hub._serverTools.ContainsKey(server.Id))
                    {
                        _ = hub.Publish(server, calls.ForHub(), null, _serverTools[server.Id].Select(tool => tool.GetService<McpClientTool>()!));
                    }
                }
            }
        }
    }

    // A selected tool belongs to the server the baseline names for it, or to the server its name is qualified with.
    private static bool Supplies(McpServerConfig server, (string Name, string? ServerId) tool) =>
        tool.ServerId is not null ? tool.ServerId == server.Id.ToString() : server.Supplies(tool.Name);

    private static ToolFailureException Unavailable(string serverName) => new(
        $"MCP connection '{serverName}' is not available.",
        "Continue without its tools. Tell the user to check it in MCP server settings and reconnect.");

    // Refreshing the account catalog replaces config objects but keeps server IDs.
    private bool IsPluginServer(Guid id) => _settings?.PluginServers.Any(plugin => plugin.Id == id) == true;

    private bool CanUse(McpServerConfig server)
    {
        if (!server.IsEnabled) { return false; }

        return server.NodeId is null || server.NodeId == _project?.NodeId;
    }

    private async Task<IClientTransport> CreateTransportAsync(McpServerConfig server, CancellationToken ct, bool setup = false)
    {
        if (_settings is not null)
        {
            var definition = _settings.GetAvailable().FirstOrDefault(candidate => candidate.Id == server.Id);
            if (definition?.IsEnabled != true || !setup && !CanUse(definition))
            {
                throw new UnauthorizedAccessException("This MCP connection is not enabled for the selected environment.");
            }

            server = definition.Clone();
            if (!await _permissions!.IsOperatorAsync(_userId, ct).ConfigureAwait(false) &&
                _settings.McpServerConfigs.Any(candidate => candidate.Id == server.Id) &&
                server.Transport == McpTransportType.Stdio && server.NodeId is null)
            {
                throw new UnauthorizedAccessException("Personal MCP programs can run only on an authorized node.");
            }
        }

        if (server.Transport == McpTransportType.Stdio && server.ExecutionEnvironment == McpExecutionEnvironment.Containerized)
        {
            // A prepared node package does not grant authority after its server plugin is disabled.
            _executionEnvironments.GetContainerLauncher();
        }

        if (server.NodeId is not null)
        {
            return new NodeMcpClientTransport(_nodes!, _userId, _project, server, _airGapped, _logs!);
        }

        var local = server.Clone();
        if (local.Transport == McpTransportType.Stdio && string.IsNullOrWhiteSpace(local.WorkingDirectory))
        {
            local.WorkingDirectory = _userDirectoryService.GetWorkspaceDirectoryPath(_userId, UserFileNames.DefaultWorkspaceDirectory);
        }

        return await McpTransportFactory.CreateAsync(local, BuildWorkspaceMounts(), _executionEnvironments,
            _httpClientFactory, _logger, _stdioShutdownTimeout, ct).ConfigureAwait(false);
    }

    private async Task ConfigurationChangedAsync(string key)
    {
        var removed = false;
        foreach (var hub in _projectHubs.Values.Prepend(this))
        {
            // Matching listed servers removes a revoked server even after it has left the catalog.
            Guid[] connections;
            lock (hub._clientLock)
            {
                connections = hub._calls.Where(entry => entry.Value.ContainerKey == key || entry.Value.ResourceKey == key).Select(entry => entry.Key).ToArray();

                // A changed server also loses its pause.
                foreach (var id in hub._attempts.Keys.Where(id => _settings!.GetResourceKey(id) == key).ToArray()) { hub.EndPause(id); }
            }

            foreach (var id in connections) { await hub.RemoveServerAsync(id, CancellationToken.None).ConfigureAwait(false); }

            removed |= connections.Length > 0;
        }

        if (removed) { ToolCollectionChanged?.Invoke(); }
    }

    private async Task PermissionsChangedAsync(string userId, IReadOnlyList<string> granted)
    {
        if (userId != _userId || granted.Contains(UserPermissionKeys.Projects)) { return; }

        await _connectionGate.WaitAsync().ConfigureAwait(false);
        try
        {
            foreach (var hub in _projectHubs.Values.Where(hub => hub._project is not null))
            {
                await hub.DisposeAllClientsAsync().ConfigureAwait(false);
            }
        }
        finally { _connectionGate.Release(); }
    }

    private async Task ReapIdleAsync()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        try
        {
            while (await timer.WaitForNextTickAsync(_stopping.Token).ConfigureAwait(false))
            {
                await _connectionGate.WaitAsync(_stopping.Token).ConfigureAwait(false);
                try
                {
                    await ReleaseIdleAsync(_stopping.Token).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "MCP idle cleanup failed for user {UserId}.", _userId);
                }
                finally { _connectionGate.Release(); }
            }
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested) { }
    }

    /// <summary>
    /// Removes retired servers and closes connections unused for 30 minutes, while no call holds them.
    /// Callers hold <see cref="_connectionGate"/>.
    /// </summary>
    private async Task ReleaseIdleAsync(CancellationToken ct)
    {
        var retired = Retired();
        var removed = false;
        foreach (var hub in _projectHubs.Values.Prepend(this))
        {
            KeyValuePair<Guid, ConnectionCalls>[] calls;
            lock (hub._clientLock) { calls = hub._calls.ToArray(); }

            foreach (var pair in calls)
            {
                if (!await pair.Value.Gate.WaitAsync(0, ct).ConfigureAwait(false)) { continue; }

                try
                {
                    if (retired(pair.Value))
                    {
                        await hub.RemoveServerAsync(pair.Key, ct).ConfigureAwait(false);
                        removed = true;
                    }
                    // An unused connection closes and keeps its tools, and the next call opens it again.
                    else if (DateTimeOffset.UtcNow - pair.Value.LastUsed >= TimeSpan.FromMinutes(30)) { await hub.CloseAsync(pair.Key).ConfigureAwait(false); }
                }
                finally { pair.Value.Gate.Release(); }
            }
        }

        if (removed) { ToolCollectionChanged?.Invoke(); }
    }

    // A server is retired once no available server has the definition it was listed with, such as an updated or disabled plugin.
    private Func<ConnectionCalls, bool> Retired()
    {
        if (_settings is null) { return _ => false; }

        var available = _settings.GetAvailable().Select(server => JsonSerializer.Serialize(server)).ToHashSet(StringComparer.Ordinal);
        return calls => !available.Contains(calls.Definition);
    }

    public void LoadTools(IEnumerable<McpServerConfig> servers)
    {
        foreach (var server in servers)
        {
            if (_settings is null || CanUse(server)) { _ = Connect(server); }
        }
    }

    public Task<McpServerConnectionResult> AddServerAsync(McpServerConfig server, CancellationToken cancellationToken)
    {
        // An asked-for reconnect ends the server's pause, also in each run's hub, so the next call anywhere connects at once.
        // Only a reconnect of a shared server reaches a run's hub this way. A reconnect of an own server changes its configuration.
        foreach (var hub in _projectHubs.Values.Append(this)) { hub.EndPause(server.Id); }

        return Connect(server).Task.WaitAsync(cancellationToken);
    }

    // Forgets a finished attempt, so the server is tried again at its next use.
    private void EndPause(Guid serverId)
    {
        lock (_clientLock)
        {
            if (_attempts.GetValueOrDefault(serverId)?.Task.IsCompleted == true) { _attempts.Remove(serverId); }
        }
    }

    public async Task RemoveServerAsync(Guid serverId, CancellationToken cancellationToken)
    {
        lock (_clientLock) { _ = Unlist(serverId); }

        await CloseAsync(serverId).ConfigureAwait(false);
    }

    /// <summary>Starts or joins the one connection attempt of a server. A failed attempt keeps answering until its pause ends.</summary>
    private Attempt Connect(McpServerConfig server)
    {
        lock (_clientLock)
        {
            if (_attempts.TryGetValue(server.Id, out var attempt) &&
                (!attempt.Task.IsCompleted || DateTimeOffset.UtcNow < attempt.RetryAt))
            {
                return attempt;
            }

            var next = new Attempt { Failures = attempt?.Failures ?? 0 };
            // The attempt belongs to no caller, so a Stop in one chat never ends it for another.
            next.Task = Task.Run(() => RunAttemptAsync(server, next));
            return _attempts[server.Id] = next;
        }
    }

    private async Task<McpServerConnectionResult> RunAttemptAsync(McpServerConfig server, Attempt attempt)
    {
        using var userScope = BeginUserScope();
        // One limit covers connecting and listing, because a server can answer the handshake and then never list.
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(_stopping.Token);
        limit.CancelAfter(TimeSpan.FromSeconds(60));
        var result = new McpServerConnectionResult { ServerId = server.Id, ServerName = server.Name, Error = "Connection timed out." };
        var interrupted = false;
        try { result = await ConnectServerCoreAsync(server, limit.Token).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            interrupted = !limit.IsCancellationRequested;
            // A server that never answers is logged like one that refuses the connection.
            if (!interrupted && !_stopping.IsCancellationRequested)
            {
                _logger.LogError("Connecting to MCP server '{McpServerId}' timed out.", server.Id);
            }
        }

        lock (_clientLock)
        {
            if (_attempts.GetValueOrDefault(server.Id) == attempt)
            {
                // A connected server has nothing to remember, and a changed configuration is tried again at its next use.
                if (result.IsConnected || interrupted) { _attempts.Remove(server.Id); }
                // Any other failure answers for 30 seconds, doubling to 10 minutes, before the next use tries again.
                else { attempt.RetryAt = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(Math.Min(600, 30 * Math.Pow(2, attempt.Failures++))); }
            }
        }

        return result;
    }

    private async Task<McpServerConnectionResult> ConnectServerCoreAsync(McpServerConfig server, CancellationToken cancellationToken)
    {
        if (!server.IsValidForConnect())
        {
            _logger.LogWarning("Skipping MCP server '{McpServerId}' due to invalid configuration.", server.Id);
            return new McpServerConnectionResult
            {
                ServerId = server.Id,
                ServerName = server.Name,
                Error = "Server configuration is incomplete."
            };
        }

        // A reconnect replaces the open connection. The listed tools stay until the new list is in.
        await CloseAsync(server.Id).ConfigureAwait(false);

        McpClient? client = null;
        try
        {
            var resourceKey = _settings?.GetResourceKey(server.Id);
            var version = resourceKey is null ? 0 : _executions!.GetConfigurationVersion(resourceKey);
            using var admission = resourceKey is null ? null :
                _executions!.RegisterConfiguration(resourceKey, version, _userId, cancellationToken);
            cancellationToken = admission?.Token ?? cancellationToken;
            var containerKey = server.Transport == McpTransportType.Stdio && server.ExecutionEnvironment == McpExecutionEnvironment.Containerized
                && _executionEnvironments is ExecutionEnvironmentCatalog catalog ? catalog.ContainerConfigurationKey() : null;
            var containerVersion = containerKey is null || _executions is null ? 0 : _executions.GetConfigurationVersion(containerKey);
            using var containerAdmission = containerKey is null || _executions is null ? null :
                _executions.RegisterConfiguration(containerKey, containerVersion, _userId, cancellationToken);
            cancellationToken = containerAdmission?.Token ?? cancellationToken;
            var setup = server.NodeId is not null && _project is null;
            // The approval must still cover the files on disk at launch.
            server.ValidatePackage?.Invoke();
            var transport = await CreateTransportAsync(server, cancellationToken, setup).ConfigureAwait(false);
            var definition = JsonSerializer.Serialize(server);
            ConnectionCalls? calls;
            lock (_clientLock) { calls = _calls.GetValueOrDefault(server.Id); }

            // Tools already handed to a run keep working on the new connection. A changed setting has removed the list by now.
            if (calls?.Definition != definition)
            {
                calls = new ConnectionCalls
                {
                    Server = server,
                    ResourceKey = resourceKey,
                    Version = version,
                    Definition = definition,
                    ContainerKey = containerKey,
                    ContainerVersion = containerVersion,
                    Destination = server.NodeId is not null
                        ? $"Device {server.NodeId}" : "Server"
                };
            }

            var options = new McpClientOptions
            {
                ClientInfo = new() { Name = "Oscova.McpClient", Version = "1.0.0" },
                Handlers = new() { ElicitationHandler = (request, token) => HandleElicitationAsync(calls, request, token) }
            };
            client = await McpClient.CreateAsync(transport, options, cancellationToken: cancellationToken).ConfigureAwait(false);
            _logger.LogDebug("MCP server '{ConfigName}' identifies itself as '{ServerInfoName}'.", server.Name, GetServerInfoName(client));
            var tools = await client.ListToolsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            var (duplicate, changed) = Publish(server, calls, client, tools);
            if (changed) { ToolCollectionChanged?.Invoke(); }

            if (duplicate.Tool is not null)
            {
                _logger.LogWarning(
                    "MCP server '{McpServerId}' exposes duplicate tool name '{ToolName}'.",
                    server.Id,
                    duplicate.Metadata.OriginalName);
                return new McpServerConnectionResult
                {
                    ServerId = server.Id,
                    ServerName = server.Name,
                    Error = $"Tool name '{duplicate.Tool.Name}' is already exposed by an MCP server."
                };
            }

            _ = ObserveCompletionAsync(server.Id, server.Name, client);
            _logger.LogDebug("Connected to MCP server '{Name}'. Tools discovered: {Count}", server.Name, tools.Count);
            // The hub owns a published connection.
            client = null;
            return new McpServerConnectionResult
            {
                ServerId = server.Id,
                ServerName = server.Name,
                IsConnected = true,
                ToolCount = tools.Count
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to connect to MCP server '{McpServerId}'.", server.Id);
            return new McpServerConnectionResult
            {
                ServerId = server.Id,
                ServerName = server.Name,
                Error = ex.Message
            };
        }
        finally
        {
            // A connection that was not published has no owner, so it closes here.
            if (client is not null) { await client.DisposeAsync().ConfigureAwait(false); }
        }
    }

    /// <summary>
    /// Replaces a server's listed tools, with the connection that listed them when there is one.
    /// Returns the tool whose name another server already exposes, and whether the hub's tool names changed.
    /// </summary>
    private ((AIFunction Tool, ExternalToolMetadata Metadata) Duplicate, bool Changed) Publish(
        McpServerConfig server, ConnectionCalls calls, McpClient? client, IEnumerable<McpClientTool> tools)
    {
        var registrations = new List<(AIFunction Tool, ExternalToolMetadata Metadata)>();
        foreach (var tool in tools)
        {
            var metadata = new ExternalToolMetadata(server.Name, tool.ProtocolTool.Name, server.NetworkScope, server.Id.ToString());
            var qualifiedName = ToolNaming.BuildMcpQualifiedName(server.Name, tool.ProtocolTool.Name);
            registrations.Add((new ToolOutputLimitingFunction(new ConnectionFunction(
                tool.WithName(qualifiedName), this, server.Id, calls, metadata), _outputStore), metadata));
        }

        var qualifiedTools = registrations.ConvertAll(registration => registration.Tool);
        lock (_clientLock)
        {
            // A server replaces its own names, so only another server's name can collide.
            var previous = Unlist(server.Id);

            // Reserve each name before publication so collisions within this batch are rejected too.
            var toolNames = _toolMetadata.Keys.ToHashSet(StringComparer.Ordinal);
            var duplicate = registrations.FirstOrDefault(registration => !toolNames.Add(registration.Tool.Name));
            if (duplicate.Tool is not null) { return (duplicate, previous.Count > 0); }

            foreach (var registration in registrations)
            {
                _toolMetadata[registration.Tool.Name] = registration.Metadata;
            }

            _serverTools[server.Id] = qualifiedTools;
            _calls[server.Id] = calls;
            if (client is not null) { _clients[server.Id] = client; }

            // Plugin tools belong to approved runs only. Keep them out of the ordinary tool picker.
            if (!IsPluginServer(server.Id)) { _tools.AddRange(qualifiedTools); }

            return (default, !previous.SetEquals(qualifiedTools.Select(tool => tool.Name)));
        }
    }

    // One AllowedDirectory per user workspace, read-write, at /workspace/<name> (same rule as the shell sandbox).
    private IReadOnlyList<AllowedDirectory> BuildWorkspaceMounts()
    {
        return _userDirectoryService.ListWorkspaces(_userId)
            .Select(name => new AllowedDirectory(
                _userDirectoryService.GetWorkspaceDirectoryPath(_userId, name),
                name,
                DirectorySourceKind.LocalPath,
                WorkspaceAccessMode.ReadWrite,
                AgentPath: PathHelper.ToWorkspaceAgentPath(name)))
            .ToList();
    }

    private bool IsListed(Guid serverId)
    {
        lock (_clientLock)
        {
            return _serverTools.ContainsKey(serverId);
        }
    }

    // Removes a server's listed tools and returns their names. Callers hold _clientLock.
    private HashSet<string> Unlist(Guid serverId)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        _calls.Remove(serverId);
        if (_serverTools.Remove(serverId, out var tools))
        {
            foreach (var tool in tools)
            {
                _tools.Remove(tool);
                _toolMetadata.Remove(tool.Name);
                names.Add(tool.Name);
            }
        }

        return names;
    }

    private McpClient? DetachClient(Guid serverId, McpClient? expectedClient = null)
    {
        lock (_clientLock)
        {
            if (expectedClient is not null &&
                (!_clients.TryGetValue(serverId, out var currentClient) ||
                 !ReferenceEquals(currentClient, expectedClient)))
            {
                return null;
            }

            _clients.Remove(serverId, out var client);
            return client;
        }
    }

    // A closed connection keeps its listed tools, and the next call to one of them connects again.
    private async Task CloseAsync(Guid serverId, McpClient? expectedClient = null)
    {
        if (DetachClient(serverId, expectedClient) is { } client) { await client.DisposeAsync().ConfigureAwait(false); }
    }

    /// <summary>Returns the open connection of a listed tool's server, connecting through the shared attempt when it is closed.</summary>
    private async Task<McpClient> GetClientAsync(Guid serverId, ConnectionCalls calls, CancellationToken ct)
    {
        McpClient? Open()
        {
            lock (_clientLock)
            {
                // A tool from a list that has since been removed or replaced never reaches the newer configuration.
                if (!ReferenceEquals(_calls.GetValueOrDefault(serverId), calls))
                {
                    throw new InvalidOperationException("The MCP connection changed. Start a new request to reconnect.");
                }

                return _clients.GetValueOrDefault(serverId) is { Completion.IsCompleted: false } client ? client : null;
            }
        }

        if (Open() is { } open) { return open; }

        await Connect(calls.Server).Task.WaitAsync(ct).ConfigureAwait(false);
        return Open() ?? throw Unavailable(calls.Server.Name);
    }

    // Warnings mirror into the owner's inbox only; without the scope they reach every operator's system inbox.
    private IDisposable? BeginUserScope() =>
        _logger.BeginScope(new Dictionary<string, object?> { ["userId"] = _userId });

    // ServerInfo is null when a server found through discovery omits its identity, and throws while the client is not connected.
    private static string GetServerInfoName(McpClient client)
    {
        try
        {
            return client.ServerInfo?.Name ?? "(unknown)";
        }
        catch (InvalidOperationException)
        {
            return "(unknown)";
        }
    }

    private async Task ObserveCompletionAsync(Guid serverId, string serverName, McpClient client)
    {
        // Completion resolves with the closure details instead of throwing, so the transport failure is read off the result.
        var completion = await client.Completion.ConfigureAwait(false);
        using var userScope = BeginUserScope();

        var detachedClient = DetachClient(serverId, client);
        if (detachedClient is null)
        {
            return;
        }

        // A crashed stdio server explains itself on stderr; surface that rather than a bare disconnect.
        if (completion is StdioClientCompletionDetails stdio)
        {
            _logger.LogWarning(
                completion.Exception,
                "MCP server '{McpServerId}' disconnected. Exit code: {ExitCode}. Error output: {StandardError}",
                serverId,
                stdio.ExitCode,
                stdio.StandardErrorTail is null ? "(none)" : string.Join(Environment.NewLine, stdio.StandardErrorTail));
        }
        else
        {
            _logger.LogWarning(
                completion.Exception,
                "MCP server '{McpServerId}' disconnected.",
                serverId);
        }

        try
        {
            await detachedClient.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error while disposing disconnected MCP client for server {ServerId}.", serverId);
        }
    }

    private async Task DisposeAllClientsAsync()
    {
        McpClient[] clients;
        lock (_clientLock)
        {
            clients = _clients.Values.ToArray();
            _clients.Clear();
            _calls.Clear();
            _attempts.Clear();
            _serverTools.Clear();
            _tools.Clear();
            _toolMetadata.Clear();
        }

        await Task.WhenAll(clients.Select(client => client.DisposeAsync().AsTask())).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        // Stopping also ends the attempts that are still connecting, in every project.
        foreach (var hub in _projectHubs.Values.Prepend(this)) { await hub._stopping.CancelAsync().ConfigureAwait(false); }

        if (_reaper is not null)
        {
            _executions!.ConfigurationChanged -= ConfigurationChangedAsync;
            _executions.Changed -= PermissionsChangedAsync;
            await _reaper.ConfigureAwait(false);
        }

        await Task.WhenAll(_projectHubs.Values.Select(hub => hub.DisposeAllClientsAsync())
            .Append(DisposeAllClientsAsync())).ConfigureAwait(false);
        _stopping.Dispose();
    }

    private sealed class ToolOutputLimitingFunction(AIFunction inner, IToolOutputStore store) : DelegatingAIFunction(inner)
    {
        protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
        {
            object? result = await InnerFunction.InvokeAsync(arguments, cancellationToken).ConfigureAwait(false);
            if (result is TextContent text)
            {
                return new TextContent(ToolOutput.LimitText(store, "mcp", text.Text));
            }

            if (result is AIContent[] contents && contents.All(static content => content is TextContent))
            {
                string joined = string.Join("\n", contents.Cast<TextContent>().Select(static content => content.Text));
                return new TextContent(ToolOutput.LimitText(store, "mcp", joined));
            }

            if (result is JsonElement json && json.GetRawText().Length > ToolOutput.InlineTextChars && HasTextOnlyContent(json))
            {
                return ToolOutput.LimitText(store, "mcp", json.GetRawText());
            }

            return result;
        }

        private static bool HasTextOnlyContent(JsonElement json)
        {
            if (json.ValueKind != JsonValueKind.Object ||
                !json.TryGetProperty("content", out JsonElement content) ||
                content.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            return content.EnumerateArray().All(static item =>
                item.ValueKind == JsonValueKind.Object &&
                item.TryGetProperty("type", out JsonElement type) &&
                type.ValueKind == JsonValueKind.String &&
                type.GetString() == "text");
        }
    }

    /// <summary>One connection attempt of a server, shared by every caller while it runs and while its failure pauses.</summary>
    private sealed class Attempt
    {
        public Task<McpServerConnectionResult> Task = null!;
        public DateTimeOffset Started = DateTimeOffset.UtcNow;
        public DateTimeOffset RetryAt;
        public int Failures;
    }

    /// <summary>Serializes one listed server's requests so input belongs to its admitted caller.</summary>
    private sealed class ConnectionCalls
    {
        public required McpServerConfig Server;
        public SemaphoreSlim Gate { get; } = new(1, 1);
        public ActiveCall? Current;
        public DateTimeOffset LastUsed = DateTimeOffset.UtcNow;
        public string? ResourceKey;
        public string? ContainerKey;
        public long ContainerVersion;
        public long Version;
        public string Destination = "Server";
        public string Definition = "";

        /// <summary>Gives another hub the same list with its own connection and call order.</summary>
        public ConnectionCalls ForHub() => new()
        {
            Server = Server,
            ResourceKey = ResourceKey,
            ContainerKey = ContainerKey,
            ContainerVersion = ContainerVersion,
            Version = Version,
            Destination = Destination,
            Definition = Definition
        };
    }

    /// <summary>Retains the exact input route until this call finishes or is cancelled.</summary>
    private sealed record ActiveCall(ElicitationContext? Context, CancellationToken Token);

    /// <summary>Binds MCP callbacks to the caller rather than the user's other active chats.</summary>
    private sealed class ConnectionFunction(McpClientTool tool, McpServerHub owner, Guid serverId,
        ConnectionCalls calls, ExternalToolMetadata metadata) : DelegatingAIFunction(tool)
    {
        public override IReadOnlyDictionary<string, object?> AdditionalProperties { get; } =
            new Dictionary<string, object?>(tool.AdditionalProperties) { [ToolMetadataProperty] = metadata };

        public override string Description => $"{InnerFunction.Description}\nExecution environment: {calls.Destination}.";

        protected override async ValueTask<object?> InvokeCoreAsync(
            AIFunctionArguments arguments, CancellationToken cancellationToken)
        {
            var run = owner._runContextAccessor.Current;
            var definition = owner._settings?.GetAvailable().FirstOrDefault(server => server.Id == serverId);
            // A retained tool must check its original revision even after a catalog refresh removes the server.
            calls.Server.ValidatePackage?.Invoke();

            if (definition?.NodeId is not null && owner._project?.NodeId != definition.NodeId)
            {
                throw new InvalidOperationException("Select a project on this MCP connection's device before using its tools.");
            }

            if (run is not null && !string.Equals(run.UserId, owner._userId, StringComparison.Ordinal))
            {
                throw new UnauthorizedAccessException("The MCP connection belongs to another user.");
            }

            if (run?.ProjectId != owner._project?.Id && owner._settings is not null)
            {
                throw new InvalidOperationException("This MCP tool belongs to another project. Start a new run.");
            }

            using var permission = owner._executions?.Register(owner._userId,
                owner._project is null ? [] : [UserPermissionKeys.Projects], cancellationToken);
            using var configuration = calls.ResourceKey is null ? null : owner._executions!.RegisterConfiguration(
                calls.ResourceKey, calls.Version, owner._userId, cancellationToken);
            using var container = calls.ContainerKey is null || owner._executions is null ? null : owner._executions.RegisterConfiguration(
                calls.ContainerKey, calls.ContainerVersion, owner._userId, cancellationToken);
            using var admitted = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken,
                permission?.Token ?? cancellationToken, configuration?.Token ?? cancellationToken, container?.Token ?? cancellationToken);
            cancellationToken = admitted.Token;
            if (owner._project is not null) { await owner._projects!.AuthorizeAsync(owner._project.Id, cancellationToken).ConfigureAwait(false); }

            if (calls.ResourceKey is { } resourceKey) { run?.ConfigurationScope?.Track(owner._executions!, resourceKey, calls.Version); }

            if (calls.ContainerKey is { } containerKey && owner._executions is not null)
            { run?.ConfigurationScope?.Track(owner._executions, containerKey, calls.ContainerVersion); }

            await calls.Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            McpClient? client = null;
            try
            {
                client = await owner.GetClientAsync(serverId, calls, lifetime.Token).ConfigureAwait(false);
                lifetime.Token.ThrowIfCancellationRequested();
                Volatile.Write(ref calls.Current, new ActiveCall(run?.Elicitation, lifetime.Token));
                var result = await new McpClientTool(client, tool.ProtocolTool, tool.JsonSerializerOptions)
                    .InvokeAsync(arguments, lifetime.Token).ConfigureAwait(false);
                lifetime.Token.ThrowIfCancellationRequested();
                return result;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Closing before releasing the gate prevents cancelled work from questioning the next caller.
                if (client is not null) { await owner.CloseAsync(serverId, client).ConfigureAwait(false); }

                throw;
            }
            catch (Exception ex) when (client is not null && (ex is IOException or HttpRequestException || client.Completion.IsCompleted))
            {
                // A call that loses its connection says so, and the next call connects again.
                using var userScope = owner.BeginUserScope();
                owner._logger.LogWarning(ex, "MCP server '{McpServerId}' closed its connection during a call.", serverId);
                await owner.CloseAsync(serverId, client).ConfigureAwait(false);
                throw new ToolFailureException($"MCP connection '{metadata.ServerName}' closed during this call.", "Call the tool again to reconnect.");
            }
            finally
            {
                calls.LastUsed = DateTimeOffset.UtcNow;
                Volatile.Write(ref calls.Current, null);
                try { await lifetime.CancelAsync().ConfigureAwait(false); }
                finally { calls.Gate.Release(); }
            }
        }
    }

}
