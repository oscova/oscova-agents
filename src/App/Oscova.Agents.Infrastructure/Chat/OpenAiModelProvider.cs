using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using OpenAI.Responses;
using Oscova.Agents.Core.Conversation;
using Oscova.Agents.Credentials;
using Oscova.Agents.Llm;
using System.ClientModel;

namespace Oscova.Agents.Infrastructure.Chat;

/// <summary>
/// OpenAI model provider that uses the Responses API for chat and OpenAI embeddings.
/// </summary>
/// <remarks>Reimplementing <see cref="IModelProvider"/> exposes this provider’s options through the catalog.</remarks>
[CredentialSlot(Key = "openai", Label = "OpenAI API Key", Description = "API key used by OpenAI model and speech providers.")]
public sealed class OpenAiModelProvider(
    ILogger<OpenAiModelProvider> logger,
    IHttpClientFactory httpClientFactory,
    RunContextAccessor runs) : OpenAiCompatibleModelProviderBase(logger, httpClientFactory), IModelProvider
{
    private static readonly Uri DefaultEndpointUriValue = new("https://api.openai.com/v1/");

    public override string Type => ModelProviderKeys.OpenAI;

    /// <inheritdoc />
    public override string? ModelCatalogId => "openai";

    /// <summary>Declares the optional web search tool for OpenAI Responses requests.</summary>
    public static ModelProviderBooleanOption WebSearchOption { get; } = new("openAiWebSearch",
        "Settings.ModelProviders.WebSearch", "Settings.ModelProviders.WebSearchHelp");

    /// <inheritdoc />
    public IReadOnlyList<ModelProviderBooleanOption> BooleanOptions { get; } = [WebSearchOption];

    protected override Uri DefaultEndpointUri => DefaultEndpointUriValue;

    /// <inheritdoc />
    public override ValueTask<IChatClient> CreateClientAsync(
        ModelProviderConfig config,
        string? apiKey = null,
        CancellationToken cancellationToken = default)
    {
        var model = ResolveModelId(config);
        var credential = new ApiKeyCredential(ResolveApiKeyOrThrow(apiKey));
        var inner = new ResponsesFailureChatClient(BuildResponsesClient(model, credential, config));
        var summaryRefused = false;
        var configured = inner.AsBuilder()
            .UseProviderRejection(ProviderRejection.IsOpenAiRejection)
            .Use(async (messages, options, next, ct) =>
            {
                var askedForSummary = !summaryRefused;
                try
                {
                    await next(messages, options, ct).ConfigureAwait(false);
                }
                // OpenAI refuses the whole request when the account is not verified for thinking text, so chat continues without it.
                catch (ClientResultException ex) when (askedForSummary && ex.Status == 400 && ex.Message.Contains("verified to generate reasoning summaries", StringComparison.OrdinalIgnoreCase))
                {
                    Logger.LogInformation("OpenAI does not provide thinking text to this account. Requests continue without it.");
                    summaryRefused = true;
                    await next(messages, options, ct).ConfigureAwait(false);
                }
            })
            // Responses can replay only its own reasoning items.
            .Use((messages, options, next, ct) => next(ProviderReasoningHistory.Filter(messages, ProviderReasoningHistory.IsOpenAiItem), options, ct))
            .ConfigureOptions(options => ApplyResponsesRequestDefaults(options, config, summaryRefused))
            .Build();

        return ValueTask.FromResult(configured);
    }

    // Responses API surfaces reasoning summary deltas natively as TextReasoningContent.
    // OPENAI001 gates the Responses API as evaluation-only; opting in is the SDK's intended path.
#pragma warning disable OPENAI001
    private IChatClient BuildResponsesClient(string model, ApiKeyCredential credential, ModelProviderConfig config)
    {
        var options = new ResponsesClientOptions { Endpoint = ResolveEndpoint(config) };
        return new ResponsesClient(credential, options).AsIChatClient(model);
    }

    private void ApplyResponsesRequestDefaults(ChatOptions options, ModelProviderConfig config, bool summaryRefused)
    {
        options.MaxOutputTokens ??= config.ChatOptions.MaxOutputTokens;
        // Internal calls inherit the saved level, while explicit per-call options retain precedence.
        var level = config.ApplySavedReasoning(options);
        if (summaryRefused && options.Reasoning is { } reasoning) { reasoning.Output = null; }

        options.Temperature = null;

        ShapeRequest<CreateResponseOptions>(options, request =>
        {
            // The Responses API stores conversation state server-side by default. The agent owns
            // chat history locally, so disable stored output on every provider-created client.
            request.StoredOutputEnabled ??= false;

            // The adapter fills this object only when it is absent, so a native level must bring the summary along.
            if (level is not null)
            {
                request.ReasoningOptions ??= new ResponseReasoningOptions
                {
                    ReasoningEffortLevel = new ResponseReasoningEffortLevel(level),
                    ReasoningSummaryVerbosity = options.Reasoning?.Output is null ? (ResponseReasoningSummaryVerbosity?)null : ResponseReasoningSummaryVerbosity.Detailed
                };
            }
        });

        if (WebSearchOption.IsEnabled(config) && runs.Current?.AirGapped != true && options.Tools is { } tools &&
            options.ToolMode is null or AutoChatToolMode)
        {
            if (!tools.Any(tool => tool is HostedWebSearchTool))
            {
                options.Tools = [.. tools, new HostedWebSearchTool()];
            }

            // Responses returns the URLs used by a search only when the request includes its sources.
            ShapeRequest<CreateResponseOptions>(options, request =>
            {
                if (!request.IncludedProperties.Contains(IncludedResponseProperty.WebSearchCallActionSources))
                {
                    request.IncludedProperties.Add(IncludedResponseProperty.WebSearchCallActionSources);
                }
            });
        }
    }
#pragma warning restore OPENAI001
}
