using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Oscova.Agents.Plugins.Shared.Speech;
using Oscova.Agents.Speech;
using Oscova.Agents.Speech.Contracts;

namespace Oscova.Agents.Plugins.DeepSeek;

/// <summary>Transcribes microphone clips and synthesizes spoken replies through DeepSeek's speech endpoints.</summary>
internal sealed class DeepSeekSpeechProvider(HttpClient http) : ISpeechRecognitionProvider, ISpeechSynthesisProvider, IDisposable
{
    internal const string ProviderType = "DeepSeek";
    private const int SampleRate = 24000;

    public string Type => ProviderType;
    public string? DefaultModel => null;
    public string? ModelPath => null;
    public string DefaultEndpoint => "https://api.deepseek.com/v1/tools/";
    public string DefaultVoiceId => "stella";

    public async Task<SpeechTranscription> TranscribeAsync(SpeechProviderConfig config, string? apiKey, byte[] wavBytes,
        string language = "auto", CancellationToken ct = default)
    {
        using var request = CreateRequest(config, apiKey, "asr");
        var multipart = new MultipartFormDataContent();
        request.Content = multipart;
        var clip = new ByteArrayContent(wavBytes);
        clip.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
        multipart.Add(clip, "file", "speech.wav");

        using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var transcript = await response.Content.ReadFromJsonAsync<JsonElement>(ct).ConfigureAwait(false);
        return new SpeechTranscription { Text = transcript.GetProperty("text").GetString() ?? string.Empty, Segments = [] };
    }

    public async Task<SpeechSynthesisResponse> SynthesizeAsync(string userId, SpeechProviderConfig config, string? apiKey,
        SpeechSynthesisRequest request, CancellationToken ct = default)
    {
        var voice = string.IsNullOrWhiteSpace(request.VoiceId) ? config.VoiceId : request.VoiceId;
        if (string.IsNullOrWhiteSpace(voice)) { voice = DefaultVoiceId; }

        using var message = CreateRequest(config, apiKey, "tts");
        message.Content = JsonContent.Create(new { text = request.Text, voice_id = voice, format = "pcm" });
        var started = Stopwatch.StartNew();
        using var response = await http.SendAsync(message, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var pcm = await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);

        return new SpeechSynthesisResponse
        {
            Audio = request.IncludeWavHeader ? PcmWaveWriter.Write(pcm, SampleRate, 1, 16) : pcm,
            SampleRate = SampleRate,
            Channels = 1,
            BitsPerSample = 16,
            TotalSamples = pcm.Length / sizeof(short),
            VoiceId = voice,
            DurationMs = started.Elapsed.TotalMilliseconds
        };
    }

    public Task<IReadOnlyList<SpeechSynthesisVoice>> GetAvailableVoicesAsync(SpeechProviderConfig config, string? apiKey,
        CancellationToken ct = default) => Task.FromResult<IReadOnlyList<SpeechSynthesisVoice>>([new("stella", "Stella"), new("tide", "Tide")]);

    public Task<bool> IsAvailableAsync(SpeechProviderConfig config, string? apiKey, CancellationToken ct = default)
        => Task.FromResult(!string.IsNullOrWhiteSpace(apiKey));

    public Task StartSessionAsync(string userId, SpeechProviderConfig config, string? apiKey, string? voiceId, CancellationToken ct = default)
    {
        RequireCredential(config, apiKey);
        return Task.CompletedTask;
    }

    public Task StopSessionAsync(string userId, SpeechProviderConfig config, CancellationToken ct = default) => Task.CompletedTask;

    public Task StartDownloadAsync(SpeechProviderConfig config, string? modelDownloadUrl, CancellationToken ct = default) => Task.CompletedTask;

    private HttpRequestMessage CreateRequest(SpeechProviderConfig config, string? apiKey, string operation)
    {
        var key = RequireCredential(config, apiKey);
        var endpoint = string.IsNullOrWhiteSpace(config.BaseUrl) ? DefaultEndpoint : config.BaseUrl;
        var message = new HttpRequestMessage(HttpMethod.Post, endpoint.TrimEnd('/') + "/" + operation);
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        return message;
    }

    private static string RequireCredential(SpeechProviderConfig config, string? key)
        => string.IsNullOrWhiteSpace(key) ? throw new InvalidOperationException($"Select a saved credential for DeepSeek speech provider '{config.Id}'.") : key;

    public void Dispose() => http.Dispose();
}
