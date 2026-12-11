using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Oscova.Agents.Core.ApiContracts.Agents;
using Oscova.Agents.Core.Conversation;
using Oscova.Agents.Infrastructure.Users;

namespace Oscova.Agents.Host.Server.Controllers;

public abstract class UserScopeControllerBase(UserServiceManager userServiceManager) : ControllerBase
{
    protected UserServiceManager UserServices => userServiceManager;

    protected void ApplyPrivateFileHeaders()
    {
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, no-store";
    }

    protected static List<ToolGroup> GetToolGroups(
        AppService appService,
        IReadOnlySet<string>? availableToolNames = null)
    {
        return [.. appService.AllTools
            .Where(tool => availableToolNames is null || availableToolNames.Contains(tool.Name))
            .GroupBy(tool => appService.CrewService.Tools.GetServerName(tool), StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => new ToolGroup
            {
                ServerName = group.Key,
                Tools = [.. group
                    .OrderBy(tool => appService.CrewService.Tools.GetOriginalName(tool), StringComparer.OrdinalIgnoreCase)
                    .Select(tool => new ToolDefinition
                    {
                        QualifiedName = tool.Name,
                        OriginalName = appService.CrewService.Tools.GetOriginalName(tool),
                        Description = tool.Description,
                        DefaultApprovalMode = appService.CrewService.Tools.GetDefaultApprovalMode(tool.Name),
                        NetworkScope = appService.CrewService.Tools.GetNetworkScope(tool.Name)
                    })]
            })];
    }

    protected string GetUserId()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new InvalidOperationException("User must be authenticated.");
        }

        return userId;
    }

    protected async Task<UserServiceScope> GetUserScopeAsync(CancellationToken ct = default)
    {
        return await GetUserScopeAsync(GetUserId(), ct);
    }

    protected async Task<UserServiceScope> GetUserScopeAsync(string userId, CancellationToken ct = default)
    {
        return await userServiceManager.GetOrCreateScopeAsync(userId, ct);
    }
}
