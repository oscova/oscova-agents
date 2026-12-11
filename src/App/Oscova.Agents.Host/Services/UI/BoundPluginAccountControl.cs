using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.WebUtilities;
using Oscova.Agents.Core.OAuth;
using Oscova.Agents.Host.Constants;
using Oscova.Agents.Plugins;

namespace Oscova.Agents.Host.Services.UI;

/// <summary>Adapts the user's OAuth tokens and consent route to one admitted plugin account.</summary>
public sealed class BoundPluginAccountControl(IOAuthTokenService tokens, NavigationManager navigation,
    string providerId, string account, Func<CancellationToken, Task> require) : IPluginAccountControl
{
    /// <inheritdoc />
    public async Task<PluginAccountStatus> GetStatusAsync(CancellationToken ct = default)
    {
        await require(ct).ConfigureAwait(false);
        var status = await tokens.GetStatusAsync(providerId, account, ct).ConfigureAwait(false);
        return new(await tokens.IsProviderConfiguredAsync(providerId, ct).ConfigureAwait(false), status.IsConnected, status.ConnectedEmail);
    }

    /// <inheritdoc />
    public void SignIn()
    {
        // OAuthController stores the token under this account and returns to the page that started consent.
        var returnUrl = "/" + navigation.ToBaseRelativePath(navigation.Uri).Split('?', '#')[0];
        navigation.NavigateTo(QueryHelpers.AddQueryString(ApiRoutes.OAuth.Authorize(providerId),
            new Dictionary<string, string?> { ["account"] = account, ["returnUrl"] = returnUrl }), forceLoad: true);
    }

    /// <inheritdoc />
    public async Task SignOutAsync(CancellationToken ct = default)
    {
        await require(ct).ConfigureAwait(false);
        await tokens.DisconnectAsync(providerId, account, ct).ConfigureAwait(false);
    }
}
