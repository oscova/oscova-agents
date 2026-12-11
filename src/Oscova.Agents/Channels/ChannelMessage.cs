using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Oscova.Agents.Channels;

/// <summary>Carries vendor-neutral message data and reply operations, including an optional file reply with the <see cref="IChannelConnection.SendFileAsync"/> stream contract.</summary>
public sealed record ChannelMessage(
    string Text,
    string SenderId,
    string SenderDisplayName,
    string ConversationId,
    string? ThreadId,
    IReadOnlyList<ChannelAttachment> Attachments,
    Func<string, CancellationToken, Task> ReplyAsync,
    Func<IDisposable>? BeginTyping = null,
    bool IsBot = false,
    Func<string, Stream, CancellationToken, Task>? SendFileAsync = null);
