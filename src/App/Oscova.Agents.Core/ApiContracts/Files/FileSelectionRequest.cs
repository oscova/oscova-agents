namespace Oscova.Agents.Core.ApiContracts.Files;

/// <summary>Selected Explorer paths and the folder chosen for a same-root transfer.</summary>
public sealed record FileSelectionRequest(IReadOnlyList<string> Paths, string? Destination = null, bool Replace = false);
