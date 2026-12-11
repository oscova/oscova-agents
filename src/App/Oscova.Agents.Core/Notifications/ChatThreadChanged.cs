namespace Oscova.Agents.Core.Notifications;

public sealed record ChatThreadChanged(string? ThreadId = null, IReadOnlyList<string>? ArchivedThreadIds = null);
