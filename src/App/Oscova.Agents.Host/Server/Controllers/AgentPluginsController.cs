using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Oscova.Agents.Core.AgentPlugins;
using Oscova.Agents.Core.ApiContracts.AgentPlugins;
using Oscova.Agents.Core.ApiContracts.Common;
using Oscova.Agents.Host.Server.Security;
using Oscova.Agents.Infrastructure.Users;
using Oscova.Agents.Skills;

namespace Oscova.Agents.Host.Server.Controllers;

/// <summary>Installs and manages the signed-in user's agent plugins. Settings and the CLI call the same routes.</summary>
[ApiController]
[Authorize]
[Route("api/agent-plugins")]
[IgnoreAntiforgeryToken]
[GovernedConfigurationException]
public sealed class AgentPluginsController(UserServiceManager userServiceManager, IAgentPluginService plugins)
    : UserScopeControllerBase(userServiceManager)
{
    private const long MaxLocalPackageRequestBytes = SkillImportLimits.MaxUploadSizeBytes + (8 * 1024L);

    /// <summary>Applies the operator's publication only after any affected work is confirmed.</summary>
    [HttpPut("{id}/shared")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Share(string id, [FromQuery] bool enabled, [FromQuery] bool confirmed, CancellationToken ct)
    {
        await plugins.ShareAsync(GetUserId(), id, enabled, confirmed, ct);
        return NoContent();
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AgentPluginSummary>>> List(CancellationToken ct) =>
        Ok(await plugins.ListAsync(GetUserId(), ct));

    [HttpGet("{id}")]
    public async Task<ActionResult<AgentPluginSummary>> Inspect(string id, CancellationToken ct) =>
        Ok(await plugins.InspectAsync(GetUserId(), id, ct));

    [HttpPost("install")]
    public async Task<ActionResult<AgentPluginSummary>> Install([FromBody] InstallAgentPluginRequest request, CancellationToken ct) =>
        await ChangedAsync(plugins.InstallAsync(GetUserId(), request, ct), ct);

    [HttpPost("install-local")]
    [RequestSizeLimit(MaxLocalPackageRequestBytes)]
    public async Task<ActionResult<AgentPluginSummary>> InstallLocal([FromForm] LocalInstallRequest request, CancellationToken ct)
    {
        if (request.File is null || request.File.Length == 0) { return BadRequest(new ErrorResult { Message = "file: attach the plugin folder as a ZIP." }); }

        await using var archive = request.File.OpenReadStream();
        return await ChangedAsync(plugins.InstallLocalAsync(GetUserId(), archive, request.ProjectId, request.AcceptHooks, ct), ct);
    }

    /// <summary>Rebuilds cached agents after the user's selection has been saved.</summary>
    [HttpPut("selection")]
    public async Task<IActionResult> SelectPlugins([FromBody] AgentPluginSelection selection, CancellationToken ct)
    {
        await plugins.SelectAsync(GetUserId(), selection, ct);
        await InvalidateAgentsAsync(ct);
        return NoContent();
    }

    [HttpPost("{id}/update")]
    public async Task<ActionResult<AgentPluginUpdateResult>> Update(string id, [FromQuery] bool apply, CancellationToken ct) =>
        await ChangedAsync(plugins.UpdateAsync(GetUserId(), id, apply, ct), ct);

    [HttpPut("{id}/enabled")]
    public async Task<ActionResult<AgentPluginSummary>> SetEnabled(string id, [FromQuery] bool enabled, CancellationToken ct) =>
        await ChangedAsync(plugins.SetEnabledAsync(GetUserId(), id, enabled, ct), ct);

    [HttpPut("{id}/components")]
    public async Task<ActionResult<AgentPluginSummary>> SetComponent(string id, [FromBody] SetAgentPluginComponentRequest request, CancellationToken ct) =>
        await ChangedAsync(plugins.SetComponentEnabledAsync(GetUserId(), id, request.Component, request.Enabled, ct), ct);

    [HttpDelete("{id}")]
    public async Task<IActionResult> Uninstall(string id, CancellationToken ct)
    {
        await plugins.UninstallAsync(GetUserId(), id, ct);
        await InvalidateAgentsAsync(ct);
        return NoContent();
    }

    [HttpGet("hooks/pending")]
    public async Task<ActionResult<IReadOnlyList<AgentPluginHookSummary>>> Pending([FromQuery] string agentId, [FromQuery] string? projectId, CancellationToken ct) =>
        Ok(await plugins.GetPendingHooksAsync(GetUserId(), agentId, projectId, ct));

    [HttpPost("hooks/approve")]
    public async Task<IActionResult> Approve([FromBody] ApproveAgentPluginHooksRequest request, CancellationToken ct)
    {
        // Only a person reviewing in the signed-in web session can grant hooks. An agent's CLI login never can.
        if (User.HasClaim(claim => claim.Type == BlazorAccessTokenAuthenticationHandler.CliTokenClaim))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new ErrorResult { Message = "Approve hooks from Review hooks in the signed-in web chat." });
        }

        await plugins.ApproveHooksAsync(GetUserId(), request.Keys, ct);
        return NoContent();
    }

    [HttpDelete("{id}/hooks")]
    public async Task<IActionResult> Revoke(string id, CancellationToken ct)
    {
        await plugins.RevokeHooksAsync(GetUserId(), id, ct);
        return NoContent();
    }

    // Skills join an agent when it is built, so a changed package rebuilds the user's cached agents.
    private async Task<ActionResult<T>> ChangedAsync<T>(Task<T> change, CancellationToken ct)
    {
        var result = await change;
        await InvalidateAgentsAsync(ct);
        return Ok(result);
    }

    private async Task InvalidateAgentsAsync(CancellationToken ct) => (await GetUserScopeAsync(ct)).AppService.InvalidateAllCachedAgents();

    /// <summary>Carries a plugin folder ZIP and its install scope.</summary>
    public sealed class LocalInstallRequest
    {
        public IFormFile? File { get; set; }
        public string? ProjectId { get; set; }
        public bool AcceptHooks { get; set; }
    }
}
