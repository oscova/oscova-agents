using Oscova.Agents.Conversations;
using System.Net.ServerSentEvents;
using System.Text;
using System.Text.Json;
using Oscova.Agents.Core.ApiContracts.Chat;
using Oscova.Agents.Core.Hooks;
using Oscova.Agents.Host.Constants;

namespace Oscova.Agents.Host.Services.Realtime;

/// <summary>
/// SSE-based AG-UI client for CLI text streaming and interactive requests.
/// </summary>
public sealed class AGUIChatClient(HttpClient httpClient, ILogger<AGUIChatClient> logger)
{
    private const string ToolApprovalToolName = "request_approval";

    public Func<ChatMessageDeltaEvent, Task>? OnMessageDeltaReceivedAsync { get; set; }
    public Func<ChatElicitationRequestedEvent, Task>? OnElicitationRequestedAsync { get; set; }
    public Func<ChatToolApprovalRequestedEvent, Task>? OnToolApprovalRequestedAsync { get; set; }

    /// <summary>
    /// Opens the AG-UI SSE stream for a single chat run. Returns when the run finishes,
    /// errors, or the caller cancels. Events are raised on the consumer's synchronization
    /// context as each SSE item is parsed.
    /// </summary>
    public async Task RunAsync(
        string threadId,
        string runId,
        string userText,
        string? agentId,
        string? modelProviderId,
        CancellationToken ct)
    {
        var forwardedProps = new Dictionary<string, object?>
        {
            ["modelProviderId"] = modelProviderId,
            ["agentId"] = agentId
        };

        var input = new
        {
            threadId,
            runId,
            messages = new[]
            {
                new { id = $"msg_{Guid.NewGuid():N}", role = "user", content = userText }
            },
            forwardedProps
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, ApiRoutes.Agent.Run)
        {
            Content = JsonContent.Create(input)
        };

        using var response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            var parser = SseParser.Create(stream);

            var state = new RunState(runId, threadId);

            await foreach (var sseItem in parser.EnumerateAsync(ct).ConfigureAwait(false))
            {
                // AG-UI emits all events as default-typed SSE items ("message"); the actual
                // event name lives in the JSON "type" discriminator, so parse from the payload.
                var eventType = ExtractEventType(sseItem.Data);
                if (eventType is null)
                {
                    continue;
                }

                await HandleEventAsync(eventType, sseItem.Data, state).ConfigureAwait(false);
            }
        }
    }

    private async Task HandleEventAsync(string eventType, string data, RunState state)
    {
        try
        {
            using var doc = JsonDocument.Parse(data);
            var root = doc.RootElement;

            switch (eventType)
            {
                case "TEXT_MESSAGE_START":
                    state.EnsureBotMessage();
                    break;
                case "TEXT_MESSAGE_CONTENT":
                    await HandleTextContentAsync(state, root).ConfigureAwait(false);
                    break;
                case "TEXT_MESSAGE_END":
                    await EmitDeltaAsync(state, isFinal: false).ConfigureAwait(false);
                    break;
                case "TOOL_CALL_START":
                    HandleToolCallStart(state, root);
                    break;
                case "TOOL_CALL_ARGS":
                    HandleToolCallArgs(state, root);
                    break;
                case "TOOL_CALL_END":
                    await HandleToolCallEndAsync(state, root).ConfigureAwait(false);
                    break;
                case "RUN_FINISHED":
                    await EmitDeltaAsync(state, isFinal: true).ConfigureAwait(false);
                    break;
                case "RUN_ERROR":
                    var message = root.TryGetProperty("message", out var m) ? m.GetString() : "Run failed.";
                    throw new InvalidOperationException(message ?? "AG-UI run error.");
            }
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Failed to parse AG-UI event '{EventType}'.", eventType);
        }
    }

    private async Task HandleTextContentAsync(RunState state, JsonElement root)
    {
        var delta = root.TryGetProperty("delta", out var d) ? d.GetString() : null;
        if (string.IsNullOrEmpty(delta))
        {
            return;
        }

        state.EnsureBotMessage().Text += delta;
        await EmitDeltaAsync(state, isFinal: false).ConfigureAwait(false);
    }

    private static void HandleToolCallStart(RunState state, JsonElement root)
    {
        var toolCallId = root.GetProperty("toolCallId").GetString() ?? string.Empty;
        var toolCallName = root.GetProperty("toolCallName").GetString() ?? string.Empty;
        // Only questions and approvals reach the terminal, so other tool calls are not collected.
        if (!IsElicitationToolName(toolCallName) &&
            !string.Equals(toolCallName, ToolApprovalToolName, StringComparison.Ordinal))
        {
            return;
        }

        state.OpenToolCalls[toolCallId] = new PendingToolCall
        {
            Name = toolCallName,
            ArgumentsBuffer = new StringBuilder()
        };
    }

    private static void HandleToolCallArgs(RunState state, JsonElement root)
    {
        var toolCallId = root.GetProperty("toolCallId").GetString() ?? string.Empty;
        if (!state.OpenToolCalls.TryGetValue(toolCallId, out var pending))
        {
            return;
        }

        var delta = root.TryGetProperty("delta", out var d) ? d.GetString() : null;
        if (!string.IsNullOrEmpty(delta))
        {
            pending.ArgumentsBuffer.Append(delta);
        }
    }

    private async Task HandleToolCallEndAsync(RunState state, JsonElement root)
    {
        var toolCallId = root.GetProperty("toolCallId").GetString() ?? string.Empty;
        if (!state.OpenToolCalls.TryGetValue(toolCallId, out var pending))
        {
            return;
        }

        state.OpenToolCalls.Remove(toolCallId);

        if (IsElicitationToolName(pending.Name))
        {
            await EmitElicitationRequestedAsync(state, pending).ConfigureAwait(false);
            return;
        }

        await EmitToolApprovalRequestedAsync(state, pending).ConfigureAwait(false);
    }

    private async Task EmitElicitationRequestedAsync(RunState state, PendingToolCall pending)
    {
        var arguments = ParseArguments(pending.ArgumentsBuffer.ToString());
        if (arguments is null ||
            !arguments.TryGetValue("request", out var requestObj) ||
            requestObj is not JsonElement requestElement)
        {
            logger.LogWarning("Elicitation tool '{ToolName}' arrived without a 'request' payload.", pending.Name);
            return;
        }

        ElicitationRequest? elicitation;
        try
        {
            elicitation = requestElement.Deserialize<ElicitationRequest>(SerializerOptions);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Failed to deserialize elicitation request for tool '{ToolName}'.", pending.Name);
            return;
        }

        if (elicitation is null)
        {
            return;
        }

        var elicitationMessageId = $"elicit_msg_{elicitation.RequestId:N}";
        var elicitationMessage = new ChatDisplayMessage
        {
            Channel = HookExecutionKinds.WebChat,
            MessageId = elicitationMessageId,
            From = MessageOwner.Bot,
            Text = string.Empty,
            Elicitation = elicitation,
            CreatedAt = DateTimeOffset.UtcNow
        };

        // Begin a fresh bot message so subsequent text streams into a new bubble after the prompt.
        state.BotMessage = null;

        if (OnElicitationRequestedAsync is not null)
        {
            await OnElicitationRequestedAsync.Invoke(
                new ChatElicitationRequestedEvent(state.RunId, state.ThreadId, elicitationMessage)).ConfigureAwait(false);
        }
    }

    private async Task EmitToolApprovalRequestedAsync(RunState state, PendingToolCall pending)
    {
        var arguments = ParseArguments(pending.ArgumentsBuffer.ToString());
        if (arguments is null ||
            !arguments.TryGetValue("request", out var requestObj) ||
            requestObj is not JsonElement requestElement)
        {
            logger.LogWarning("Tool approval call '{ToolName}' arrived without a 'request' payload.", pending.Name);
            return;
        }

        ToolApprovalRequest? approvalRequest;
        try
        {
            approvalRequest = requestElement.Deserialize<ToolApprovalRequest>(SerializerOptions);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Failed to deserialize tool approval request for tool '{ToolName}'.", pending.Name);
            return;
        }

        if (approvalRequest is null || string.IsNullOrEmpty(approvalRequest.RequestId))
        {
            return;
        }

        var approvalMessage = new ChatDisplayMessage
        {
            Channel = HookExecutionKinds.WebChat,
            MessageId = $"approve_msg_{approvalRequest.RequestId}",
            From = MessageOwner.Bot,
            Text = string.Empty,
            ToolApproval = approvalRequest,
            CreatedAt = DateTimeOffset.UtcNow
        };

        state.BotMessage = null;

        if (OnToolApprovalRequestedAsync is not null)
        {
            await OnToolApprovalRequestedAsync.Invoke(
                new ChatToolApprovalRequestedEvent(state.RunId, state.ThreadId, approvalMessage)).ConfigureAwait(false);
        }
    }

    private async Task EmitDeltaAsync(RunState state, bool isFinal)
    {
        if (state.BotMessage is null || OnMessageDeltaReceivedAsync is null)
        {
            return;
        }

        await OnMessageDeltaReceivedAsync.Invoke(
            new ChatMessageDeltaEvent(state.RunId, state.ThreadId, state.BotMessage, isFinal)).ConfigureAwait(false);
    }

    private static bool IsElicitationToolName(string name) =>
        name is "request_boolean_input" or "request_string_input"
             or "request_number_input" or "request_enum_input";

    private static string? ExtractEventType(string data)
    {
        if (string.IsNullOrWhiteSpace(data))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(data);
            return doc.RootElement.TryGetProperty("type", out var typeProp) && typeProp.ValueKind == JsonValueKind.String
                ? typeProp.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IDictionary<string, object?>? ParseArguments(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            // Named tool arguments can only be read from a JSON object.
            if (doc.RootElement.ValueKind != JsonValueKind.Object) { return null; }

            var dict = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                dict[prop.Name] = prop.Value.Clone();
            }

            return dict;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private sealed class RunState(string runId, string threadId)
    {
        public string RunId { get; } = runId;
        public string ThreadId { get; } = threadId;
        public ChatDisplayMessage? BotMessage { get; set; }
        public IDictionary<string, PendingToolCall> OpenToolCalls { get; } = new Dictionary<string, PendingToolCall>(StringComparer.Ordinal);

        // The message keeps its own generated id. A model service can repeat an id after an approval,
        // and the caller tells messages apart by id.
        public ChatDisplayMessage EnsureBotMessage() => BotMessage ??= new ChatDisplayMessage
        {
            Channel = HookExecutionKinds.WebChat,
            From = MessageOwner.Bot
        };
    }

    private sealed class PendingToolCall
    {
        public required string Name { get; init; }
        public required StringBuilder ArgumentsBuffer { get; init; }
    }
}
