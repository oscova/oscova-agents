using System.Diagnostics.CodeAnalysis;

namespace Oscova.Agents.Core.Conversation;

/// <summary>
/// Provides ambient access to the current app-owned <see cref="RunContext"/> via AsyncLocal.
/// </summary>
[SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "<Pending>")]
public sealed class RunContextAccessor
{
    private static readonly AsyncLocal<RunContext?> _current = new();

    public RunContext? Current
    {
        get => _current.Value;
        set => _current.Value = value;
    }

    /// <summary>Attributes standalone provider dispatch to its consumer while preserving an existing run's origin.</summary>
    public RunContextScope SetUserRequestContext(string userId, string executionId) => SetContext(
        Current is { } current && current.UserId == userId ? current : new RunContext
        {
            UserId = userId,
            ExecutionId = executionId,
            ExecutionKind = RunExecutionKind.WebChat
        });

    /// <summary>
    /// Sets the ambient run context and returns its scope.
    /// The context stays set until the calling async method returns.
    /// </summary>
    public RunContextScope SetContext(RunContext context)
    {
        // Register at admission, including cached agents and calls resumed after approval.
        if (context.ConfigurationScope is { } configuration) { context.Packages?.TrackUse?.Invoke(configuration); }

        _current.Value = context;
        return new RunContextScope();
    }

    /// <summary>
    /// Marks the calls that belong to one run context. An async disposal cannot change its caller's context.
    /// </summary>
    public sealed class RunContextScope : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
