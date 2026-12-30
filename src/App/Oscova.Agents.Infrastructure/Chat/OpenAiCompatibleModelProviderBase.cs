using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using OpenAI;
using OpenAI.Chat;
using OpenAI.Models;
using Oscova.Agents.Llm;
using System.ClientModel;
using System.ClientModel.Primitives;

namespace Oscova.Agents.Infrastructure.Chat;

/// <summary>
/// Shared OpenAI-compatible provider implementation for hosted and custom chat-completions endpoints.
/// </summary>
public abstract class OpenAiCompatibleModelProviderBase(
    ILogger logger,
    IHttpClientFactory httpClientFactory) : IModelProvider
{
    private const string PlaceholderApiKey = "not-needed";

    protected ILogger Logger { get; } = logger;

    protected IHttpClientFactory HttpClientFactory { get; } = httpClientFactory;

    public abstract string Type { get; }

    public string? DefaultEndpoint => DefaultEndpointUri.ToString();

    public virtual string DefaultModel => "gpt-4o-mini";

    public bool? DefaultIsLocalEndpoint => null;

    public virtual bool SupportsEmbedding => true;

    /// <inheritdoc cref="IModelProvider.ModelCatalogId" />
    public virtual string? ModelCatalogId => null;

    protected abstract Uri DefaultEndpointUri { get; }

    protected virtual bool RequiresApiKey => true;

    public virtual ValueTask<IChatClient> CreateClientAsync(
        ModelProviderConfig config,
        string? apiKey = null,
        CancellationToken cancellationToken = default)
    {
        var model = ResolveModelId(config);
        var apiCredential = new ApiKeyCredential(ResolveApiKeyOrThrow(apiKey));
        var inner = BuildChatCompletionsClient(model, apiCredential, config);

        return ValueTask.FromResult(WrapChatClient(ConfigureChatClient(inner, config), config));
    }

    /// <summary>Applies request defaults and explains refused requests.</summary>
    protected IChatClient ConfigureChatClient(IChatClient inner, ModelProviderConfig config)
    {
        return inner.AsBuilder()
            .UseProviderRejection(ProviderRejection.IsOpenAiRejection)
            .ConfigureOptions(options => ApplyRequestDefaults(options, config))
            .Build();
    }

    public virtual ValueTask<IEmbeddingGenerator<string, Embedding<float>>> CreateEmbeddingGeneratorAsync(
        ModelProviderConfig config,
        string? apiKey = null,
        CancellationToken cancellationToken = default)
    {
        var model = string.IsNullOrWhiteSpace(config.ModelId) ? "text-embedding-3-small" : config.ModelId!;
        var resolvedApiKey = ResolveApiKeyOrThrow(apiKey);

        var clientOptions = BuildClientOptions(config);
        var credential = new ApiKeyCredential(resolvedApiKey);
        var openAiClient = new OpenAIClient(credential, clientOptions);
        var embeddingClient = openAiClient.GetEmbeddingClient(model);
        return ValueTask.FromResult(embeddingClient.AsIEmbeddingGenerator());
    }

    public virtual async Task<IReadOnlyList<ModelDescriptor>> GetAvailableModelsAsync(
        ModelProviderConfig config,
        string? apiKey = null,
        CancellationToken cancellationToken = default)
    {
        var modelIds = await GetAvailableModelIdsAsync(config, apiKey, cancellationToken).ConfigureAwait(false);
        return CreateModelDescriptors(modelIds);
    }

    public async Task<(bool Success, string Message)> TestAsync(
        ModelProviderConfig config,
        string? apiKey = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey) && RequiresApiKey)
        {
            return (false, BuildMissingApiKeyMessage());
        }

        return await ExecuteHealthCheckAsync(config, apiKey, cancellationToken).ConfigureAwait(false);
    }

    protected virtual IChatClient WrapChatClient(IChatClient client, ModelProviderConfig config)
    {
        return client;
    }

    protected virtual void ApplyRequestDefaults(ChatOptions options, ModelProviderConfig config)
    {
        if (config.ApplySavedReasoning(options) is { } level)
        {
#pragma warning disable OPENAI001 // The level field is evaluation-only in the SDK.
            ShapeRequest<ChatCompletionOptions>(options, request => request.ReasoningEffortLevel ??= new ChatReasoningEffortLevel(level));
#pragma warning restore OPENAI001
        }
    }

    /// <summary>Edits the native request the SDK sends, keeping what a caller or an earlier step already set.</summary>
    protected static void ShapeRequest<TRequest>(ChatOptions options, Action<TRequest> shape) where TRequest : class, new()
    {
        var previousFactory = options.RawRepresentationFactory;
        options.RawRepresentationFactory = client =>
        {
            var request = previousFactory?.Invoke(client) as TRequest ?? new TRequest();
            shape(request);
            return request;
        };
    }

    private async Task<(bool Success, string Message)> ExecuteHealthCheckAsync(
        ModelProviderConfig config,
        string? apiKey,
        CancellationToken cancellationToken)
    {
        try
        {
            var options = BuildClientOptions(config);
            var credential = new ApiKeyCredential(ResolveApiKeyOrThrow(apiKey));
            var openAiClient = new OpenAIClient(credential, options);
            var modelClient = openAiClient.GetOpenAIModelClient();
            ClientResult<OpenAIModelCollection> result = await modelClient.GetModelsAsync(cancellationToken).ConfigureAwait(false);

            return result.Value.Any()
                ? (true, "Successfully connected to the OpenAI API.")
                : (false, "Connected to the OpenAI API, but no models were returned.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Failed to contact OpenAI endpoint {Endpoint}", config.BaseUrl);
            return (false, ex.Message);
        }
    }

    private async Task<IReadOnlyList<string>> GetAvailableModelIdsAsync(
        ModelProviderConfig config,
        string? apiKey,
        CancellationToken cancellationToken)
    {
        var resolvedApiKey = ResolveApiKeyOrThrow(apiKey);

        try
        {
            var options = BuildClientOptions(config);
            var credential = new ApiKeyCredential(resolvedApiKey);
            var openAiClient = new OpenAIClient(credential, options);
            var modelClient = openAiClient.GetOpenAIModelClient();
            ClientResult<OpenAIModelCollection> result = await modelClient.GetModelsAsync(cancellationToken).ConfigureAwait(false);

            return NormalizeModelIds(result.Value.Select(model => model.Id));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Failed to fetch OpenAI models from {Endpoint}", config.BaseUrl);
            return [];
        }
    }

    protected IChatClient BuildChatCompletionsClient(string model, ApiKeyCredential credential, ModelProviderConfig config)
    {
        var chatClient = new ChatClient(model, credential, BuildClientOptions(config));
        return chatClient.AsIChatClient();
    }

    protected OpenAIClientOptions BuildClientOptions(ModelProviderConfig config)
    {
        var options = new OpenAIClientOptions { Endpoint = ResolveEndpoint(config) };

        // Checks events before the SDK parses them: some error events carry values it rejects, such as an "error" finish reason.
        options.AddPolicy(new StreamedErrorPolicy(), PipelinePosition.PerCall);
        return options;
    }

    /// <summary>Returns the configured base URL when it is a valid absolute URL, otherwise the provider's own.</summary>
    protected Uri ResolveEndpoint(ModelProviderConfig config) =>
        Uri.TryCreate(config.BaseUrl, UriKind.Absolute, out var configured) ? configured : DefaultEndpointUri;

    protected string ResolveModelId(ModelProviderConfig config)
    {
        return string.IsNullOrWhiteSpace(config.ModelId)
            ? DefaultModel
            : config.ModelId!;
    }

    protected string ResolveApiKeyOrThrow(string? apiKey)
    {
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            return apiKey;
        }

        if (!RequiresApiKey)
        {
            return PlaceholderApiKey;
        }

        throw new InvalidOperationException(BuildMissingApiKeyMessage());
    }

    protected string BuildMissingApiKeyMessage()
    {
        return $"An API key is required for {Type}. Link a saved credential, then try again.";
    }

    protected static IReadOnlyList<ModelDescriptor> CreateModelDescriptors(IEnumerable<string> modelIds)
    {
        return [.. modelIds.Select(id => new ModelDescriptor { Id = id })];
    }

    private static IReadOnlyList<string> NormalizeModelIds(IEnumerable<string?> modelIds)
    {
        return [.. modelIds
            .Where(modelId => !string.IsNullOrWhiteSpace(modelId))
            .Cast<string>()
            .Distinct(StringComparer.Ordinal)
            .OrderBy(modelId => modelId, StringComparer.Ordinal)];
    }

    protected static Uri EnsureTrailingSlash(Uri uri)
    {
        var value = uri.ToString();
        return value.EndsWith("/", StringComparison.Ordinal) ? uri : new Uri(value + "/");
    }
}
