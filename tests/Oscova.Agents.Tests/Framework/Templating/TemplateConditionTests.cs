using Oscova.Agents.Templating;

namespace Oscova.Agents.Tests.Framework.Templating;

public sealed class TemplateConditionTests
{
    private static readonly string[] AgentTools = ["files__read"];
    private static readonly Dictionary<string, object?> Values = new() { ["task_since"] = "2026-12-20T08:00:00.0000000+00:00" };

    private readonly List<string> _calls = [];
    private readonly TemplateEntry[] _entries;

    public TemplateConditionTests()
    {
        _entries =
        [
            Function("is_ready", [], new Func<string, bool>(name => Record($"is_ready:{name}", name == "yes"))),
            Function("has_items", ["files__read"], new Func<string, Task<bool>>(since => Task.FromResult(Record($"has_items:{since}", true)))),
            Function("has_match", [], new Func<string, IDictionary<string, object>?, bool>((folder, where) =>
                Record($"has_match:{folder}:{where?["state"]}", true))),
            Function("has_mail", ["mail__list"], new Func<bool>(() => Record("has_mail", true))),
            Function("is_broken", [], new Func<bool>(() => throw new UnauthorizedAccessException("The folder is outside the allowed folders."))),
            Function("item_count", [], new Func<int>(() => 3)),
            new("task_since", TemplateEntry.ValueKind, "task_since", "string", "A time.", "task_since", "Built-in", [])
        ];
    }

    /// <summary>A usable condition returns its Boolean result, with named, map and registered-value arguments.</summary>
    [Theory]
    [InlineData("is_ready(\"yes\")", true)]
    [InlineData("!is_ready(\"yes\")", false)]
    [InlineData("is_ready(\"no\") || has_items(since: task_since)", true)]
    [InlineData("(is_ready(\"no\") || is_ready(\"yes\")) && !is_ready(\"no\")", true)]
    [InlineData("has_match(\"/workspace/knowledge/backlog\", {state: \"open\"})", true)]
    public async Task Evaluate_UsableCondition_ReturnsItsResult(string condition, bool expected)
    {
        Assert.Null(PromptTemplateRenderer.ValidateCondition(condition, _entries, AgentTools));

        Assert.Equal(expected, await PromptTemplateRenderer.EvaluateConditionAsync(condition, _entries, AgentTools, Values));
    }

    /// <summary>A registered value reaches the function as the caller supplied it.</summary>
    [Fact]
    public async Task Evaluate_RegisteredValueArgument_PassesTheCurrentValue()
    {
        await PromptTemplateRenderer.EvaluateConditionAsync("has_items(since: task_since)", _entries, AgentTools, Values);

        Assert.Equal(["has_items:2026-12-20T08:00:00.0000000+00:00"], _calls);
    }

    /// <summary>An operand the result does not need is never called.</summary>
    [Fact]
    public async Task Evaluate_DecidedByTheLeftOperand_SkipsTheRightOperand()
    {
        var result = await PromptTemplateRenderer.EvaluateConditionAsync("is_ready(\"no\") && has_items(since: task_since)", _entries, AgentTools, Values);

        Assert.False(result);
        Assert.Equal(["is_ready:no"], _calls);
    }

    /// <summary>Each kind of mistake is rejected with its own code, and nothing is called.</summary>
    [Theory]
    [InlineData("is_ready(", PromptTemplateRenderer.ConditionInvalid)]
    [InlineData("file_exist(\"a\")", PromptTemplateRenderer.ConditionUnknownName)]
    [InlineData("has_mail()", PromptTemplateRenderer.ConditionMissingTool)]
    [InlineData("is_ready()", PromptTemplateRenderer.ConditionArguments)]
    [InlineData("is_ready(3)", PromptTemplateRenderer.ConditionArguments)]
    [InlineData("is_ready(nmae: \"yes\")", PromptTemplateRenderer.ConditionArguments)]
    [InlineData("has_items(since: is_ready(\"yes\"))", PromptTemplateRenderer.ConditionArguments)]
    [InlineData("item_count() > 2", PromptTemplateRenderer.ConditionNotAllowed)]
    [InlineData("x = is_ready(\"yes\")", PromptTemplateRenderer.ConditionNotAllowed)]
    [InlineData("is_ready(\"yes\"); is_ready(\"no\")", PromptTemplateRenderer.ConditionNotAllowed)]
    [InlineData("is_ready(\"yes\") | string.upcase", PromptTemplateRenderer.ConditionNotAllowed)]
    [InlineData("task_since", PromptTemplateRenderer.ConditionNotBoolean)]
    [InlineData("item_count()", PromptTemplateRenderer.ConditionNotBoolean)]
    [InlineData("is_ready(\"yes\") && file_exist(\"a\")", PromptTemplateRenderer.ConditionUnknownName)]
    public async Task Validate_Mistake_IsRejectedWithItsCode(string condition, string expectedCode)
    {
        var error = PromptTemplateRenderer.ValidateCondition(condition, _entries, AgentTools);

        Assert.Equal(expectedCode, error?.Code);
        await Assert.ThrowsAsync<TemplateConditionException>(() =>
            PromptTemplateRenderer.EvaluateConditionAsync(condition, _entries, AgentTools, Values));
        Assert.Empty(_calls);
    }

    /// <summary>The correction names the rejected part and how to write it.</summary>
    [Fact]
    public void Validate_WrongArguments_NamesTheSignatureAndExample()
    {
        var error = PromptTemplateRenderer.ValidateCondition("is_ready()", _entries, AgentTools);

        Assert.Equal("'is_ready' has the wrong arguments. Write it as is_ready(name), for example is_ready(\"yes\").", error?.Message);
    }

    /// <summary>A check that cannot read its location fails the evaluation with its own reason, so a negated check cannot pass.</summary>
    [Fact]
    public async Task Evaluate_CheckThrows_FailsWithTheCheckReason()
    {
        var exception = await Assert.ThrowsAsync<TemplateConditionException>(() =>
            PromptTemplateRenderer.EvaluateConditionAsync("!is_broken()", _entries, AgentTools, Values));

        Assert.Equal("The folder is outside the allowed folders.", exception.Message);
    }

    /// <summary>Awaited prompt rendering calls the registered functions the agent's tools permit and no others.</summary>
    [Fact]
    public async Task RenderAsync_RegisteredFunctions_AreLimitedToTheAgentTools()
    {
        var functions = _entries.Where(entry => entry.Kind == TemplateEntry.FunctionKind).ToArray();
        var context = new PromptTemplateContext(TimeProvider.System, Functions: functions).ForTools(AgentTools);

        var rendered = await PromptTemplateRenderer.RenderAsync("[{{ has_items \"today\" }}][{{ has_mail }}]", new { }, context);

        Assert.Equal("[true][]", rendered);
        Assert.Equal(["has_items:today"], _calls);
    }

    private static TemplateEntry Function(string name, string[] requiredTools, Delegate function) =>
        TemplateEntry.FromFunction(name, "A check.", name == "is_ready" ? "is_ready(\"yes\")" : $"{name}()", "Built-in", requiredTools, function);

    private bool Record(string call, bool result)
    {
        _calls.Add(call);
        return result;
    }
}
