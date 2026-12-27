using Oscova.Agents.Core.Cli;
using Oscova.Agents.Infrastructure.Utils;
using Oscova.Agents.Infrastructure.Updates;

namespace Oscova.Agents.App.Cli;

public sealed class CliPaths
{
    public CliPaths() : this(null)
    {
    }

    public CliPaths(string? rootDirectory)
    {
        RootDirectory = string.IsNullOrWhiteSpace(rootDirectory)
            ? Path.Combine(ResolveUserProfileDirectory(), ".oscova")
            : rootDirectory;
    }

    public string RootDirectory { get; }

    /// <summary>Gets the persistent environment directory for a CLI-managed host.</summary>
    public string AppDataDirectory => Path.Combine(RootDirectory, "app_data");

    public string AuthFilePath => Path.Combine(RootDirectory, "auth.json");
    public string ConfigFilePath => Path.Combine(RootDirectory, "cli-config.yaml");
    public string RuntimeFilePath => Path.Combine(RootDirectory, "runtime.json");
    public string UpdatesDirectory => Path.Combine(RootDirectory, "updates");
    /// <summary>Gets the prompt history file that earlier releases kept in plaintext.</summary>
    public string HistoryFilePath => Path.Combine(RootDirectory, "history");
    public string AvatarDirectory => Path.Combine(RootDirectory, "avatar");
    public string AvatarEngineDirectory => Path.Combine(AvatarDirectory, "engine");
    public string AvatarRuntimeFilePath => Path.Combine(AvatarDirectory, "runtime.json");
    public string AvatarMcpRuntimeFilePath => Path.Combine(AvatarDirectory, "mcp-runtime.json");
    public string AvatarOnboardingMarkerFilePath => Path.Combine(AvatarDirectory, "onboarding-complete");

    public void EnsureRootDirectory()
    {
        CliFileSecurity.EnsurePrivateDirectory(RootDirectory);
    }

    /// <summary>Deletes the plaintext prompt history earlier releases kept; recall now lives only in memory.</summary>
    public void DeletePromptHistory()
    {
        if (File.Exists(HistoryFilePath))
        {
            File.Delete(HistoryFilePath);
        }
    }

    /// <summary>Selects and publishes the environment directory used by every CLI surface.</summary>
    internal void SelectAppDataDirectory()
    {
        var configuredPath = Environment.GetEnvironmentVariable(PathUtil.AppDataDirectoryEnvironmentVariable);
        var selectedPath = string.IsNullOrWhiteSpace(configuredPath) ? AppDataDirectory : configuredPath;
        Environment.SetEnvironmentVariable(
            PathUtil.AppDataDirectoryEnvironmentVariable,
            Path.GetFullPath(selectedPath));
        Environment.SetEnvironmentVariable(
            ApplicationUpdateFiles.UpdateRootEnvironmentVariable,
            Path.GetFullPath(UpdatesDirectory));
    }

    private static string ResolveUserProfileDirectory()
    {
        var home = Environment.GetEnvironmentVariable(OperatingSystem.IsWindows() ? "USERPROFILE" : "HOME");
        return string.IsNullOrWhiteSpace(home)
            ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            : home;
    }
}
