using System.Text.Json;
namespace Oscova.Agents.Host.Components.Prompts;

/// <summary>
/// Represents a numeric response collected from the user.
/// </summary>
public readonly record struct NumberElicitationChoice(Guid RequestId, IReadOnlyDictionary<string, JsonElement> Values, bool IsCancel);

