using Oscova.Agents.Channels;

#if GOOGLEWORKSPACE_PLUGIN
using Oscova.Agents.Plugins.GoogleWorkspace.Settings;
namespace Oscova.Agents.Plugins.GoogleWorkspace;
#elif MICROSOFTGRAPH_PLUGIN
using Oscova.Agents.Plugins.MicrosoftGraph.Settings;
namespace Oscova.Agents.Plugins.MicrosoftGraph;
#endif

/// <summary>Declares a mailbox channel that answers one authorized sender through a named account of this plugin's provider.</summary>
public sealed class EmailChannel(ChannelDefinition definition, string providerId,
    Func<AgentPluginContext, ChannelConnectionContext, EmailChannelSettings, IChannelConnection> createConnection) : IAgentChannel
{
    /// <summary>Names the provider account that holds the channel mailbox, kept apart from the personal account.</summary>
    public const string Account = "channel";

    /// <inheritdoc />
    public ChannelDefinition Definition => definition;

    /// <summary>Gets the channel page, placed under Channels beside the other messaging channels.</summary>
    public AgentSettingsContribution SettingsPanel => new(definition.Id, PluginSettingsSlots.Page, null,
        typeof(EmailChannelSettingsComponent), context => new EmailChannelSettingsContext(context, definition.Id, definition.Title, providerId),
        PluginSettingsAccess.CurrentUser, Help: definition.Help)
    {
        Page = new("channels", definition.Title, definition.Description, definition.TitleKey, definition.DescriptionKey,
            definition.IconResourceName)
    };

    /// <inheritdoc />
    public async Task<ChannelRuntimeConfiguration> ReadConfigurationAsync(AgentPluginContext context, bool requireComplete, CancellationToken ct = default)
    {
        var settings = await EmailChannelSettings.LoadAsync(context, ct).ConfigureAwait(false);
        var errors = settings.Validate(requireComplete || settings.StartAtStartup);
        if (errors.Count > 0) { throw new ArgumentException(string.Join(" ", errors.Values.Select(error => error.Message))); }

        return new(settings.StartAtStartup, settings.AgentId, connection => createConnection(context, connection, settings));
    }
}

/// <summary>Binds the shared email channel page to its channel and the provider whose named account holds the mailbox.</summary>
public sealed record EmailChannelSettingsContext(PluginSettingsContext Settings, string ChannelId, string Title, string ProviderId);
