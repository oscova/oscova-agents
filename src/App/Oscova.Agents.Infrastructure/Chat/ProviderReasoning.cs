using Microsoft.Extensions.AI;
using Oscova.Agents.Llm;

namespace Oscova.Agents.Infrastructure.Chat;

/// <summary>Applies one provider's saved thinking choice to its requests.</summary>
internal static class ProviderReasoning
{
    /// <summary>Returns the level the provider's own request field must carry, or null when the model's default applies.</summary>
    /// <remarks>A saved level passes through untouched, because the same name can mean different things to two models.</remarks>
    internal static string? ApplySavedReasoning(this ModelProviderConfig config, ChatOptions options)
    {
        if (config.SupportsThinking)
        {
            options.Reasoning ??= new ReasoningOptions();
            options.Reasoning.Output ??= ReasoningOutput.Full;

            // Every off form and Claude's history filter read this shared value.
            if (config.ReasoningEffort == "none") { options.Reasoning.Effort ??= ReasoningEffort.None; }
        }

        switch (options.Reasoning?.Effort)
        {
            case null:
                // Default sends no level, so the model uses its own.
                return config.SupportsThinking ? config.ReasoningEffort : null;
            case ReasoningEffort.None:
                // Disabled reasoning cannot produce a thinking summary.
                options.Reasoning.Output = null;
                return null;
            case ReasoningEffort.ExtraHigh:
                return "xhigh";
            case var effort:
                return effort.ToString()!.ToLowerInvariant();
        }
    }
}
