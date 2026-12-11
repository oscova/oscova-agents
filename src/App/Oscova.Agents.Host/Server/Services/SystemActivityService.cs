using Microsoft.AspNetCore.Components.Authorization;
using Oscova.Agents.Core.Channels;
using Oscova.Agents.Core.Interfaces;
using Oscova.Agents.Host.Server.Chat;
using Oscova.Agents.Host.Server.Security;
using Oscova.Agents.Infrastructure.Skills;
using Oscova.Agents.Infrastructure.Users;
using Oscova.Agents.Tasks;

namespace Oscova.Agents.Host.Server.Services;

/// <summary>A host-wide count of work that a restart could interrupt.</summary>
public sealed record SystemActivitySnapshot(DateTimeOffset CheckedAt, int WebChats, int QueuedChatMessages,
    int ChannelMessages, int Tasks, int LibrariesIndexing, int ManagedDownloads, int BackgroundCommands)
{
    /// <summary>Whether any tracked work is active.</summary>
    public bool IsBusy => WebChats > 0 || QueuedChatMessages > 0 || ChannelMessages > 0 || Tasks > 0 ||
        LibrariesIndexing > 0 || ManagedDownloads > 0 || BackgroundCommands > 0;
}

/// <summary>Reads live activity for an authorized browser administrator.</summary>
public sealed class SystemActivityService(AuthenticationStateProvider authentication, BrowserViewerAccess viewer,
    ChatRunHost chats, IChannelManager channels, AgentTaskSchedulerService tasks, UserServiceManager users,
    IDownloadService downloads, BackgroundShellJobRegistry commands, TimeProvider clock)
{
    /// <summary>Checks the current viewer and samples each runtime owner.</summary>
    public async Task<SystemActivitySnapshot> ReadAsync()
    {
        var principal = (await authentication.GetAuthenticationStateAsync().ConfigureAwait(false)).User;
        if (!principal.IsInRole("Admin")) { throw new UnauthorizedAccessException(); }

        await viewer.RequireAsync().ConfigureAwait(false);
        var (executions, queuedMessages) = chats.GetActivity();
        return new(clock.GetUtcNow(), executions, queuedMessages, channels.ActiveMessageCount, tasks.ActiveExecutionCount,
            users.IndexingLibraryCount, downloads.ActiveDownloads.Count(item => item.Status is DownloadStatus.Pending or DownloadStatus.Downloading),
            commands.RunningCount);
    }
}
