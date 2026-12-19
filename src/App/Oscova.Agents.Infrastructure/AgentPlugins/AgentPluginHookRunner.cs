using System.Text.Json;
using Microsoft.Extensions.Logging;
using Oscova.Agents.Core.AgentPlugins;
using Oscova.Agents.Core.Conversation;
using Oscova.Agents.Execution;
using Oscova.Agents.Hooks;
using Oscova.Agents.Infrastructure.Skills;
using Oscova.Agents.Toolsets;

namespace Oscova.Agents.Infrastructure.AgentPlugins;

/// <summary>Runs approved plugin hook handlers in order on the run's admitted execution device and maps their output through the vendor profile.</summary>
internal sealed class AgentPluginHookRunner(
    IAgentPluginService plugins,
    ShellExecutorFactory shells,
    RunContextAccessor runs,
    ILogger<AgentPluginHookRunner> logger)
{
    /// <summary>Runs matching handlers. A block from a blocking event stops at once. Otherwise context accumulates in order.</summary>
    public async Task<HookDispatchResult> RunAsync(AgentPluginHookEvent hookEvent, bool isBlocking, CancellationToken ct)
    {
        if (runs.Current is not { } run) { return HookDispatchResult.Allow(); }

        var handlers = await plugins.ResolveHandlersAsync(hookEvent.UserId, hookEvent.AgentId, run.ProjectId, hookEvent.Event, ct).ConfigureAwait(false);
        // A selection saved by this turn takes effect only after the next turn grants the revision.
        var matching = handlers.Where(handler => run.Packages?.Directories.Any(grant => grant.Value == handler.PackageRoot) == true &&
            AgentPluginProfile.Find(handler.Profile)!.Matches(handler.Handler, hookEvent)).ToArray();
        if (matching.Length == 0) { return HookDispatchResult.Allow(); }

        IExecutionSession session;

        try
        {
            session = await shells.GetSessionAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException)
        {
            // Node-bound projects and disabled shells never launch package hooks, and chat continues without them.
            logger.LogWarning("Agent plugin hooks for {Event} skipped: {Reason}", hookEvent.Event, ex.Message);
            return HookDispatchResult.Allow();
        }

        var projectDirectory = TryResolve(session, shells.GetExecutionTargetWorkspaceDirectory(run));
        var context = new List<HookContextEntry>();

        try
        {
            foreach (var runnable in matching)
            {
                // The handler's declared status text shows in the run's activity line while it runs.
                run.HookStatus?.Invoke(runnable.Handler.StatusMessage);
                var output = await RunHandlerAsync(session, runnable, hookEvent, projectDirectory, ct).ConfigureAwait(false);
                if (output is null) { continue; }

                if (output.Blocked && isBlocking)
                {
                    logger.LogInformation("Agent plugin {PluginId} hook {HandlerId} blocked {Event}.", runnable.Install.Id, runnable.Handler.Id, hookEvent.Event);
                    return HookDispatchResult.Deny(string.IsNullOrWhiteSpace(output.Reason) ? $"{runnable.Install.Name} blocked this action." : output.Reason, "plugin_denied");
                }

                if (!string.IsNullOrWhiteSpace(output.Context))
                {
                    context.Add(new(runnable.Install.Id, runnable.Install.Origin, runnable.Handler.Id, Path.GetFileName(runnable.PackageRoot),
                        hookEvent.Event, output.Context));
                }
            }
        }
        finally
        {
            run.HookStatus?.Invoke(null);
        }

        return new HookDispatchResult { Context = context };
    }

    private async Task<AgentPluginHookOutput?> RunHandlerAsync(IExecutionSession session, AgentPluginRunnableHandler runnable,
        AgentPluginHookEvent hookEvent, string? projectDirectory, CancellationToken ct)
    {
        var profile = AgentPluginProfile.Find(runnable.Profile)!;
        var root = TryResolve(session, runnable.PackageRoot)
            ?? throw new InvalidOperationException("The plugin package is not visible to the execution environment.");
        var data = session.ResolveScriptPath(runnable.DataDirectory);
        var environment = profile.BuildEnvironment(root, data, projectDirectory);
        var buffer = new BoundedOutputBuffer();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct, runnable.Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(runnable.Handler.TimeoutSeconds));
        var job = await session.StartBackgroundAsync(AgentPluginProfile.Expand(runnable.Handler.Command, environment), buffer,
            new ExecutionCommandInput(profile.BuildInput(hookEvent, projectDirectory), environment), limit.Token).ConfigureAwait(false);
        await using var owned = job.ConfigureAwait(false);

        try
        {
            await job.Completion.WaitAsync(limit.Token).ConfigureAwait(false);

            // Container jobs publish their final output on refresh.
            await job.RefreshAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Agent plugin {PluginId} hook {HandlerId} stopped: {Reason}.", runnable.Install.Id, runnable.Handler.Id,
                runnable.Cancellation.IsCancellationRequested ? "approval revoked" : "timed out");
            return null;
        }

        try
        {
            var output = profile.ParseOutput(hookEvent.Event, job.ExitCode ?? -1, buffer.ReadFrom(0, BoundedOutputBuffer.DefaultCapacityBytes).Text);
            logger.LogDebug("Agent plugin {PluginId} hook {HandlerId} completed {Event} with exit code {ExitCode}.",
                runnable.Install.Id, runnable.Handler.Id, hookEvent.Event, job.ExitCode);
            return output;
        }
        catch (JsonException)
        {
            logger.LogWarning("Agent plugin {PluginId} hook {HandlerId} returned output that is not valid JSON.", runnable.Install.Id, runnable.Handler.Id);
            return null;
        }
    }

    private static string? TryResolve(IExecutionSession session, string hostPath)
    {
        try { return session.ResolveScriptPath(hostPath); }
        catch (InvalidOperationException) { return null; }
    }
}
