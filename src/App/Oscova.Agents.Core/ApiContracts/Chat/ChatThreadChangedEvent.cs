namespace Oscova.Agents.Core.ApiContracts.Chat;

public sealed record ChatThreadChangedEvent(DateTimeOffset TimestampUtc, string? ThreadId = null, IReadOnlyList<string>? ArchivedThreadIds = null);
