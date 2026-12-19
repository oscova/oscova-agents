using Oscova.Agents.Harness;
using Oscova.Agents.Conversations;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Oscova.Agents.Core.Conversation;
using Oscova.Agents.Policies;
using Oscova.Agents.Secrets;

namespace Oscova.Agents.Infrastructure.Conversations;

public sealed class ToolApprovalRouter(
    IWebToolApprovalService webToolApprovalService,
    ITextChannelToolApprovalService textChannelToolApprovalService,
    IRedactionService redactionService,
    ILogger<ToolApprovalRouter> logger) : IToolApprovalRouter
{
    /// <summary>Returns the not-found error for a skill script that cannot run, or null when approval is needed.</summary>
    public Func<string, string, string?>? FindMissingSkillScript { get; set; }

    /// <summary>Resolves a review from trusted toolset data, or null to describe the call from its arguments.</summary>
    public Func<FunctionCallContent, CancellationToken, Task<ToolApprovalReview?>>? DescribeAsync { get; set; }

    public async Task<ToolApprovalSubmission> RouteAsync(
        ToolApprovalRequestContent request,
        ToolApprovalContext context,
        CancellationToken cancellationToken)
    {
        // A script that does not exist cannot run, so the model gets the framework's error instead of an approval card.
        if (FindMissingSkillScript is { } findMissing &&
            request.ToolCall is FunctionCallContent { Name: AgentSkillsProvider.RunSkillScriptToolName } call &&
            ToolApprovalRequestBuilder.TryGetString(call.Arguments, "skillName") is { } skillName &&
            ToolApprovalRequestBuilder.TryGetString(call.Arguments, "scriptName") is { } scriptName &&
            findMissing(skillName, scriptName) is { } missing)
        {
            return AutoDecision(request, approved: false, missing);
        }

        // Automatic decisions never need a display or a second lookup. Execution still checks current permissions.
        var web = context.ChannelMetadata as WebToolApprovalMetadata;
        if (context.Channel == ToolApprovalChannel.WebUI)
        {
            if (web is null)
            {
                logger.LogError("Missing WebToolApprovalMetadata for web UI tool approval.");
                return AutoDecision(request, false, "Missing web metadata");
            }

            cancellationToken.ThrowIfCancellationRequested();
            var automatic = webToolApprovalService.TryAutoApprove(request, web.ChatThread, web.OnStateChanged, context.RunMode,
                context.RecordsAutomaticApprovals);
            if (automatic is not null) { return automatic; }
        }
        else if (context.RunMode == ToolApprovalRunMode.AutoApproveRequired)
        {
            return AutoDecision(request, true, "Auto-approved by run mode");
        }
        else if (context.RunMode == ToolApprovalRunMode.AutoRejectRequired)
        {
            return AutoDecision(request, false, "Auto-rejected by run mode");
        }
        else if (context.Channel == ToolApprovalChannel.BackgroundTask)
        {
            return AutoDecision(request, false, "Background task auto-rejected");
        }
        else if (context.Channel != ToolApprovalChannel.Plugin)
        {
            throw new NotSupportedException($"Tool approval channel {context.Channel} is not supported.");
        }

        var displaySource = await CreateDisplaySourceAsync(request, context.UserId, cancellationToken).ConfigureAwait(false);

        try
        {
            var review = await DescribeCallAsync(request, cancellationToken).ConfigureAwait(false);
            ToolApprovalSubmission answer;
            if (web is not null && context.Channel == ToolApprovalChannel.WebUI)
            {
                // The displayed ID uniquely binds the card to its pending request across concurrent chats.
                var display = webToolApprovalService.RegisterToolApproval(request, displaySource, review, web.ChatThread, web.OnStateChanged);
                answer = await webToolApprovalService.WaitForToolApprovalAsync(display.RequestId, cancellationToken).ConfigureAwait(false);
            }
            else if (context.ChannelMetadata is TextChannelToolApprovalMetadata text && context.Channel == ToolApprovalChannel.Plugin)
            {
                answer = await textChannelToolApprovalService.HandleApprovalAsync(request, displaySource, review, text.ChannelOriginator,
                    cancellationToken).ConfigureAwait(false);
            }
            else
            {
                logger.LogError("Missing TextChannelToolApprovalMetadata for {Channel} tool approval.", context.Channel);
                return AutoDecision(request, false, "Missing text metadata");
            }

            return answer;
        }
        catch (ToolFailureException ex)
        {
            return AutoDecision(request, false, ex.Message);
        }
    }

    private async Task<ToolApprovalReview?> DescribeCallAsync(ToolApprovalRequestContent request, CancellationToken cancellationToken) =>
        DescribeAsync is { } describe && request.ToolCall is FunctionCallContent call
            ? await describe(call, cancellationToken).ConfigureAwait(false)
            : null;

    private async Task<ToolApprovalRequestContent> CreateDisplaySourceAsync(
        ToolApprovalRequestContent source,
        string userId,
        CancellationToken cancellationToken)
    {
        if (source.ToolCall is not FunctionCallContent { Arguments: not null } call)
        {
            return source;
        }

        var arguments = await redactionService
            .RedactArgumentsAsync(call.Arguments, userId, cancellationToken)
            .ConfigureAwait(false);

        // Approval displays use a redacted copy so execution retains the original arguments.
        return new ToolApprovalRequestContent(
            source.RequestId,
            new FunctionCallContent(call.CallId, call.Name, arguments));
    }

    private static ToolApprovalSubmission AutoDecision(ToolApprovalRequestContent request, bool approved, string reason)
    {
        var response = request.CreateResponse(approved, reason);
        return new ToolApprovalSubmission(response, null);
    }
}

public sealed class WebToolApprovalMetadata
{
    public required ChatThread ChatThread { get; init; }
    public required Action OnStateChanged { get; init; }
}

public sealed class TextChannelToolApprovalMetadata
{
    public required PluginElicitationOrigin ChannelOriginator { get; init; }
}
