using Oscova.Agents.Conversations;

namespace Oscova.Agents.Core.ApiContracts.Chat;

/// <summary>Returns one archive page and the project choices available across the owner's archive.</summary>
public sealed record ArchivedChatPage(IReadOnlyList<ChatThread> Threads, IReadOnlyList<string> ProjectIds, bool HasMore, int AutoArchiveDays = 0);

/// <summary>Selects archive membership explicitly so retrying a request is safe.</summary>
public sealed record SetChatArchiveRequest
{
    public required bool Archived { get; init; }
}
