using Microsoft.Extensions.AI;

namespace Oscova.Agents.Infrastructure.Chat;

/// <summary>Keeps reasoning that the receiving model provider can replay.</summary>
internal static class ProviderReasoningHistory
{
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
