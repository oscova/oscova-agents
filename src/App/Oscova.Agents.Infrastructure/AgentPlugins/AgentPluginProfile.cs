using Oscova.Agents.Workspace;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Oscova.Agents.Core.AgentPlugins;
using Oscova.Agents.Core.Mcp;
using Oscova.Agents.Hooks;
using Oscova.Agents.Skills;
using Oscova.Agents.Utils;

namespace Oscova.Agents.Infrastructure.AgentPlugins;

/// <summary>One vendor plugin format (manifest, hooks, input, environment, output). A new vendor adds a subclass to <see cref="All"/>.</summary>
internal abstract class AgentPluginProfile
{
    /// <summary>Registered profiles in preference order, with the application's own format first.</summary>
    public static IReadOnlyList<AgentPluginProfile> All { get; } = [new OscovaPluginProfile(), new CodexPluginProfile(), new ClaudePluginProfile()];

    private const int DefaultTimeoutSeconds = 60;
    private const int MaxTimeoutSeconds = 300;

    // The events this host runs. Other standard events are listed as unsupported.
    private static readonly HookEventKind[] SupportedEvents =
    [
        HookEventKind.SessionStart, HookEventKind.UserPromptSubmit, HookEventKind.PreToolUse, HookEventKind.PostToolUse,
        HookEventKind.SubagentStart, HookEventKind.PreCompact, HookEventKind.PostCompact
    ];

    public abstract string Id { get; }
    protected abstract string ManifestPath { get; }

    // Folder import accepts standalone skills only.
    internal static bool HasManifest(string root, IWorkspaceFileAccess files) =>
        All.Any(profile => files.GetEntry(Path.Combine(root, profile.ManifestPath)) is not null);

    /// <summary>Reads a package with the first profile whose manifest it declares.</summary>
    public static AgentPluginPackage Load(string root) =>
        (All.FirstOrDefault(profile => File.Exists(Path.Combine(root, profile.ManifestPath)))
            ?? throw new InvalidDataException("No supported plugin manifest was found. Expected .oscova-plugin/plugin.json, .codex-plugin/plugin.json or .claude-plugin/plugin.json.")).Read(root);

    public static AgentPluginProfile? Find(string id) => All.FirstOrDefault(profile => profile.Id == id);

    /// <summary>Reads the declared package. A malformed manifest or hook file fails the install.</summary>
    public AgentPluginPackage Read(string root)
    {
        var manifest = ReadJson(root, ManifestPath) as JsonObject
            ?? throw new InvalidDataException($"{ManifestPath} must be a JSON object.");
        var name = (string?)manifest["name"] ?? "";

        if (!SkillDiscoverer.IsValidName(name))
        {
            throw new InvalidDataException($"{ManifestPath} name must use lowercase letters, digits and hyphens, at most 64 characters.");
        }

        var unsupported = new List<AgentPluginUnsupported>();
        var handlers = new List<AgentPluginHandler>();

        foreach (var hookFile in HookFiles(root, manifest))
        {
            ReadHooks(root, hookFile, handlers, unsupported);
        }

        foreach (var (key, label) in UnsupportedKeys)
        {
            if (manifest[key] is not null) { unsupported.Add(new(label, "This host does not run this component yet.")); }
        }

        var skillsDirectory = Contained(root, (string?)manifest["skills"] ?? "skills");
        var skills = Directory.Exists(skillsDirectory)
            ? new SkillDiscoverer().Discover(skillsDirectory)
                .Select(skill => new AgentPluginSkill(skill.Name, skill.Description,
                    PathHelper.ToSlashSeparatedRelativePath(Path.GetRelativePath(root, skill.DirectoryPath))))
                .ToArray()
            : [];
        var website = (string?)manifest["interface"]?["websiteURL"] ?? (string?)manifest["homepage"];
        return new AgentPluginPackage(
            name,
            (string?)manifest["version"] ?? "0.0.0",
            (string?)manifest["description"] ?? "",
            (string?)manifest["author"]?["name"],
            Uri.TryCreate(website, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps ? uri.ToString() : null,
            Id,
            skills,
            handlers,
            ReadMcpServers(root, manifest["mcpServers"]),
            unsupported);
    }

    /// <summary>Builds the minimal environment a handler sees, without inherited credentials or other vendors' switches.</summary>
    public abstract IReadOnlyDictionary<string, string> BuildEnvironment(string root, string data, string? projectDirectory);

    /// <summary>Replaces each <c>${NAME}</c> package variable in a declaration, since PowerShell reads that syntax as its own variable.</summary>
    public static string Expand(string value, IReadOnlyDictionary<string, string> variables) =>
        variables.Aggregate(value, (text, variable) => text.Replace($"${{{variable.Key}}}", variable.Value, StringComparison.Ordinal));

    /// <summary>Builds the JSON written to the handler's stdin. Only prompt handlers receive raw user text.</summary>
    public virtual string BuildInput(AgentPluginHookEvent hookEvent, string? projectDirectory)
    {
        var input = new JsonObject
        {
            ["session_id"] = hookEvent.ChatThreadId,
            ["cwd"] = projectDirectory,
            ["hook_event_name"] = hookEvent.Event.ToString()
        };

        switch (hookEvent.Event)
        {
            case HookEventKind.SessionStart: input["source"] = hookEvent.Source; break;
            case HookEventKind.UserPromptSubmit: input["prompt"] = hookEvent.Prompt; break;
            case HookEventKind.PreCompact or HookEventKind.PostCompact: input["trigger"] = hookEvent.Source; break;
            case HookEventKind.SubagentStart: input["agent_id"] = hookEvent.ChildAgentId; input["agent_type"] = hookEvent.ChildAgentName; break;
            case HookEventKind.PreToolUse or HookEventKind.PostToolUse:
                input["tool_name"] = hookEvent.ToolName;
                input["tool_input"] = hookEvent.ToolInput is { } arguments ? JsonNode.Parse(arguments.GetRawText()) : null;
                if (hookEvent.Event == HookEventKind.PostToolUse) { input["tool_outcome"] = hookEvent.ToolOutcome; }

                break;
        }

        return input.ToJsonString();
    }

    /// <summary>Returns whether the handler's matcher selects this event: a tool name, or the session source.</summary>
    public virtual bool Matches(AgentPluginHandler handler, AgentPluginHookEvent hookEvent)
    {
        if (string.IsNullOrEmpty(handler.Matcher) || handler.Matcher == "*") { return true; }

        var subject = hookEvent.Event switch
        {
            HookEventKind.PreToolUse or HookEventKind.PostToolUse => hookEvent.ToolName,
            HookEventKind.SessionStart or HookEventKind.PreCompact or HookEventKind.PostCompact => hookEvent.Source,
            HookEventKind.SubagentStart => hookEvent.ChildAgentName,
            _ => null
        };
        return subject is null || Regex.IsMatch(subject, $"^(?:{handler.Matcher})$",
            RegexOptions.None, TimeSpan.FromSeconds(1));
    }

    /// <summary>Maps exit code and output to a decision and context, or null for a failed run. Exit 2 or a block/deny field stops the action.</summary>
    public virtual AgentPluginHookOutput? ParseOutput(HookEventKind hookEvent, int exitCode, string stdout)
    {
        if (exitCode == 2) { return new(Blocked: true, Reason: stdout.Trim(), Context: null); }

        if (exitCode != 0) { return null; }

        var text = stdout.Trim();

        if (!text.StartsWith('{'))
        {
            // Plain stdout is context only for the events whose vendors define it so.
            return new(false, null, hookEvent is HookEventKind.SessionStart or HookEventKind.UserPromptSubmit ? text : null);
        }

        var json = JsonNode.Parse(text) as JsonObject ?? throw new JsonException("Hook output must be a JSON object.");
        var specific = json["hookSpecificOutput"];
        var blocked = (string?)json["decision"] == "block" || (bool?)json["continue"] == false ||
            (string?)specific?["permissionDecision"] == "deny";
        var reason = (string?)json["reason"] ?? (string?)json["stopReason"] ?? (string?)specific?["permissionDecisionReason"];
        return new(blocked, reason, (string?)specific?["additionalContext"]);
    }

    /// <summary>Lists hook files relative to the package root.</summary>
    protected virtual IEnumerable<string> HookFiles(string root, JsonObject manifest) =>
        (string?)manifest["hooks"] is { } path ? [path] : [];

    /// <summary>Manifest keys this host recognizes but does not run, with their display label.</summary>
    protected virtual IReadOnlyList<(string Key, string Label)> UnsupportedKeys =>
        [("apps", "Apps"), ("commands", "Commands"), ("agents", "Agents")];

    private static void ReadHooks(string root, string relativePath, List<AgentPluginHandler> handlers, List<AgentPluginUnsupported> unsupported)
    {
        var file = ReadJson(root, relativePath) as JsonObject ?? throw new InvalidDataException($"{relativePath} must be a JSON object.");
        if (file["modules"] is JsonArray { Count: > 0 }) { unsupported.Add(new($"UI modules ({relativePath})", "This host does not load in-process UI modules.")); }

        foreach (var (eventName, groups) in file["hooks"] as JsonObject ?? [])
        {
            if (!Enum.TryParse<HookEventKind>(eventName, out var kind) || !SupportedEvents.Contains(kind))
            {
                unsupported.Add(new($"{eventName} hook", "This host does not run this hook event yet."));
                continue;
            }

            foreach (var group in groups as JsonArray ?? throw new InvalidDataException($"{relativePath} {eventName} must be an array."))
            {
                foreach (var hook in group?["hooks"] as JsonArray ?? [])
                {
                    if ((string?)hook?["type"] != "command" || (string?)hook["command"] is not { Length: > 0 } command)
                    {
                        unsupported.Add(new($"{eventName} {(string?)hook?["type"]} hook", "Only command hooks run on this host."));
                        continue;
                    }

                    var timeout = (int?)hook["timeout"] ?? DefaultTimeoutSeconds;
                    handlers.Add(new(
                        $"{kind}-{handlers.Count(handler => handler.Event == kind) + 1}",
                        kind,
                        (string?)group!["matcher"],
                        command,
                        Math.Clamp(timeout, 1, MaxTimeoutSeconds),
                        (string?)hook["statusMessage"]));
                }
            }
        }
    }

    // The manifest names a server file or lists servers inline. Otherwise the package's .mcp.json applies.
    private static IReadOnlyList<McpServerConfig> ReadMcpServers(string root, JsonNode? declared)
    {
        var file = declared is JsonValue path ? ReadJson(root, (string)path!)
            : declared ?? (File.Exists(Path.Combine(root, ".mcp.json")) ? ReadJson(root, ".mcp.json") : null);
        return file is null ? [] : McpConfigJsonParser.Parse(file.ToJsonString());
    }

    protected static JsonNode? ReadJson(string root, string relativePath)
    {
        try { return JsonNode.Parse(File.ReadAllText(Contained(root, relativePath))); }
        catch (JsonException ex) { throw new InvalidDataException($"{relativePath} is not valid JSON: {ex.Message}", ex); }
    }

    protected static string Contained(string root, string relativePath) =>
        PathHelper.TryResolveContainedPath(root, relativePath, out var full)
            ? full
            : throw new InvalidDataException($"{relativePath} must stay inside the plugin.");
}

/// <summary>Oscova packages declare one hook file and expose the package and data directories.</summary>
internal sealed class OscovaPluginProfile : AgentPluginProfile
{
    public override string Id => "oscova";
    protected override string ManifestPath => ".oscova-plugin/plugin.json";

    public override IReadOnlyDictionary<string, string> BuildEnvironment(string root, string data, string? projectDirectory) =>
        new Dictionary<string, string> { ["PLUGIN_ROOT"] = root, ["PLUGIN_DATA"] = data };
}

/// <summary>Codex plugins: <c>.codex-plugin/plugin.json</c> names one hook file and Codex plugin variables.</summary>
internal sealed class CodexPluginProfile : AgentPluginProfile
{
    public override string Id => "codex";
    protected override string ManifestPath => ".codex-plugin/plugin.json";

    public override IReadOnlyDictionary<string, string> BuildEnvironment(string root, string data, string? projectDirectory) =>
        new Dictionary<string, string>
        {
            ["PLUGIN_ROOT"] = root,
            ["PLUGIN_DATA"] = data,
            ["CLAUDE_PLUGIN_ROOT"] = root,
            ["CLAUDE_PLUGIN_DATA"] = data
        };
}

/// <summary>Claude plugins: <c>.claude-plugin/plugin.json</c> lists hook files, defaulting to <c>hooks/hooks.json</c>.</summary>
internal sealed class ClaudePluginProfile : AgentPluginProfile
{
    public override string Id => "claude";
    protected override string ManifestPath => ".claude-plugin/plugin.json";

    protected override IReadOnlyList<(string Key, string Label)> UnsupportedKeys =>
        [.. base.UnsupportedKeys, ("userConfig", "Plugin settings"), ("outputStyles", "Output styles"), ("lspServers", "Language servers")];

    protected override IEnumerable<string> HookFiles(string root, JsonObject manifest) => manifest["hooks"] switch
    {
        JsonArray paths => paths.Select(path => (string?)path ?? throw new InvalidDataException("Claude hook paths must be strings.")),
        JsonValue path => [(string)path!],
        _ => File.Exists(Path.Combine(root, "hooks", "hooks.json")) ? ["hooks/hooks.json"] : []
    };

    public override IReadOnlyDictionary<string, string> BuildEnvironment(string root, string data, string? projectDirectory)
    {
        var environment = new Dictionary<string, string> { ["CLAUDE_PLUGIN_ROOT"] = root, ["CLAUDE_PLUGIN_DATA"] = data };
        if (projectDirectory is not null) { environment["CLAUDE_PROJECT_DIR"] = projectDirectory; }

        return environment;
    }
}

/// <summary>The event facts a profile turns into hook input. Prompt text is present only for prompt events.</summary>
internal sealed record AgentPluginHookEvent(
    HookEventKind Event,
    string UserId,
    string AgentId,
    string? ChatThreadId,
    string? Source = null,
    string? Prompt = null,
    string? ToolName = null,
    JsonElement? ToolInput = null,
    string? ToolOutcome = null,
    string? ChildAgentId = null,
    string? ChildAgentName = null);

/// <summary>A handler's mapped result: whether it stopped the action, why, and context to add.</summary>
internal sealed record AgentPluginHookOutput(bool Blocked, string? Reason, string? Context);
