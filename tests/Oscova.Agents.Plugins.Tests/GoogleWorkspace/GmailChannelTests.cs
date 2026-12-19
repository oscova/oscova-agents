using System.Buffers.Text;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Oscova.Agents.Channels;
using Oscova.Agents.Plugins.GoogleWorkspace;
using Oscova.Agents.Plugins.Tests.TestSupport;

namespace Oscova.Agents.Plugins.Tests.GoogleWorkspace;

/// <summary>Checks Gmail channel polling, sender authentication and reply failure reporting against a fake mailbox.</summary>
public sealed class GmailChannelTests
{
    private const string Mailbox = "oscova@example.test";
    private const string Sender = "owner@example.test";
    private const string Pass = "mx.google.com; dkim=pass header.i=@example.test header.s=s1 header.b=abc; spf=pass smtp.mailfrom=owner@example.test; dmarc=pass (p=NONE) header.from=example.test";

    [Fact]
    public async Task Polling_ChecksAtStartAndEachMinute_AndIgnoresForgedAuthentication()
    {
        var clock = new FakeTimeProvider();
        var checks = new SemaphoreSlim(0);
        var turns = 0;
        // The sender's own pass header sits below Gmail's failing one, so the message is not a request.
        var forged = Message("m1", "Request", "mx.google.com; dkim=none; dmarc=fail header.from=example.test", Pass);
        await using var connection = Connect(Mailbox, request => { checks.Release(); return forged; }, clock: clock,
            receive: () => Interlocked.Increment(ref turns));

        await connection.StartAsync(CancellationToken.None);
        await checks.WaitAsync(TimeSpan.FromSeconds(10));
        clock.Advance(TimeSpan.FromMinutes(1));
        await checks.WaitAsync(TimeSpan.FromSeconds(10));
        clock.Advance(TimeSpan.FromMinutes(1));
        await checks.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(0, turns);
    }

    [Fact]
    public async Task Reply_RefusedToken_KeepsErrorUntilAReplySucceeds()
    {
        var clock = new FakeTimeProvider();
        var refuse = false;
        var requests = new SemaphoreSlim(0);
        var received = new TaskCompletionSource<ChannelMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var statuses = new List<ChannelConnectionStatus>();
        await using var connection = Connect(Mailbox, _ => Message("m1", "Hello", Pass), clock, () =>
            {
                requests.Release();
                return refuse ? throw new HttpRequestException("Offline mode is on: credential-backed outbound requests are blocked.") : "token";
            },
            onMessage: message => received.TrySetResult(message), status: statuses.Add);
        await connection.StartAsync(CancellationToken.None);
        var message = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        refuse = true;

        await Assert.ThrowsAsync<IOException>(() => message.ReplyAsync("Answer", CancellationToken.None));
        // The next check fails too, then one succeeds, and a third check proves the successful one finished.
        await NextCheckAsync();
        refuse = false;
        await NextCheckAsync();
        await NextCheckAsync();

        Assert.Equal("Hello", message.Text);
        Assert.Equal(ChannelConnectionState.Error, statuses[^1].State);
        Assert.Contains("Offline mode is on", statuses[^1].Error, StringComparison.Ordinal);

        async Task NextCheckAsync()
        {
            while (requests.CurrentCount > 0) { await requests.WaitAsync(); }

            clock.Advance(TimeSpan.FromMinutes(1));
            Assert.True(await requests.WaitAsync(TimeSpan.FromSeconds(10)));
        }
    }

    private static GmailChannelConnection Connect(string mailbox, Func<HttpRequestMessage, string> read,
        FakeTimeProvider? clock = null, Func<string>? token = null, Action? receive = null,
        Action<ChannelMessage>? onMessage = null, Action<ChannelConnectionStatus>? status = null)
    {
        var handler = new StubHttpMessageHandler(request =>
        {
            var path = request.RequestUri!.PathAndQuery;
            var json = path.EndsWith("/profile", StringComparison.Ordinal) ? $$"""{"emailAddress":"{{mailbox}}"}"""
                : path.Contains("/messages?q=", StringComparison.Ordinal) ? """{"messages":[{"id":"m1"}]}"""
                : read(request);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        });
        return new GmailChannelConnection(
            PluginTestContext.Create(new MissingCredentials(), Path.GetTempPath(), Path.GetTempPath(),
                (_, _) => Task.FromResult<string?>(token?.Invoke() ?? "token"), clock: clock),
            PluginTestContext.Channel((message, _) => { receive?.Invoke(); onMessage?.Invoke(message); return Task.CompletedTask; },
                state => { status?.Invoke(state); return Task.CompletedTask; }, new HttpClient(handler)),
            new EmailChannelSettings { AuthorizedSender = Sender });
    }

    private static string Message(string id, string text, params string[] authenticationResults) => JsonSerializer.Serialize(new
    {
        id,
        threadId = "t1",
        payload = new
        {
            mimeType = "text/plain",
            headers = authenticationResults.Select(value => new { name = "Authentication-Results", value })
                .Append(new { name = "From", value = $"Owner <{Sender}>" }).Append(new { name = "To", value = Mailbox })
                .Append(new { name = "Subject", value = "Question" }),
            body = new { data = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(text)) }
        }
    });

    private sealed class MissingCredentials : IToolCredentialResolver
    {
        public Task<string?> ResolveAsync(string key, CancellationToken ct = default) => Task.FromResult<string?>(null);
        public Task<string?> ResolveAsync(string key, string field, CancellationToken ct = default) => ResolveAsync(key, ct);
    }
}
