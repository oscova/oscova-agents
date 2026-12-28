using System.Net;
using System.Net.Mime;
using System.Net.NetworkInformation;
using Oscova.Agents.Host.Hosting;

namespace Oscova.Agents.App.Cli;

public sealed class StartCollisionChecker(IHttpClientFactory httpClientFactory)
{
    public async Task<RuntimeDescriptor?> FindRunningHostAsync(CancellationToken cancellationToken)
    {
        return await RuntimeDescriptorWriter.TryReadLiveAsync(httpClientFactory.CreateClient(), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Returns whether an Oscova answers at an address on this computer. A strict check reports silence and unexpected failures instead of saying no.
    /// </summary>
    public async Task<bool> AnswersAsync(string hostUrl, bool strict, CancellationToken cancellationToken)
    {
        if (!IsListening(new Uri(hostUrl).Port)) { return false; }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        // Dual-stack localhost refusal can take over three seconds on Windows.
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        using var client = httpClientFactory.CreateClient();
        try
        {
            var requestUri = new Uri(new Uri(hostUrl.TrimEnd('/') + "/"), "api/host/version");
            using var response = await client.GetAsync(requestUri, timeout.Token).ConfigureAwait(false);
            // Oscova answers 503 while it closes, so that is not reported as stopped.
            if (strict && response.StatusCode == HttpStatusCode.ServiceUnavailable)
            {
                response.EnsureSuccessStatusCode();
            }

            // Any other answer without the version document comes from another program on this port.
            return response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType == MediaTypeNames.Application.Json;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException) when (strict)
        {
            throw NoAnswer(hostUrl);
        }
        catch (HttpRequestException exception) when (
            strict &&
            exception.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.NameResolutionError)
        {
            return false;
        }
        catch (Exception) when (!strict)
        {
            return false;
        }
    }

    /// <summary>Returns at once whether any program listens on a local port, while Windows takes seconds to refuse a connection.</summary>
    internal static bool IsListening(int port) =>
        IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(listener => listener.Port == port);

    /// <summary>Explains an address that accepts connections and then stays silent.</summary>
    internal static CliExitException NoAnswer(string hostUrl) =>
        new(1, $"{hostUrl} accepts connections but does not answer. Try again in a moment.");
}
