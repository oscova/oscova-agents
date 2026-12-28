using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using Oscova.Agents.Core.Cli;

namespace Oscova.Agents.App.Cli;

public sealed class HostApiClient(IHttpClientFactory httpClientFactory)
{
    internal const string ClientName = "oscova-host";

    public HttpClient Create(ResolvedHost host)
    {
        var client = httpClientFactory.CreateClient(ClientName);
        client.BaseAddress = new Uri(host.HostUrl.TrimEnd('/') + "/");
        client.DefaultRequestHeaders.UserAgent.ParseAdd(BuildUserAgent());
        if (!string.IsNullOrWhiteSpace(host.Token))
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", host.Token);
        }

        return client;
    }

    /// <summary>
    /// Creates a loopback lifecycle client authorized by the runtime control token.
    /// </summary>
    public HttpClient CreateLocalControl(string hostUrl, string controlToken)
    {
        var client = httpClientFactory.CreateClient();
        client.BaseAddress = new Uri(hostUrl.TrimEnd('/') + "/");
        client.DefaultRequestHeaders.UserAgent.ParseAdd(BuildUserAgent());
        client.DefaultRequestHeaders.Add("X-Oscova-Control-Token", controlToken);
        return client;
    }

    internal static string BuildUserAgent()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "dev";
        return $"Oscova-Cli/{version}";
    }
}

/// <summary>
/// Explains a call the host could not take: its own sentence when it refuses, such as while the Vault is locked, or a plain one when it is unreachable or wants a login.
/// </summary>
internal sealed class HostRefusalHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var host = request.RequestUri!.GetLeftPart(UriPartial.Authority);
        // Looked up first, because Windows takes seconds to refuse a connection and a start can finish meanwhile.
        var busy = request.RequestUri.IsLoopback && !StartCollisionChecker.IsListening(request.RequestUri.Port) && LocalHostControl.IsBusy();
        HttpResponseMessage response;
        try
        {
            response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException exception) when (
            exception.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.NameResolutionError)
        {
            // Says what the user can act on, and keeps the error kind that login and the gateway check before they recover.
            var message = !request.RequestUri.IsLoopback ? $"Could not reach the Oscova host at {host}."
                : busy ? LocalLifecycleLease.BusyMessage
                : "The Oscova host is not running. Run 'oscova start' to start it.";
            throw new HttpRequestException(exception.HttpRequestError, message, exception);
        }

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            response.Dispose();
            throw new CliExitException(2, request.Headers.Authorization is null
                ? $"Run 'oscova login --host {host}' first."
                : $"Your CLI login for {host} is no longer valid. A restart of Oscova ends it. Run 'oscova login --host {host}' again.");
        }

        if (response.StatusCode == HttpStatusCode.Conflict &&
            ReadReason(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false)) is { } reason)
        {
            response.Dispose();
            throw new CliExitException(1, reason);
        }

        return response;
    }

    // A locked Vault sends problem details and a busy chat sends a plain sentence. Other conflicts belong to the calling command.
    private static string? ReadReason(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var reason = document.RootElement;
            if (reason.ValueKind == JsonValueKind.Object && reason.TryGetProperty("detail", out var detail))
            {
                reason = detail;
            }

            return reason.ValueKind == JsonValueKind.String ? reason.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>
/// Maps host HTTP failures onto the single CLI exit-code contract.
/// </summary>
public static class CliHttpErrors
{
    private const int MaxBodyLength = 400;
    // Problem details carry the reason in detail, while their title is a generic sentence.
    private static readonly string[] MessagePropertyNames = ["message", "detail", "title"];

    /// <summary>
    /// Throws a <see cref="CliExitException"/> when the response is not a success status.
    /// </summary>
    public static async Task EnsureSuccessAsync(HttpResponseMessage response, string operation, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        throw await ToCliExceptionAsync(response, operation, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Builds the exit-coded exception for a failed host response.
    /// </summary>
    public static async Task<CliExitException> ToCliExceptionAsync(HttpResponseMessage response, string operation, CancellationToken cancellationToken)
    {
        var detail = await ReadDetailAsync(response, cancellationToken).ConfigureAwait(false);
        var message = string.IsNullOrWhiteSpace(detail)
            ? $"{operation} failed with HTTP {(int)response.StatusCode}."
            : $"{operation} failed: {detail}";

        return new CliExitException(MapExitCode(response.StatusCode), message);
    }

    /// <summary>
    /// Maps an HTTP status onto an exit code: 401 to 2, 403 to 3, 400 and 409 to 4, everything else to 1.
    /// </summary>
    public static int MapExitCode(HttpStatusCode statusCode) => statusCode switch
    {
        HttpStatusCode.Unauthorized => 2,
        HttpStatusCode.Forbidden => 3,
        HttpStatusCode.BadRequest or HttpStatusCode.Conflict => 4,
        _ => 1
    };

    private static async Task<string?> ReadDetailAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        string body;
        try
        {
            body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        // Host controllers answer with either an ErrorResult document or a bare string.
        var message = TryReadMessageProperty(body) ?? body;
        message = message.Trim();
        return message.Length > MaxBodyLength ? message[..MaxBodyLength] + "..." : message;
    }

    private static string? TryReadMessageProperty(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            foreach (var name in MessagePropertyNames)
            {
                if (document.RootElement.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
                {
                    return value.GetString();
                }
            }
        }
        catch (JsonException)
        {
        }

        return null;
    }
}
