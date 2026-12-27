namespace Oscova.Agents.Core.ApiContracts.Nodes;

/// <summary>Summarizes one plugin's readiness on every account's connected devices, for the operator.</summary>
public sealed record NodePluginStatus(string PluginId, IReadOnlyList<string> Ready,
    IReadOnlyList<string> Preparing, IReadOnlyList<string> Unavailable);
