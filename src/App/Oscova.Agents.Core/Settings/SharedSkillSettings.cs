using Microsoft.Extensions.Logging;
using Oscova.Agents.Core.AgentPlugins;
using Oscova.Agents.Settings;
using Oscova.Agents.Skills;

namespace Oscova.Agents.Core.Settings;

/// <summary>Retains the explicitly published skill packages under the operator's existing vault protection.</summary>
public sealed class SharedSkillSettings(IAppSettingsRepository repository, string userId, ILoggerFactory logs)
    : SettingsBase(repository, userId, logs)
{
    public const string Key = "shared-skills";
    public override string SettingsKey => Key;
    public IReadOnlyDictionary<string, SharedAgentPlugin> Plugins { get; set; } = new Dictionary<string, SharedAgentPlugin>();
    public IReadOnlyDictionary<string, byte[]> Packages { get; private set; } =
        new Dictionary<string, byte[]>(SkillDiscoverer.NameComparer);
    public IReadOnlyDictionary<string, string[]> Recipients { get; private set; } =
        new Dictionary<string, string[]>(SkillDiscoverer.NameComparer);

    /// <summary>Publishes a detached catalog so readers never enumerate a collection being edited.</summary>
    public void Replace(IReadOnlyDictionary<string, byte[]> packages, IReadOnlyDictionary<string, string[]> recipients)
    {
        Packages = new Dictionary<string, byte[]>(packages, SkillDiscoverer.NameComparer);
        Recipients = new Dictionary<string, string[]>(recipients, SkillDiscoverer.NameComparer);
        OnChanged();
    }

    public override string ToYaml() => Yaml.Serialize(new Snapshot { Plugins = Plugins.ToDictionary(), Packages = Packages.ToDictionary(), Recipients = Recipients.ToDictionary() });

    public override void FromYaml(string yaml)
    {
        var value = Yaml.Deserialize<Snapshot>(yaml) ?? new Snapshot();
        Plugins = value.Plugins;
        Replace(value.Packages, value.Recipients);
    }

    /// <summary>Stores package ownership with its published bytes in the operator vault.</summary>
    private sealed class Snapshot
    {
        public Dictionary<string, SharedAgentPlugin> Plugins { get; set; } = [];
        public Dictionary<string, byte[]> Packages { get; set; } = [];
        public Dictionary<string, string[]> Recipients { get; set; } = [];
    }
}

/// <summary>Only package identity and exported files travel with a publication.</summary>
public sealed class SharedAgentPlugin
{
    public AgentPluginInstall Source { get; set; } = new();
    public byte[] Archive { get; set; } = [];
}
