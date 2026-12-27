namespace Oscova.Agents.Host.Server.Chat;

/// <summary>Carries the localized budget notice to the viewer of a run that never started.</summary>
internal sealed class ModelBudgetReachedException(string notice) : Exception(notice);
