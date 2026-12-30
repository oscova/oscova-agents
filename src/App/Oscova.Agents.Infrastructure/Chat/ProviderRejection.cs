using Microsoft.Extensions.AI;
using Oscova.Agents.Core.Conversation;
using System.ClientModel;

namespace Oscova.Agents.Infrastructure.Chat;

internal static class ProviderRejection
{
    /// <summary>Recognizes a refused request from any endpoint that speaks OpenAI's API. NVIDIA NIM answers 422 for a refused value.</summary>
    public static bool IsOpenAiRejection(Exception ex) => ex is ClientResultException { Status: 400 or 422 };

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
