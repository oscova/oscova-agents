namespace Oscova.Agents.Llm;

/// <summary>Declares a provider-owned checkbox and its label and help resource keys.</summary>
public sealed record ModelProviderBooleanOption(string Key, string LabelKey, string HelpKey)
{
    /// <summary>The stored value for an explicit opt-in. Off is represented by removing the key.</summary>
    public const string EnabledValue = "true";

    /// <summary>Reads this option from a saved provider or editor draft.</summary>
    public bool IsEnabled(ModelProviderConfig config) =>
        config.Options?.TryGetValue(Key, out var value) == true && value == EnabledValue;
}
