namespace FloeFling.Core;

/// <summary>Makes the game's sound effects from scratch (no sample files).</summary>
public static class SoundSynth
{
    public const int SampleRate = 22050;

    private static float[] Tone(double seconds, Func<double, double> freqAt, Func<double, double> envAt, double square = 0)
    {
        int n = (int)(seconds * SampleRate);
        var buf = new float[n];
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            double p = i / (double)n;
            phase += 2 * Math.PI * freqAt(p) / SampleRate;
            double s = Math.Sin(phase);
            if (square > 0) s = (1 - square) * s + square * Math.Sign(s);
            buf[i] = (float)(s * envAt(p));
        }
        return buf;
    }

    private static float[] Noise(double seconds, Func<double, double> envAt, int seed, Func<double, double> smoothAt)
    {
        int n = (int)(seconds * SampleRate);
        var buf = new float[n];
        var rng = new Random(seed);
        double last = 0;
        for (int i = 0; i < n; i++)
        {
            double p = i / (double)n;
            double sm = smoothAt(p);
            last = last * sm + (rng.NextDouble() * 2 - 1) * (1 - sm);
            buf[i] = (float)(last * envAt(p) * (1.2 + 3 * sm));
        }
        return buf;
    }

    private static float[] Concat(params float[][] parts) => parts.SelectMany(p => p).ToArray();

    private static float[] Sum(params float[][] parts)
    {
        var buf = new float[parts.Max(p => p.Length)];
        foreach (var p in parts)
            for (int i = 0; i < p.Length; i++) buf[i] += p[i];
        return buf;
    }

    private static double Decay(double p) => Math.Pow(1 - p, 2);

    private static double Swell(double p) => Math.Sin(Math.PI * p);

    public static float[] Make(SoundId id) => id switch
    {
        SoundId.Click => Tone(0.03, _ => 1250, p => 0.3 * (1 - p)),
        SoundId.Slide => Noise(0.7, p => 0.22 * Swell(p), 3, p => 0.93 - 0.1 * p),
        SoundId.Whoosh => Noise(0.16, p => 0.4 * Math.Pow(p, 0.7) * (1 - p) * 3, 5, p => 0.75 - 0.4 * p),
        SoundId.Thwack => Sum(Tone(0.14, p => 150 - 90 * p, p => 0.6 * Decay(p)), Noise(0.06, p => 0.5 * Decay(p), 9, _ => 0.35)),
        SoundId.Bounce => Sum(Tone(0.08, p => 260 + 240 * p, p => 0.35 * Decay(p)), Noise(0.05, p => 0.25 * Decay(p), 11, _ => 0.6)),
        SoundId.Skip => Tone(0.07, p => 1100 + 700 * p, p => 0.3 * Decay(p)),
        SoundId.Splash => Noise(0.5, p => 0.55 * Decay(p), 13, p => 0.55 + 0.35 * p),
        SoundId.Flap => Concat(Noise(0.05, p => 0.3 * Swell(p), 17, _ => 0.7), Noise(0.05, p => 0.25 * Swell(p), 19, _ => 0.7)),
        SoundId.Eel => Concat(Tone(0.06, _ => 1320, p => 0.3 * Decay(p)), Tone(0.12, _ => 1760, p => 0.3 * Decay(p))),
        SoundId.Boing => Tone(0.32, p => 170 + 380 * p + 25 * Math.Sin(p * 60), p => 0.4 * Decay(p), 0.15),
        SoundId.Thud => Sum(Tone(0.18, p => 95 - 30 * p, p => 0.55 * Decay(p)), Noise(0.18, p => 0.35 * Decay(p), 23, _ => 0.9)),
        SoundId.Fanfare => Concat(
            Tone(0.1, _ => 587, p => 0.32 * Decay(p)), Tone(0.1, _ => 740, p => 0.32 * Decay(p)),
            Tone(0.1, _ => 880, p => 0.32 * Decay(p)), Tone(0.1, _ => 1175, p => 0.32 * Decay(p)),
            Tone(0.4, _ => 1480, p => 0.32 * Decay(p))),
        SoundId.Medal => Concat(Tone(0.09, _ => 988, p => 0.3 * Decay(p)), Tone(0.25, _ => 1319, p => 0.3 * Decay(p))),
        _ => Array.Empty<float>(),
    };
}

/// <summary>
/// Mixes sound effects and an original, lilting background tune into 16-bit mono samples.
/// Thread-safe: the host's audio thread calls <see cref="Fill"/> while the game calls <see cref="Play"/>.
/// </summary>
public sealed class Mixer : ISoundOut
{
    private readonly Dictionary<SoundId, float[]> _bank = new();
    private readonly List<(float[] Data, int Pos)> _voices = new();
    private readonly object _gate = new();
    private long _musicSample;

    public Mixer()
    {
        foreach (SoundId id in Enum.GetValues<SoundId>()) _bank[id] = SoundSynth.Make(id);
    }

    public bool SoundOn { get; set; } = true;
    public bool MusicOn { get; set; } = true;
    public float MusicVolume { get; set; } = 0.1f;

    public void Play(SoundId id)
    {
        if (!SoundOn) return;
        lock (_gate)
        {
            if (_voices.Count(v => v.Data == _bank[id] && v.Pos < 500) >= 1) return;
            if (_voices.Count > 12) _voices.RemoveAt(0);
            _voices.Add((_bank[id], 0));
        }
    }

    // An original eight-bar tune in a swaying six-beat feel: D minor, C, G, A.
    private static readonly int[] Roots = { 50, 48, 43, 45, 50, 48, 43, 45 };
    private static readonly int[][] Chords =
    {
        new[] { 0, 3, 7 }, new[] { 0, 4, 7 }, new[] { 0, 4, 7 }, new[] { 0, 4, 7 },
        new[] { 0, 3, 7 }, new[] { 0, 4, 7 }, new[] { 0, 4, 7 }, new[] { 0, 4, 7 },
    };
    private static readonly int[] Melody =
    {
        74, -1, 77, 81, -1, 79,
        76, -1, 72, 76, 79, -1,
        74, -1, 71, 74, -1, 79,
        76, -1, -1, 73, 76, -1,
        81, -1, 79, 77, 76, 74,
        72, -1, 76, 79, -1, 84,
        83, -1, 79, 74, -1, 71,
        73, -1, 76, 74, -1, -1,
    };

    private const double StepSeconds = 0.2;
    private const int StepsPerBar = 6;

    private static double Freq(int midi) => 440.0 * Math.Pow(2, (midi - 69) / 12.0);

    private static double MusicSample(long n)
    {
        double t = n / (double)SoundSynth.SampleRate;
        int step = (int)(t / StepSeconds);
        double inStep = t - step * StepSeconds;
        int bar = (step / StepsPerBar) % Roots.Length;
        int idx = step % Melody.Length;
        int inBar = step % StepsPerBar;

        double s = 0;
        // bass on beats 1 and 4 of the bar
        int pluck = inBar < 3 ? 0 : 3;
        double bassT = (inBar - pluck) * StepSeconds + inStep;
        double bf = Freq(Roots[bar] - 12);
        s += 0.5 * Math.Sin(2 * Math.PI * bf * bassT) * Math.Exp(-bassT * 1.8);
        // soft rolling chord
        var chord = Chords[bar];
        int arp = Roots[bar] + 12 + chord[inBar % 3] + (inBar >= 3 ? 12 : 0);
        s += 0.14 * Math.Sin(2 * Math.PI * Freq(arp) * inStep) * Math.Exp(-inStep * 7);
        // bell-like melody, ringing through rests
        int m = Melody[idx];
        int back = 0;
        while (m < 0 && back < 3)
        {
            back++;
            m = Melody[(idx - back + Melody.Length) % Melody.Length];
        }
        if (m > 0)
        {
            double mt = inStep + back * StepSeconds;
            double env = Math.Min(1, mt * 50) * Math.Exp(-mt * 2.8);
            double f = Freq(m);
            s += 0.42 * env * (Math.Sin(2 * Math.PI * f * mt) + 0.2 * Math.Sin(6 * Math.PI * f * mt) * Math.Exp(-mt * 6));
        }
        return s;
    }

    public void Fill(short[] buffer)
    {
        lock (_gate)
        {
            for (int i = 0; i < buffer.Length; i++)
            {
                double s = 0;
                if (MusicOn) s += MusicSample(_musicSample) * MusicVolume;
                _musicSample++;
                for (int v = 0; v < _voices.Count; v++)
                {
                    var (data, pos) = _voices[v];
                    if (pos < data.Length) s += data[pos] * 0.8;
                    _voices[v] = (data, pos + 1);
                }
                buffer[i] = (short)(Math.Clamp(s, -1, 1) * 30000);
            }
            _voices.RemoveAll(v => v.Pos >= v.Data.Length);
        }
    }
}
