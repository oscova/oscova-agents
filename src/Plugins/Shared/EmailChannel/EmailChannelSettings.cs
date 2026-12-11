using System.Net.Mail;
using Oscova.Agents.Channels;
using Oscova.Agents.Persistence;

#if GOOGLEWORKSPACE_PLUGIN
using Oscova.Agents.Plugins.GoogleWorkspace.Settings;
namespace Oscova.Agents.Plugins.GoogleWorkspace;
#elif MICROSOFTGRAPH_PLUGIN
using Oscova.Agents.Plugins.MicrosoftGraph.Settings;
namespace Oscova.Agents.Plugins.MicrosoftGraph;
#endif

/// <summary>Owns an email channel's per-user configuration, validation and encrypted YAML persistence.</summary>
public sealed record EmailChannelSettings : OfficialChannelConfiguration
{
    /// <summary>Names the authorized sender field in validation results.</summary>
    public const string AuthorizedSenderField = "authorized_sender";

    /// <summary>Gets the only address whose authenticated mail starts a turn, such as name@example.com.</summary>
    public string AuthorizedSender { get; init; } = string.Empty;

    /// <summary>Reads this plugin's channel model from its current-user bound store.</summary>
    public static async Task<EmailChannelSettings> LoadAsync(AgentPluginContext context, CancellationToken ct = default)
    {
        var content = await Store(context).ReadAsync("channel", ct).ConfigureAwait(false);
        return content is null ? new() : new YamlConverter().Deserialize<EmailChannelSettings>(content)
            ?? throw new InvalidDataException("Email channel configuration must be a YAML mapping.");
    }

    /// <summary>Atomically saves this plugin's YAML through the encrypted current-user store.</summary>
    public Task SaveAsync(AgentPluginContext context, CancellationToken ct = default) =>
        Store(context).WriteAsync("channel", new YamlConverter().Serialize(this), ct);

    private static IPluginSettings Store(AgentPluginContext context) => context.UserSettings
        ?? throw new InvalidOperationException("Email channel settings require an authenticated current-user store.");

    /// <summary>Requires one plain email address once the sender is entered or the channel must be complete.</summary>
    public IReadOnlyDictionary<string, ChannelValidationError> Validate(bool complete)
    {
        var errors = new Dictionary<string, ChannelValidationError>(StringComparer.Ordinal);
        if ((complete || !string.IsNullOrWhiteSpace(AuthorizedSender)) &&
            !(MailAddress.TryCreate(AuthorizedSender, out var address) && string.Equals(address.Address, AuthorizedSender, StringComparison.Ordinal)))
        {
            errors[AuthorizedSenderField] = new("Authorized sender must be one email address, such as name@example.com.",
                PluginTextKeys.ValidationAuthorizedSender);
        }

        return errors;
    }
}
