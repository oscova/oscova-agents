using System.Text.Json;
using Oscova.Agents.Infrastructure;
using Oscova.Agents.Core.ApiContracts.Agents;

namespace Oscova.Agents.Host.Components.Shared;

/// <summary>
/// Describes a prompt token that can be inserted into a textarea and explained in a short tooltip.
/// </summary>
public sealed record PromptVariableOption(string Token, string Description, string? ToolName = null, string? Source = null)
{
    // The same registered tool may also have a stable key used by existing instructions.
    internal static IReadOnlyList<PromptVariableOption> FromTools(IReadOnlyList<ToolGroup> groups, IReadOnlyDictionary<string, string>? bindings = null)
    {
        var options = new Dictionary<string, PromptVariableOption>(StringComparer.Ordinal);
        foreach (var (key, name) in bindings ?? PromptToolVariables.InstructionBindings)
        {
            options[name] = new(MemberToken("tools", key), ToolNaming.SplitQualifiedName(name).Tool, name);
        }

        foreach (var group in groups)
        {
            foreach (var tool in group.Tools)
            {
                var name = tool.QualifiedName;
                var token = options.TryGetValue(name, out var bound) ? bound.Token : MemberToken("tools", name);
                options[name] = new(token, tool.OriginalName, name, group.ServerName);
            }
        }

        return [.. options.Values];
    }

    // Scriban requires a quoted lookup for names such as "event-title" and hyphenated plugin names.
    internal static string MemberToken(string group, string name) =>
        char.IsDigit(name[0]) || name.Any(c => c != '_' && !char.IsLetterOrDigit(c))
            ? "{{ " + group + "[" + JsonSerializer.Serialize(name) + "] }}"
            : "{{ " + group + "." + name + " }}";
}
