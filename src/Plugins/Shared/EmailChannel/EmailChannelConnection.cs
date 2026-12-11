using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Oscova.Agents.Channels;

#if GOOGLEWORKSPACE_PLUGIN
namespace Oscova.Agents.Plugins.GoogleWorkspace;
#elif MICROSOFTGRAPH_PLUGIN
namespace Oscova.Agents.Plugins.MicrosoftGraph;
#endif

/// <summary>Carries the parts of one incoming email that the channel filters on, submits and replies to.</summary>
/// <param name="Id">The provider's message identifier.</param>
/// <param name="ThreadId">The provider's email thread identifier, which selects the Oscova chat.</param>
/// <param name="From">The plain From address.</param>
/// <param name="Recipients">The plain To and Cc addresses.</param>
/// <param name="AuthenticationResults">The topmost Authentication-Results header value.</param>
/// <param name="Text">The sender's own words without quoted mail or signature.</param>
/// <param name="Subject">The subject line.</param>
/// <param name="InternetMessageId">The Message-ID header that a threaded reply references.</param>
/// <param name="References">The References header that a threaded reply extends.</param>
public sealed record EmailMessage(string Id, string ThreadId, string From, IReadOnlyList<string> Recipients,
    string? AuthenticationResults, string Text, string Subject = "", string? InternetMessageId = null, string? References = null);

/// <summary>Checks one signed-in mailbox each minute and submits the authorized sender's authenticated mail as channel turns.</summary>
public abstract class EmailChannelConnection : IChannelConnection
{
    private readonly ChannelConnectionContext _connection;
    private readonly CancellationTokenSource _lifetime = new();
    // Submitted messages stay unread until their thread is answered, so later checks skip them by ID.
    private readonly ConcurrentDictionary<string, EmailMessage> _submitted = new(StringComparer.Ordinal);
    private Task _polling = Task.CompletedTask;
    private string _mailbox = string.Empty;
    private bool _checkFailed, _replyFailed, _disposed;

    /// <summary>Creates a stopped connection from an immutable configuration snapshot.</summary>
    protected EmailChannelConnection(AgentPluginContext context, ChannelConnectionContext connection, EmailChannelSettings settings, string name)
    {
        Context = context;
        Name = name;
        _connection = connection;
        Sender = settings.AuthorizedSender;
        Logger = context.LoggerFactory.CreateLogger(GetType());
    }

    /// <summary>Gets the plugin context that resolves the mailbox token.</summary>
    protected AgentPluginContext Context { get; }
    /// <summary>Gets the connection-owned transport for mailbox requests.</summary>
    protected HttpClient Transport => _connection.Transport;
    /// <summary>Gets the only address whose mail starts a turn and receives replies.</summary>
    protected string Sender { get; }
    /// <summary>Gets the logger for mailbox failures.</summary>
    protected ILogger Logger { get; }
    /// <summary>Gets the product name used in status and error messages.</summary>
    protected string Name { get; }

    /// <summary>Returns the signed-in mailbox address, or throws when the channel account is not signed in.</summary>
    protected abstract Task<string> GetMailboxAsync(CancellationToken ct);
    /// <summary>Lists unread inbox message IDs from the sender.</summary>
    protected abstract Task<IReadOnlyList<string>> ListUnreadAsync(CancellationToken ct);
    /// <summary>Reads one message.</summary>
    protected abstract Task<EmailMessage> ReadAsync(string id, CancellationToken ct);
    /// <summary>Replies to the sender alone, from the mailbox, in the request's email thread.</summary>
    protected abstract Task SendReplyAsync(EmailMessage request, string text, CancellationToken ct);
    /// <summary>Marks answered messages read.</summary>
    protected abstract Task MarkReadAsync(IReadOnlyList<EmailMessage> messages, CancellationToken ct);

    /// <summary>Gives the sign-in correction when the channel account has no token.</summary>
    protected InvalidOperationException NotSignedIn() => new($"Connect the {Name} channel mailbox on its channel page before starting.");

    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
        try { _mailbox = await GetMailboxAsync(linked.Token).ConfigureAwait(false); }
        catch (OperationCanceledException) when (linked.IsCancellationRequested) { throw; }
        catch (InvalidOperationException) { throw; }
        catch (Exception ex)
        {
            Logger.LogError(ex, "{Channel} could not start.", Name);
            throw new InvalidOperationException($"{Name} could not start. Check the channel mailbox connection and connectivity.", ex);
        }

        await _connection.Sink.StatusChangedAsync(new(ChannelConnectionState.Connected, _mailbox)).ConfigureAwait(false);
        _polling = PollAsync(_lifetime.Token);
    }

    /// <inheritdoc />
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_disposed) { return; }

        await _lifetime.CancelAsync().ConfigureAwait(false);
        try { await _polling.ConfigureAwait(false); }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
    }

    /// <inheritdoc />
    public Task SendNotificationAsync(string text, CancellationToken cancellationToken) =>
        throw new NotSupportedException($"{Name} answers only the email threads it receives.");

    /// <inheritdoc />
    public Task SendFileAsync(string fileName, Stream content, CancellationToken cancellationToken) =>
        throw new NotSupportedException($"{Name} answers only the email threads it receives.");

    private async Task PollAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), Context.TimeProvider);
        do { await CheckAsync(ct).ConfigureAwait(false); }
        while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false));
    }

    private async Task CheckAsync(CancellationToken ct)
    {
        try
        {
            foreach (var id in await ListUnreadAsync(ct).ConfigureAwait(false))
            {
                if (_submitted.ContainsKey(id)) { continue; }

                var message = await ReadAsync(id, ct).ConfigureAwait(false);
                if (!IsRequest(message)) { continue; }

                _submitted[id] = message;
                // The host admits work before returning, so approval replies are read on the next check.
                await _connection.Sink.ReceiveAsync(new ChannelMessage(message.Text, Sender, Sender, _mailbox, message.ThreadId, [],
                    (text, token) => ReplyAsync(message, text, token)), ct).ConfigureAwait(false);
            }

            if (_checkFailed) { _checkFailed = false; await ReportRecoveredAsync().ConfigureAwait(false); }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            _checkFailed = true;
            Logger.LogError(ex, "{Channel} mailbox check failed.", Name);
            await _connection.Sink.StatusChangedAsync(new(ChannelConnectionState.Error, _mailbox,
                $"{Name} could not check the mailbox. {ex.Message}")).ConfigureAwait(false);
        }
    }

    // Only the sender's authenticated mail that names this mailbox in To or Cc is a request, approval replies included.
    private bool IsRequest(EmailMessage message) =>
        string.Equals(message.From, Sender, StringComparison.OrdinalIgnoreCase) &&
        message.Recipients.Contains(_mailbox, StringComparer.OrdinalIgnoreCase) &&
        EmailText.IsAuthenticated(message.AuthenticationResults, message.From);

    private async Task ReplyAsync(EmailMessage request, string text, CancellationToken ct)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _lifetime.Token);
        try
        {
            await SendReplyAsync(request, text, linked.Token).ConfigureAwait(false);
            var answered = _submitted.Values.Where(message => string.Equals(message.ThreadId, request.ThreadId, StringComparison.Ordinal)).ToList();
            await MarkReadAsync(answered, linked.Token).ConfigureAwait(false);
            foreach (var message in answered) { _submitted.TryRemove(message.Id, out _); }

            if (_replyFailed) { _replyFailed = false; await ReportRecoveredAsync().ConfigureAwait(false); }
        }
        catch (OperationCanceledException) when (linked.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            // A refused token, such as inside a Local-only run, stays on the status badge until a reply succeeds.
            _replyFailed = true;
            Logger.LogError(ex, "{Channel} reply failed in thread {ThreadId}.", Name, request.ThreadId);
            await _connection.Sink.StatusChangedAsync(new(ChannelConnectionState.Error, _mailbox, ex.Message)).ConfigureAwait(false);
            throw new IOException($"{Name} reply could not be sent. {ex.Message}", ex);
        }
    }

    // A check failure and a reply failure each keep the error until both have recovered.
    private Task ReportRecoveredAsync() => _checkFailed || _replyFailed ? Task.CompletedTask
        : _connection.Sink.StatusChangedAsync(new(ChannelConnectionState.Connected, _mailbox));

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed) { return; }

        try { await StopAsync(CancellationToken.None).ConfigureAwait(false); }
        finally
        {
            _connection.Transport.Dispose();
            _lifetime.Dispose();
            _disposed = true;
        }

        GC.SuppressFinalize(this);
    }
}
