using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Oscova.Agents.Conversations;
using Oscova.Agents.Core.ApiContracts.Agents;
using Oscova.Agents.Workspace;
using Oscova.Agents.Core.Conversation;
using Oscova.Agents.Host.Artifacts;
using Oscova.Agents.Host.Server.Services;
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

    // A Markdown reference inherits the producing agent's ordinary folders, never a file-only grant.
    protected static Task<IReadOnlyList<AllowedDirectory>> WorkspaceDirectoriesAsync(
        UserServiceScope scope, ChatThread thread, string? source, CancellationToken ct)
    {
        string? producer = null;
        if (source is not null)
        {
            var artifact = ThreadArtifactProjector.Project(thread.DisplayMessages, thread.ProjectId is not null)
                .Artifacts.FirstOrDefault(item => item.Id == source);
            if (artifact is null || !ArtifactFilePresentation.IsMarkdown(artifact.FileName) ||
                ThreadArtifactProjector.IsArtifactOnly(artifact.CanonicalPath ?? artifact.AgentPath))
            { throw new KeyNotFoundException(); }

            producer = artifact.AgentId;
        }

        return scope.ProjectAccess.ResolveThreadDirectoriesAsync(thread, scope.CrewService, scope.AgentDefinitionStore, producer, ct);
    }

    // Files and embedded media share authorization. Only registered media may omit the attachment header.
    protected async Task<IActionResult> WorkspaceDownloadAsync(ArtifactFileAccessService files, WorkspaceFileTarget target,
        bool inline, CancellationToken ct)
    {
        var name = Path.GetFileName(target.Path);
        if (inline && !ArtifactFilePresentation.IsMedia(name)) { return StatusCode(StatusCodes.Status415UnsupportedMediaType); }

        ApplyPrivateFileHeaders();
        var stream = await files.OpenReadAsync(GetUserId(), target, ct).ConfigureAwait(false);
        return inline
            ? File(stream, ArtifactFilePresentation.GetInlineContentType(name), enableRangeProcessing: true)
            : File(stream, "application/octet-stream", name, enableRangeProcessing: true);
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
