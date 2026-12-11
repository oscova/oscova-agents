namespace Oscova.Agents.Hooks;

/// <summary>
/// Context a reviewed hook handler returned, attributed to its package so later requests can check it is still eligible.
/// </summary>
/// <param name="PackageId">Installed package identity, such as <c>name@marketplace</c>.</param>
/// <param name="Origin">Canonical source the package was installed from.</param>
/// <param name="HandlerId">Stable handler identity within the package.</param>
/// <param name="Revision">Package revision digest that produced the text.</param>
/// <param name="Event">Event that produced the text.</param>
/// <param name="Text">Context text added below host policy.</param>
public sealed record HookContextEntry(string PackageId, string Origin, string HandlerId, string Revision, HookEventKind Event, string Text);
