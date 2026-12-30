using Oscova.Agents.Llm;

namespace Oscova.Agents.Core.Llm;

/// <summary>Looks up public details of a provider's models, for providers whose own model list leaves them out.</summary>
public interface IModelDetailsCatalog
{
    /// <summary>Gets the known models of one catalog group by exact model ID. An unreachable catalog knows none.</summary>
    Task<IReadOnlyDictionary<string, ModelDescriptor>> GetModelsAsync(string groupId, CancellationToken cancellationToken = default);
}
