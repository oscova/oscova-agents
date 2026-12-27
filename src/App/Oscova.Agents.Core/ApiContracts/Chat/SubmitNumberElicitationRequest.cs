using System.Text.Json;

namespace Oscova.Agents.Core.ApiContracts.Chat;

/// <summary>Submits one or more numeric elicitation field values.</summary>
public sealed class SubmitNumberElicitationRequest
{
    public IDictionary<string, JsonElement> Values { get; set; } = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);

    public bool IsCancel { get; set; }
}
