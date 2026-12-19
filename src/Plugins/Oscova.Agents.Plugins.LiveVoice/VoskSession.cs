using Oscova.Agents.Plugins.Shared.Speech;
using Oscova.Agents.Speech;
using System.Runtime.InteropServices;
using System.Text.Json;
using Vosk;

namespace Oscova.Agents.Plugins.LiveVoice;

/// <summary>Separates wake audio from commands and confirms interruptions locally before submitting speech.</summary>
internal sealed class VoskSession : LiveVoiceSession
{
    private readonly Model _model;
    private readonly EchoProcessor _echo;
    private readonly VoskRecognizer _speech;
    private readonly byte[] _clean = new byte[640];
    private readonly Queue<byte[]> _lookback = new();
    private readonly MemoryStream _utterance = new();
    private readonly string _phrase;
    private VoskRecognizer? _wake;
    private long _wakeBytes;
    private int _playbackAge = 100;
    private int _nearAge = 100;
    private int _nearFrames;
    private bool _confirmed;

    internal VoskSession(string path, LiveVoiceSettings settings)
        : base(settings.WakeEnabled ? settings.WakePhrase.Trim() : null, settings.ContinuationWaitMilliseconds)
    {
        _phrase = string.Join(' ', settings.WakePhrase.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        _model = VoskLibrary.OpenModel(path);
        try
        {
            _speech = new VoskRecognizer(_model, 16000);
            _echo = new EchoProcessor();
            ReturnToStandby();
        }
        catch
        {
            _echo?.Dispose();
            _speech?.Dispose();
            _model.Dispose();
            throw;
        }
    }

    public override void ReturnToStandby()
    {
        _lookback.Clear();
        _utterance.SetLength(0);
        _speech.Reset();
        _confirmed = false;
        _wakeBytes = 0;
        _nearAge = _playbackAge = 100;
        _nearFrames = 0;
        _wake?.Dispose();
        _wake = WakePhrase is null ? null : VoskLibrary.OpenWake(_model, _phrase);
    }

    public override LiveVoiceFrame Process(ReadOnlySpan<byte> pairedAudio)
    {
        if (pairedAudio.Length != 1280) { throw new ArgumentException("Expected 320 microphone and 320 speaker samples.", nameof(pairedAudio)); }

        _echo.Process(pairedAudio, _clean);
        // A brief sound near the microphone can lower speaker volume while Vosk waits for a word.
        _playbackAge = MeanSquare(pairedAudio[640..]) > 10737 ? 0 : Math.Min(100, _playbackAge + 1);
        _nearFrames = _playbackAge < 15 && MeanSquare(_clean) > 53815 ? _nearFrames + 1 : 0;
        _nearAge = _nearFrames >= 6 ? 0 : Math.Min(100, _nearAge + 1);

        if (_wake is not null) { return DetectWake(); }

        return DetectSpeech(_clean) with { PossibleSpeech = _nearFrames >= 6 && (_nearFrames - 6) % 40 == 0 };
    }

    private LiveVoiceFrame DetectWake()
    {
        BufferFrame(_clean);
        _wakeBytes += _clean.Length;
        bool final = _wake!.AcceptWaveform(_clean, _clean.Length);
        using var json = JsonDocument.Parse(final ? _wake.Result() : _wake.PartialResult());
        var root = json.RootElement;
        var words = root.GetProperty(final ? "text" : "partial").GetString();
        if (words is null || !(" " + words + " ").Contains(" " + _phrase + " ", StringComparison.Ordinal)) { return default; }

        // Only decode audio after the last wake word. A partial with no timestamps can acquire them at endpoint.
        bool timed = root.TryGetProperty(final ? "result" : "partial_result", out var tokens);
        double? end = null;
        if (timed)
        {
            string[] phrase = _phrase.Split(' ');
            var spans = tokens.EnumerateArray().ToArray();
            for (int i = 0; i + phrase.Length <= spans.Length; i++)
            {
                if (!phrase.Select((word, j) => word == spans[i + j].GetProperty("word").GetString()).All(match => match)) { continue; }

                end = spans[i + phrase.Length - 1].GetProperty("end").GetDouble();
                break;
            }
        }

        if (end is null && !final) { return default; }

        _wake.Dispose();
        _wake = null;
        byte[] suffix = [];
        if (end is not null)
        {
            var saved = _lookback.SelectMany(frame => frame).ToArray();
            // Vosk measures from the start of listening. Subtract discarded bytes to find the word end in the retained audio.
            long cut = 2 * (long)Math.Ceiling(end.Value * 16000) - (_wakeBytes - saved.Length);
            suffix = saved[(int)Math.Clamp(cut, 0, saved.Length)..];
        }

        _lookback.Clear();
        return (suffix.Length == 0 ? default(LiveVoiceFrame) : DetectSpeech(suffix)) with { Wake = true };
    }

    private LiveVoiceFrame DetectSpeech(byte[] frame)
    {
        if (_confirmed) { _utterance.Write(frame); }
        else { BufferFrame(frame); }

        bool final = _speech.AcceptWaveform(frame, frame.Length);
        using var result = JsonDocument.Parse(final ? _speech.Result() : _speech.PartialResult());
        string? words = result.RootElement.GetProperty(final ? "text" : "partial").GetString();
        bool recognized = !string.IsNullOrWhiteSpace(words) && words != "[unk]";
        // During playback a word also needs recent microphone activity to qualify as an interruption.
        bool started = !_confirmed && recognized && (_playbackAge >= 100 || _nearAge < 100);
        if (started)
        {
            _confirmed = true;
            foreach (var prior in _lookback) { _utterance.Write(prior); }

            _lookback.Clear();
        }

        if (!final) { return new(ConfirmedSpeech: started); }

        byte[]? recording = !_confirmed ? null : recognized ? PcmWaveWriter.Write(_utterance.ToArray(), 16000, 1, 16) : [];
        _utterance.SetLength(0);
        _lookback.Clear();
        _confirmed = false;
        return new(ConfirmedSpeech: started, Utterance: recording);
    }

    private void BufferFrame(byte[] frame)
    {
        _lookback.Enqueue((byte[])frame.Clone());
        if (_lookback.Count > 100) { _lookback.Dequeue(); }
    }

    private static double MeanSquare(ReadOnlySpan<byte> pcm)
    {
        double energy = 0;
        foreach (short sample in MemoryMarshal.Cast<byte, short>(pcm)) { energy += (double)sample * sample; }

        return energy / (pcm.Length / 2);
    }

    public override void Dispose()
    {
        _wake?.Dispose();
        _speech.Dispose();
        _model.Dispose();
        _echo.Dispose();
        _utterance.Dispose();
    }
}
