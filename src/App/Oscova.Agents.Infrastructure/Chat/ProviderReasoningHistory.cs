using Microsoft.Extensions.AI;
using Oscova.Agents.Llm;

namespace Oscova.Agents.Infrastructure.Chat;

/// <summary>Keeps reasoning that the receiving model provider can replay.</summary>
internal static class ProviderReasoningHistory
{
    private const string ProviderKey = "oscova.reasoning.provider";

    // Claude and Gemini share the same signature field. Only the issuer can replay its reasoning.
    internal static ChatClientBuilder UseNativeReasoning(this ChatClientBuilder builder, string provider)
    {
        // Claude also rejects earlier thinking when the caller disables it, and a thought without its closing signature.
        // The signature arrives last, so a thought cut off by Stop never has one.
        IEnumerable<ChatMessage> History(IEnumerable<ChatMessage> messages, ChatOptions? options) =>
            Filter(messages, item =>
                (provider != ModelProviderKeys.Anthropic ||
                    (options?.Reasoning?.Effort != ReasoningEffort.None && !string.IsNullOrEmpty(item.ProtectedData))) &&
                item.AdditionalProperties?.GetValueOrDefault(ProviderKey)?.ToString() == provider);

        // Joined stream chunks inherit the first chunk's properties.
        void Stamp(IEnumerable<AIContent> contents)
        {
            foreach (var item in contents.OfType<TextReasoningContent>())
            {
                (item.AdditionalProperties ??= new())[ProviderKey] = provider;
            }
        }

        return builder.Use(async (messages, options, client, ct) =>
        {
            var response = await client.GetResponseAsync(History(messages, options), options, ct).ConfigureAwait(false);
            Stamp(response.Messages.SelectMany(message => message.Contents));
            return response;
        }, (messages, options, client, ct) =>
            client.GetStreamingResponseAsync(History(messages, options), options, ct).Select(update =>
            {
                Stamp(update.Contents);
                return update;
            }));
    }

    // The Responses SDK saves this identifier on its reasoning items for replay.
    internal static bool IsOpenAiItem(TextReasoningContent item) =>
        item.AdditionalProperties?.ContainsKey("reasoningItemId") == true;

    internal static IEnumerable<ChatMessage> Filter(IEnumerable<ChatMessage> messages, Func<TextReasoningContent, bool> keep)
    {
        foreach (var message in messages)
        {
            if (!message.Contents.OfType<TextReasoningContent>().Any(item => !keep(item)))
            {
                yield return message;
                continue;
            }

            // Provider serialization must never change the caller's stored history.
            var copy = message.Clone();
            copy.Contents = [.. message.Contents.Where(content => content is not TextReasoningContent item || keep(item))];
            if (copy.Contents.Count > 0) { yield return copy; }
        }
    }
}
