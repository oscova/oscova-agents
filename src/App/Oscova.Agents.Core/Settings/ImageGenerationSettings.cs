using Microsoft.Extensions.Logging;
using Oscova.Agents.Llm;
using Oscova.Agents.Settings;

namespace Oscova.Agents.Core.Settings;

/// <summary>Stores the user's own image generation provider, model and saved API key.</summary>
public sealed class ImageGenerationSettings : SettingsBase
{
    public const string Key = "image-generation";

    /// <summary>Provider types the image tool can call, in display order.</summary>
    public static IReadOnlyList<string> ProviderTypes { get; } = [ModelProviderKeys.OpenAI, ModelProviderKeys.Google];

    private string? _provider;
    private string? _modelId;
    private string? _credentialKey;
    private string? _baseUrl;

    public ImageGenerationSettings(IAppSettingsRepository repository, string userId, ILoggerFactory loggerFactory)
        : base(repository, userId, loggerFactory)
    {
    }

    public override string SettingsKey => Key;

    /// <summary>The selected provider type, with null meaning image generation is off.</summary>
    public string? Provider
    {
        get => _provider;
        set => SetProperty(ref _provider, ProviderTypes.Contains(value) ? value : null);
    }

    /// <summary>The requested image model, with null meaning the provider's default.</summary>
    public string? ModelId
    {
        get => _modelId;
        set => SetProperty(ref _modelId, Normalize(value));
    }

    /// <summary>The saved credential holding the provider's API key.</summary>
    public string? CredentialKey
    {
        get => _credentialKey;
        set => SetProperty(ref _credentialKey, Normalize(value));
    }

    /// <summary>An optional endpoint override, kept in the file only like speech provider entries.</summary>
    public string? BaseUrl
    {
        get => _baseUrl;
        set => SetProperty(ref _baseUrl, Normalize(value));
    }

    /// <summary>The model sent to the provider: the saved model, or the provider's default.</summary>
    public string EffectiveModel => ModelId ?? DefaultModel(Provider);

    /// <summary>Suggests a current image model for a provider type, which the user can replace.</summary>
    public static string DefaultModel(string? providerType) =>
        providerType == ModelProviderKeys.Google ? "gemini-3.1-flash-image" : "gpt-image-2";

    public override string ToYaml() => Yaml.Serialize(new Snapshot
    {
        Provider = Provider,
        ModelId = ModelId,
        CredentialKey = CredentialKey,
        BaseUrl = BaseUrl
    });

    public override void FromYaml(string yaml)
    {
        var data = Yaml.Deserialize<Snapshot>(yaml);
        Provider = data.Provider;
        ModelId = data.ModelId;
        CredentialKey = data.CredentialKey;
        BaseUrl = data.BaseUrl;
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed class Snapshot
    {
        public string? Provider { get; set; }
        public string? ModelId { get; set; }
        public string? CredentialKey { get; set; }
        public string? BaseUrl { get; set; }
    }
}
