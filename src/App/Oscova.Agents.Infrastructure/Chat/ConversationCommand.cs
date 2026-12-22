using Oscova.Agents.Core.ApiContracts.Chat;

namespace Oscova.Agents.Infrastructure.Chat;

/// <summary>Reads a /permissions or /resume command from the first line of a user's message, for the composer and every text channel.</summary>
public sealed record ConversationCommand(string Name, string? Argument, string Request, string? Error)
{
    public const string Permissions = "/permissions";
    public const string Resume = "/resume";

    /// <summary>The mode words accepted in every language, with the preset each selects and its English label.</summary>
    public static readonly IReadOnlyList<(string Word, ChatPermissionPreset Preset, string Label)> Modes =
    [
        ("default", ChatPermissionPreset.UseAgentPolicy, "Use agent policy"),
        ("auto", ChatPermissionPreset.AutoApprove, "Auto-approve"),
        ("reject", ChatPermissionPreset.AutoReject, "Auto-reject"),
        ("full", ChatPermissionPreset.FullAccess, "Full access")
    ];

    /// <summary>The preset a valid /permissions argument selects, or null for every other command.</summary>
    public ChatPermissionPreset? Preset => Name == Permissions && Error is null ? FindMode(Argument) : null;

    /// <summary>Returns null for text that is not one of the two commands, so it stays ordinary content.</summary>
    public static ConversationCommand? TryParse(string text)
    {
        // Only the first non-empty line can be a command. Everything below it is the request.
        var body = text.TrimStart();
        var lineEnd = body.IndexOfAny(['\r', '\n']);
        var parts = (lineEnd < 0 ? body : body[..lineEnd]).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var name = parts.Length == 0 ? string.Empty : parts[0].ToLowerInvariant();
        if (name is not (Permissions or Resume)) { return null; }

        var argument = parts.Length > 1 ? parts[1] : null;
        var request = lineEnd < 0 ? string.Empty : body[lineEnd..].Trim();

        // The whole line must match. A valid first word followed by more text is never accepted.
        var valid = parts.Length <= 2 && (argument is not null || request.Length == 0) &&
            (name == Resume || argument is null || FindMode(argument) is not null);
        if (valid) { return new(name, argument, request, null); }

        var usage = name == Resume ? "Send /resume to list recent chats, or /resume and a chat ID to open one."
            : FindMode(argument) is null ? "Send /permissions default, /permissions auto, /permissions reject or /permissions full."
            : $"Send /permissions {argument!.ToLowerInvariant()} with nothing after it.";
        return new(name, argument, request, request.Length == 0 ? usage : usage + " Nothing changed and your request was not sent.");
    }

    private static ChatPermissionPreset? FindMode(string? word)
    {
        foreach (var mode in Modes)
        {
            if (string.Equals(mode.Word, word, StringComparison.OrdinalIgnoreCase)) { return mode.Preset; }
        }

        return null;
    }
}
