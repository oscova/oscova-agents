using System;
using System.Collections.Generic;
using Oscova.Agents.Tasks;

namespace Oscova.Agents.Plugins;

/// <summary>Declares task defaults and optional code executed through the host task scheduler.</summary>
/// <param name="Key">The contribution key.</param>
/// <param name="DefinitionFactory">Creates the task defaults for the current user.</param>
/// <param name="DeterministicHandlerFactory">Creates the handler for a run without an agent.</param>
/// <param name="AgentHandlerFactory">Creates the handler that prepares an agent run.</param>
/// <param name="RequiredProviders">Resolves the providers required before execution.</param>
/// <param name="UsesTaskInstruction">Indicates whether execution uses the selected task instruction, so task tools can report editability and reject instruction changes the handler would ignore.</param>
public sealed record AgentTaskContribution(
    string Key,
    Func<AgentPluginContext, AgentTaskDefinition> DefinitionFactory,
    Func<AgentPluginContext, IDeterministicTaskHandler>? DeterministicHandlerFactory = null,
    Func<AgentPluginContext, IAgentTaskHandler>? AgentHandlerFactory = null,
    Func<AgentPluginContext, AgentTaskDefinition, IReadOnlyList<Guid>>? RequiredProviders = null,
    bool UsesTaskInstruction = true);
