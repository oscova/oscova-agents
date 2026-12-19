using Microsoft.Extensions.AI;
using System.ClientModel;
using OpenAI.Chat;
using OpenAI.Responses;
using System.Text.Json;
using ChatMessage = Microsoft.Extensions.AI.ChatMessage;
using System.ClientModel.Primitives;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

namespace Oscova.Agents.Infrastructure.Chat;

#pragma warning disable OPENAI001, SCME0001 // SDK access to provider-specific response items and extension fields.

/// <summary>Replays DeepSeek reasoning without replacing the SDK's message and tool serialization.</summary>
internal sealed class DeepSeekReasoningChatClient(
    IChatClient inner,
    Func<IReadOnlyList<ChatMessage>, ChatOptions?, IChatClient> createClient) : DelegatingChatClient(inner)
{
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var history = RestoreSearchItems(messages);
        using var client = createClient(history, options);
        var response = await client.GetResponseAsync(history, options, cancellationToken).ConfigureAwait(false);
        if (response.RawRepresentation is ChatCompletion completion)
        {
            CaptureFlashSearch(completion.Patch, "message", completion.Id, response.Messages[^1].Contents);
        }

        foreach (var reply in response.Messages) { CaptureProSearch(reply.Contents); }

        return response;
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var history = RestoreSearchItems(messages);
        using var client = createClient(history, options);
        await foreach (var update in client.GetStreamingResponseAsync(history, options, cancellationToken).ConfigureAwait(false))
        {
            if (update.RawRepresentation is StreamingChatCompletionUpdate chunk && chunk.FinishReason is not null)
            {
                CaptureFlashSearch(chunk.Patch, "delta", chunk.CompletionId, update.Contents);
            }

            CaptureProSearch(update.Contents);
            yield return update;
        }
    }

    // Search results carry provider replay data in the existing encrypted AIContent properties.
    private const string FlashReplay = "deepseek.server_tool_calls";
    private const string ProReplay = "deepseek.web_search_call";

    private static void CaptureFlashSearch(in JsonPatch patch, string container, string id, IList<AIContent> contents)
    {
        if (!patch.TryGetJson("$.choices"u8, out ReadOnlyMemory<byte> choices)) { return; }

        using var document = JsonDocument.Parse(choices);
        if (document.RootElement.GetArrayLength() == 0 || !document.RootElement[0].TryGetProperty(container, out var message)
            || !message.TryGetProperty("server_tool_calls", out var calls) || calls.ValueKind != JsonValueKind.Array) { return; }

        contents.Add(new WebSearchToolResultContent(id) { AdditionalProperties = new() { [FlashReplay] = calls.GetRawText() } });
        if (!message.TryGetProperty("annotations", out var annotations) || annotations.ValueKind != JsonValueKind.Array) { return; }

        var urls = new HashSet<string>(StringComparer.Ordinal);
        foreach (var annotation in annotations.EnumerateArray())
        {
            if (annotation.TryGetProperty("url_citation", out var citation) && citation.TryGetProperty("url", out var value)
                && Uri.TryCreate(value.GetString(), UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http")
            {
                urls.Add(uri.AbsoluteUri);
            }
        }

        if (urls.Count > 0) { contents.Add(new TextContent("\n\n" + string.Join("\n\n", urls.Select(url => $"<{url}>")))); }
    }

    private static void CaptureProSearch(IList<AIContent> contents)
    {
        foreach (var result in contents.OfType<WebSearchToolResultContent>())
        {
            if (result.RawRepresentation is WebSearchCallResponseItem item)
            {
                (result.AdditionalProperties ??= new())[ProReplay] = ModelReaderWriter.Write(item).ToString();
            }
        }
    }

    private static ChatMessage[] RestoreSearchItems(IEnumerable<ChatMessage> messages)
    {
        return messages.Select(message =>
        {
            var results = message.Contents.OfType<WebSearchToolResultContent>()
                .Where(result => result.RawRepresentation is null && result.AdditionalProperties?.ContainsKey(ProReplay) == true);
            foreach (var result in results)
            {
                // Restore the raw item on a copy so simultaneous provider calls keep independent histories.
                var copy = message.Clone();
                copy.Contents = [.. message.Contents];
                copy.Contents[copy.Contents.IndexOf(result)] = new WebSearchToolResultContent(result.CallId)
                {
                    RawRepresentation = ModelReaderWriter.Read<ResponseItem>(BinaryData.FromString(result.AdditionalProperties![ProReplay]!.ToString()!)),
                    AdditionalProperties = result.AdditionalProperties,
                    Outputs = result.Outputs
                };
                message = copy;
            }

            return message;
        }).ToArray();
    }

    /// <summary>Adds vendor fields to the completed SDK request using that call's reasoning history.</summary>
    internal sealed class RequestPolicy(IReadOnlyList<ChatMessage> history, bool thinkingEnabled, ReasoningEffort? effort, bool search, bool responses) : PipelinePolicy
    {
        public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
        {
            ShapeRequest(message);
            ProcessNext(message, pipeline, currentIndex);
        }

        public override async ValueTask ProcessAsync(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
        {
            ShapeRequest(message);
            await ProcessNextAsync(message, pipeline, currentIndex).ConfigureAwait(false);
        }

        private void ShapeRequest(PipelineMessage message)
        {
            using var stream = new MemoryStream();
            message.Request.Content!.WriteTo(stream, CancellationToken.None);
            stream.Position = 0;
            var body = JsonNode.Parse(stream)!.AsObject();
            var level = effort switch
            {
                ReasoningEffort.ExtraHigh => "max",
                ReasoningEffort.Medium or ReasoningEffort.High => "high",
                ReasoningEffort.Low => "low",
                _ => null
            };

            if (search)
            {
                var tools = body["tools"] as JsonArray ?? [];
                if (tools.Parent is null) { body["tools"] = tools; }

                var type = responses ? "web_search" : "deepseek_web_search";
                if (!tools.Any(tool => (string?)tool?["type"] == type))
                {
                    tools.Add(new JsonObject { ["type"] = type });
                }
            }

            if (responses)
            {
                // DeepSeek supports locally replayed output and rejects OpenAI's include request.
                body.Remove("include");
                body.Remove("previous_response_id");
                body["store"] = false;
                body.Remove("reasoning");
                if (!thinkingEnabled || level is not null)
                {
                    body["reasoning"] = new JsonObject { ["effort"] = thinkingEnabled ? level : "none" };
                }
            }
            else
            {
                body["thinking"] = new JsonObject { ["type"] = thinkingEnabled ? "enabled" : "disabled" };
                body.Remove("reasoning_effort");
                if (thinkingEnabled && level is not null) { body["reasoning_effort"] = level; }

                ShapeChatMessages(body);
            }

            message.Request.Content = BinaryContent.Create(BinaryData.FromString(body.ToJsonString()));
        }

        private void ShapeChatMessages(JsonObject body)
        {
            if (body["max_completion_tokens"] is { } maxTokens)
            {
                body["max_tokens"] = maxTokens.DeepClone();
                body.Remove("max_completion_tokens");
            }

            var assistants = history.Where(item => item.Role == ChatRole.Assistant)
                .ToArray();
            var assistantIndex = 0;
            foreach (var item in body["messages"]!.AsArray())
            {
                var assistant = item!.AsObject();
                if (assistant["role"]!.GetValue<string>() != "assistant") { continue; }

                var source = assistants[assistantIndex++];
                var replay = source.Contents.OfType<WebSearchToolResultContent>().Select(result => result.AdditionalProperties?.GetValueOrDefault(FlashReplay)).FirstOrDefault(value => value is not null);
                if (replay is not null) { assistant["server_tool_calls"] = JsonNode.Parse(replay.ToString()!); }

                if (thinkingEnabled)
                {
                    // Keep generated reasoning in full, including assistant turns without a tool call.
                    var text = string.Concat(source.Contents.OfType<TextReasoningContent>().Select(content => content.Text));
                    if (text.Length > 0 || assistant["reasoning_content"] is null)
                    {
                        assistant["reasoning_content"] = text;
                    }
                }
                else
                {
                    assistant.Remove("reasoning_content");
                }
            }

        }
    }
}

#pragma warning restore OPENAI001, SCME0001
