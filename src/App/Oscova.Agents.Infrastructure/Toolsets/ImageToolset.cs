using System.ComponentModel;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Oscova.Agents.Core.Conversation;
using Oscova.Agents.Core.Interfaces;
using Oscova.Agents.Harness;
using Oscova.Agents.Infrastructure.Chat;
using Oscova.Agents.Infrastructure.Users;
using Oscova.Agents.Policies;
using Oscova.Agents.Utils;
using Oscova.Agents.Workspace;

namespace Oscova.Agents.Infrastructure.Toolsets;

/// <summary>Creates pictures with the user's selected image provider and saves them as ordinary chat files.</summary>
[DisplayName("Image")]
public sealed partial class ImageToolset(UserServiceManager users, RunContextAccessor runs,
    IChatAttachmentService attachments, ILogger<ImageToolset> logger) : IAgentToolset
{
    public static readonly string QualifiedToolName = ToolNaming.BuildToolsetQualifiedName<ImageToolset>(nameof(GenerateAsync));

    private const int MaxPromptLength = 32000;

    /// <summary>Waits for one generated image and returns its agent-facing path.</summary>
    [DisplayName("generate")]
    [AgentTool]
    [ToolNetworkScope(NetworkScope.Egress)]
    [Description("""
        Generate one new image from a text description and save it as an image file.
        Returns file_path, the saved image's path.
        To show the image, write ![short description](path) in your reply, with the returned file_path value as path.
        Copy or move the file with other tools when the user wants it elsewhere.
        Prompt must contain 1-32000 characters.
        Requires the directly selected agent in browser chat.
        Requires an image provider selected in Image generation settings.
        Unavailable in user, agent or run local-only mode.
        """)]
    public async Task<string> GenerateAsync(
        [Description("Description of the image to create, 1-32000 characters.")] string prompt,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(prompt) || prompt.Length > MaxPromptLength)
        {
            throw new ToolFailureException("prompt must contain 1-32000 characters. Describe the image to create.");
        }

        var run = runs.Current;
        if (run is null || run.ExecutionKind != RunExecutionKind.WebChat ||
            run.Elicitation?.Channel != ElicitationChannel.WebUI || run.DelegationAgentIds.Count > 0)
        {
            throw new ToolFailureException("Image generation requires the directly selected agent in browser chat.");
        }

        if (run.AirGapped)
        {
            throw new ToolFailureException("Image generation is unavailable in local-only mode because the image provider is online.");
        }

        var scope = await users.GetOrCreateScopeAsync(run.UserId, cancellationToken).ConfigureAwait(false);
        // Read the saved choices once, so a save during this call cannot pair one provider with another's key.
        var settings = scope.ImageGenerationSettings;
        var (model, credentialKey, baseUrl) = (settings.EffectiveModel, settings.CredentialKey, settings.BaseUrl);
        if (settings.Provider is not { } providerType)
        {
            throw new ToolFailureException("No image provider is selected. Ask the user to choose one in Image generation settings.");
        }

        var thread = await scope.ChatThreadRepository.GetThreadAsync(run.UserId, run.ExecutionId, cancellationToken).ConfigureAwait(false)
            ?? throw new ToolFailureException("The current chat is unavailable.");
        var folder = attachments.ResolveGeneratedImageFolderPath(run.UserId, thread.Id, thread.IsIncognito);

        // The run's own grant authorizes the save, so the path cannot escape this thread's folder.
        var probe = PathHelper.ResolveAuthorizedHostPath(Path.Combine(folder, "image.png"), run.AllowedDirectories,
            WorkspacePathAccess.Write, out _, out _);
        var apiKey = credentialKey is null ? null
            : await scope.CredentialService.ResolveFieldAsync(credentialKey, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new ToolFailureException("The image provider has no API key. Ask the user to choose a saved API key in Image generation settings.");
        }

        (byte[] Bytes, string MediaType) image;
        try
        {
            image = await ImageGenerationClient.GenerateAsync(providerType, baseUrl, apiKey, model, prompt.Trim(), cancellationToken).ConfigureAwait(false);
        }
        // A provider timeout also surfaces as a cancellation, so only the run's own stop is passed through.
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Image generation failed for provider {ProviderType} model {ModelId}.", providerType, model);
            throw new ToolFailureException($"The image provider rejected the request: {ex.Message}");
        }

        var extension = image.MediaType switch
        {
            "image/jpeg" => ".jpg",
            "image/webp" => ".webp",
            _ => ".png"
        };
        var path = Path.Combine(Path.GetDirectoryName(probe)!, BuildFileName(prompt) + extension);
        new WorkspaceFileAccess(() => run.AllowedDirectories).Write(path, stream => stream.Write(image.Bytes));
        return JsonSerializer.Serialize(new { file_path = PathHelper.ResolveToAgentPath(path, run.AllowedDirectories) });
    }

    // A readable stem from the first words keeps downloads recognizable, and the suffix keeps names unique.
    private static string BuildFileName(string prompt)
    {
        var stem = string.Join('-', Words().Matches(prompt.ToLowerInvariant()).Select(match => match.Value).Take(6));
        stem = stem.Length > 48 ? stem[..48].TrimEnd('-') : stem;
        return (stem.Length == 0 ? "image" : stem) + "-" + Guid.NewGuid().ToString("N")[..8];
    }

    [GeneratedRegex("[a-z0-9]+", RegexOptions.None, 1000)]
    private static partial Regex Words();
}
