using System.Text.Json;
using System.Xml.Linq;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Oscova.Agents.Core.Auth;
using Oscova.Agents.Skills;
using Oscova.Agents.Utils;

#pragma warning disable MAAI001

namespace Oscova.Agents.Core.Conversation;

/// <summary>Executes a discovered script under the active run's shell permissions.</summary>
public delegate Task<object?> RunSkillScript(DiscoveredSkill skill, string file, JsonElement? arguments, CancellationToken ct);

/// <summary>Captures a managed package's version and registers its use when a tool is called.</summary>
public delegate Task<Func<CancellationToken, ExecutionPermissionRegistry.Registration>?> CaptureSkillUse(string name, CancellationToken ct);

/// <summary>Exposes assigned file skills using the same Unicode metadata reader as Settings and Import.</summary>
internal sealed class AssignedSkillsProvider(Func<CancellationToken, ValueTask<AIContext>> createContext) : AIContextProvider
{
    // Approval and invocation use the same nested names advertised by load_skill.
    private static readonly EnumerationOptions SupportFiles = new() { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };

    protected override ValueTask<AIContext> ProvideAIContextAsync(InvokingContext context, CancellationToken cancellationToken = default) =>
        createContext(cancellationToken);

    /// <summary>Capture the executing agent's assigned skills and publication versions.</summary>
    internal static async Task<AIContext> CreateContextAsync(string home, IReadOnlyList<DiscoveredSkill> assigned, string? prompt,
        bool scriptsEnabled, bool suppressApproval, RunSkillScript? runner, CaptureSkillUse? captureUse,
        CancellationToken cancellationToken)
    {
        var skills = assigned.ToDictionary(skill => skill.Name, StringComparer.Ordinal);

        var uses = new Dictionary<string, Func<CancellationToken, ExecutionPermissionRegistry.Registration>>();
        if (captureUse is not null)
        {
            foreach (var name in skills.Keys)
            {
                var register = await captureUse(name, cancellationToken).ConfigureAwait(false);
                if (register is not null) { uses.Add(name, register); }
            }
        }

        var listing = skills.Values.OrderBy(s => s.Name, StringComparer.Ordinal).Select(s => new XElement("skill", new XElement("name", s.Name), new XElement("description", s.Description)));
        var template = prompt ?? SkillsPromptDefaults.DefaultInstructions;
        if (!template.Contains("{skills}", StringComparison.Ordinal))
        {
            throw new ArgumentException("The skills prompt must contain the {skills} placeholder.");
        }

        var load = AIFunctionFactory.Create((string skillName, CancellationToken ct) => InvokeAsync(skillName, Operation.Load, null, null, ct),
            AgentSkillsProvider.LoadSkillToolName, "Loads the full content of a specific skill");
        var read = AIFunctionFactory.Create((string skillName, string resourceName, CancellationToken ct) => InvokeAsync(skillName, Operation.Resource, resourceName, null, ct),
            AgentSkillsProvider.ReadSkillResourceToolName, "Reads a resource listed by the skill.");
        var run = AIFunctionFactory.Create((string skillName, string scriptName, JsonElement? arguments = null, CancellationToken ct = default) =>
            InvokeAsync(skillName, Operation.Script, scriptName, arguments, ct), AgentSkillsProvider.RunSkillScriptToolName, "Runs a script listed by the skill.");

        return new AIContext
        {
            Instructions = template.Replace("{skills}", string.Join("\n", listing), StringComparison.Ordinal),
            Tools = [load, read, suppressApproval ? run : new ApprovalRequiredAIFunction(run)]
        };

        async Task<object?> InvokeAsync(string skillName, Operation operation, string? file, JsonElement? arguments, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(skillName)) { return "Error: Skill name cannot be empty."; }

            if (!skills.TryGetValue(skillName, out var skill)) { return $"Error: Skill '{skillName}' not found."; }

            // Check links from the installation root that owns this skill.
            var root = UserFileNames.SkillRoot(home, skillName);
            using var registration = uses.GetValueOrDefault(skillName)?.Invoke(ct);
            var token = registration?.Token ?? ct;
            token.ThrowIfCancellationRequested();

            if (operation == Operation.Load)
            {
                var path = Path.Combine(skill.DirectoryPath, "SKILL.md");
                if (!PathHelper.IsPathWithinDirectory(path, root) || PathHelper.HasSymlinkInPath(path, root))
                {
                    throw new UnauthorizedAccessException("The skill file must be inside its installation and cannot be linked.");
                }

                var document = await File.ReadAllTextAsync(path, token).ConfigureAwait(false);
                var resources = new XElement("available_resources", Files(root, skill, false)
                    .Select(n => new XElement("resource", new XAttribute("name", n.Name))));
                var scripts = new XElement("available_scripts", (scriptsEnabled ? Files(root, skill, true) : [])
                    .Select(n => new XElement("script", new XAttribute("name", n.Name),
                        new XElement("parameters_schema", """{"type":"array","items":{"type":"string"}}"""))));
                return $"{document}\n{resources}\n{scripts}";
            }

            var isScript = operation == Operation.Script;
            if (string.IsNullOrWhiteSpace(file)) { return $"Error: {operation} name cannot be empty."; }

            // Only a file advertised by the package is callable. Recheck links at use, including the skill directory.
            var selected = isScript && !scriptsEnabled ? default : Files(root, skill, isScript).FirstOrDefault(f => f.Name == file);
            if (selected.Path is null || PathHelper.HasSymlinkInPath(selected.Path, root))
            {
                return $"Error: {operation} '{file}' not found in skill '{skillName}'.";
            }

            if (isScript)
            {
                if (runner is null) { throw new InvalidOperationException("Skill scripts require a configured script runner."); }

                return await runner(skill, selected.Path, arguments, token).ConfigureAwait(false);
            }

            return await File.ReadAllTextAsync(selected.Path, token).ConfigureAwait(false);
        }
    }

    private enum Operation { Load, Resource, Script }

    /// <summary>Enumerates supported files inside the skill's resource or script folders.</summary>
    internal static IEnumerable<(string Name, string Path)> Files(string root, DiscoveredSkill skill, bool scripts)
    {
        var folders = scripts ? SkillFileDiscoveryOptions.ScriptDirectories : SkillFileDiscoveryOptions.ResourceDirectories;
        var extensions = scripts ? SkillFileDiscoveryOptions.ScriptExtensions : SkillFileDiscoveryOptions.ResourceExtensions;
        if (!PathHelper.IsPathWithinDirectory(skill.DirectoryPath, root) || PathHelper.HasSymlinkInPath(skill.DirectoryPath, root)) { yield break; }

        foreach (var directory in Directory.EnumerateDirectories(skill.DirectoryPath))
        {
            if (!folders.Contains(Path.GetFileName(directory), StringComparer.OrdinalIgnoreCase) ||
                PathHelper.HasSymlinkInPath(directory, root)) { continue; }

            foreach (var path in Directory.EnumerateFiles(directory, "*", SupportFiles))
            {
                if (extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase) &&
                    !Path.GetFileName(path).Contains('\\') &&
                    !string.Equals(Path.GetFileName(path), "SKILL.md", StringComparison.OrdinalIgnoreCase) &&
                    !PathHelper.HasSymlinkInPath(path, root))
                {
                    yield return (PathHelper.ToSlashSeparatedRelativePath(Path.GetRelativePath(skill.DirectoryPath, path)), path);
                }
            }
        }
    }
}
