using System.Threading;
using System.Threading.Tasks;

namespace Oscova.Agents.Plugins;

/// <summary>Manages one named account of a provider declared by the owning plugin, for the current user.</summary>
public interface IPluginAccountControl
{
    /// <summary>Returns whether the provider is set up and whether this account is connected.</summary>
    Task<PluginAccountStatus> GetStatusAsync(CancellationToken ct = default);
    /// <summary>Opens the provider's sign-in, which returns to the current settings page.</summary>
    void SignIn();
    /// <summary>Deletes only this account's stored token.</summary>
    Task SignOutAsync(CancellationToken ct = default);
}

/// <summary>Describes one named provider account for the current user.</summary>
/// <param name="IsConfigured">Whether an operator saved the provider's OAuth app, which sign-in requires.</param>
/// <param name="IsConnected">Whether the account holds a token.</param>
/// <param name="Email">The connected account's email address, when the provider returned one.</param>
public sealed record PluginAccountStatus(bool IsConfigured, bool IsConnected, string? Email);
