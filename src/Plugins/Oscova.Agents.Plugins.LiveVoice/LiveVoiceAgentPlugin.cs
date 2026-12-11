using Oscova.Agents.Channels;
using Oscova.Agents.Speech;

namespace Oscova.Agents.Plugins.LiveVoice;

/// <summary>Registers local wake and interruption detection for the user's existing speech providers.</summary>
public sealed class LiveVoiceAgentPlugin : IAgentPlugin
{
    /// <summary>Declares the processor without loading audio models during host startup.</summary>
    public void Configure(AgentPluginBuilder builder) => builder.UseResources<PluginText>()
        .AddLiveVoiceProvider(context => new LiveVoiceProvider(context))
        .AddSettingsPanel(new("settings", PluginSettingsSlots.Page, null, typeof(LiveVoiceSettingsComponent),
            context => context, PluginSettingsAccess.CurrentUser,
            Help: new PluginHelpTopic("settings", "Oscova.Agents.Plugins.LiveVoice.Help.settings.md"))
        {
            Page = new("workspace", "Live Voice", "Configure local voice activation and conversation pauses.",
                PluginTextKeys.Title, PluginTextKeys.Hint, "Oscova.Agents.Plugins.LiveVoice.Icons.soundwave.svg")
        });
}

/// <summary>Opens one decoder for this user's microphone session.</summary>
internal sealed class LiveVoiceProvider(AgentPluginContext context) : ILiveVoiceProvider
{
    public async Task<LiveVoiceSession> OpenAsync(CancellationToken ct)
    {
        var settings = await LiveVoiceSettings.ReadAsync(context, ct).ConfigureAwait(false);
        string path = settings.Model.DirectoryPath(context);
        if (!Directory.Exists(path)) { throw new DirectoryNotFoundException("Download the selected model in Live Voice settings."); }

        VoskLibrary.Load(context.PluginDirectory);
        return new VoskSession(path, settings);
    }
}
