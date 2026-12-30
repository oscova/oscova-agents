using Microsoft.Extensions.Logging;
using Oscova.Agents.Core.Llm;
using Oscova.Agents.Llm;
using System.Net.Http.Json;
using System.Text.Json;

namespace Oscova.Agents.Infrastructure.Chat;

/// <summary>Reads model details from the public models.dev catalog, so new models need no Oscova update.</summary>
/// <remarks>One copy stays in memory for four hours. Nothing is saved to disk.</remarks>
internal sealed class ModelsDevCatalog(IHttpClientFactory httpClientFactory, TimeProvider timeProvider, ILogger<ModelsDevCatalog> logger)
    : IModelDetailsCatalog
{
    public const string ClientName = "models.dev";

    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(4);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private Dictionary<string, CatalogGroup> _groups = [];
    private DateTimeOffset _expiresAt;

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, ModelDescriptor>> GetModelsAsync(string groupId, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (timeProvider.GetUtcNow() >= _expiresAt)
            {
                using var client = httpClientFactory.CreateClient(ClientName);
                _groups = await client.GetFromJsonAsync<Dictionary<string, CatalogGroup>>("api.json", JsonOptions, cancellationToken).ConfigureAwait(false) ?? [];
                _expiresAt = timeProvider.GetUtcNow() + Lifetime;
            }
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // The provider's own list still shows, with an older copy of the details when there is one.
            logger.LogWarning(ex, "The models.dev catalog could not be read. Model details may be missing.");
        }
        finally
        {
            _gate.Release();
        }

        return _groups.TryGetValue(groupId, out var group)
            ? group.Models.ToDictionary(entry => entry.Key, entry => Describe(entry.Key, entry.Value), StringComparer.Ordinal)
            : [];
    }

    private static ModelDescriptor Describe(string id, CatalogModel model) => new()
    {
        Id = id,
        SupportsThinking = model.Reasoning,
        // A listed model without an effort entry has no levels. "default" is the editor's own Default choice.
        ReasoningEffortLevels = [.. (model.ReasoningOptions?.FirstOrDefault(option => option.Type == "effort")?.Values ?? []).Where(level => level != "default")],
        SupportsImages = model.Modalities?.Input.Contains("image"),
        // Zero means the catalog does not know the limit.
        ContextWindowSize = new[] { model.Limit?.Input, model.Limit?.Context }.FirstOrDefault(size => size > 0)
    };

    private sealed record CatalogGroup(Dictionary<string, CatalogModel> Models);

    private sealed record CatalogModel(bool? Reasoning, IReadOnlyList<ReasoningOption>? ReasoningOptions, CatalogModalities? Modalities, CatalogLimit? Limit);

    private sealed record ReasoningOption(string Type, IReadOnlyList<string>? Values);

    private sealed record CatalogModalities(IReadOnlyList<string> Input);

    private sealed record CatalogLimit(int? Context, int? Input);
}
