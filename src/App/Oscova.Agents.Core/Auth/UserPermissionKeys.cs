using Oscova.Agents.Utils;
using Oscova.Agents.Workspace;

namespace Oscova.Agents.Core.Auth;

/// <summary>Names the operator grants accepted by account settings and execution boundaries.</summary>
public static class UserPermissionKeys
{
    public const string Projects = "projects";
    public const string WorkspaceShell = "workspace.shell";
    public const string ProjectShell = "project.shell";
    public const string InstallApprovedSkills = "skills.install-approved";
    public const string ManageCustomSkills = "skills.manage-custom";
    public const string ManagePersonalMcp = "mcp.manage-personal";
    public const string ManagePersonalModelProviders = "models.manage-personal";
    public const string SharedFolder = "shared-folder";

    /// <summary>Gets the supported claims, which are all granted to the operator.</summary>
    public static IReadOnlyList<string> All { get; } =
        [Projects, WorkspaceShell, ProjectShell, InstallApprovedSkills, ManageCustomSkills, ManagePersonalMcp, ManagePersonalModelProviders, SharedFolder];

    /// <summary>Gets the grants required by the selected shell execution surface.</summary>
    public static IReadOnlyList<string> ForShell(bool project) => project
        ? [Projects, ProjectShell]
        : [WorkspaceShell];

    // Plugin state remains writable independently of permission to edit installed code.
    internal static bool CanEditPackage(AllowedDirectory directory) =>
        directory.AccessMode == WorkspaceAccessMode.ReadWrite && PathHelper.IsPackagePath(directory.AgentPath) &&
        !directory.AgentPath!.StartsWith("/plugin-data/", StringComparison.Ordinal);

    /// <summary>Holds every revocable permission exposed by the shell's mounts for the command lifetime.</summary>
    public static IReadOnlyList<string> ForShell(bool project, IEnumerable<AllowedDirectory> directories)
    {
        var keys = ForShell(project).ToList();

        if (directories.Any(directory => directory.AgentPath == PathHelper.SharedAgentPath)) { keys.Add(SharedFolder); }

        if (directories.Any(CanEditPackage)) { keys.Add(ManageCustomSkills); }

        return keys;
    }
}
