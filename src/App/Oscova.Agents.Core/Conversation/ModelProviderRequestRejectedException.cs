namespace Oscova.Agents.Core.Conversation;

/// <summary>Marks a request the model provider refused as invalid, such as a reasoning effort the model does not accept.</summary>
/// <remarks>Provider text stays in the inner exception for the log, because a gateway can echo anything into it.</remarks>
public sealed class ModelProviderRequestRejectedException(Exception inner)
    : InvalidOperationException(
        "The model provider rejected this request. Check this provider's model and Reasoning effort in Model Providers. The log has the provider's reason.", inner);
