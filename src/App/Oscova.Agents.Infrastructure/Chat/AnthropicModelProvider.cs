using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta;
using Anthropic.Models.Beta.Messages;
using Anthropic.Models.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Oscova.Agents.Core.Settings;
using Oscova.Agents.Credentials;
using Oscova.Agents.Llm;
using System.Text.Json;

namespace Oscova.Agents.Infrastructure.Chat;

[CredentialSlot(Key = "anthropic", Label = "Anthropic API Key", Description = "API key used by Anthropic model providers.")]
public sealed class AnthropicModelProvider(ILogger<AnthropicModelProvider> logger) : IModelProvider
{
    private readonly ILogger<AnthropicModelProvider> _logger = logger;

    private static readonly Uri DefaultEndpointUri = new("https://api.anthropic.com/");
    private const string DefaultModelId = ModelProviderConfigPresets.AnthropicDefaultModelId;

    // Every current Claude model accepts this many output tokens. Used when the model lookup names no maximum.
    private const int UnlistedModelMaxOutputTokens = 32_000;

    public string Type => ModelProviderKeys.Anthropic;

    public string? DefaultEndpoint => DefaultEndpointUri.ToString();

    public string? DefaultModel => DefaultModelId;

    public bool? DefaultIsLocalEndpoint => null;

    public bool SupportsEmbedding => false;

    public ValueTask<IChatClient> CreateClientAsync(
        ModelProviderConfig config,
        string? apiKey = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("API key is required for Anthropic.");
        }

        var client = BuildClient(config, apiKey);
        var modelId = ResolveModelId(config);
        ThinkingTypes? thinkingTypes = null;
        int? modelMaximum = null;
        var hasModel = false;
        return ValueTask.FromResult(client.Beta.AsIChatClient(modelId).AsBuilder()
            .Use(async (messages, options, next, ct) =>
            {
                // Read on the first request, so an outage fails only that request and the next one tries again.
                if (!hasModel)
                {
                    (thinkingTypes, modelMaximum) = await GetModelLimitsAsync(client, modelId, ct).ConfigureAwait(false);
                    hasModel = true;
                }

                await next(messages, options, ct).ConfigureAwait(false);
            })
            .ConfigureOptions(options =>
            {
                // The API requires a limit and thinking counts toward it, so a blank setting sends the most the model accepts.
                options.MaxOutputTokens ??= config.ChatOptions.MaxOutputTokens ?? modelMaximum ?? UnlistedModelMaxOutputTokens;

                // The adapter requests summarized thinking through the shared reasoning contract.
                var level = config.ApplySavedReasoning(options);
                if (CreateThinkingRequest(thinkingTypes, options.ModelId ?? modelId, options, level) is { } request)
                {
                    options.RawRepresentationFactory ??= _ => request;
                }
            })
            .UseNativeReasoning(Type)
            .UseProviderRejection(ex => ex is AnthropicBadRequestException)
            .Build());
    }

    // Each model lists the thinking types it accepts and its output maximum. Gateways that do not serve the lookup keep the adapter's default thinking and the fallback maximum.
    // Outages and rate limits throw instead, so no request is sent without the binding fix.
    private async Task<(ThinkingTypes? Thinking, int? MaxOutputTokens)> GetModelLimitsAsync(AnthropicClient client, string modelId, CancellationToken cancellationToken)
    {
        try
        {
            var model = await client.Models.Retrieve(modelId, cancellationToken: cancellationToken).ConfigureAwait(false);
            return (model.Capabilities?.Thinking.Types, (int?)model.MaxTokens);
        }
        catch (Exception ex) when (ex is Anthropic4xxException and not AnthropicRateLimitException or AnthropicInvalidDataException)
        {
            _logger.LogWarning(ex, "Could not read the thinking types and output limit of Anthropic model {ModelId}", modelId);
            return default;
        }
    }

    // Sends only the thinking kind, off form and level that the model reports. A null result leaves the request to the adapter.
    private static MessageCreateParams? CreateThinkingRequest(ThinkingTypes? types, string modelId, ChatOptions options, string? level)
    {
        MessageCreateParams Request(BetaThinkingConfigParam? thinking) => new()
        {
            Model = modelId,
            MaxTokens = options.MaxOutputTokens!.Value,
            Messages = [],
            Thinking = thinking,
            OutputConfig = level is null ? null : new BetaOutputConfig { Effort = level }
        };

        var off = options.Reasoning?.Effort is ReasoningEffort.None;
        if (off && types is { Adaptive.Supported: true, Disabled.Supported: true })
        {
            return null;
        }

        if (off && types is { Adaptive.Supported: true, BetweenTools.Supported: true })
        {
            // Sonnet 5.5 rejects disabled, the adapter's default for None.
            return Request(new BetaThinkingConfigBetweenTools());
        }

        // Without a reported off form the model keeps thinking, so its earlier thinking stays in the history.
        if (off || types?.Adaptive.Supported == false) { options.Reasoning = null; }

        if (types is null) { return level is null ? null : Request(null); }

        // The adapter's other thinking kind and every level are refused by models without adaptive thinking.
        if (!types.Adaptive.Supported) { return null; }

        // Saving a memory or toggling a tool changes the system prompt or tool list, which voids earlier thinking signatures.
        // These models think even when thinking is unticked, so every request asks the API to drop stale blocks instead of failing.
        var request = Request(new BetaThinkingConfigAdaptive
        {
            Display = options.Reasoning?.Output is ReasoningOutput.Summary or ReasoningOutput.Full ? Display.Summarized : Display.Omitted,
            BlockBinding = new BetaThinkingBlockBinding { PrefixMismatchBehavior = BetaThinkingPrefixMismatchBehavior.DropBlock }
        });
        return request with { Betas = [AnthropicBeta.ThinkingBindingControls2026_08_01] };
    }

    public ValueTask<IEmbeddingGenerator<string, Embedding<float>>> CreateEmbeddingGeneratorAsync(
        ModelProviderConfig config,
        string? apiKey = null,
        CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("Anthropic embedding generation is not enabled for this provider.");
    }

    public async Task<IReadOnlyList<ModelDescriptor>> GetAvailableModelsAsync(
        ModelProviderConfig config,
        string? apiKey = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return [];
        }

        try
        {
            var client = BuildClient(config, apiKey);
            var modelListPage = await client.Models.List(cancellationToken: cancellationToken).ConfigureAwait(false);

            return [.. modelListPage.Items
                .Where(model => !string.IsNullOrWhiteSpace(model.ID))
                .DistinctBy(model => model.ID, StringComparer.Ordinal)
                .OrderBy(model => model.ID, StringComparer.Ordinal)
                .Select(DescribeModel)];
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch Anthropic models from {BaseUrl}", ResolveEndpoint(config));
            return [];
        }
    }

    // Oscova sends only adaptive thinking, so a model without it is reported as not thinking.
    private static ModelDescriptor DescribeModel(ModelInfo model)
    {
        var types = model.Capabilities?.Thinking.Types;
        IEnumerable<string> off = types is { Disabled.Supported: true } or { BetweenTools.Supported: true } ? ["none"] : [];
        return new ModelDescriptor
        {
            Id = model.ID,
            ContextWindowSize = model.MaxInputTokens is > 0 ? (int)model.MaxInputTokens : null,
            SupportsImages = model.Capabilities?.ImageInput.Supported,
            SupportsThinking = types?.Adaptive.Supported,
            // Each effort entry is named after its level, so a level Anthropic adds later appears by itself.
            ReasoningEffortLevels = types is null ? null : !types.Adaptive.Supported ? [] :
                [.. off, .. model.Capabilities!.Effort.RawData
                    .Where(entry => entry.Value.ValueKind == JsonValueKind.Object && entry.Value.GetProperty("supported").GetBoolean())
                    .Select(entry => entry.Key)]
        };
    }

    public async Task<(bool Success, string Message)> TestAsync(
        ModelProviderConfig config,
        string? apiKey = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return (false, "API key is required for Anthropic.");
        }

        try
        {
            var client = BuildClient(config, apiKey);
            var modelListPage = await client.Models.List(cancellationToken: cancellationToken).ConfigureAwait(false);

            return modelListPage.Items.Any()
                ? (true, "Connected to Anthropic successfully.")
                : (false, "Connected to Anthropic, but no models were returned.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Anthropic health check failed for {BaseUrl}", ResolveEndpoint(config));
            return (false, ex.Message);
        }
    }

    private static AnthropicClient BuildClient(ModelProviderConfig config, string apiKey)
    {
        if (!string.IsNullOrWhiteSpace(config.BaseUrl))
        {
            return new AnthropicClient
            {
                ApiKey = apiKey,
                BaseUrl = ResolveEndpoint(config).ToString()
            };
        }

        return new AnthropicClient
        {
            ApiKey = apiKey
        };
    }

    private static Uri ResolveEndpoint(ModelProviderConfig config)
    {
        if (!string.IsNullOrWhiteSpace(config.BaseUrl)
            && Uri.TryCreate(config.BaseUrl, UriKind.Absolute, out var uri))
        {
            return uri;
        }

        return DefaultEndpointUri;
    }

    private static string ResolveModelId(ModelProviderConfig config)
    {
        return string.IsNullOrWhiteSpace(config.ModelId) ? DefaultModelId : config.ModelId!;
    }

}
