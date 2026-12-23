using Microsoft.Extensions.Logging;
using Oscova.Agents.Settings;

namespace Oscova.Agents.Core.Settings;

/// <summary>
/// Per-user privacy posture and browser sign-out settings.
/// </summary>
public sealed class PrivacySettings : SettingsBase
{
    public const string Key = "privacy";

    private bool _isLocalOnly;
    private int _idleLogoutMinutes;
    private IReadOnlyList<MaskedWord> _maskedWords = [];

    public static IReadOnlyList<int> AllowedIdleLogoutMinutes { get; } = [0, 5, 15, 30];

    public PrivacySettings(IAppSettingsRepository repository, string userId, ILoggerFactory loggerFactory)
        : base(repository, userId, loggerFactory)
    {
    }

    public override string SettingsKey => Key;

    /// <summary>
    /// When true, the user's agent may reach only loopback and local-network endpoints.
    /// </summary>
    public bool IsLocalOnly
    {
        get => _isLocalOnly;
        set => SetProperty(ref _isLocalOnly, value);
    }

    /// <summary>
    /// Gets or sets the human-idle period before browser sign-out; zero disables it.
    /// </summary>
    public int IdleLogoutMinutes
    {
        get => _idleLogoutMinutes;
        set => SetProperty(
            ref _idleLogoutMinutes,
            AllowedIdleLogoutMinutes.Contains(value) ? value : 0);
    }

    /// <summary>
    /// Texts the built-in file tools replace for the agent and put back when it writes.
    /// </summary>
    public IReadOnlyList<MaskedWord> MaskedWords
    {
        get => _maskedWords;
        set => SetProperty(ref _maskedWords, value);
    }

    public Snapshot CreateSnapshot() => new()
    {
        IsLocalOnly = IsLocalOnly,
        IdleLogoutMinutes = IdleLogoutMinutes,
        MaskedWords = [.. MaskedWords]
    };

    public void ApplyFrom(Snapshot data)
    {
        IsLocalOnly = data.IsLocalOnly;
        IdleLogoutMinutes = data.IdleLogoutMinutes;
        MaskedWords = [.. data.MaskedWords];
    }

    public override string ToYaml() => Yaml.Serialize(CreateSnapshot());

    public override void FromYaml(string yaml)
    {
        var data = Yaml.Deserialize<Snapshot>(yaml);
        if (data is not null)
        {
            ApplyFrom(data);
        }
    }

    public sealed class Snapshot
    {
        public bool IsLocalOnly { get; set; }
        public int IdleLogoutMinutes { get; set; }

        // Settings saved before masked words existed have no list and load as empty.
        public IList<MaskedWord> MaskedWords { get; set; } = [];
    }
}
