using System;
using System.Text.Json.Serialization;

namespace Oscova.Agents.Conversations;

/// <summary>Represents one bounded row in the chat session index.</summary>
internal sealed class ChatSessionIndexEntry
{
    [JsonPropertyName("v")]
    public int Version { get; set; } = 1;

    public string SessionId { get; set; } = string.Empty;

    public string Channel { get; set; } = ChatChannels.Web;

    public string Title { get; set; } = string.Empty;

    public ChatBranchOrigin? BranchOrigin { get; set; }

    public string? AgentId { get; set; }

    public string? ProjectId { get; set; }

    public string? AgentName { get; set; }

    public string? ChannelId { get; set; }

    public string? ChannelThreadId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Gets or sets when the owner archived the conversation.</summary>
    public DateTimeOffset? ArchivedAt { get; set; }

    /// <summary>Whether the current archive was triggered by the owner's inactivity setting.</summary>
    public bool AutoArchived { get; set; }

    /// <summary>When the owner last restored this conversation to active history.</summary>
    public DateTimeOffset? LastRestoredAt { get; set; }

    public bool IsCurrent { get; set; }

    public bool IsUnread { get; set; }


    public int LastIndexedMessageCount { get; set; }

    public int LastSummarizedMessageCount { get; set; }
    public int LastSummarizedMessageOffset { get; set; }

    public int LastReflectedMessageCount { get; set; }
    public int LastReflectedMessageOffset { get; set; }
}
