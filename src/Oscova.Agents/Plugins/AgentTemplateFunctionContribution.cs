using System;
using System.Collections.Generic;

namespace Oscova.Agents.Plugins;

/// <summary>Declares a function that prompt templates and task run conditions can call.</summary>
/// <param name="Name">The lower_snake_case name written in a template.</param>
/// <param name="Description">One sentence telling what the function returns.</param>
/// <param name="Example">A complete call ready to insert.</param>
/// <param name="RequiredTools">Tool names an agent must already have to use the function.</param>
/// <param name="Factory">Creates the function for the current user. Its parameters and result define the signature.</param>
public sealed record AgentTemplateFunctionContribution(
    string Name,
    string Description,
    string Example,
    IReadOnlyList<string> RequiredTools,
    Func<AgentPluginContext, Delegate> Factory);
