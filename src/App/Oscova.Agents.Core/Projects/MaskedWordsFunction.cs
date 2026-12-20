using Microsoft.Extensions.AI;
using Oscova.Agents.Core.Settings;

namespace Oscova.Agents.Core.Projects;

/// <summary>Lets an agent work with an account's replacements while the built-in file tools run on the real text.</summary>
internal sealed class MaskedWordsFunction(AIFunction inner, PrivacySettings privacy) : DelegatingAIFunction(inner)
{
    protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        // The account's current list applies to each call, and an empty list leaves the call untouched.
        var words = privacy.MaskedWords;
        if (words.Count == 0)
        {
            return await base.InvokeCoreAsync(arguments, cancellationToken).ConfigureAwait(false);
        }

        // Restore before the inner tool routes the call, so a paired device receives the real text like the server does.
        var restored = new AIFunctionArguments(arguments.ToDictionary(
            argument => argument.Key, argument => MaskedWord.Restore(words, argument.Value), StringComparer.Ordinal))
        {
            Services = arguments.Services,
            Context = arguments.Context
        };

        return MaskedWord.Mask(words, await base.InvokeCoreAsync(restored, cancellationToken).ConfigureAwait(false));
    }
}
