using Oscova.Agents.Core.Interfaces;
using Oscova.Agents.Plugins;
using Oscova.Agents.Utils;

namespace Oscova.Agents.Host.Services.UI;

/// <summary>Binds settings download cards to the host transfer service and their current access checks.</summary>
internal static class PluginModelDownloads
{
    public static PluginSpeechModelDownload ForPluginModel(this IDownloadService downloads, PluginSettingsContext context,
        string path, Func<bool> ready, Func<CancellationToken, Task> install)
    {
        path = Path.GetFullPath(path);
        if (!PathHelper.IsPathWithinDirectory(path, context.Plugin.ModelStorageDirectory))
        {
            throw new ArgumentException("The download path must be under the host model directory.", nameof(path));
        }

        return downloads.ForModel(null, () => context.RequireAccessAsync(CancellationToken.None), () =>
        {
            downloads.TryGet(path, out var progress);
            return Task.FromResult(new PluginSpeechDownloadStatus(ready(),
                progress?.Status is DownloadStatus.Pending or DownloadStatus.Downloading, progress?.Percent));
        }, () => install(CancellationToken.None), () =>
        {
            downloads.TryCancel(path);
            return Task.CompletedTask;
        });
    }

    public static PluginSpeechModelDownload ForModel(this IDownloadService downloads, string? title, Func<Task> require,
        Func<Task<PluginSpeechDownloadStatus>> read, Func<Task> start, Func<Task> cancel)
    {
        // Panels can outlive a provider selection or an unlocked vault. Recheck access on each operation.
        return new(title, async () => { await require(); return await read(); },
            async () => { await require(); await start(); }, async () => { await require(); await cancel(); }, callback =>
            {
                EventHandler handler = (_, _) => callback();
                downloads.DownloadsChanged += handler;
                return new Subscription(() => downloads.DownloadsChanged -= handler);
            });
    }

    private sealed class Subscription(Action unsubscribe) : IDisposable
    {
        public void Dispose() => unsubscribe();
    }
}
