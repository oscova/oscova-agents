using Oscova.Agents.Persistence;

namespace Oscova.Agents.Plugins.LiveVoice;

/// <summary>Stores the current user's activation phrase, language and pause preference in their encrypted plugin settings.</summary>
internal sealed record LiveVoiceSettings
{
    public string Language { get; init; } = "en-US";
    public bool WakeEnabled { get; init; }
    public string WakePhrase { get; init; } = "Hey Jargon";
    public int ContinuationWaitMilliseconds { get; init; } = 500;

    internal LiveVoiceModel Model => LiveVoiceModel.Catalog.Single(item => item.Culture == Language);

    internal static async Task<LiveVoiceSettings> ReadAsync(AgentPluginContext context, CancellationToken ct)
    {
        var yaml = await Store(context).ReadAsync("settings", ct).ConfigureAwait(false);
        return yaml is null ? new() : new YamlConverter().Deserialize<LiveVoiceSettings>(yaml)
            ?? throw new InvalidDataException("Live Voice settings must be a YAML mapping.");
    }

    internal Task SaveAsync(AgentPluginContext context, CancellationToken ct) =>
        Store(context).WriteAsync("settings", new YamlConverter().Serialize(this), ct);

    private static IPluginSettings Store(AgentPluginContext context) => context.UserSettings
        ?? throw new InvalidOperationException("Live Voice requires the current user's settings.");
}
