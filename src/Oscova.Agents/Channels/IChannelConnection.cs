using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Oscova.Agents.Channels;

/// <summary>Owns one vendor connection using configuration and callbacks supplied by its host.</summary>
public interface IChannelConnection : IAsyncDisposable
{
    /// <summary>Starts the connection and reports readiness through the status callback.</summary>
    Task StartAsync(CancellationToken cancellationToken);
    /// <summary>Stops receiving and sending through this connection.</summary>
    Task StopAsync(CancellationToken cancellationToken);
    /// <summary>Sends a notification to the configured recipient or throws if delivery fails.</summary>
    Task SendNotificationAsync(string text, CancellationToken cancellationToken);
    /// <summary>Uploads one file to the configured recipient or throws with a safe message naming the correction.</summary>
    /// <param name="fileName">File name shown to the recipient.</param>
    /// <param name="content">Seekable stream of known length at its start. The host owns it until the call completes, and the plugin may dispose it.</param>
    /// <param name="cancellationToken">Cancels the upload.</param>
    Task SendFileAsync(string fileName, Stream content, CancellationToken cancellationToken);
}
