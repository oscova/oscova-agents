using Microsoft.Extensions.AI;
using Oscova.Agents.Conversations;
using Oscova.Agents.Infrastructure.AgentPlugins;
using Oscova.Agents.Utils;
using Oscova.Agents.Toolsets;
using Oscova.Agents.Workspace;
using System.ComponentModel;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Oscova.Agents.Core.ApiContracts.Skills;
using Oscova.Agents.Core.Conversation;
using Oscova.Agents.Core.Skills;
using Oscova.Agents.Definitions;
using Oscova.Agents.Harness;
using Oscova.Agents.Policies;
using Oscova.Agents.Runtime;
using Oscova.Agents.Skills;

namespace Oscova.Agents.Infrastructure.Toolsets;

/// <summary>
/// Lets an approved agent create, update or import skills for future runs.
/// </summary>
public sealed class SkillAuthoringToolset(
    string userId,
    ISkillImportService skillImportService,
    IAgentDefinitionRepository agentDefinitions,
    IAgentCacheInvalidator cacheInvalidator,
    RunContextAccessor runContext,
    IWorkspaceFileAccess files,
    ILogger<SkillAuthoringToolset> logger) : IAgentToolset
{
    internal static readonly string ImportToolName = ToolNaming.BuildToolsetQualifiedName<SkillAuthoringToolset>(nameof(ImportAsync));

    // Resolve the approved identity from the granted folder, independently of the installer layout.
    private (string Root, string Name) ReadSource(string path)
    {
        try
        {
            var root = PathHelper.ResolveAuthorizedHostPath(path, runContext.Current!.AllowedDirectories, WorkspacePathAccess.Read);
            if (AgentPluginProfile.HasManifest(root, files)) { throw Failed("path contains a plugin. Choose one standalone skill folder."); }

            using var manifest = files.OpenRead(Path.Combine(root, "SKILL.md"));
            using var reader = new StreamReader(manifest);
            // Use the discovery rules before showing the identity on the approval card.
            if (!SkillFrontmatter.TryRead(reader.ReadToEnd(), out var fields))
            {
                throw Failed("Start SKILL.md with YAML frontmatter between --- lines.");
            }

            if (!fields.TryGetValue("name", out var name) || !SkillDiscoverer.IsValidName(name))
            {
                throw Failed("Use 1–64 lowercase letters or numbers in name, with single hyphens between words.");
            }

            if (!fields.TryGetValue("description", out var description) || !SkillDiscoverer.IsValidDescription(description))
            {
                throw Failed("Set description to 1–1024 nonblank characters in SKILL.md.");
            }

            return (root, name);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            // Exception messages can include the source path or manifest content.
            logger.LogWarning("Skill manifest rejected. {ExceptionType}: {ExceptionStackTrace}", ex.GetType().Name, ex.StackTrace);
            throw Failed("path must be a granted folder with a readable SKILL.md containing a skill name.");
        }
    }

    /// <summary>Shows only the requested source, verified name and replacement intent alongside the calling agent.</summary>
    public ToolApprovalReview? DescribeImport(FunctionCallContent call)
    {
        if (call.Name != ImportToolName) { return null; }

        var path = ToolApprovalRequestBuilder.TryGetString(call.Arguments, "path") ?? "";
        var replace = bool.TryParse(ToolApprovalRequestBuilder.TryGetString(call.Arguments, "replace"), out var value) && value;
        var (_, name) = ReadSource(path);
        runContext.Current!.ReviewPackage(call.CallId, name);
        return new ToolApprovalReview
        {
            Kind = "package",
            Operation = replace ? "replace" : "import",
            SkillName = name,
            SourcePath = path,
            Description = replace ? $"Replace skill {name} from {path}?" : $"Import skill {name} from {path} without replacement?"
        };
    }

    /// <summary>Copies one complete skill from the run's granted directories and selects it for future turns.</summary>
    [DisplayName("import")]
    [AgentTool]
    [Description("Install an external skill from a folder for future use and assign it to you.\nRequires custom skill management.\nRoot SKILL.md needs YAML frontmatter between --- lines.\nname: 1–64 lowercase letters or numbers with single hyphens between words.\ndescription: 1–1024 characters, not blank.\nExclude plugin manifests, links and metadata.oscova-* keys.\nMaximum 10 MiB zipped and 30 MiB expanded.\nAvailable next turn.")]
    [ToolPolicy(ApprovalMode = ToolApprovalMode.RequireApproval)]
    public async Task<string> ImportAsync(
        // Hold the shared folder permission through the copy, including after a manual approval.
        [WorkspacePath(Access = WorkspacePathAccess.Read)]
        [Description("Path to one standalone skill folder in a granted directory.")] string path,
        [Description("Set true only to replace an assigned editable skill with the same name. Defaults to false.")] bool replace = false,
        CancellationToken cancellationToken = default)
    {
        if (runContext.Current?.CurrentAgentId is not { } id) { throw Failed("An active agent is required."); }

        var (root, name) = ReadSource(path);
        runContext.Current.VerifyPackage(name);

        if (replace)
        {
            var agent = await agentDefinitions.GetAgentAsync(userId, id, cancellationToken).ConfigureAwait(false);
            if (agent?.AllowedSkillNames.Contains(name, SkillDiscoverer.NameComparer) != true ||
                runContext.Current.Packages?.Skills.Any(skill => SkillDiscoverer.NameComparer.Equals(skill.Name, name)) != true)
            {
                throw Failed("replace requires an installed skill assigned to this agent with the same name.");
            }
        }

        // Wrapping in the reviewed name also rejects a manifest renamed during the copy.
        SkillImportResult result;
        try
        {
            var bytes = await SkillImportService.ExportDirectoryAsync(files, root, name, cancellationToken).ConfigureAwait(false);
            using var content = new MemoryStream(bytes);
            result = await skillImportService.ImportAsync(userId, name + ".zip", content, cancellationToken, replace ? name : null)
                .ConfigureAwait(false);
        }
        catch (SkillImportConflictException)
        {
            throw Failed("This skill is installed. Use replace=true only for an assigned editable skill.");
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Skill import rejected. {ExceptionType}: {ExceptionStackTrace}", ex.GetType().Name, ex.StackTrace);
            throw Failed(ex switch
            {
                ArgumentException { ParamName: "metadata" } => "Remove metadata.oscova-* keys from SKILL.md.",
                UnauthorizedAccessException => "Custom skill management is required. Operator-managed copies are read-only.",
                ArgumentException => "Check the package under path. Limit it to 10 MiB zipped and 30 MiB expanded.",
                InvalidOperationException => "Remove links from the skill folder before importing.",
                _ => "Check that path and its files are readable and the installation is writable."
            });
        }

        return await CompleteSafelyAsync(replace ? "replaced" : "imported", SkillImportResultMapper.ToImportedSkillResult(result),
            cancellationToken).ConfigureAwait(false);
    }

    [DisplayName("create")]
    [AgentTool]
    [Description("Create a markdown-only skill from a complete SKILL.md document and assign it to you.\nRequires user approval.\nThe skill becomes available on your next run.")]
    [ToolPolicy(ApprovalMode = ToolApprovalMode.RequireApproval)]
    public async Task<string> CreateSkillAsync(
        [Description("The complete SKILL.md markdown, including YAML frontmatter with name and description.")] string content,
        CancellationToken cancellationToken = default)
    {
        var authoring = CreateAuthoringContext();
        if (authoring is null)
        {
            throw Failed("No active agent context; cannot create a skill.");
        }

        ImportedSkillResult result;
        try
        {
            var frameworkResult = await skillImportService
                .ImportAgentAuthoredMarkdownAsync(userId, content, authoring, cancellationToken)
                .ConfigureAwait(false);
            result = SkillImportResultMapper.ToImportedSkillResult(frameworkResult);
        }
        catch (SkillImportConflictException)
        {
            throw Failed("A skill with that name already exists.");
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            logger.LogError(ex, "Agent-authored skill create input was rejected.");
            throw Failed("The skill content is invalid.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "Agent-authored skill create failed.");
            throw Failed("The skill could not be saved.");
        }
        catch (Exception ex) when (ex is not ToolFailureException and not OperationCanceledException)
        {
            logger.LogError(ex, "Agent-authored skill create failed unexpectedly.");
            throw;
        }

        return await CompleteSafelyAsync("created", result, cancellationToken).ConfigureAwait(false);
    }

    [DisplayName("update")]
    [AgentTool]
    [Description("Replace a previously agent-authored markdown-only skill with a complete SKILL.md document.\nRequires user approval.\nThe updated skill becomes available on your next run.")]
    [ToolPolicy(ApprovalMode = ToolApprovalMode.RequireApproval)]
    public async Task<string> UpdateSkillAsync(
        [Description("The exact skill name to update. Must match the SKILL.md frontmatter name.")] string skillName,
        [Description("The complete replacement SKILL.md markdown, including YAML frontmatter.")] string content,
        CancellationToken cancellationToken = default)
    {
        var authoring = CreateAuthoringContext();
        if (authoring is null)
        {
            throw Failed("No active agent context; cannot update a skill.");
        }

        ImportedSkillResult result;
        try
        {
            var frameworkResult = await skillImportService
                .ReplaceAgentAuthoredMarkdownAsync(userId, skillName, content, authoring, cancellationToken)
                .ConfigureAwait(false);
            result = SkillImportResultMapper.ToImportedSkillResult(frameworkResult);
        }
        catch (SkillAuthorshipException)
        {
            throw Failed("Only an agent-authored skill can be updated with skillauthoring__update.");
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or FileNotFoundException)
        {
            logger.LogError(ex, "Agent-authored skill update input was rejected for {SkillName}.", skillName);
            throw Failed("The skill update is invalid or the skill was not found.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "Agent-authored skill update failed for {SkillName}.", skillName);
            throw Failed("The skill could not be updated.");
        }
        catch (Exception ex) when (ex is not ToolFailureException and not OperationCanceledException)
        {
            logger.LogError(ex, "Agent-authored skill update failed unexpectedly for {SkillName}.", skillName);
            throw;
        }

        return await CompleteSafelyAsync("updated", result, cancellationToken).ConfigureAwait(false);
    }

    private async Task<string> CompleteSafelyAsync(
        string status,
        ImportedSkillResult result,
        CancellationToken cancellationToken)
    {
        try
        {
            return await CompleteAsync(status, result, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not ToolFailureException and not OperationCanceledException)
        {
            logger.LogError(ex, "Agent-authored skill was saved but assignment failed unexpectedly.");
            throw;
        }
    }

    private AgentAuthoredSkillContext? CreateAuthoringContext()
    {
        var context = runContext.Current;
        if (context is null || string.IsNullOrWhiteSpace(context.CurrentAgentId))
        {
            return null;
        }

        return new AgentAuthoredSkillContext(
            context.CurrentAgentId,
            string.IsNullOrWhiteSpace(context.CurrentAgentName) ? context.CurrentAgentId : context.CurrentAgentName,
            DateTimeOffset.UtcNow);
    }

    private async Task<string> CompleteAsync(
        string status,
        ImportedSkillResult result,
        CancellationToken cancellationToken)
    {
        var assignment = await SkillToolsetAssignment.AssignToCurrentAgentAsync(
            userId,
            result.Name,
            agentDefinitions,
            cacheInvalidator,
            runContext,
            logger,
            cancellationToken).ConfigureAwait(false);

        if (!assignment.Success)
        {
            throw new ToolFailureException(
                "The skill was saved but could not be assigned.",
                "Assign it to the agent in Settings.");
        }

        return JsonSerializer.Serialize(new
        {
            status,
            skillName = result.Name,
            description = result.Description,
            assignedToAgent = assignment.AgentName,
            available = "next_run",
            warnings = result.Warnings,
            message = "Saved and assigned. The skill is available the next time this agent starts a run."
        });
    }

    private static ToolFailureException Failed(string reason) => new(reason);
}
