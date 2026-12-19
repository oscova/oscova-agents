using System.Globalization;
using Discord;
using Discord.WebSocket;
using Microsoft.Extensions.Logging;
using Oscova.Agents.Channels;

namespace Oscova.Agents.Plugins.Discord;

/// <summary>Translates Discord events into normalized messages for the host.</summary>
public sealed class DiscordChannelConnection : IChannelConnection
{
    private const int MessageLimit = 2000;
    private readonly AgentPluginContext _services;
    private readonly ChannelConnectionContext _connection;
    private readonly ILogger _logger;
    private readonly DiscordSocketClient _client;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly ulong _authorizedUserId;

    /// <summary>Creates a disconnected client using one immutable configuration snapshot.</summary>
    public DiscordChannelConnection(AgentPluginContext services, ChannelConnectionContext connection, DiscordSettings settings)
    {
        _services = services;
        _connection = connection;
        _logger = services.LoggerFactory.CreateLogger<DiscordChannelConnection>();
        _authorizedUserId = ulong.Parse(settings.AuthorizedUserId, CultureInfo.InvariantCulture);
        _client = new DiscordSocketClient(new DiscordSocketConfig
        {
            UseInteractionSnowflakeDate = false,
            GatewayIntents = GatewayIntents.Guilds | GatewayIntents.GuildMessages |
                GatewayIntents.DirectMessages | GatewayIntents.MessageContent
        });
        _client.MessageReceived += OnMessageReceivedAsync;
        _client.Connected += OnConnectedAsync;
        _client.Disconnected += OnDisconnectedAsync;
        _client.Log += OnLogAsync;
    }

    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var token = await _services.CredentialResolver.ResolveAsync(
            DiscordChannel.Credential.Key, DiscordChannel.BotToken, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(token)) { throw new InvalidOperationException("Save the Discord bot token in Credentials before starting."); }

        cancellationToken.ThrowIfCancellationRequested();
        await _client.LoginAsync(TokenType.Bot, token).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        await _client.StartAsync().ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _lifetime.CancelAsync().ConfigureAwait(false);
        await _client.StopAsync().ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task SendNotificationAsync(string text, CancellationToken cancellationToken)
    {
        var channel = await OpenRecipientChannelAsync(cancellationToken).ConfigureAwait(false);
        await ReplyAsync(channel, text, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task SendFileAsync(string fileName, Stream content, CancellationToken cancellationToken)
    {
        var channel = await OpenRecipientChannelAsync(cancellationToken).ConfigureAwait(false);
        await UploadAsync(channel, fileName, content, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IMessageChannel> OpenRecipientChannelAsync(CancellationToken ct)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _lifetime.Token);
        var options = new RequestOptions { CancelToken = linked.Token };
        IUser? user = _client.GetUser(_authorizedUserId);
        user ??= await _client.Rest.GetUserAsync(_authorizedUserId, options).ConfigureAwait(false);
        if (user is null) { throw new InvalidOperationException("The Discord recipient could not be reached."); }

        return await user.CreateDMChannelAsync(options).ConfigureAwait(false);
    }

    private Task OnMessageReceivedAsync(SocketMessage message)
    {
        if (_lifetime.IsCancellationRequested || message.Author.Id != _authorizedUserId ||
            message.Author.Id == _client.CurrentUser?.Id)
        {
            return Task.CompletedTask;
        }

        var client = _connection.Transport;
        var attachments = message.Attachments.Select(attachment => new ChannelAttachment(
            attachment.Filename, attachment.ContentType, attachment.Size,
            ct => client.GetStreamAsync(attachment.Url, ct))).ToArray();
        var inbound = new ChannelMessage(message.Content ?? string.Empty,
            message.Author.Id.ToString(CultureInfo.InvariantCulture), message.Author.Username,
            message.Channel.Id.ToString(CultureInfo.InvariantCulture), null, attachments,
            (text, ct) => ReplyAsync(message.Channel, text, ct),
            () => message.Channel.EnterTypingState(), message.Author.IsBot,
            (name, content, ct) => UploadAsync(message.Channel, name, content, ct));
        // The host returns after admission so the SDK can receive the pending turn's replies.
        return _connection.Sink.ReceiveAsync(inbound, _lifetime.Token);
    }

    private async Task ReplyAsync(IMessageChannel channel, string text, CancellationToken ct)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _lifetime.Token);
        foreach (var chunk in TextChannelReplyChunker.Split(text, MessageLimit))
        {
            // Replies are inert text: mention markup from the agent never notifies users, roles or the server.
            await channel.SendMessageAsync(chunk, options: new RequestOptions { CancelToken = linked.Token },
                allowedMentions: AllowedMentions.None).ConfigureAwait(false);
        }
    }

    private async Task UploadAsync(IMessageChannel channel, string fileName, Stream content, CancellationToken ct)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _lifetime.Token);

        try
        {
            await channel.SendFileAsync(content, fileName, options: new RequestOptions { CancelToken = linked.Token },
                allowedMentions: AllowedMentions.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (linked.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Discord file upload failed.");
            throw new IOException("Discord file could not be sent. Check the bot's Attach Files permission in a server channel, that the user accepts direct messages from the bot, and the file size.", ex);
        }
    }

    // Connected follows both a fresh session and a gateway resume, while Ready follows only a fresh session.
    private Task OnConnectedAsync() => _connection.Sink.StatusChangedAsync(
        new(ChannelConnectionState.Connected, _client.CurrentUser?.Username));

    private Task OnDisconnectedAsync(Exception? exception)
    {
        if (exception is not null) { _logger.LogWarning(exception, "Discord connection was interrupted."); }

        return _connection.Sink.StatusChangedAsync(new(
            exception is null ? ChannelConnectionState.Disconnected : ChannelConnectionState.Error,
            Error: exception is null ? null : "Discord connection was interrupted. Check the connection logs."));
    }

    private Task OnLogAsync(LogMessage message)
    {
        var level = message.Severity switch
        {
            LogSeverity.Critical => LogLevel.Critical,
            LogSeverity.Error => LogLevel.Error,
            LogSeverity.Warning => LogLevel.Warning,
            _ => LogLevel.Debug
        };
        _logger.Log(level, message.Exception, "Discord: {Message}", message.Message);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _client.MessageReceived -= OnMessageReceivedAsync;
        _client.Connected -= OnConnectedAsync;
        _client.Disconnected -= OnDisconnectedAsync;
        _client.Log -= OnLogAsync;
        await _lifetime.CancelAsync().ConfigureAwait(false);
        try { await _client.DisposeAsync().ConfigureAwait(false); }
        finally
        {
            _connection.Transport.Dispose();
            _lifetime.Dispose();
        }
    }
}
