using Oscova.Agents.Infrastructure.Tasks;

namespace Oscova.Agents.Infrastructure.Agents;

/// <summary>
/// Resolves built-in persona system instructions from invariant seed markdown.
/// </summary>
public interface IAgentPersonaProvider
{
    /// <summary>
    /// Returns the templated system instruction for the given seeded persona.
    /// </summary>
    string GetSystemInstruction(string personaId);
}

/// <summary>
/// Reads persona markdown embedded under the default SeedContent/personas instructions.
/// </summary>
public sealed class AgentPersonaProvider : IAgentPersonaProvider
{
    private const string PersonaFolder = "personas";

    /// <inheritdoc />
    public string GetSystemInstruction(string personaId) =>
        SeedContentProvider.GetInstruction($"{PersonaFolder}/{personaId}.md");
}
