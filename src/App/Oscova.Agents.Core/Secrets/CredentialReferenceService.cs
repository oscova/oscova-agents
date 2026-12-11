using Oscova.Agents.Core.Settings;

namespace Oscova.Agents.Core.Secrets;

/// <summary>
/// Owns app settings that persist links to user-renamable credentials.
/// </summary>
public static class CredentialReferenceService
{
    /// <summary>Returns user-facing descriptions of user-scoped settings linked to a credential key.</summary>
    public static IReadOnlyList<string> GetUserReferences(
        ModelProviderSettings settings,
        SpeechSettings speechSettings,
        ImageGenerationSettings imageSettings,
        string credentialKey)
    {
        var references = new List<string>();
        foreach (var provider in settings.OwnedProviders
                     .Where(config => string.Equals(config.CredentialKey, credentialKey, StringComparison.OrdinalIgnoreCase)))
        {
            var providerLabel = settings.EmbeddingProviderIds.Contains(provider.Id)
                ? $"embedding provider '{provider.Name}'"
                : $"model provider '{provider.Name}'";
            references.Add(providerLabel);
        }

        references.AddRange(GetSpeechReferences(speechSettings, credentialKey));
        if (imageSettings.Provider is not null && IsLinked(imageSettings, credentialKey))
        {
            references.Add($"image generation provider '{imageSettings.Provider}'");
        }

        return references;
    }

    /// <summary>Returns user-facing descriptions of all settings linked to a credential key.</summary>
    public static IReadOnlyList<string> GetReferences(
        ModelProviderSettings settings,
        SpeechSettings speechSettings,
        ImageGenerationSettings imageSettings,
        HookSettings hookSettings,
        string credentialKey)
    {
        var references = new List<string>(GetUserReferences(settings, speechSettings, imageSettings, credentialKey));
        references.AddRange(GetHookReferences(hookSettings, credentialKey));
        return references;
    }

    /// <summary>Returns user-facing descriptions of speech providers linked to a credential key.</summary>
    public static IReadOnlyList<string> GetSpeechReferences(SpeechSettings settings, string credentialKey)
    {
        var references = new List<string>();
        foreach (var provider in settings.RecognitionProviderConfigs
                     .Where(config => string.Equals(config.CredentialKey, credentialKey, StringComparison.OrdinalIgnoreCase)))
        {
            references.Add($"speech recognition provider '{provider.Name}'");
        }

        foreach (var provider in settings.SynthesisProviderConfigs
                     .Where(config => string.Equals(config.CredentialKey, credentialKey, StringComparison.OrdinalIgnoreCase)))
        {
            references.Add($"speech synthesis provider '{provider.Name}'");
        }

        return references;
    }

    /// <summary>Returns user-facing descriptions of hook headers linked to a credential key.</summary>
    public static IReadOnlyList<string> GetHookReferences(HookSettings hookSettings, string credentialKey)
    {
        var references = new List<string>();
        foreach (var hook in hookSettings.Hooks.Where(hook => hook.Http is not null))
        {
            foreach (var header in hook.Http!.SecretHeaders
                         .Where(header => string.Equals(header.CredentialKey, credentialKey, StringComparison.OrdinalIgnoreCase)))
            {
                references.Add($"hook '{hook.Name}' header '{header.Name}'");
            }
        }

        return references;
    }

    /// <summary>Moves model, embedding, speech and image provider links to a renamed credential key.</summary>
    public static async Task<bool> RenameReferencesAsync(
        ModelProviderSettings settings,
        SpeechSettings speechSettings,
        ImageGenerationSettings imageSettings,
        string oldCredentialKey,
        string newCredentialKey)
    {
        var linkedProviders = settings.OwnedProviders
            .Where(config => string.Equals(config.CredentialKey, oldCredentialKey, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var linkedSpeechProviders = speechSettings.RecognitionProviderConfigs
            .Concat(speechSettings.SynthesisProviderConfigs)
            .Where(config => string.Equals(config.CredentialKey, oldCredentialKey, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var hasModelReferences = linkedProviders.Count > 0;
        var hasSpeechReferences = linkedSpeechProviders.Count > 0;
        var hasImageReference = IsLinked(imageSettings, oldCredentialKey);

        if (!hasModelReferences && !hasSpeechReferences && !hasImageReference)
        {
            return false;
        }

        SetCredentialKeys(newCredentialKey);

        if (hasModelReferences && !await settings.TrySaveAsync().ConfigureAwait(false))
        {
            SetCredentialKeys(oldCredentialKey);
            throw new CredentialReferenceRenameException(referencesRestored: true);
        }

        if (hasSpeechReferences && !await speechSettings.TrySaveAsync().ConfigureAwait(false))
        {
            SetCredentialKeys(oldCredentialKey);
            var referencesRestored = !hasModelReferences || await settings.TrySaveAsync().ConfigureAwait(false);
            throw new CredentialReferenceRenameException(referencesRestored);
        }

        if (hasImageReference && !await imageSettings.TrySaveAsync().ConfigureAwait(false))
        {
            SetCredentialKeys(oldCredentialKey);
            var modelRestored = !hasModelReferences || await settings.TrySaveAsync().ConfigureAwait(false);
            var speechRestored = !hasSpeechReferences || await speechSettings.TrySaveAsync().ConfigureAwait(false);
            throw new CredentialReferenceRenameException(modelRestored && speechRestored);
        }

        return true;

        void SetCredentialKeys(string credentialKey)
        {
            foreach (var provider in linkedProviders)
            {
                provider.CredentialKey = credentialKey;
            }

            foreach (var provider in linkedSpeechProviders)
            {
                provider.CredentialKey = credentialKey;
            }

            if (hasImageReference)
            {
                imageSettings.CredentialKey = credentialKey;
            }
        }
    }

    private static bool IsLinked(ImageGenerationSettings imageSettings, string credentialKey) =>
        string.Equals(imageSettings.CredentialKey, credentialKey, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Reports whether failed credential-reference persistence restored every previously saved link.</summary>
public sealed class CredentialReferenceRenameException(bool referencesRestored)
    : InvalidOperationException("Credential references could not be updated.")
{
    public bool ReferencesRestored { get; } = referencesRestored;
}
