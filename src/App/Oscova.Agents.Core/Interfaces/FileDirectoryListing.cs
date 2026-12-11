namespace Oscova.Agents.Core.Interfaces;

public sealed record FileDirectoryListing(IReadOnlyList<FileSystemEntry> Entries, bool CanCreateFolder, bool CanReceiveFiles);
