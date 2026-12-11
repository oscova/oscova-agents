using Microsoft.Extensions.AI;
using OpenAI.Responses;
using System.ClientModel;
using System.Runtime.CompilerServices;

namespace Oscova.Agents.Infrastructure.Chat;

#pragma warning disable OPENAI001 // Inspect the same Responses SDK event types returned by both providers.

/// <summary>Propagates failed Responses events through the shared fallback and run-failure paths.</summary>
internal sealed class ResponsesFailureChatClient(IChatClient inner) : DelegatingChatClient(inner)
{
    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var update in base.GetStreamingResponseAsync(messages, options, cancellationToken).ConfigureAwait(false))
        {
            // Refusals and incomplete responses have distinct event types and retain their existing behavior.
            if (update.RawRepresentation is StreamingResponseFailedUpdate or StreamingResponseErrorUpdate)
            {
                var message = update.RawRepresentation is StreamingResponseFailedUpdate failed
                    ? failed.Response.Error?.Message
                    : update.Contents.OfType<ErrorContent>().FirstOrDefault()?.Message;
                throw new ClientResultException(message ?? "The model provider reported an error in its response stream.");
            }

            yield return update;
        }
    }
}

#pragma warning restore OPENAI001
