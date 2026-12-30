using Microsoft.Extensions.Localization;
using Oscova.Agents.Host.Localization;
using Oscova.Agents.Host.Services.Api;
using Oscova.Agents.Llm;

namespace Oscova.Agents.Host.Components.Dialogs.Settings;

/// <summary>Runs one provider test and words its result for the provider list and the provider dialog.</summary>
internal static class ModelProviderTest
{
    /// <summary>Sends the settings as given, saved or not, and returns the outcome in the user's language.</summary>
    public static async Task<(bool Success, string Message)> RunAsync(
        ManagementApiClient client, ModelProviderConfig provider, IStringLocalizer<SettingsText> loc, IStringLocalizer<ChatText> chatLoc, CancellationToken cancellationToken)
    {
        try
        {
            var result = await client.TestModelProviderAsync(provider, cancellationToken);
            string message = result.Outcome switch
            {
                "skipped" => loc[SettingsTextKeys.ModelProvidersTestSkipped],
                "timedout" => loc[SettingsTextKeys.ModelProvidersTestTimedOut],
                "cancelled" => loc[SettingsTextKeys.ModelProvidersTestCancelled],
                "passed" when result.TestKind == "inference" => loc[SettingsTextKeys.ModelProvidersTestInferencePassed,
                    result.LoadMilliseconds?.ToString() ?? "?", result.InferenceMilliseconds?.ToString() ?? "?"],
                "passed" when result.TestKind == "chat" => loc[SettingsTextKeys.ModelProvidersTestChatPassed],
                "failed" when result.TestKind == "inference" && result.Reason == "model-unavailable" => loc[SettingsTextKeys.ModelProvidersTestModelUnavailable],
                "failed" when result.TestKind == "inference" => loc[SettingsTextKeys.ModelProvidersTestInferenceFailed],
                "failed" when result.Reason == "request-rejected" => chatLoc[ChatTextKeys.ProviderRejected],
                _ => result.Message
            };
            if (result.TestKind == "inference" && result.Success)
            {
                message += " " + (result.Runtime?.Backend is { } backend
                    ? loc[SettingsTextKeys.ModelProvidersTestRuntime, backend, result.Runtime.Device ?? "?", result.Runtime.OffloadedLayers?.ToString() ?? "?"]
                    : loc[SettingsTextKeys.ModelProvidersTestPlacementUnknown]);
            }

            if (!result.CleanupConfirmed) { message += " " + loc[SettingsTextKeys.ModelProvidersTestCleanupUnconfirmed]; }

            return (result.Success, message);
        }
        catch (OperationCanceledException)
        {
            return (false, loc[SettingsTextKeys.ModelProvidersTestCancelled]);
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException)
        {
            return (false, ex.Message);
        }
    }
}
