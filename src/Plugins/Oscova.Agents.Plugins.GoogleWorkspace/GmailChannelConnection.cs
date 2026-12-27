using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Mail;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Oscova.Agents.Channels;

namespace Oscova.Agents.Plugins.GoogleWorkspace;

/// <summary>Reads and answers the Gmail channel mailbox through the Gmail REST API on the channel transport.</summary>
public sealed class GmailChannelConnection(AgentPluginContext context, ChannelConnectionContext connection, EmailChannelSettings settings)
    : EmailChannelConnection(context, connection, settings, Definition.Title)
{
    private const string Api = "https://gmail.googleapis.com/gmail/v1/users/me/";

    /// <summary>Gets the Gmail channel declaration.</summary>
    public static ChannelDefinition Definition { get; } = new()
    {
        Id = "gmail",
        Title = "Gmail",
        TitleKey = PluginTextKeys.SettingsSectionGmailLabel,
        Description = "Answer email from one authorized sender through a Gmail mailbox.",
        DescriptionKey = PluginTextKeys.SettingsSectionGmailDescription,
        IconResourceName = "Oscova.Agents.Plugins.GoogleWorkspace.Icons.gmail.svg",
        Help = new PluginHelpTopic("gmail", "Oscova.Agents.Plugins.GoogleWorkspace.Help.gmail.md")
    };

    /// <inheritdoc />
    protected override async Task<string> GetMailboxAsync(CancellationToken ct) =>
        (await SendAsync(HttpMethod.Get, "profile", null, ct).ConfigureAwait(false)).GetProperty("emailAddress").GetString()!;

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<string>> ListUnreadAsync(CancellationToken ct)
    {
        var query = Uri.EscapeDataString($"from:{Sender} is:unread in:inbox");
        var result = await SendAsync(HttpMethod.Get, $"messages?q={query}", null, ct).ConfigureAwait(false);
        // Gmail lists the newest message first, and the channel answers emails in the order they were sent.
        return result.TryGetProperty("messages", out var messages)
            ? [.. messages.EnumerateArray().Select(message => message.GetProperty("id").GetString()!).Reverse()] : [];
    }

    /// <inheritdoc />
    protected override async Task<EmailMessage> ReadAsync(string id, CancellationToken ct)
    {
        var message = await SendAsync(HttpMethod.Get, $"messages/{Uri.EscapeDataString(id)}?format=full", null, ct).ConfigureAwait(false);
        var payload = message.GetProperty("payload");
        // Gmail lists headers top to bottom, so the first Authentication-Results is the one Gmail added.
        var headers = payload.GetProperty("headers").EnumerateArray()
            .Select(header => (Name: header.GetProperty("name").GetString(), Value: header.GetProperty("value").GetString())).ToList();
        string? Header(string name) => headers.FirstOrDefault(header => string.Equals(header.Name, name, StringComparison.OrdinalIgnoreCase)).Value;

        return new(id, message.GetProperty("threadId").GetString()!, Addresses(Header("From")).FirstOrDefault() ?? string.Empty,
            [.. Addresses(Header("To")), .. Addresses(Header("Cc"))], Header("Authentication-Results"),
            EmailText.ExtractReply(FindText(payload) ?? string.Empty), Header("Subject") ?? string.Empty,
            Header("Message-ID"), Header("References"));
    }

    /// <inheritdoc />
    protected override async Task SendReplyAsync(EmailMessage request, string text, CancellationToken ct)
    {
        var subject = request.Subject.StartsWith("Re:", StringComparison.OrdinalIgnoreCase) ? request.Subject : $"Re: {request.Subject}";
        await SendAsync(HttpMethod.Post, "messages/send", new
        {
            raw = GmailToolset.BuildRawMessage(Sender, null, subject, text, isHtml: false, request.InternetMessageId, request.References),
            threadId = request.ThreadId
        }, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    protected override async Task MarkReadAsync(IReadOnlyList<EmailMessage> messages, CancellationToken ct)
    {
        // Only the answered messages are marked, so a follow-up that arrived before the reply stays unread for the next check.
        foreach (var message in messages)
        {
            await SendAsync(HttpMethod.Post, $"messages/{Uri.EscapeDataString(message.Id)}/modify",
                new { removeLabelIds = new[] { "UNREAD" } }, ct).ConfigureAwait(false);
        }
    }

    private async Task<JsonElement> SendAsync(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        var token = await Context.ResolveAccessTokenAsync(GoogleWorkspaceProvider.Id, EmailChannel.Account, ct).ConfigureAwait(false)
            ?? throw NotSignedIn();
        using var request = new HttpRequestMessage(method, Api + path) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await Transport.SendAsync(request, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            Logger.LogWarning("Gmail {Method} request returned {Status}: {Body}", method, (int)response.StatusCode,
                await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
            throw new HttpRequestException($"Gmail returned {(int)response.StatusCode} {response.ReasonPhrase}.", null, response.StatusCode);
        }

        return await response.Content.ReadFromJsonAsync<JsonElement>(ct).ConfigureAwait(false);
    }

    private static IEnumerable<string> Addresses(string? header)
    {
        var addresses = new MailAddressCollection();
        // A malformed address header names no recipient or sender that the channel can match.
        try { if (!string.IsNullOrWhiteSpace(header)) { addresses.Add(header); } }
        catch (FormatException) { }

        return addresses.Select(address => address.Address);
    }

    // The sender's own words are in the first plain-text part of the message tree.
    private static string? FindText(JsonElement part) =>
        string.Equals(part.GetProperty("mimeType").GetString(), "text/plain", StringComparison.OrdinalIgnoreCase) &&
        part.TryGetProperty("body", out var body) && body.TryGetProperty("data", out var data)
            ? GmailToolset.DecodeBody(data.GetString())
            : part.TryGetProperty("parts", out var parts) ? parts.EnumerateArray().Select(FindText).FirstOrDefault(text => text is not null) : null;
}
