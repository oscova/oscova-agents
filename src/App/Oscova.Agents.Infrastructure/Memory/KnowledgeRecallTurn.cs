using Microsoft.Extensions.AI;
using Oscova.Agents.Conversations;
using Oscova.Agents.Core.ApiContracts.Audit;
using Oscova.Agents.Core.Conversation;

namespace Oscova.Agents.Infrastructure.Memory;

/// <summary>Keeps delivered context in the turn checkpoint, separate from the authored message and later model history.</summary>
public sealed class KnowledgeRecallTurn(KnowledgeRecallService recall, ChatParticipantSessions session, string messageId,
    string query, RunContextAccessor runs, Action save)
{
    private KnowledgeSearchResult? _result;

    public void RecordRead(string source)
    {
        if (recall.Settings.Enabled && !session.KnowledgeRecall.Any(item => item.Sources.Contains(source)))
        {
            session.KnowledgeRecall = [.. session.KnowledgeRecall, new(messageId, [source], "concept-read", null)];
            save();
        }
    }

    public async Task<IReadOnlyList<ChatMessage>> PrepareAsync(IReadOnlyList<ChatMessage> messages,
        ChatOptions? options, CancellationToken ct)
    {
        if (!recall.Settings.Enabled || runs.Current is not { } run) { return messages; }

        var delivered = session.KnowledgeRecall.FirstOrDefault(item => item.MessageId == messageId && item.Block is not null);
        // A steer can follow the original request during its tool loop. Keep evidence on the request that received it.
        var human = messages.LastOrDefault(m => m.IsSubmittedRequest() && (delivered is null || m.MessageId == messageId) &&
            m.Contents.Any(content => content is TextContent));
        if (human is null || human.MessageId != messageId) { return messages; }

        if (delivered is null)
        {
            var seen = session.KnowledgeRecall.SelectMany(item => item.Sources).ToHashSet(StringComparer.Ordinal);
            _result ??= await recall.SearchAsync(query, true, run.AirGapped, run.AllowedDirectories, seen,
                text => options?.Instructions?.Contains(text, StringComparison.Ordinal) == true ||
                    messages.Any(m => m.Role == ChatRole.System && m.Text.Contains(text, StringComparison.Ordinal)),
                ct, run.ExecutionId).ConfigureAwait(false);
            var selected = _result.Included(recall.MinimumSimilarity);
            if (selected.Count == 0) { return messages; }

            ct.ThrowIfCancellationRequested();
            delivered = new KnowledgeDelivery(messageId, selected.Select(match => match.Source).ToArray(),
                "user-message-prefix", string.Join("\n", selected.Select(match => match.Render())));
            session.KnowledgeRecall = [.. session.KnowledgeRecall, delivered];
            save();
        }

        var copy = human.Clone();
        copy.Contents = [new TextContent(delivered.Block + "\n\n"), .. human.Contents];
        return messages.Select(message => ReferenceEquals(message, human) ? copy : message).ToArray();
    }
}
