using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Oscova.Agents.Templating;

namespace Oscova.Agents.Tasks;

/// <summary>Renders a task instruction as a prompt template, with external-trigger values under <c>parameters</c>.</summary>
public static class TaskInstructionRenderer
{
    /// <summary>Renders the instruction, passing trigger values as model values so a value is never parsed as a template.</summary>
    public static string Render(string instruction, IReadOnlyDictionary<string, JsonElement> parameters,
        PromptTemplateContext? context = null, IReadOnlyDictionary<string, string>? tools = null)
    {
        var values = parameters.ToDictionary(parameter => parameter.Key, parameter => FormatValue(parameter.Value),
            StringComparer.OrdinalIgnoreCase);
        return PromptTemplateRenderer.Render(instruction, new { parameters = values, tools }, context);
    }

    private static string FormatValue(JsonElement value)
    {
        return value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : value.GetRawText();
    }
}
