using System.Globalization;
using System.Net.Http.Headers;

namespace Oscova.Agents.Host.Services.Api;

public sealed class ApiAuthorizationHandler(ApiAccessTokenProvider accessTokenProvider) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Headers.Authorization is null)
        {
            var token = await accessTokenProvider.GetTokenAsync().ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
        }

        // The page's language travels with its API calls, so a message the server writes reaches the page in that language.
        request.Headers.AcceptLanguage.TryParseAdd(CultureInfo.CurrentUICulture.Name);

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
