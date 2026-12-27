using Oscova.Agents.Conversations;
using ModelContextProtocol.Protocol;
using Oscova.Agents.Core.Conversation;
using Oscova.Agents.Core.Localization;
using Oscova.Agents.Infrastructure.Users;

namespace Oscova.Agents.Infrastructure.Conversations;

public class ElicitationRouter(
    IWebElicitationService webElicitationService,
    ITextChannelElicitationService textChannelElicitationService,
    UserServiceManager userServiceManager) : IElicitationRouter
{
    public async Task<ElicitResult> RouteElicitationAsync(
        ElicitRequestParams requestParams,
        ElicitationContext context,
        CancellationToken cancellationToken)
    {
        // Plugin channels share the renderer and carry their original reply callback.
        return context.Channel == ElicitationChannel.WebUI
            ? await HandleWebElicitationAsync(requestParams, context, cancellationToken).ConfigureAwait(false)
            : await HandleTextChannelElicitationAsync(requestParams, context, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ElicitResult> HandleWebElicitationAsync(
        ElicitRequestParams requestParams,
        ElicitationContext context,
        CancellationToken cancellationToken)
    {
        var metadata = (WebElicitationMetadata)context.ChannelMetadata!;
        return await webElicitationService.HandleMcpElicitationAsync(
            requestParams,
            metadata.ChatThread,
            metadata.OnStateChanged,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<ElicitResult> HandleTextChannelElicitationAsync(
        ElicitRequestParams requestParams,
        ElicitationContext context,
        CancellationToken cancellationToken)
    {
        var metadata = (TextChannelElicitationMetadata)context.ChannelMetadata!;

        // Establish the user's culture once so prompt and re-prompt resources resolve consistently.
        var scope = await userServiceManager.GetOrCreateScopeAsync(context.UserId, cancellationToken).ConfigureAwait(false);
        using var cultureScope = new CultureScope(scope.UiSettings.CultureName);

        return await textChannelElicitationService.HandleMcpElicitationAsync(
            requestParams,
            metadata.ChannelOriginator,
            cancellationToken).ConfigureAwait(false);
    }
}

public class WebElicitationMetadata
{
    public required ChatThread ChatThread { get; init; }
    public required Action OnStateChanged { get; init; }
}
