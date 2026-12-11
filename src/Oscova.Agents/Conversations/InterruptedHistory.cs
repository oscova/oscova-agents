using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace Oscova.Agents.Conversations;

/// <summary>Rebuilds a session history after a stopped or failed run.</summary>
public static class InterruptedHistory
{
    // Agent Framework keeps separate internal queues for gated calls and the automatic calls in the same batch.
    private const string PendingApprovalsStateKey = "_pendingApprovalRequests";
    private const string AutoApprovedCallsStateKey = "_autoApprovedFunctionCalls";

    /// <summary>Replaces the session history after a stopped or failed run.</summary>
    [SuppressMessage("Design", "MA0016", Justification = "SetInMemoryChatHistory takes a List<ChatMessage>.")]
    public static void Restore(AgentSession session, List<ChatMessage> history)
    {
        session.SetInMemoryChatHistory(history);
        // Neither queue can replay calls that the interrupted history dropped.
        session.StateBag.TryRemoveValue(PendingApprovalsStateKey);
        session.StateBag.TryRemoveValue(AutoApprovedCallsStateKey);
    }

    /// <summary>Retains emitted native content while removing unfinished tool exchanges.</summary>
    [SuppressMessage("Design", "MA0016", Justification = "SetInMemoryChatHistory takes a List<ChatMessage>.")]
    public static List<ChatMessage> Build(
        IReadOnlyList<ChatMessage> historyBeforeRun,
        IReadOnlyList<ChatMessage> inputMessages,
        IEnumerable<ChatResponseUpdate> updates)
    {
        var messages = updates.ToChatResponse().Messages;
        return [.. historyBeforeRun, .. inputMessages, .. RemoveUnfinishedToolExchanges(messages)];
    }

    /// <summary>Copies history while retaining only tool calls and results that have a matching counterpart.</summary>
    [SuppressMessage("Design", "MA0016", Justification = "SetInMemoryChatHistory takes a List<ChatMessage>.")]
    public static List<ChatMessage> RemoveUnfinishedToolExchanges(IEnumerable<ChatMessage> history)
    {
        var messages = history.Select(message => message.Clone()).ToList();
        var calls = messages.SelectMany(message => message.Contents)
            .OfType<FunctionCallContent>().Select(call => call.CallId).ToHashSet(StringComparer.Ordinal);
        var results = messages.SelectMany(message => message.Contents)
            .OfType<FunctionResultContent>().Select(result => result.CallId).ToHashSet(StringComparer.Ordinal);
        calls.IntersectWith(results);

        // A canceled call may have changed external state, but has no confirmed native result.
        foreach (var message in messages)
        {
            message.Contents = message.Contents.Where(content => content switch
            {
                FunctionCallContent call => calls.Contains(call.CallId),
                FunctionResultContent result => calls.Contains(result.CallId),
                _ => true
            }).ToList();
        }

        return messages.Where(message => message.Contents.Count > 0).ToList();
    }
}
