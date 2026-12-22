namespace Oscova.Agents.Core.ApiContracts.Chat;

/// <summary>Carries composer text whose first line is a /permissions or /resume command.</summary>
public sealed record RunChatCommandRequest(string Text);

/// <summary>Returns the command's reply and, after a successful selection, the chat it applies to.</summary>
public sealed record ChatCommandResult(string Message, string? ThreadId = null);
