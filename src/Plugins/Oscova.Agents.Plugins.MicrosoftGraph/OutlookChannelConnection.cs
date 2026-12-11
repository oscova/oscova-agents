using Microsoft.Graph;
using Microsoft.Graph.Me.Messages.Item.Reply;
using Microsoft.Graph.Models;
using Oscova.Agents.Channels;

namespace Oscova.Agents.Plugins.MicrosoftGraph;

/// <summary>Reads and answers the Outlook channel mailbox through Microsoft Graph on the channel transport.</summary>
public sealed class OutlookChannelConnection(AgentPluginContext context, ChannelConnectionContext connection, EmailChannelSettings settings)
    : EmailChannelConnection(context, connection, settings, Definition.Title)
{
    /// <summary>Gets the Outlook channel declaration.</summary>
    public static ChannelDefinition Definition { get; } = new()
    {
        Id = "outlook",
        Title = "Outlook",
        TitleKey = PluginTextKeys.SettingsSectionOutlookLabel,
        Description = "Answer email from one authorized sender through an Outlook mailbox.",
        DescriptionKey = PluginTextKeys.SettingsSectionOutlookDescription,
        IconResourceName = "Oscova.Agents.Plugins.MicrosoftGraph.Icons.outlook.svg",
        Help = new PluginHelpTopic("outlook", "Oscova.Agents.Plugins.MicrosoftGraph.Help.outlook.md")
    };

    /// <inheritdoc />
    protected override async Task<string> GetMailboxAsync(CancellationToken ct)
    {
        var user = await (await ClientAsync(ct).ConfigureAwait(false)).Me.GetAsync(request =>
            request.QueryParameters.Select = ["mail", "userPrincipalName"], ct).ConfigureAwait(false);
        return user?.Mail ?? user?.UserPrincipalName ?? throw NotSignedIn();
    }

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<string>> ListUnreadAsync(CancellationToken ct)
    {
        var client = await ClientAsync(ct).ConfigureAwait(false);
        var page = await client.Me.MailFolders["inbox"].Messages.GetAsync(request =>
        {
            request.QueryParameters.Filter = $"isRead eq false and from/emailAddress/address eq '{Sender.Replace("'", "''", StringComparison.Ordinal)}'";
            request.QueryParameters.Select = ["id"];
        }, ct).ConfigureAwait(false);
        return [.. page?.Value?.Select(message => message.Id!) ?? []];
    }

    /// <inheritdoc />
    protected override async Task<EmailMessage> ReadAsync(string id, CancellationToken ct)
    {
        var client = await ClientAsync(ct).ConfigureAwait(false);
        var message = await client.Me.Messages[id].GetAsync(request =>
        {
            request.QueryParameters.Select = ["id", "conversationId", "from", "toRecipients", "ccRecipients", "uniqueBody", "internetMessageHeaders"];
            // uniqueBody leaves out the earlier mail this message quotes.
            request.Headers.Add("Prefer", "outlook.body-content-type=\"text\"");
        }, ct).ConfigureAwait(false) ?? throw new InvalidOperationException($"Outlook message {id} was not found.");

        return new(id, message.ConversationId!, message.From?.EmailAddress?.Address ?? string.Empty,
            [.. (message.ToRecipients ?? []).Concat(message.CcRecipients ?? []).Select(recipient => recipient.EmailAddress?.Address ?? string.Empty)],
            // Headers are listed top to bottom, so the first Authentication-Results is the one Exchange added.
            message.InternetMessageHeaders?.FirstOrDefault(header => string.Equals(header.Name, "Authentication-Results", StringComparison.OrdinalIgnoreCase))?.Value,
            EmailText.ExtractReply(message.UniqueBody?.Content ?? string.Empty));
    }

    /// <inheritdoc />
    protected override async Task SendReplyAsync(EmailMessage request, string text, CancellationToken ct)
    {
        var client = await ClientAsync(ct).ConfigureAwait(false);
        await client.Me.Messages[request.Id].Reply.PostAsync(new ReplyPostRequestBody
        {
            Message = new Message
            {
                ToRecipients = [new Recipient { EmailAddress = new EmailAddress { Address = Sender } }],
                Body = new ItemBody { ContentType = BodyType.Text, Content = text }
            }
        }, cancellationToken: ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    protected override async Task MarkReadAsync(IReadOnlyList<EmailMessage> messages, CancellationToken ct)
    {
        var client = await ClientAsync(ct).ConfigureAwait(false);
        foreach (var message in messages)
        {
            await client.Me.Messages[message.Id].PatchAsync(new Message { IsRead = true }, cancellationToken: ct).ConfigureAwait(false);
        }
    }

    private async Task<GraphServiceClient> ClientAsync(CancellationToken ct) =>
        await MicrosoftGraphClientFactory.CreateAsync(Context, Transport, EmailChannel.Account, ct).ConfigureAwait(false) ?? throw NotSignedIn();
}
