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
                options.Reasoning ??= config.ChatOptions.Clone().Reasoning;
                if (config.SupportsThinking)
                {
                    options.Reasoning ??= new ReasoningOptions();
                    options.Reasoning.Output ??= ReasoningOutput.Full;
                }

                if (thinkingTypes is not null && CreateThinkingRequest(thinkingTypes, options.ModelId ?? modelId, options) is { } request)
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

    private static MessageCreateParams? CreateThinkingRequest(ThinkingTypes types, string modelId, ChatOptions options)
    {
        var reasoning = options.Reasoning;
        if (reasoning?.Effort is ReasoningEffort.None)
        {
            // Sonnet 5.5 rejects disabled, the adapter's default for None.
            return types.Disabled.Supported || !types.BetweenTools.Supported
                ? null
                : new MessageCreateParams { Model = modelId, MaxTokens = options.MaxOutputTokens!.Value, Messages = [], Thinking = new BetaThinkingConfigBetweenTools() };
        }

        if (!types.Adaptive.Supported)
        {
            return null;
        }

        // Saving a memory or toggling a tool changes the system prompt or tool list, which voids earlier thinking signatures.
        // These models think even when thinking is unticked, so every request asks the API to drop stale blocks instead of failing.
        var thinking = new BetaThinkingConfigAdaptive
        {
            Display = reasoning?.Output is ReasoningOutput.Summary or ReasoningOutput.Full ? Display.Summarized : Display.Omitted,
            BlockBinding = new BetaThinkingBlockBinding { PrefixMismatchBehavior = BetaThinkingPrefixMismatchBehavior.DropBlock }
        };
        Effort? effort = reasoning?.Effort switch
        {
            ReasoningEffort.Low => Effort.Low,
            ReasoningEffort.Medium => Effort.Medium,
            ReasoningEffort.High => Effort.High,
            ReasoningEffort.ExtraHigh => Effort.Xhigh,
            _ => null
        };
        return new MessageCreateParams
        {
            Model = modelId,
            MaxTokens = options.MaxOutputTokens!.Value,
            Messages = [],
            Thinking = thinking,
            OutputConfig = effort is { } value ? new BetaOutputConfig { Effort = value } : null,
            Betas = [AnthropicBeta.ThinkingBindingControls2026_08_01]
        };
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

            // Anthropic's listing exposes ids only; no context window or capability metadata.
            return [.. modelListPage.Items
                .Select(model => model.ID)
                .Where(modelId => !string.IsNullOrWhiteSpace(modelId))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(modelId => modelId, StringComparer.Ordinal)
                .Select(modelId => new ModelDescriptor { Id = modelId })];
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
