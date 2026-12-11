using System.Text;
using Oscova.Agents.Speech;
using Oscova.Agents.Tests.TestSupport.TestPlugin;

namespace Oscova.Agents.Plugins.Tests.LocalSpeech;

/// <summary>Checks that local Whisper rejects unusable WAV files before it loads a model.</summary>
public sealed class LocalSpeechRecognitionAudioTests
{
    /// <summary>Unusable audio fails as a file problem, while supported WAV layouts reach the model.</summary>
    [Theory]
    [InlineData("pcm", false)]
    [InlineData("extensible", false)]
    [InlineData("float", false)]
    [InlineData("1hz", true)]
    [InlineData("mulaw", true)]
    [InlineData("4ch", true)]
    [InlineData("renamed", true)]
    [InlineData("negative-ds64", true)]
    public async Task Transcribe_RejectsUnusableAudioBeforeLoadingTheModel(string fixture, bool rejected)
    {
        using var root = TestPluginRoot.Create();
        root.AddPluginFromProjectOutput(Path.Combine("src", "Plugins", "Oscova.Agents.Plugins.LocalSpeechRecognition"), "oscova.local-speech-recognition");
        var plugin = Assert.Single(AgentPluginLoader.LoadDirectory(root.RootPath).Plugins);
        var models = Directory.CreateTempSubdirectory("oscova-whisper-models-");
        try
        {
            var context = PluginTestContext.Create(new MissingCredentials(), plugin.PluginDirectory, models.FullName);
            var provider = Assert.Single(plugin.SpeechRecognitionProviders).Factory(context);

            // A corrupt header must fail promptly rather than spin in the parser.
            var transcribe = Task.Run(() => provider.TranscribeAsync(new SpeechProviderConfig(), null, Fixture(fixture)));
            var error = await Record.ExceptionAsync(() => transcribe.WaitAsync(TimeSpan.FromSeconds(30)));

            if (rejected)
            {
                Assert.Equal("wavBytes", Assert.IsType<ArgumentException>(error).ParamName);
            }
            else
            {
                Assert.IsType<SpeechModelUnavailableException>(error);
            }
        }
        finally
        {
            models.Delete(recursive: true);
        }
    }

    private static byte[] Fixture(string name) => name switch
    {
        "pcm" => Wav(1, 16000, 16),
        "extensible" => Wav(0xFFFE, 16000, 16, extensibleSubFormat: 1),
        "float" => Wav(3, 22050, 32),
        "1hz" => Wav(1, 1, 16),
        "mulaw" => Wav(7, 8000, 8),
        "4ch" => Wav(1, 16000, 16, channels: 4),
        "renamed" => Encoding.ASCII.GetBytes("ID3 this is not a wave file at all"),
        "negative-ds64" => NegativeDs64(),
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    private static byte[] Wav(ushort formatTag, int sampleRate, short bits, short? extensibleSubFormat = null, short channels = 1)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        var data = new byte[sampleRate * channels * (bits / 8) / 10 + 64];
        writer.Write("RIFF"u8);
        writer.Write(0);
        writer.Write("WAVE"u8);
        WriteFormat(writer, formatTag, sampleRate, bits, extensibleSubFormat, channels);
        writer.Write("data"u8);
        writer.Write(data.Length);
        writer.Write(data);
        writer.Seek(4, SeekOrigin.Begin);
        writer.Write((int)stream.Length - 8);
        return stream.ToArray();
    }

    private static void WriteFormat(BinaryWriter writer, ushort formatTag, int sampleRate, short bits, short? extensibleSubFormat, short channels = 1)
    {
        writer.Write("fmt "u8);
        writer.Write(extensibleSubFormat is null ? 16 : 40);
        writer.Write(formatTag);
        writer.Write(channels);
        writer.Write(sampleRate);
        writer.Write(sampleRate * channels * bits / 8);
        writer.Write((short)(channels * bits / 8));
        writer.Write(bits);
        if (extensibleSubFormat is { } subFormat)
        {
            writer.Write((short)22);
            writer.Write(bits);
            writer.Write(4);
            writer.Write(new Guid(subFormat, 0, 0x10, 0x80, 0, 0, 0xAA, 0, 0x38, 0x9B, 0x71).ToByteArray());
        }
    }

    // An RF64 file whose ds64 chunk declares a data length of -8.
    private static byte[] NegativeDs64()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("RF64"u8);
        writer.Write(-1);
        writer.Write("WAVE"u8);
        writer.Write("ds64"u8);
        writer.Write(28);
        writer.Write(64L);
        writer.Write(-8L);
        writer.Write(0L);
        writer.Write(0);
        WriteFormat(writer, 1, 16000, 16, null);
        writer.Write("data"u8);
        writer.Write(-1);
        writer.Write(new byte[16]);
        return stream.ToArray();
    }

    private sealed class MissingCredentials : IToolCredentialResolver
    {
        public Task<string?> ResolveAsync(string key, CancellationToken ct = default) => Task.FromResult<string?>(null);
        public Task<string?> ResolveAsync(string key, string field, CancellationToken ct = default) => ResolveAsync(key, ct);
    }
}
