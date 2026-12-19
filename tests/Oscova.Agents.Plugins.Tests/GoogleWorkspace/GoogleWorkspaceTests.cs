using Oscova.Agents.Plugins.Tests.TestSupport;
using Microsoft.Extensions.AI;
using System.Text;
using System.IO.Compression;
using System.Net;
using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using System.Web;
using System.Globalization;
using System.Text.RegularExpressions;
using NuGet.Packaging;
using Oscova.Agents.Collections;
using Oscova.Agents.Credentials;
using Oscova.Agents.Harness;
using Oscova.Agents.Plugins.GoogleWorkspace;
using Oscova.Agents.Policies;
using Oscova.Agents.Tests.TestSupport.TestPlugin;
using Oscova.Agents.Tests.TestSupport;

namespace Oscova.Agents.Plugins.Tests.GoogleWorkspace;

/// <summary>Proves Google registration, disconnected failures and package ownership.</summary>
public sealed class GoogleWorkspaceTests
{
    /// <summary>Reads an HTML body while leaving a named text attachment unfetched.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReadEmail_SelectsBodyInsteadOfNamedAttachment(bool mixed)
    {
        const string Body = "<p>The meeting is at noon.</p>";
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(Body));
        var calls = 0;
        var context = PluginTestContext.Create(new MissingCredentials(), Path.GetTempPath(), Path.GetTempPath(),
            (_, _) => Task.FromResult<string?>("access-token"), () => new StubHttpMessageHandler(request =>
            {
                calls++;
                var payload = mixed
                    ? $$$"""{"payload":{"mimeType":"multipart/mixed","parts":[{"mimeType":"multipart/alternative","parts":[{"mimeType":"text/html","body":{"data":"{{{encoded}}}"}}]},{"mimeType":"text/plain","filename":"notes.txt","body":{"attachmentId":"file-1"}}]}}"""
                    : request.RequestUri!.AbsolutePath.EndsWith("/attachments/body-1", StringComparison.Ordinal)
                        ? JsonSerializer.Serialize(new { data = encoded })
                        : """{"payload":{"mimeType":"text/html","body":{"attachmentId":"body-1"}}}""";
                Assert.DoesNotContain("file-1", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(payload, Encoding.UTF8, "application/json") };
            }));

        var result = await new GmailToolset(context).ReadEmailAsync("message-1");

        Assert.Contains(Body, result, StringComparison.Ordinal);
        Assert.Equal(mixed ? 1 : 2, calls);
    }

    /// <summary>Reads inline and separately stored text bodies through the same Gmail tool.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReadEmail_ResolvesBodyAttachment(bool separateBody)
    {
        const string Body = "The meeting is at noon.";
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(Body)).TrimEnd('=');
        var paths = new List<string>();
        var context = PluginTestContext.Create(new MissingCredentials(), Path.GetTempPath(), Path.GetTempPath(),
            (_, _) => Task.FromResult<string?>("access-token"), () => new StubHttpMessageHandler(request =>
            {
                var path = request.RequestUri!.AbsolutePath;
                paths.Add(path);
                var payload = path.EndsWith("/attachments/body-1", StringComparison.Ordinal)
                    ? JsonSerializer.Serialize(new { data = encoded })
                    : JsonSerializer.Serialize(new
                    {
                        payload = new
                        {
                            mimeType = "multipart/alternative",
                            parts = new[]
                    {
                        new { mimeType = "text/plain", body = new { data = separateBody ? null : encoded, attachmentId = separateBody ? "body-1" : null } }
                    }
                        }
                    });
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(payload, Encoding.UTF8, "application/json") };
            }));
        var gmail = new GmailToolset(context);
        var function = AIFunctionFactory.Create(typeof(GmailToolset).GetMethod(nameof(GmailToolset.ReadEmailAsync))!, gmail);

        var result = await function.InvokeAsync(new AIFunctionArguments { ["messageId"] = "message-1" });

        Assert.Contains(Body, result!.ToString(), StringComparison.Ordinal);
        Assert.Equal(separateBody ? 2 : 1, paths.Count);
        if (separateBody) { Assert.EndsWith("/users/me/messages/message-1/attachments/body-1", paths[1], StringComparison.Ordinal); }
    }

    /// <summary>Every Google operation releases its per-call transport on success and provider failure.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task Reads_DisposeOwnedTransport(int index)
    {
        foreach (var status in new[] { HttpStatusCode.OK, HttpStatusCode.BadRequest })
        {
            using var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(status)
            {
                Content = new StringContent(status == HttpStatusCode.OK
                    ? "{\"items\":[{\"id\":\"item-1\"}]}"
                    : "{\"error\":{\"code\":400,\"message\":\"invalid request\"}}", Encoding.UTF8, "application/json")
            });
            var context = PluginTestContext.Create(new MissingCredentials(), Path.GetTempPath(), Path.GetTempPath(),
                (_, _) => Task.FromResult<string?>("access-token"), () => handler);
            var (target, method, arguments, _) = CreateRead(index, context);
            var function = AIFunctionFactory.Create(target.GetType().GetMethod(method)!, target);
            if (status == HttpStatusCode.OK)
            {
                await function.InvokeAsync(arguments);
            }
            else
            {
                await Assert.ThrowsAsync<ToolFailureException>(() => function.InvokeAsync(arguments).AsTask());
            }

            Assert.True(handler.IsDisposed);
        }
    }

    /// <summary>Loads the real assembly and retains its provider and tool declarations.</summary>
    [Fact]
    public void Loader_PreservesAccountMetadataAndSharedFrameworkIdentity()
    {
        using var root = TestPluginRoot.Create();
        root.AddPluginFromProjectOutput(Path.Combine("src", "Plugins", "Oscova.Agents.Plugins.GoogleWorkspace"), "oscova.google-workspace");
        Assert.Empty(AgentPluginLoader.LoadDirectory(root.RootPath, new HashSet<string>()).Plugins);
        var catalog = AgentPluginLoader.LoadDirectory(root.RootPath);
        Assert.Empty(catalog.Diagnostics);
        var plugin = Assert.Single(catalog.Plugins);
        var provider = Assert.Single(plugin.OAuthProviders);
        Assert.Equal("google", provider.Id);
        Assert.Equal("Google", provider.DisplayName);
        Assert.Equal("Gmail, Calendar, YouTube", provider.Services);
        Assert.Equal(7, provider.Scopes.Count);
        Assert.Equal("offline", provider.AuthorizationParameters["access_type"]);
        Assert.Equal("consent select_account", provider.AuthorizationParameters["prompt"]);
        Assert.Same(provider.AppCredential, Assert.Single(plugin.Credentials));
        Assert.Equal(CredentialScope.System, provider.AppCredential.Scope);
        Assert.Equal(new[] { "clientId", "clientSecret" }, provider.AppCredential.Fields.Select(field => field.Name));
        Assert.Same(typeof(OAuthProviderDefinition).Assembly, provider.GetType().Assembly);
        using var identity = JsonDocument.Parse("{\"email\":\"person@example.test\"}");
        Assert.Equal("person@example.test", provider.ReadConnectedEmail(identity.RootElement));
        Assert.Equal(3, plugin.Toolsets.Count);
        var tools = plugin.Toolsets.SelectMany(toolset => toolset.ToolsetType.GetMethods())
            .Where(method => method.GetCustomAttribute<DisplayNameAttribute>() is not null).ToArray();
        Assert.Equal(8, tools.Length);
        Assert.All(tools, method => Assert.NotNull(method.GetCustomAttribute<ToolNetworkScopeAttribute>()));
        var collection = new AgentToolCollection();
        collection.Add(new GmailToolset(PluginTestContext.Create(new MissingCredentials(), Path.GetTempPath(), Path.GetTempPath())), plugin.Manifest.Id);
        Assert.Equal(ToolApprovalMode.RequireApproval, collection.GetDefaultApprovalMode(
            Assert.Single(collection, tool => tool.Name.EndsWith("__send_email", StringComparison.Ordinal)).Name));
    }

    /// <summary>Sends one encoded Gmail message and rejects recipients that would add headers.</summary>
    [Fact]
    public async Task SendEmail_SendsEncodedMessageAndRejectsHeaderInjection()
    {
        string? raw = null;
        var requests = 0;
        var context = PluginTestContext.Create(new MissingCredentials(), Path.GetTempPath(), Path.GetTempPath(),
            (_, _) => Task.FromResult<string?>("access-token"),
            () => new StubHttpMessageHandler(async (request, ct) =>
            {
                requests++;
                Assert.Equal(HttpMethod.Post, request.Method);
                Assert.EndsWith("/users/me/messages/send", request.RequestUri!.AbsolutePath, StringComparison.Ordinal);
                // The Google client gzips request bodies.
                await using var gzip = new GZipStream(await request.Content!.ReadAsStreamAsync(ct), CompressionMode.Decompress);
                using var json = await JsonDocument.ParseAsync(gzip, cancellationToken: ct);
                raw = json.RootElement.GetProperty("raw").GetString();
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"id\":\"sent-1\"}", Encoding.UTF8, "application/json") };
            }));
        var gmail = new GmailToolset(context);

        const string Subject = "Café plans for the whole team offsite next week ✓ with lunch and travel details";
        var result = await gmail.SendEmailAsync("a@example.test, b@example.test", Subject + "\r\nBcc: x@example.test", "Hello ✓", cc: "c@example.test");

        Assert.Equal($"Email sent.\nTo: a@example.test, b@example.test\nSubject: {Subject} Bcc: x@example.test\nCc: c@example.test", result.ReplaceLineEndings("\n"));
        var message = Encoding.UTF8.GetString(System.Buffers.Text.Base64Url.DecodeFromChars(raw));
        var (headers, body) = (message[..message.IndexOf("\r\n\r\n", StringComparison.Ordinal)], message[(message.IndexOf("\r\n\r\n", StringComparison.Ordinal) + 4)..]);
        // Long subjects fold into encoded words of at most 75 characters each.
        var words = Regex.Matches(headers, @"=\?UTF-8\?B\?[^?]*\?=", RegexOptions.None, TimeSpan.FromSeconds(1)).Select(match => match.Value).ToList();
        Assert.True(words.Count > 1);
        Assert.All(words, word => Assert.True(word.Length <= 75, word));
        Assert.Equal(Subject + " Bcc: x@example.test", string.Concat(words.Select(word => Encoding.UTF8.GetString(Convert.FromBase64String(word[10..^2])))));
        Assert.Contains("To: a@example.test, b@example.test\r\n", headers, StringComparison.Ordinal);
        Assert.Contains("Cc: c@example.test\r\n", headers, StringComparison.Ordinal);
        Assert.DoesNotContain("\r\nBcc:", headers, StringComparison.Ordinal);
        Assert.Contains("Content-Type: text/plain; charset=UTF-8", headers, StringComparison.Ordinal);
        Assert.Equal("Hello ✓", Encoding.UTF8.GetString(Convert.FromBase64String(body)));
        var failure = await Assert.ThrowsAsync<ToolFailureException>(() => gmail.SendEmailAsync("a@example.test\r\nBcc: x@example.test", "Subject", "Body"));
        Assert.Contains("a@example.test\r\nBcc: x@example.test", failure.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<ToolFailureException>(() => gmail.SendEmailAsync(", ,", "Subject", "Body", cc: "c@example.test"));
        Assert.Equal(1, requests);
    }

    /// <summary>Preserves actionable failures and propagates cancellation without remote requests.</summary>
    [Fact]
    public async Task Tools_RejectMissingTokensAndIdentifiersAndPropagateCancellation()
    {
        var context = PluginTestContext.Create(new MissingCredentials(), Path.GetTempPath(), Path.GetTempPath());
        var gmail = new GmailToolset(context);
        var calendar = new GoogleCalendarToolset(context);
        var youtube = new YouTubeToolset(context);
        foreach (var read in new Func<Task<string>>[] { () => gmail.SearchEmailsAsync(), () => calendar.ListEventsAsync(), () => youtube.ListSubscriptionsAsync() })
        {
            var failure = await Assert.ThrowsAsync<ToolFailureException>(read);
            Assert.Contains("not connected", failure.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("Settings", failure.Message, StringComparison.Ordinal);
        }

        foreach (var read in new Func<Task<string>>[] { () => gmail.ReadEmailAsync(" "), () => calendar.GetEventAsync(" "), () => youtube.GetVideoDetailsAsync(" ") })
        {
            var failure = await Assert.ThrowsAsync<ToolFailureException>(read);
            Assert.Contains("ID is required", failure.Message, StringComparison.Ordinal);
        }

        var cancelled = PluginTestContext.Create(new MissingCredentials(), Path.GetTempPath(), Path.GetTempPath(),
            (_, _) => throw new OperationCanceledException());
        await Assert.ThrowsAsync<OperationCanceledException>(() => new GmailToolset(cancelled).SearchEmailsAsync());
        await Assert.ThrowsAsync<OperationCanceledException>(() => new GoogleCalendarToolset(cancelled).ListEventsAsync());
        await Assert.ThrowsAsync<OperationCanceledException>(() => new YouTubeToolset(cancelled).ListSubscriptionsAsync());
    }

    /// <summary>Checks the package carries Google dependencies without private or duplicate framework assemblies.</summary>
    [Fact]
    [Trait("Category", "Slow")]
    public void Package_ContainsManifestAndVendorAndFrameworkDependencies()
    {
        var directory = Environment.GetEnvironmentVariable("OSCOVA_NUGET_PACKAGE_DIRECTORY")
            ?? throw new InvalidOperationException("Set OSCOVA_NUGET_PACKAGE_DIRECTORY to the reviewed local feed.");
        using var package = new PackageArchiveReader(Path.Combine(directory, $"Oscova.Agents.Plugins.GoogleWorkspace.{PackageVersions.Get("Oscova.Agents.Plugins.GoogleWorkspace")}.nupkg"));
        var files = package.GetFiles().ToArray();
        Assert.Contains("oscova-plugin.json", files);
        Assert.Contains("lib/net10.0/Oscova.Agents.Plugins.GoogleWorkspace.dll", files);
        Assert.DoesNotContain(files, file => file.EndsWith("/Oscova.Agents.dll", StringComparison.Ordinal) ||
            file.Contains("Oscova.Agents.Core", StringComparison.Ordinal) || file.Contains("Oscova.Agents.Infrastructure", StringComparison.Ordinal) ||
            file.Contains("Oscova.Agents.Host", StringComparison.Ordinal));
        Assert.Equal(new[] { "Google.Apis.Calendar.v3", "Google.Apis.Gmail.v1", "Google.Apis.YouTube.v3", "Oscova.Agents" },
            package.NuspecReader.GetDependencyGroups().SelectMany(group => group.Packages).Select(dependency => dependency.Id).Order(StringComparer.Ordinal));
    }

    /// <summary>Preserves invocation cancellation through token resolution and actual SDK requests.</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    [InlineData(4, true)]
    [InlineData(5, false)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    [InlineData(6, true)]
    public async Task Reads_CancelAtTokenAndHttpBoundaries(int index, bool atHttp)
    {
        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var source = CancellationTokenSource.CreateLinkedTokenSource(budget.Token);
        using var cleanup = new CancellationTokenSource();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var httpCalls = 0;
        var context = PluginTestContext.Create(new MissingCredentials(), Path.GetTempPath(), Path.GetTempPath(),
            async (_, ct) =>
            {
                Assert.Equal(source.Token, ct);
                if (atHttp) { return "access-token"; }

                entered.TrySetResult();
                await Task.Delay(Timeout.Infinite, ct);
                throw new InvalidOperationException("Token resolution continued after cancellation.");
            },
            () => new StubHttpMessageHandler(async (_, ct) =>
            {
                Interlocked.Increment(ref httpCalls);
                entered.TrySetResult();
                using var handlerCancellation = CancellationTokenSource.CreateLinkedTokenSource(ct, cleanup.Token);
                await Task.Delay(Timeout.Infinite, handlerCancellation.Token);
                throw new InvalidOperationException("HTTP continued after cancellation.");
            }));
        var (target, method, arguments, _) = CreateRead(index, context);
        var function = AIFunctionFactory.Create(target.GetType().GetMethod(method)!, target);
        Assert.False(function.JsonSchema.TryGetProperty("properties", out var properties) && properties.TryGetProperty("ct", out _));
        var invocation = function.InvokeAsync(arguments, source.Token).AsTask();
        try
        {
            await entered.Task.WaitAsync(budget.Token);
            await source.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => invocation.WaitAsync(TimeSpan.FromSeconds(2)));
            Assert.True(invocation.IsCompleted);
            Assert.False(budget.IsCancellationRequested);
            Assert.Equal(atHttp ? 1 : 0, httpCalls);
        }
        finally
        {
            await cleanup.CancelAsync();
            await source.CancelAsync();
            try { await invocation.WaitAsync(TimeSpan.FromSeconds(1)); }
            catch (OperationCanceledException) { }
        }
    }

    /// <summary>Retains safe provider failures through actual tool and SDK execution.</summary>
    [Theory]
    [InlineData(0, 401)]
    [InlineData(0, 403)]
    [InlineData(0, 400)]
    [InlineData(2, 401)]
    [InlineData(2, 403)]
    [InlineData(2, 400)]
    [InlineData(4, 401)]
    [InlineData(4, 403)]
    [InlineData(4, 400)]
    public async Task Reads_PreserveProviderFailureMessages(int index, int status)
    {
        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var json = JsonSerializer.Serialize(new
        {
            error = new
            {
                code = status,
                message = "denied",
                errors = new[] { new { message = "denied", domain = "global", reason = "authError" } }
            }
        });
        var context = PluginTestContext.Create(new MissingCredentials(), Path.GetTempPath(), Path.GetTempPath(),
            (_, _) => Task.FromResult<string?>("access-token"),
            () => new StubHttpMessageHandler(_ => new HttpResponseMessage((HttpStatusCode)status)
            { Content = new StringContent(json, Encoding.UTF8, "application/json") }));
        var (target, method, arguments, service) = CreateRead(index, context);
        var function = AIFunctionFactory.Create(target.GetType().GetMethod(method)!, target);
        var failure = await Assert.ThrowsAsync<ToolFailureException>(() =>
            function.InvokeAsync(arguments, budget.Token).AsTask().WaitAsync(budget.Token));
        Assert.Equal(status is 401 or 403
            ? $"{service} is not connected. Ask the user to connect their Google account."
            : $"The {service} request failed.", failure.Message);
        Assert.Equal(status is 401 or 403 ? null : "Check the connection or try again later.", failure.Fix);
    }

    /// <summary>Reads a calendar range without an offset in the user's time zone.</summary>
    [Fact]
    public async Task ListEvents_WhenRangeHasNoOffset_UsesTheUserTimeZone()
    {
        var context = PluginTestContext.Create(new MissingCredentials(), Path.GetTempPath(), Path.GetTempPath(),
            (_, _) => Task.FromResult<string?>("access-token"),
            () => new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent("{\"items\":[{\"id\":\"e1\",\"summary\":\"Standup\",\"start\":{\"dateTime\":\"2026-10-17T09:30:00+14:00\"},\"end\":{\"dateTime\":\"2026-10-17T10:00:00+14:00\"}}]}", Encoding.UTF8, "application/json") }),
            clock: new ZoneClock(TimeZoneInfo.FindSystemTimeZoneById("Pacific/Kiritimati")));

        var result = await new GoogleCalendarToolset(context).ListEventsAsync("2026-10-17T09:00:00", "2026-10-17T17:00:00");

        Assert.Contains("Range: 2026-10-17 09:00 -> 2026-10-17 17:00", result, StringComparison.Ordinal);
        await Assert.ThrowsAsync<ToolFailureException>(() => new GoogleCalendarToolset(context).ListEventsAsync("next friday"));
    }

    /// <summary>A filtered upload check reads subscriptions in full pages, so a late or missing match costs few calls.</summary>
    [Fact]
    public async Task CheckNewUploads_WithChannelFilter_ReadsSubscriptionsInFullPages()
    {
        // Arrange: 120 subscriptions, none matching, served in pages of the requested size.
        const int total = 120;
        var subscriptionCalls = 0;
        var context = PluginTestContext.Create(new MissingCredentials(), Path.GetTempPath(), Path.GetTempPath(),
            (_, _) => Task.FromResult<string?>("access-token"),
            () => new StubHttpMessageHandler(request =>
            {
                subscriptionCalls++;
                var query = HttpUtility.ParseQueryString(request.RequestUri!.Query);
                var start = int.Parse(query["pageToken"] ?? "0", CultureInfo.InvariantCulture);
                var end = Math.Min(total, start + int.Parse(query["maxResults"]!, CultureInfo.InvariantCulture));
                var items = Enumerable.Range(start, end - start).Select(index => new { snippet = new { title = $"Channel {index}", description = "" } });
                var body = JsonSerializer.Serialize(new { items, nextPageToken = end < total ? end.ToString(CultureInfo.InvariantCulture) : null });
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            }));

        // Act: ask for one channel by a name no subscription has.
        var result = await new YouTubeToolset(context).CheckNewUploadsAsync(channelQuery: "Missing", maxChannels: 1);

        // Assert: three full pages are read, not one call per subscription.
        Assert.Equal("No subscribed channels matched the requested filter.", result);
        Assert.Equal(3, subscriptionCalls);
    }

    private sealed class ZoneClock(TimeZoneInfo zone) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => zone;
    }

    private static (object Target, string Method, AIFunctionArguments Arguments, string Service) CreateRead(
        int index, AgentPluginContext context) => index switch
        {
            0 => (new GmailToolset(context), nameof(GmailToolset.SearchEmailsAsync), new(), "Gmail"),
            1 => (new GmailToolset(context), nameof(GmailToolset.ReadEmailAsync), new() { ["messageId"] = "message-1" }, "Gmail"),
            2 => (new GoogleCalendarToolset(context), nameof(GoogleCalendarToolset.ListEventsAsync), new(), "Google Calendar"),
            3 => (new GoogleCalendarToolset(context), nameof(GoogleCalendarToolset.GetEventAsync), new() { ["eventId"] = "event-1" }, "Google Calendar"),
            4 => (new YouTubeToolset(context), nameof(YouTubeToolset.ListSubscriptionsAsync), new(), "YouTube"),
            5 => (new YouTubeToolset(context), nameof(YouTubeToolset.CheckNewUploadsAsync), new(), "YouTube"),
            6 => (new YouTubeToolset(context), nameof(YouTubeToolset.GetVideoDetailsAsync), new() { ["videoId"] = "video-1" }, "YouTube"),
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };

    private sealed class MissingCredentials : IToolCredentialResolver
    {
        public Task<string?> ResolveAsync(string key, CancellationToken ct = default) => Task.FromResult<string?>(null);
        public Task<string?> ResolveAsync(string key, string field, CancellationToken ct = default) => ResolveAsync(key, ct);
    }
}
