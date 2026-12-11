using System.ComponentModel;
using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;
using Oscova.Agents.Core.Conversation;
using Oscova.Agents.Core.Memory;
using Oscova.Agents.Core.Settings;
using Oscova.Agents.Core.Utils;
using Oscova.Agents.Definitions;
using Oscova.Agents.Harness;
using Oscova.Agents.Infrastructure.Memory;

namespace Oscova.Agents.Infrastructure.Toolsets;

/// <summary>Searches and reads indexed past conversations.</summary>
public sealed class MemoryToolset(
    string userId,
    IChatMemoryService chatMemoryService,
    AssistantUiSettings uiSettings,
    PrivacySettings privacySettings,
    IAgentDefinitionRepository agentDefinitions,
    RunContextAccessor runContextAccessor,
    ILogger<MemoryToolset> logger) : IAgentToolset
{
    /// <summary>Searches indexed historical conversation excerpts.</summary>
    [DisplayName("search")]
    [AgentTool]
    [Description("Search past conversations, not saved knowledge.\nFor saved facts and preferences, use knowledge__find.\nmaxResults defaults to 5. Values below 1 use 5. Values above 50 use 50.")]
    public Task<string> SearchMemoryAsync(
        [Description("Words describing the past discussion.")] string query,
        [Description("Result count. Default 5. Values below 1 use 5. Values above 50 use 50.")] int maxResults = 5,
        CancellationToken ct = default) => ExecuteAsync("conversation search", async () =>
    {
        var agentId = CurrentAgentId();
        maxResults = maxResults <= 0 ? 5 : Math.Min(maxResults, 50);
        var agent = await agentDefinitions.GetAgentAsync(userId, agentId, ct).ConfigureAwait(false);
        // A run inherits local-only execution from its owner or delegating parent, so search stays local too.
        var results = await chatMemoryService.SearchAsync(userId, agentId, query, maxResults,
            requireLocalEndpoint: privacySettings.IsLocalOnly || agent?.IsLocalOnly == true || runContextAccessor.Current?.AirGapped == true,
            ct: ct).ConfigureAwait(false);
        if (results.UnavailableReason is { } reason) { return reason; }

        if (results.Matches.Count == 0) { return "No relevant indexed conversation excerpts found."; }

        return FormatResults(results.Matches, includeScore: true);
    }, ct);

    /// <summary>Reads indexed excerpts from a previously discovered conversation.</summary>
    [DisplayName("get")]
    [AgentTool]
    [Description("Read indexed excerpts from a past conversation.\nUse a threadId returned by search.\nThis is not the full transcript.")]
    public Task<string> GetMemoryAsync(
        [Description("Thread ID returned by conversation search.")] string threadId,
        CancellationToken ct = default) => ExecuteAsync("conversation read", async () =>
    {
        var results = await chatMemoryService.GetByThreadIdAsync(userId, CurrentAgentId(), threadId, ct).ConfigureAwait(false);
        return results.Count == 0 ? "No indexed excerpts found for this thread." : FormatResults(results, includeScore: false);
    }, ct);

    private string CurrentAgentId() => runContextAccessor.Current?.CurrentAgentId
        ?? throw new ToolFailureException("An active agent run is required.");

    private string FormatResults(IReadOnlyList<ChatMemorySearchResult> results, bool includeScore)
    {
        var builder = new StringBuilder();
        foreach (var result in results)
        {
            var localTime = result.TimestampUtc.ToUserTime(uiSettings.GetTimeZone());
            builder.AppendLine(result.Content)
                .Append($"[Local Time: {localTime.ToString("O", CultureInfo.InvariantCulture)}, Thread: {result.ThreadId}");
            if (includeScore && result.Score.HasValue) { builder.Append($", Score: {result.Score.Value:F3}"); }

            builder.AppendLine("]").AppendLine();
        }

        return builder.ToString().TrimEnd();
    }

    private async Task<string> ExecuteAsync(string operation, Func<Task<string>> action, CancellationToken ct)
    {
        try { return await action().ConfigureAwait(false); }
        catch (ToolFailureException) { throw; }
        catch (LocalOnlyEmbeddingProviderBlockedException ex) { throw new ToolFailureException(ex.Message); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            logger.LogError(ex, "Memory operation {Operation} failed for user {UserId}", operation, userId);
            throw new ToolFailureException($"Memory {operation} is temporarily unavailable. Check the Assistant log.");
        }
    }
}
