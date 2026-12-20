using System.Diagnostics;
using Microsoft.Extensions.Logging;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using Oscova.Agents.Speech;
using Whisper.net;
#if LOCAL_SPEECH_CUDA
using Whisper.net.LibraryLoader;
#endif

namespace Oscova.Agents.Plugins.LocalSpeechRecognition;

/// <summary>Runs local speech recognition through the packaged Whisper runtime.</summary>
internal sealed class WhisperSpeechRecognitionProvider : ISpeechRecognitionProvider, IDisposable
{
    private const int MinSampleRate = 8000;
    private const string SilenceSegment = "[BLANK_AUDIO]";
    private const string DefaultModelUrl = "https://huggingface.co/sandrohanea/whisper.net/resolve/v3/classic/ggml-base.bin";
    private readonly Func<string, string, string, CancellationToken, Task> _ensureDownloadAsync;
    private readonly ILogger<WhisperSpeechRecognitionProvider> _logger;
    private readonly SemaphoreSlim _initGate = new(1, 1);
    private readonly SemaphoreSlim _runGate = new(Environment.ProcessorCount > 1 ? 2 : 1, 2);
    private WhisperFactory? _factory;

    public WhisperSpeechRecognitionProvider(
        string modelPath,
        Func<string, string, string, CancellationToken, Task> ensureDownloadAsync,
        ILogger<WhisperSpeechRecognitionProvider> logger)
    {
        ModelPath = modelPath;
        _ensureDownloadAsync = ensureDownloadAsync;
        _logger = logger;
    }

    public string Type => SpeechProviderKeys.Local;
    public string? DefaultModel => Path.GetFileName(ModelPath);

    public string? DefaultEndpoint => null;

    public string ModelPath { get; }

    public Task StartDownloadAsync(
        SpeechProviderConfig config,
        string? modelDownloadUrl,
        CancellationToken ct = default)
    {
        var url = string.IsNullOrWhiteSpace(modelDownloadUrl) ? DefaultModelUrl : modelDownloadUrl;
        return _ensureDownloadAsync("asr-model", url, ModelPath, ct);
    }

    public async Task<SpeechTranscription> TranscribeAsync(
        SpeechProviderConfig config,
        string? apiKey,
        byte[] wavBytes,
        string language = "auto",
        CancellationToken ct = default)
    {
        if (wavBytes is null || wavBytes.Length == 0)
        {
            throw new ArgumentException("Audio payload is empty.", nameof(wavBytes));
        }

        ValidateAudio(wavBytes);
        await EnsureFactoryAsync(ct).ConfigureAwait(false);
        await _runGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            using var input = new MemoryStream(wavBytes, writable: false);
            using var reader = new WaveFileReader(input);
            ISampleProvider samples = reader.ToSampleProvider();
            if (samples.WaveFormat.Channels > 1)
            {
                samples = new StereoToMonoSampleProvider(samples);
            }

            var resampled = new WdlResamplingSampleProvider(samples, 16000);
            using var wav16k = new MemoryStream();
            WaveFileWriter.WriteWavFileToStream(wav16k, resampled.ToWaveProvider16());
            wav16k.Position = 0;

            var stopwatch = Stopwatch.StartNew();
            var transcription = new SpeechTranscription
            {
                Text = string.Empty,
                Segments = []
            };

            var processor = _factory!.CreateBuilder()
                .WithLanguage(language)
                .Build();
            // Cancellation can return before native inference finishes. Wait before releasing the model to another request.
            await using var lifetime = processor.ConfigureAwait(false);

            await foreach (var result in processor.ProcessAsync(wav16k, ct).ConfigureAwait(false))
            {
                // A silent window comes back as this one token, which no speaker produces, so silence transcribes to nothing.
                if (result is null || string.Equals(result.Text.Trim(), SilenceSegment, StringComparison.Ordinal))
                {
                    continue;
                }

                transcription.Text += result.Text;
                if (!string.IsNullOrWhiteSpace(result.Text))
                {
                    transcription.Segments.Add(result.Text);
                }
            }

            stopwatch.Stop();
            _logger.LogDebug(
                "ASR completed in {ElapsedMs} ms | Mode={Backend} | Lang={Lang} | Segments={Segments} | TextLen={Length}",
                stopwatch.ElapsedMilliseconds,
                LocalSpeechRecognitionAgentPlugin.Backend,
                language,
                transcription.Segments.Count,
                transcription.Text.Length);
            return transcription;
        }
        finally
        {
            _runGate.Release();
        }
    }

    public Task<bool> IsAvailableAsync(
        SpeechProviderConfig config,
        string? apiKey,
        CancellationToken ct = default)
    {
        return Task.FromResult(File.Exists(ModelPath));
    }

    public void Dispose()
    {
        _factory?.Dispose();
        _initGate.Dispose();
        _runGate.Dispose();
    }

    // Rejects audio the resampler cannot read, before the model loads. A tiny declared sample rate
    // would expand a small file enormously when resampled to 16 kHz, so rates below telephony are refused.
    private static void ValidateAudio(byte[] wavBytes)
    {
        WaveFormat format;
        try
        {
            using var reader = new WaveFileReader(new MemoryStream(wavBytes, writable: false));
            format = reader.ToSampleProvider().WaveFormat;
        }
        catch (Exception exception)
        {
            throw new ArgumentException("Audio is not an uncompressed PCM or float WAV file.", nameof(wavBytes), exception);
        }

        if (format.SampleRate < MinSampleRate)
        {
            throw new ArgumentException($"Audio must be recorded at {MinSampleRate} Hz or higher.", nameof(wavBytes));
        }

        // The stereo downmix used before resampling accepts only one or two channels.
        if (format.Channels > 2)
        {
            throw new ArgumentException("Audio must be mono or stereo.", nameof(wavBytes));
        }
    }

    private async Task EnsureFactoryAsync(CancellationToken ct)
    {
        if (_factory is not null)
        {
            return;
        }

        await _initGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_factory is not null)
            {
                return;
            }

            if (!File.Exists(ModelPath))
            {
                _logger.LogWarning("Speech recognition model not available at path: {ModelPath}", ModelPath);
                throw new SpeechModelUnavailableException("Speech recognition model is not available.");
            }

#if LOCAL_SPEECH_CUDA
            try
            {
                var runtimeInfo = WhisperFactory.GetRuntimeInfo();
                // The selected distribution alone does not prove that the CUDA backend registered.
                if (RuntimeOptions.LoadedLibrary != RuntimeLibrary.Cuda ||
                    runtimeInfo?.Contains("CUDA : ", StringComparison.Ordinal) != true)
                {
                    throw new InvalidOperationException("Whisper did not register its CUDA backend.");
                }

                _factory = WhisperFactory.FromPath(ModelPath);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                throw new InvalidOperationException(
                    "NVIDIA speech recognition could not initialize CUDA. Check the NVIDIA driver and CUDA 13 installation, or install the CPU speech edition and restart.",
                    exception);
            }
#else
            _factory = WhisperFactory.FromPath(ModelPath);
#endif
        }
        finally
        {
            _initGate.Release();
        }
    }
}
