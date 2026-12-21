using System.ComponentModel;
using System.Text.Json;
using Oscova.Agents.Core.Conversation;
using Oscova.Agents.Definitions;
using Oscova.Agents.Harness;
using Oscova.Agents.Tasks;
using Oscova.Agents.Templating;

namespace Oscova.Agents.Infrastructure.Toolsets;

/// <summary>
/// Lets the active agent look up the values and functions a task run condition or a task instruction may use,
/// so it never has to guess a name a plugin registered.
/// </summary>
public sealed class TemplateToolset(
    string userId,
    IAgentTaskRepository taskRepository,
    IAgentDefinitionRepository agentDefinitions,
    RunContextAccessor runContext,
    IReadOnlyList<TemplateEntry> registeredFunctions) : IAgentToolset
{
    /// <summary>The entries a task run condition may use.</summary>
    public const string TaskCondition = "task_condition";

    /// <summary>The entries a task instruction may use.</summary>
    public const string TaskInstruction = "task_instruction";

    /// <summary>Lists the values and functions the active agent, or one of its tasks, may write in a template.</summary>
    [DisplayName("list")]
    [AgentTool]
    [Description("""
        List the values and functions you may write in a task run condition or a task instruction.
        Each entry has its name, kind, signature, resultType, description, source and a ready example.
        A run condition is one true or false expression. It takes only the entries listed for task_condition.
        Call this before you set runCondition on agenttask__create or agenttask__update.
        It returns names only. It never runs a function and never returns a live value.
        """)]
    public async Task<string> ListAsync(
        [Description("Where you will write the entry: 'task_condition' (default) or 'task_instruction'.")] string use = TaskCondition,
        [Description("Optional task id from agenttask__list. Limits the entries to what that task may use.")] string? taskId = null,
        CancellationToken cancellationToken = default)
    {
        if (use is not (TaskCondition or TaskInstruction))
        {
            throw new ToolFailureException($"use '{use}' is not supported.",
                $"Set use to '{TaskCondition}' or '{TaskInstruction}'.");
        }

        var agentId = runContext.Current?.CurrentAgentId;
        var agent = string.IsNullOrWhiteSpace(agentId)
            ? null
            : await agentDefinitions.GetAgentAsync(userId, agentId, cancellationToken).ConfigureAwait(false);
        IEnumerable<string> tools = agent?.AllowedToolNames ?? [];
        AgentTaskDefinition? task = null;
        if (!string.IsNullOrWhiteSpace(taskId))
        {
            task = await taskRepository.GetTaskAsync(userId, taskId.Trim(), cancellationToken).ConfigureAwait(false)
                ?? throw new ToolFailureException($"taskId '{taskId}' is not one of your tasks.",
                    $"Use a task id returned by {ToolNaming.BuildToolsetQualifiedName<AgentTaskToolset>(nameof(AgentTaskToolset.ListTasksAsync))}.");
            // A task runs with its own tool list when it has one, otherwise with its agent's.
            var owner = await agentDefinitions.GetAgentAsync(userId, task.AgentId, cancellationToken).ConfigureAwait(false);
            var taskTools = task.RunScope?.AllowedToolNames ?? owner?.AllowedToolNames ?? [];
            tools = tools.Intersect(taskTools, StringComparer.OrdinalIgnoreCase);
        }

        var permittedTools = tools.ToArray();
        var entries = registeredFunctions.Where(entry => entry.IsPermitted(permittedTools)).ToList();
        if (use == TaskCondition)
        {
            // A condition takes true or false checks, and task_since as an argument of one.
            entries = [.. entries.Where(entry => entry.ResultType == TemplateEntry.BooleanType), TaskInstructionRenderer.TaskSince];
        }
        else
        {
            entries.AddRange(PromptTemplateRenderer.BuiltIns);
            entries.Add(new("tools.<tool_name>", TemplateEntry.ValueKind, "tools.<tool_name>", "string",
                "The current name of one of the agent's tools. Replace <tool_name> with the tool's name.",
                "tools.knowledge__find", TemplateEntry.BuiltInSource, []));
            entries.Add(TaskInstructionRenderer.TaskSince);
            entries.AddRange((task?.ExternalTrigger.Parameters ?? [])
                .Select(parameter => TemplateEntry.MemberPath("parameters", parameter.Name))
                .Select(path => new TemplateEntry(path, TemplateEntry.ValueKind, path, "string",
                    "The value a webhook start supplied for this parameter.", path, TemplateEntry.BuiltInSource, [])));
        }

        return JsonSerializer.Serialize(new
        {
            use,
            entries = entries.Select(entry => new
            {
                name = entry.Name,
                kind = entry.Kind,
                signature = entry.Signature,
                resultType = entry.ResultType,
                description = entry.Description,
                source = entry.Source,
                // A condition is a bare expression. A prompt writes the same expression inside braces.
                example = use == TaskCondition ? entry.Example : $"{{{{ {entry.Example} }}}}"
            })
        });
    }
}
