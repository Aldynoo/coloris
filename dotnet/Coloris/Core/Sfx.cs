using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Coloris.Core;

public static class Sfx
{
    private static WaveOut? _output;
    private static MixingSampleProvider? _mixer;
    private static bool _muted;

    public static bool Muted => _muted;

    public static void SetMuted(bool muted) => _muted = muted;

    public static void Unlock()
    {
        if (_muted || _output is not null)
            return;

        try
        {
            _mixer = new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(44100, 1))
            {
                ReadFully = true,
            };
            _output = new WaveOut();
            _output.Init(_mixer);
            _output.Play();
        }
        catch
        {
            _output = null;
            _mixer = null;
        }
    }

    public static void Move() => Tone(220, 0.03, WaveKind.Square, 0.03);
    public static void Rotate() => Tone(330, 0.04, WaveKind.Triangle, 0.05);
    public static void Lock() => Tone(140, 0.06, WaveKind.Sine, 0.06);
    public static void Tap() => Tone(480, 0.025, WaveKind.Square, 0.03);

    public static void HardDrop()
    {
        Tone(180, 0.05, WaveKind.Square, 0.05);
        Tone(90, 0.08, WaveKind.Sine, 0.06, 0.03);
    }

    public static void Clear(int cascade)
    {
        var bass = 440 + cascade * 80;
        Tone(bass, 0.1, WaveKind.Triangle, 0.09);
        Tone(bass * 1.25, 0.12, WaveKind.Sine, 0.06, 0.04);
    }

    public static void Win()
    {
        double[] notes = [523, 659, 784, 1046];
        for (var i = 0; i < notes.Length; i++)
            Tone(notes[i], 0.15, WaveKind.Triangle, 0.07, i * 0.08);
    }

    public static void Lose()
    {
        Tone(200, 0.2, WaveKind.Saw, 0.05);
        Tone(120, 0.3, WaveKind.Sine, 0.06, 0.1);
    }

    private static void Tone(double freq, double dur, WaveKind kind, double gain, double delay = 0)
    {
        if (_muted || _mixer is null || gain <= 0)
            return;

        _mixer.AddMixerInput(new ToneProvider(freq, dur, kind, gain, delay));
    }

    private enum WaveKind
    {
        Sine,
        Square,
        Triangle,
        Saw,
    }

    private sealed class ToneProvider : ISampleProvider
    {
        private readonly double _freq;
        private readonly double _dur;
        private readonly WaveKind _kind;
        private readonly double _gain;
        private readonly double _delay;
        private readonly int _total;
        private int _pos;

        public ToneProvider(double freq, double dur, WaveKind kind, double gain, double delay)
        {
            _freq = freq;
            _dur = dur;
            _kind = kind;
            _gain = gain;
            _delay = delay;
            _total = (int)(44100 * (delay + dur));
        }

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(44100, 1);

        public int Read(Span<float> buffer)
        {
            var frames = Math.Min(buffer.Length, _total - _pos);
            for (var i = 0; i < frames; i++)
            {
                var time = _pos / 44100.0;
                var sample = 0f;
                if (time >= _delay && _dur > 0)
                {
                    var local = time - _delay;
                    var env = Math.Pow(0.001 / _gain, local / _dur);
                    sample = (float)(Wave(local * _freq) * _gain * env);
                }

                buffer[i] = sample;
                _pos++;
            }

            return frames;
        }

        private double Wave(double phase)
        {
            var wrapped = phase - Math.Floor(phase);
            return _kind switch
            {
                WaveKind.Square => wrapped < 0.5 ? 1 : -1,
                WaveKind.Triangle => 4 * Math.Abs(wrapped - 0.5) - 1,
                WaveKind.Saw => 2 * wrapped - 1,
                _ => Math.Sin(phase * Math.PI * 2),
            };
        }
    }
}
