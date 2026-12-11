namespace Oscova.Agents.Plugins.MicrosoftGraph;

/// <summary>Registers Microsoft account metadata, Outlook and To Do tools, and the Outlook channel.</summary>
public sealed class MicrosoftGraphAgentPlugin : IAgentPlugin
{
    /// <summary>Declares account support and per-user tool factories.</summary>
    public void Configure(AgentPluginBuilder builder)
    {
        var channel = new EmailChannel(OutlookChannelConnection.Definition, MicrosoftGraphProvider.Id,
            (context, connection, settings) => new OutlookChannelConnection(context, connection, settings));
        builder.UseResources<PluginText>()
            .AddOAuthProvider(MicrosoftGraphProvider.Definition)
            .AddToolset(context => new OutlookToolset(context))
            .AddToolset(context => new MicrosoftTodoToolset(context))
            .AddChannel(channel)
            .AddSettingsPanel(channel.SettingsPanel);
    }
}
