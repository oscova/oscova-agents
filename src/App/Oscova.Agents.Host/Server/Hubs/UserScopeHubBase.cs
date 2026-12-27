using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Oscova.Agents.Host.Server.Hubs;

[Authorize]
public abstract class UserScopeHubBase : Hub
{
    protected string GetUserId()
    {
        var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new HubException("User must be authenticated.");
        }

        return userId;
    }

    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, HubGroupNames.ForUser(GetUserId())).ConfigureAwait(false);
        await base.OnConnectedAsync().ConfigureAwait(false);
    }
}
