using Oscova.Agents.Core.Settings;

namespace Oscova.Agents.Core.ApiContracts.Privacy;

/// <summary>
/// Request to update the current user's privacy posture.
/// </summary>
public sealed class UpdatePrivacySettingsRequest
{
    public bool IsLocalOnly { get; set; }

    public int IdleLogoutMinutes { get; set; }

    /// <summary>The full masked words list, which replaces the saved one.</summary>
    public IReadOnlyList<MaskedWord> MaskedWords { get; set; } = [];
}
