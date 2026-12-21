using System.Text.Json;
using Oscova.Agents.Tasks;

namespace Oscova.Agents.Tests.Framework.Tasks;

public sealed class TaskExternalTriggerValidatorTests
{
    [Fact]
    public void ValidateParameters_WhenSourceDocumentIsDisposed_ReturnsUsableClones()
    {
        IReadOnlyDictionary<string, JsonElement> result;
        using (var document = JsonDocument.Parse("{\"name\":\"build\",\"count\":3,\"flag\":true,\"payload\":{\"id\":1}}"))
        {
            var supplied = document.RootElement.EnumerateObject()
                .ToDictionary(property => property.Name, property => property.Value);
            result = TaskExternalTriggerValidator.ValidateParameters(CreateTask(), supplied);
        }

        Assert.Equal("build", result["name"].GetString());
        Assert.Equal(3, result["count"].GetInt32());
        Assert.True(result["flag"].GetBoolean());
        Assert.Equal(1, result["payload"].GetProperty("id").GetInt32());
    }

    [Fact]
    public void ValidateParameters_WhenSuppliedNameDiffersByCase_UsesDeclaredName()
    {
        var supplied = new Dictionary<string, JsonElement>
        {
            ["NAME"] = JsonSerializer.SerializeToElement("build")
        };

        var result = TaskExternalTriggerValidator.ValidateParameters(CreateTask(), supplied);

        Assert.Equal("name", Assert.Single(result).Key);
        Assert.Equal("build", result["NAME"].GetString());
    }

    [Theory]
    [InlineData("{\"extra\":\"x\"}", TaskExternalTriggerValidationFailureKind.UnknownParameter, "extra", null)]
    [InlineData("{\"count\":3}", TaskExternalTriggerValidationFailureKind.RequiredParameterMissing, "name", null)]
    [InlineData("{\"name\":3}", TaskExternalTriggerValidationFailureKind.ParameterKindMismatch, "name", TaskExternalParameterKind.String)]
    public void ValidateParameters_WhenPayloadIsInvalid_ReportsTypedFailure(
        string json,
        TaskExternalTriggerValidationFailureKind expectedFailure,
        string expectedParameter,
        TaskExternalParameterKind? expectedKind)
    {
        using var document = JsonDocument.Parse(json);
        var supplied = document.RootElement.EnumerateObject().ToDictionary(property => property.Name, property => property.Value);

        var exception = Assert.Throws<TaskExternalTriggerValidationException>(
            () => TaskExternalTriggerValidator.ValidateParameters(CreateTask(), supplied));

        Assert.Equal(expectedFailure, exception.FailureKind);
        Assert.Equal(expectedParameter, exception.ParameterName);
        Assert.Equal(expectedKind, exception.ExpectedKind);
    }

    [Fact]
    public void ValidateParameters_WhenExternalTriggerIsDisabled_ReportsTypedFailure()
    {
        var task = CreateTask();
        task.ExternalTrigger.IsEnabled = false;

        var exception = Assert.Throws<TaskExternalTriggerValidationException>(
            () => TaskExternalTriggerValidator.ValidateParameters(task, new Dictionary<string, JsonElement>()));

        Assert.Equal(TaskExternalTriggerValidationFailureKind.TriggerDisabled, exception.FailureKind);
        Assert.Null(exception.ParameterName);
        Assert.Null(exception.ExpectedKind);
    }

    [Fact]
    public async Task Render_ReplacesParameterPlaceholders_AndRendersUnknownValuesEmpty()
    {
        using var document = JsonDocument.Parse("{\"name\":\"build\",\"count\":3}");
        var parameters = document.RootElement.EnumerateObject().ToDictionary(property => property.Name, property => property.Value.Clone());

        var rendered = await TaskInstructionRenderer.RenderAsync("Run {{parameters.name}} {{parameters.count}} {{agent.id}}", parameters);

        Assert.Equal("Run build 3 ", rendered);
    }

    /// <summary>Saved tool keys resolve to current names, including registered names with a hyphen.</summary>
    [Fact]
    public async Task Render_ResolvesToolNamesAlongsideTriggerValues()
    {
        const string instruction = """Use {{ tools.knowledge__save }} and {{ tools["my-calendar__list"] }} for {{ parameters["event-title"] }} on {{ current_date }}.""";
        var tools = new Dictionary<string, string> { ["knowledge__save"] = "knowledge__store", ["my-calendar__list"] = "my-calendar__list" };
        var parameters = new Dictionary<string, JsonElement> { ["event-title"] = JsonSerializer.SerializeToElement("Planning") };

        var rendered = await TaskInstructionRenderer.RenderAsync(instruction, parameters, tools: tools);

        Assert.Matches(@"^Use knowledge__store and my-calendar__list for Planning on \d{4}-\d{2}-\d{2}\.$", rendered);
    }

    [Fact]
    public async Task Render_WithObjectAndArray_UsesRawJson()
    {
        var parameters = new Dictionary<string, JsonElement>
        {
            ["payload"] = JsonSerializer.SerializeToElement(new { id = 1 }),
            ["items"] = JsonSerializer.SerializeToElement(new[] { 1, 2 })
        };

        var rendered = await TaskInstructionRenderer.RenderAsync(
            "Use {{parameters.payload}} {{parameters.items}}",
            parameters);

        Assert.Equal("Use {\"id\":1} [1,2]", rendered);
    }

    [Fact]
    public async Task Render_WhenValueContainsAnotherPlaceholder_DoesNotRescanReplacementText()
    {
        var parameters = new Dictionary<string, JsonElement>
        {
            ["first"] = JsonSerializer.SerializeToElement("{{parameters.second}}"),
            ["second"] = JsonSerializer.SerializeToElement("expanded")
        };

        var rendered = await TaskInstructionRenderer.RenderAsync(
            "Use {{parameters.first}}, {{parameters.second}}, and {{parameters.unknown}}.",
            parameters);

        Assert.Equal("Use {{parameters.second}}, expanded, and .", rendered);
    }

    [Fact]
    public async Task Render_WhenValueCallsTemplateFunction_KeepsItLiteral()
    {
        var parameters = new Dictionary<string, JsonElement>
        {
            ["note"] = JsonSerializer.SerializeToElement("{{ read_file \"secret.txt\" }}")
        };

        var rendered = await TaskInstructionRenderer.RenderAsync("Note: {{ parameters.note }}", parameters);

        Assert.Equal("Note: {{ read_file \"secret.txt\" }}", rendered);
    }

    private static AgentTaskDefinition CreateTask()
    {
        return new AgentTaskDefinition
        {
            ExternalTrigger = new TaskExternalTrigger
            {
                IsEnabled = true,
                Slug = "nightly-build",
                Parameters =
                [
                    new TaskExternalParameter { Name = "name", Kind = TaskExternalParameterKind.String, IsRequired = true },
                    new TaskExternalParameter { Name = "count", Kind = TaskExternalParameterKind.Number },
                    new TaskExternalParameter { Name = "flag", Kind = TaskExternalParameterKind.Boolean },
                    new TaskExternalParameter { Name = "payload", Kind = TaskExternalParameterKind.Json }
                ]
            }
        };
    }
}
