using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Oscova.Agents.Credentials;
using Oscova.Agents.Llm;
using OpenAI.Chat;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Oscova.Agents.Infrastructure.Chat;

/// <summary>
/// OpenRouter model provider using OpenAI-compatible chat completions and model listing.
/// </summary>
[CredentialSlot(Key = "openrouter", Label = "OpenRouter API Key", Description = "API key used by OpenRouter model providers.")]
public sealed class OpenRouterModelProvider(
    ILogger<OpenRouterModelProvider> logger,
    IHttpClientFactory httpClientFactory) : OpenAiCompatibleModelProviderBase(logger, httpClientFactory)
{
    private static readonly Uri DefaultEndpointUriValue = new("https://openrouter.ai/api/v1/");

    public override string Type => ModelProviderKeys.OpenRouter;

    public override string DefaultModel => "openai/gpt-4o-mini";

    protected override Uri DefaultEndpointUri => DefaultEndpointUriValue;

    protected override IChatClient WrapChatClient(IChatClient client, ModelProviderConfig config)
    {
        return config.SupportsThinking ? new ReasoningRecoveryChatClient(client) : client;
    }

    protected override void ApplyRequestDefaults(ChatOptions options, ModelProviderConfig config)
    {
        base.ApplyRequestDefaults(options, config);
        if (!config.SupportsThinking || config.ReasoningEffort is not null || options.Reasoning?.Effort is not null) { return; }

        // Some models think only when asked, so Default asks without naming a level.
#pragma warning disable SCME0001
        ShapeRequest<ChatCompletionOptions>(options, request => request.Patch.Set("$.reasoning.enabled"u8, true));
#pragma warning restore SCME0001
    }

    /// <inheritdoc />
    public override async Task<IReadOnlyList<ModelDescriptor>> GetAvailableModelsAsync(
        ModelProviderConfig config,
        string? apiKey = null,
        CancellationToken cancellationToken = default)
    {
        Uri? endpoint = null;
        try
        {
            endpoint = ResolveEndpoint(config);
            var modelsEndpoint = new Uri(EnsureTrailingSlash(endpoint), "models");
            using var request = new HttpRequestMessage(HttpMethod.Get, modelsEndpoint);
            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            }

            var httpClient = HttpClientFactory.CreateClient();
            using var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var listing = await response.Content.ReadFromJsonAsync<Listing>(ListingJson, cancellationToken).ConfigureAwait(false);
            return [.. (listing?.Data ?? [])
                .Where(model => !string.IsNullOrWhiteSpace(model.Id))
                .DistinctBy(model => model.Id, StringComparer.Ordinal)
                .OrderBy(model => model.Id, StringComparer.Ordinal)
                .Select(model => new ModelDescriptor
                {
                    Id = model.Id!,
                    ContextWindowSize = model.ContextLength is > 0 ? model.ContextLength : null,
                    SupportsImages = model.Architecture?.InputModalities?.Contains("image", StringComparer.Ordinal),
                    // Entries that route to other models accept reasoning without describing it, so their levels stay unknown.
                    SupportsThinking = model.SupportedParameters?.Contains("reasoning", StringComparer.Ordinal),
                    ReasoningEffortLevels = model.Reasoning is { } reasoning ? reasoning.SupportedEfforts ?? [] : null
                })];
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Failed to fetch OpenRouter models from {Endpoint}", endpoint);
            return [];
        }
    }

    private static readonly JsonSerializerOptions ListingJson = new(JsonSerializerDefaults.Web) { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private sealed record Listing(IReadOnlyList<ListedModel>? Data);

    private sealed record ListedModel(string? Id, int? ContextLength, ListedArchitecture? Architecture, IReadOnlyList<string>? SupportedParameters, ListedReasoning? Reasoning);

    private sealed record ListedArchitecture(IReadOnlyList<string>? InputModalities);

    private sealed record ListedReasoning(IReadOnlyList<string>? SupportedEfforts);
}
