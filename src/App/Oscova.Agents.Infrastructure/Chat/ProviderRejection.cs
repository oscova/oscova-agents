using Microsoft.Extensions.AI;
using Oscova.Agents.Core.Conversation;

namespace Oscova.Agents.Infrastructure.Chat;

internal static class ProviderRejection
{
    /// <summary>Turns the provider's own invalid-request error into the failure the chat panel explains.</summary>
    public static ChatClientBuilder UseProviderRejection(this ChatClientBuilder builder, Func<Exception, bool> isRejection) =>
        builder.Use(async (messages, options, next, cancellationToken) =>
        {
            try
            {
                await next(messages, options, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (isRejection(ex))
            {
                throw new ModelProviderRequestRejectedException(ex);
            }
        });
}
