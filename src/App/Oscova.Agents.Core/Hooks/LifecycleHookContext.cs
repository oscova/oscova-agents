using Oscova.Agents.Hooks;

namespace Oscova.Agents.Core.Hooks;

/// <summary>
/// Carries a session lifecycle event: start (with its source), child start or compaction.
/// </summary>
public sealed record LifecycleHookContext
{
    public required HookEventKind Event { get; init; }
    public required string UserId { get; init; }
    public required string AgentId { get; init; }
    public required string ChatThreadId { get; init; }
    /// <summary><c>startup</c>, <c>resume</c> or <c>compact</c> for session starts, and <c>manual</c> or <c>auto</c> for compaction.</summary>
    public string? Source { get; init; }
    public string? ChildAgentId { get; init; }
    public string? ChildAgentName { get; init; }
}
