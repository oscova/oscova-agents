using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Oscova.Agents.Infrastructure.Users;
using Oscova.Agents.Persistence;

namespace Oscova.Agents.Host.Server.Security;

/// <summary>Serializes thread-scoped requests with archive transitions before they can change conversation state.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class ChatWriteAttribute(bool allowArchived = false) : Attribute, IAsyncActionFilter
{
    internal const string RestoreMessage = "Restore this archived chat before continuing.";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.RouteData.Values["threadId"] is not string threadId)
        {
            await next().ConfigureAwait(false);
            return;
        }

        var http = context.HttpContext;
        var userId = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) { context.Result = new UnauthorizedResult(); return; }

        var coordinator = http.RequestServices.GetRequiredService<FileSessionIndexCoordinator>();
        await coordinator.RunForThreadAsync(userId, threadId, async ct =>
        {
            if (!allowArchived)
            {
                var users = http.RequestServices.GetRequiredService<UserServiceManager>();
                var scope = await users.GetOrCreateScopeAsync(userId, ct).ConfigureAwait(false);
                if (await scope.ChatThreadRepository.IsArchivedAsync(userId, threadId, ct).ConfigureAwait(false))
                {
                    context.Result = new ConflictObjectResult(new ProblemDetails { Title = RestoreMessage });
                    return;
                }
            }

            await next().ConfigureAwait(false);
        }, http.RequestAborted).ConfigureAwait(false);
    }
}
