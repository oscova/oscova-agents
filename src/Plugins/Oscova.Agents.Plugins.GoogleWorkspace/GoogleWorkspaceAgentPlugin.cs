namespace Oscova.Agents.Plugins.GoogleWorkspace;

/// <summary>Registers Google account metadata, its Gmail, Calendar and YouTube tools, and the Gmail channel.</summary>
public sealed class GoogleWorkspaceAgentPlugin : IAgentPlugin
{
    /// <summary>Declares account support and per-user tool factories without opening a connection.</summary>
    public void Configure(AgentPluginBuilder builder)
    {
        var channel = new EmailChannel(GmailChannelConnection.Definition, GoogleWorkspaceProvider.Id,
            (context, connection, settings) => new GmailChannelConnection(context, connection, settings));
        builder.UseResources<PluginText>()
            .AddOAuthProvider(GoogleWorkspaceProvider.Definition)
            .AddToolset(context => new GmailToolset(context))
            .AddToolset(context => new GoogleCalendarToolset(context))
            .AddToolset(context => new YouTubeToolset(context))
            .AddChannel(channel)
            .AddSettingsPanel(channel.SettingsPanel);
    }
}
