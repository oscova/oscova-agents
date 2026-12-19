using SoundFlow.Extensions.WebRtc.Apm;
using System.Runtime.InteropServices;

namespace Oscova.Agents.Plugins.LiveVoice;

/// <summary>Cleans microphone frames using the audio that actually reached browser playback.</summary>
internal sealed class EchoProcessor : IDisposable
{
    private const int Frame = 320;
    private const int Tail = 4800;
    private readonly AudioProcessingModule _processor = new();
    private readonly StreamConfig _format = new(16000, 1);
    private readonly float[][] _input = [new float[160]];
    private readonly float[][] _output = [new float[160]];
    private readonly short[] _render = new short[Tail + Frame];
    private readonly short[] _near = new short[Frame];
    private int _lag;

    internal EchoProcessor()
    {
        using var config = new ApmConfig();
        config.SetEchoCanceller(true, false);
        Check(_processor.ApplyConfig(config));
        Check(_processor.Initialize());
    }

    internal void Process(ReadOnlySpan<byte> paired, byte[] cleaned)
    {
        var pcm = MemoryMarshal.Cast<byte, short>(paired);
        var reference = pcm[Frame..];
        var output = MemoryMarshal.Cast<byte, short>(cleaned.AsSpan());
        pcm[..Frame].CopyTo(_near);
        _render.AsSpan(Frame).CopyTo(_render);
        reference.CopyTo(_render.AsSpan(Tail));

        // Each 10 ms render block must precede its matching microphone block.
        for (int offset = 0; offset < Frame; offset += 160)
        {
            Fill(reference[offset..]);
            Check(_processor.ProcessReverseStream(_input, _format, _format, _output));
            Fill(pcm[offset..]);
            _processor.SetStreamDelayMs(0);
            Check(_processor.ProcessStream(_input, _format, _format, _output));

            for (int i = 0; i < 160; i++)
            {
                output[offset + i] = (short)Math.Clamp(_output[0][i] * 32768f, short.MinValue, short.MaxValue);
            }
        }

        // A strong playback match is speaker echo. Preserve independent speech when the browser already removed it.
        var match = PlaybackCorrelation();
        if (match > 0.78) { output.Clear(); }
        else if (match < 0.22)
        {
            _near.CopyTo(output);
        }
    }

    private void Fill(ReadOnlySpan<short> data)
    {
        for (int i = 0; i < 160; i++) { _input[0][i] = data[i] / 32768f; }
    }

    // Reject a delayed copy of the loudspeaker while WebRTC's adaptive filter settles.
    private double PlaybackCorrelation()
    {
        double energy = 0;
        for (int i = 0; i < Frame; i += 4) { energy += (double)_near[i] * _near[i]; }

        if (energy < Frame / 4 * 40.0 * 40) { return 1; }

        if (!_render.AsSpan().ContainsAnyExcept((short)0)) { return 0; }

        var previous = Correlation(_lag, energy);
        if (previous > 0.78) { return previous; }

        int peak = 0;
        double best = 0;
        for (int delay = 0; delay <= Tail; delay += 4)
        {
            double score = Correlation(delay, energy);
            if (score > best) { best = score; peak = delay; }
        }

        for (int delay = Math.Max(0, peak - 3); delay <= Math.Min(Tail, peak + 3); delay++)
        {
            double score = Correlation(delay, energy);
            if (score >= best) { best = score; _lag = delay; }
        }

        return best;
    }

    private double Correlation(int delay, double nearEnergy)
    {
        double dot = 0, energy = 0;
        for (int i = 0; i < Frame; i += 4)
        {
            double sample = _render[Tail - delay + i];
            dot += _near[i] * sample;
            energy += sample * sample;
        }

        return energy > 0 ? dot * dot / (nearEnergy * energy) : 0;
    }

    private static void Check(ApmError error)
    {
        if (error != ApmError.NoError) { throw new InvalidOperationException($"WebRTC audio processing failed ({error})."); }
    }

    public void Dispose()
    {
        _format.Dispose();
        _processor.Dispose();
    }
}
