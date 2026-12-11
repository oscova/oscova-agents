using Microsoft.Extensions.Logging;
using Oscova.Agents.Settings;
using Oscova.Agents.Vector;

namespace Oscova.Agents.Core.Settings;

/// <summary>Controls personal Knowledge indexing and the similarity cutoff for each embedding space.</summary>
public sealed class MemorySettings(IAppSettingsRepository repository, string userId, ILoggerFactory loggerFactory)
    : SettingsBase(repository, userId, loggerFactory)
{
    public const string Key = "memory";
    public override string SettingsKey => Key;
    private Snapshot _values = new();
    public bool Enabled => _values.Enabled;

    public double MinimumSimilarity(DurableVectorSpace? space) =>
        space is null ? DefaultMinimumSimilarity : _values.Thresholds.GetValueOrDefault(SpaceKey(space), DefaultMinimumSimilarity);

    public const double DefaultMinimumSimilarity = 0.62;

    public async Task UpdateAsync(bool enabled, DurableVectorSpace? space, double minimumSimilarity)
    {
        if (!double.IsFinite(minimumSimilarity) || minimumSimilarity is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumSimilarity));
        }

        var thresholds = new Dictionary<string, double>(_values.Thresholds);
        if (space is not null) { thresholds[SpaceKey(space)] = minimumSimilarity; }

        _values = new() { Enabled = enabled, Thresholds = thresholds };
        await SaveAsync().ConfigureAwait(false);
    }

    private static string SpaceKey(DurableVectorSpace space) => $"{space.Fingerprint}|{space.VectorDimensions}";

    protected override void OnMissingSettings() => _values = new();
    public override string ToYaml() => Yaml.Serialize(_values);
    public override void FromYaml(string yaml) => _values = Yaml.Deserialize<Snapshot>(yaml);
    private sealed class Snapshot
    {
        public bool Enabled { get; set; }
        public Dictionary<string, double> Thresholds { get; set; } = new();
    }
}
