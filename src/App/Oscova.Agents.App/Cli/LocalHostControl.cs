using System.ComponentModel;
using System.Diagnostics;
using System.Net.Http.Json;
using Oscova.Agents.Core.ApiContracts.HostControl;
using Oscova.Agents.Core.Cli;
using Oscova.Agents.Host.Hosting;
using Oscova.Agents.Infrastructure.Utils;
using Oscova.Agents.Utils;

namespace Oscova.Agents.App.Cli;

/// <summary>
/// Controls the live same-machine host by runtime token instead of user login.
/// </summary>
public sealed class LocalHostControl(
    CliConfigStore configStore,
    CliAuthFileStore authStore,
    HostApiClient apiClient,
    StartCollisionChecker collisionChecker,
    AvatarMcpManager avatarMcpManager)
{
    /// <summary>
    /// Returns the live local host descriptor when the effective command target is same-machine.
    /// </summary>
    public async Task<RuntimeDescriptor?> TryResolveLocalAsync(OscovaCommandSettings settings, CancellationToken ct, bool allowUnresponsive = false)
    {
        // Local control must honor the same saved-login target as bearer commands.
        var config = configStore.Read();
        var explicitHost = CliHostResolver.GetSelectedHost(settings, config, null);
        var selectedHost = explicitHost ?? (await authStore.ReadAsync(ct).ConfigureAwait(false))?.CurrentHost;
        var normalizedHost = string.IsNullOrWhiteSpace(selectedHost) ? null : CliHostResolver.NormalizeHostUrl(selectedHost);
        if (normalizedHost is not null && !CliHostUrlSelector.IsLoopback(normalizedHost))
        {
            return null;
        }

        var descriptor = allowUnresponsive ? ReadRecordedHost() :
            await collisionChecker.FindRunningHostAsync(ct).ConfigureAwait(false);
        if (descriptor is null || string.IsNullOrWhiteSpace(descriptor.ControlToken))
        {
            return null;
        }

        // Explicit ports may be port-forwards; an old loopback login must not pin local lifecycle control.
        if (explicitHost is not null && !CliHostUrlSelector.PortMatchesAny(
            await CliHostResolver.SelectHostAsync(settings, config, null, collisionChecker, ct).ConfigureAwait(false), descriptor.Urls))
        {
            return null;
        }

        return descriptor;
    }

    /// <summary>The state shown while <see cref="IsBusy"/> is true.</summary>
    internal const string BusyState = "starting, stopping or updating";

    /// <summary>Returns whether Oscova is starting, stopping or updating on this computer right now.</summary>
    internal static bool IsBusy()
    {
        using var free = LocalLifecycleLease.TryAcquire(Path.GetDirectoryName(RuntimeDescriptorWriter.RuntimePath)!);
        return free is null;
    }

    /// <summary>Returns the record of the Host whose process runs on this computer, even while it does not answer.</summary>
    internal static RuntimeDescriptor? ReadRecordedHost()
    {
        var descriptor = RuntimeDescriptorWriter.ReadOrNull();
        try
        {
            using var process = descriptor is null ? null : FindRecordedHost(descriptor);
            return process is null ? null : descriptor;
        }
        // An Oscova started as administrator runs, while Windows refuses its handle to an ordinary window.
        catch (Win32Exception) { return descriptor; }
    }

    /// <summary>Returns the process that wrote a Host record, or null when that Host has ended.</summary>
    internal static Process? FindRecordedHost(RuntimeDescriptor descriptor) =>
        ProcessIdentity.FindRecorded(descriptor.Pid, process => descriptor.ProcessStartIdentifier == 0
            // Earlier Hosts recorded no start marker, so only a process that started after the record is ruled out.
            ? process.StartTime.ToUniversalTime() <= descriptor.StartedAtUtc.UtcDateTime.AddSeconds(5)
            : ProcessIdentity.GetStartIdentifier(process) == descriptor.ProcessStartIdentifier);

    /// <summary>
    /// Requests local shutdown, falling back to process-tree termination if HTTP control is unavailable.
    /// </summary>
    public async Task StopAsync(RuntimeDescriptor descriptor, CancellationToken ct)
    {
        using var process = FindRecordedHost(descriptor);
        if (process is null) { return; }

        if (!await TryPostAsync(descriptor, "api/host/shutdown", ct).ConfigureAwait(false))
        {
            if (process.HasExited) { return; }

            var current = RuntimeDescriptorWriter.ReadOrNull();
            // Earlier Hosts can authenticate HTTP shutdown but cannot prove identity for force termination.
            if (descriptor.ProcessStartIdentifier == 0 || current?.Pid != descriptor.Pid ||
                current.ProcessStartIdentifier != descriptor.ProcessStartIdentifier || current.StartedAtUtc != descriptor.StartedAtUtc ||
                string.IsNullOrWhiteSpace(descriptor.ControlToken) || current.ControlToken != descriptor.ControlToken ||
                string.IsNullOrWhiteSpace(descriptor.ExecutablePath) ||
                !PathHelper.ArePathsEqual(process.MainModule?.FileName ?? string.Empty, descriptor.ExecutablePath))
            {
                throw new CliExitException(1, "The local Host could not be verified for shutdown. Check 'oscova status'.");
            }

            if (!process.HasExited) { process.Kill(entireProcessTree: true); }
        }

        try
        {
            await process.WaitForExitAsync(ct).WaitAsync(TimeSpan.FromSeconds(60), ct).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            throw new CliExitException(1, "Oscova Host is still running after 60 seconds. No shutdown was confirmed.");
        }
    }

    /// <summary>Stops the owned MCP and Host and reports whether either process needed stopping.</summary>
    public async Task<bool> StopLocalServicesAsync(RuntimeDescriptor? descriptor, CancellationToken ct)
    {
        var mcpStopped = await avatarMcpManager.StopAsync(ct).ConfigureAwait(false);
        if (descriptor is not null)
        {
            await StopAsync(descriptor, ct).ConfigureAwait(false);
        }

        return descriptor is not null || mcpStopped;
    }

    /// <summary>
    /// Requests local restart through the running host so it can relaunch itself.
    /// </summary>
    public async Task RestartAsync(RuntimeDescriptor descriptor, CancellationToken ct)
    {
        if (!await TryPostAsync(descriptor, "api/host/restart", ct).ConfigureAwait(false))
        {
            throw new CliExitException(1, "The local host did not accept the restart request.");
        }
    }

    /// <summary>
    /// Reads local host status with the runtime control token.
    /// </summary>
    public async Task<HostStatusResponse> StatusAsync(RuntimeDescriptor descriptor, CancellationToken ct)
    {
        var url = CliHostUrlSelector.SelectLocalHost(descriptor.Urls);
        using var client = apiClient.CreateLocalControl(url, descriptor.ControlToken);
        try
        {
            using var response = await client.GetAsync("api/host/status", ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<HostStatusResponse>(CliJson.Options, ct)
                .ConfigureAwait(false) ?? throw new CliExitException(1, "The host returned an empty status response.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw StartCollisionChecker.NoAnswer(url);
        }
    }

    /// <summary>
    /// Selects the loopback URL that should be shown and called by local CLI control.
    /// </summary>
    public static string SelectLocalHost(RuntimeDescriptor descriptor) => CliHostUrlSelector.SelectLocalHost(descriptor.Urls);

    private async Task<bool> TryPostAsync(RuntimeDescriptor descriptor, string path, CancellationToken ct)
    {
        try
        {
            var url = CliHostUrlSelector.SelectLocalHost(descriptor.Urls);
            using var client = apiClient.CreateLocalControl(url, descriptor.ControlToken);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            using var response = await client.PostAsync(path, null, timeout.Token).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return false;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }
}
