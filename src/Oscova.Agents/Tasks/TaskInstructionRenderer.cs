using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Oscova.Agents.Templating;

namespace Oscova.Agents.Tasks;

/// <summary>Renders a task instruction as a prompt template, with external-trigger values under <c>parameters</c>.</summary>
public static class TaskInstructionRenderer
{
    /// <summary>
    /// Describes <c>task_since</c>, the value a task's run condition and instruction both read to find what is new
    /// since the task last did its work.
    /// </summary>
    public static TemplateEntry TaskSince { get; } = new("task_since", TemplateEntry.ValueKind, "task_since", "string",
        "Start time of this task's newest Completed run, or the task's creation time when it has none. ISO 8601 with offset.",
        "task_since", TemplateEntry.BuiltInSource, []);

    /// <summary>Formats the start of the newest Completed run, or the creation time, as the <c>task_since</c> value.</summary>
    public static string FormatTaskSince(DateTimeOffset? newestCompletedStart, DateTimeOffset createdAt) =>
        (newestCompletedStart ?? createdAt).ToString("O", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Renders the instruction, passing trigger values as model values so a value is never parsed as a template.</summary>
    public static Task<string> RenderAsync(string instruction, IReadOnlyDictionary<string, JsonElement> parameters,
        PromptTemplateContext? context = null, IReadOnlyDictionary<string, string>? tools = null, string? taskSince = null)
    {
        var values = parameters.ToDictionary(parameter => parameter.Key, parameter => FormatValue(parameter.Value),
            StringComparer.OrdinalIgnoreCase);
        return PromptTemplateRenderer.RenderAsync(instruction, new { parameters = values, tools, task_since = taskSince }, context);
    }

    private static string FormatValue(JsonElement value)
    {
        return value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : value.GetRawText();
    }
}
