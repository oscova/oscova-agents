using System.ClientModel;
using System.ClientModel.Primitives;
using Google.GenAI;
using Google.GenAI.Types;
using OpenAI;
using OpenAI.Images;
using Oscova.Agents.Llm;

namespace Oscova.Agents.Infrastructure.Chat;

/// <summary>Requests one image from the OpenAI Images API or Gemini native image output.</summary>
public static class ImageGenerationClient
{
    // One image can take minutes, and a resent request is generated and billed again, so the call is bounded and never retried.
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromMinutes(5);

    /// <summary>Returns the encoded image bytes and their media type for one prompt.</summary>
    public static async Task<(byte[] Bytes, string MediaType)> GenerateAsync(string providerType, string? baseUrl, string apiKey,
        string model, string prompt, CancellationToken ct)
    {
        if (providerType == ModelProviderKeys.Google)
        {
            using var gemini = new Client(apiKey: apiKey, httpOptions: new HttpOptions
            {
                BaseUrl = baseUrl,
                Timeout = (int)RequestTimeout.TotalMilliseconds,
                RetryOptions = new HttpRetryOptions { Attempts = 1 }
            });
            // Gemini returns the picture as inline data when only image output is requested.
            var response = await gemini.Models.GenerateContentAsync(model, prompt,
                new GenerateContentConfig { ResponseModalities = ["IMAGE"], Store = false }, ct).ConfigureAwait(false);
            var image = response.Candidates?.SelectMany(candidate => candidate.Content?.Parts ?? [])
                .Select(part => part.InlineData).FirstOrDefault(data => data?.Data is { Length: > 0 });
            return image is null
                ? throw new InvalidOperationException($"Gemini returned no image. Finish reason: {response.Candidates?.FirstOrDefault()?.FinishReason?.ToString() ?? "none"}.")
                : (image.Data!, image.MimeType ?? "image/png");
        }

        var options = new OpenAIClientOptions { NetworkTimeout = RequestTimeout, RetryPolicy = new ClientRetryPolicy(maxRetries: 0) };
        if (Uri.TryCreate(baseUrl, UriKind.Absolute, out var endpoint)) { options.Endpoint = endpoint; }

        // GPT Image models always return base64 PNG bytes unless another output format is requested.
        var result = await new ImageClient(model, new ApiKeyCredential(apiKey), options)
            .GenerateImageAsync(prompt, new ImageGenerationOptions(), ct).ConfigureAwait(false);
        return result.Value.ImageBytes is { } bytes && !bytes.IsEmpty
            ? (bytes.ToArray(), "image/png")
            : throw new InvalidOperationException("OpenAI returned no image bytes.");
    }
}
