using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Oscova.Agents.Core.Users;
using Oscova.Agents.Infrastructure.Utils;

namespace Oscova.Agents.Host.Server.Controllers;

/// <summary>Serves screenshots bundled with the current release.</summary>
[ApiController]
[Authorize]
[Route("api/whats-new")]
public sealed class WhatsNewController : ControllerBase
{
    /// <summary>Returns the packaged WebP requested by the release notes.</summary>
    [HttpGet("{name}")]
    public IActionResult GetImage(string name)
    {
        // Only a bare release screenshot name can select a file in the help folder.
        if (!name.StartsWith("whats-new-", StringComparison.Ordinal) || !name.EndsWith(".webp", StringComparison.Ordinal) ||
            name.Contains('/') || name.Contains('\\'))
        {
            return NotFound();
        }

        var path = Path.Combine(PathUtil.HelpDocsPath, name);
        return System.IO.File.Exists(path) ? PhysicalFile(path, ImageContent.WebPContentType) : NotFound();
    }
}
