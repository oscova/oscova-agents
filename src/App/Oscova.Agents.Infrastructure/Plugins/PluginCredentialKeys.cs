using System.Text.RegularExpressions;

namespace Oscova.Agents.Infrastructure.Plugins;

/// <summary>Owns the private storage namespace for plugin credentials.</summary>
public static partial class PluginCredentialKeys
{
    public static string Prefix(string pluginId) => $"plugin:{pluginId.Trim().ToLowerInvariant()}:";
    public static string Qualify(string pluginId, string localKey)
        => Prefix(pluginId) + localKey.Trim().ToLowerInvariant();

    /// <summary>Names the managed token payload for a plugin's personal account, or for one of its named accounts.</summary>
    public static string OAuthToken(string pluginId, string providerId, string? account = null)
    {
        if (account is not null && !IsAccountName(account))
        { throw new ArgumentException("An account name must be 1 to 64 lowercase letters, digits or hyphens.", nameof(account)); }

        return Qualify(pluginId, account is null ? $"oauth:{providerId}" : $"oauth:{providerId}:{account}");
    }

    /// <summary>Accepts the names a plugin may give additional accounts of one provider.</summary>
    public static bool IsAccountName(string account) => AccountName().IsMatch(account);

    /// <summary>Identifies managed OAuth payload keys for diagnostic token redaction.</summary>
    public static bool IsOAuthToken(string storedKey) => storedKey.StartsWith("plugin:", StringComparison.Ordinal)
        && storedKey.Contains(":oauth:", StringComparison.Ordinal);

    [GeneratedRegex(@"^[a-z0-9-]{1,64}\z", RegexOptions.CultureInvariant, 100)]
    private static partial Regex AccountName();
}
