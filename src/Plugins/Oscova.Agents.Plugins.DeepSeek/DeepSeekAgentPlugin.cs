namespace Oscova.Agents.Plugins.DeepSeek;

/// <summary>Contributes hosted DeepSeek speech providers using host-supplied credentials and transport.</summary>
public sealed class DeepSeekAgentPlugin : IAgentPlugin
{
    /// <summary>Registers speech recognition and synthesis without a separate credential declaration.</summary>
    public void Configure(AgentPluginBuilder builder)
    {
        builder.UseResources<PluginText>().AddSpeechRecognitionProvider(context => new DeepSeekSpeechProvider(context.CreateHttpClient()))
            .AddSpeechSynthesisProvider(context => new DeepSeekSpeechProvider(context.CreateHttpClient()))
            .AddSettingsPanel(new("recognition", PluginSettingsSlots.SpeechRecognition, DeepSeekSpeechProvider.ProviderType,
                typeof(SpeechRecognitionSettingsComponent), context => context, PluginSettingsAccess.CurrentUser))
            .AddSettingsPanel(new("synthesis", PluginSettingsSlots.SpeechSynthesis, DeepSeekSpeechProvider.ProviderType,
                typeof(SpeechSynthesisSettingsComponent), context => context, PluginSettingsAccess.CurrentUser));
    }
}
