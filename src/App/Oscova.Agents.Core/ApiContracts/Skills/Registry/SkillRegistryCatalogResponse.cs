using Oscova.Agents.Core.Skills.Registry;

namespace Oscova.Agents.Core.ApiContracts.Skills.Registry;

/// <summary>
/// The remote skills discovered in one configured registry, plus any errors from reading it.
/// </summary>
public sealed class SkillRegistryCatalogResponse
{
    public IList<RemoteSkillCatalogEntry> Entries { get; set; } = [];
    public IList<string> Errors { get; set; } = [];
}
