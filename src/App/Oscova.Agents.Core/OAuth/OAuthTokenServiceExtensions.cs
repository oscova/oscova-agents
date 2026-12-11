namespace Oscova.Agents.Core.OAuth;

/// <summary>Answers provider questions shared by the OAuth endpoints and plugin account controls.</summary>
public static class OAuthTokenServiceExtensions
{
    /// <summary>Returns whether an operator saved both the provider's client ID and client secret.</summary>
    public static async Task<bool> IsProviderConfiguredAsync(this IOAuthTokenService oAuthTokenService, string provider, CancellationToken ct)
    {
        var clientId = await oAuthTokenService.GetProviderClientIdAsync(provider, ct).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(clientId))
        {
            return false;
        }

        return await oAuthTokenService.HasProviderClientSecretAsync(provider, ct).ConfigureAwait(false);
    }
}
