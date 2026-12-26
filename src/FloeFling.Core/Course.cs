namespace FloeFling.Core;

public enum Surface { Ice, Water }

public readonly record struct Span(double Start, double End, Surface Kind)
{
    public double Length => End - Start;
}

public enum PropKind { Seal, Drift, Eel }

/// <summary>Something on the course: a sleepy seal (bouncy), a snow drift (stops you) or a sand eel (extra flap).</summary>
public sealed class Prop
{
    public Prop(PropKind kind, double x, double y = 0)
    {
        Kind = kind;
        X = x;
        Y = y;
    }

    public PropKind Kind { get; }
    public double X { get; }
    public double Y { get; }

    /// <summary>For eels: eaten. For seals: already bounced on this throw.</summary>
    public bool Used { get; set; }
}

/// <summary>
/// The sea to the right of the bear: the home ice shelf, then floes and open water.
/// The layout is fixed for a given seed so players can learn it.
/// </summary>
public sealed class Course
{
    public const double ShelfStart = -60;
    public const double ShelfEnd = 34;
    public const int DefaultSeed = 20261214;

    private readonly List<Span> _spans;
    private readonly List<Prop> _props;

    public Course(IEnumerable<Span> spans, IEnumerable<Prop> props)
    {
        _spans = spans.OrderBy(s => s.Start).ToList();
        _props = props.OrderBy(p => p.X).ToList();
    }

    public IReadOnlyList<Span> Spans => _spans;
    public IReadOnlyList<Prop> Props => _props;

    public double Length => _spans.Count == 0 ? 0 : _spans[^1].End;

    /// <summary>What's at sea level at x. Beyond the end of the course it's solid pack ice.</summary>
    public Surface SurfaceAt(double x)
    {
        if (_spans.Count == 0 || x >= Length) return Surface.Ice;
        int lo = 0, hi = _spans.Count - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            var s = _spans[mid];
            if (x < s.Start) hi = mid - 1;
            else if (x >= s.End) lo = mid + 1;
            else return s.Kind;
        }
        return Surface.Water;
    }

    public void ResetProps()
    {
        foreach (var p in _props) p.Used = false;
    }

    public static Course Generate(int seed = DefaultSeed, double length = 2400)
    {
        var rng = new Random(seed);
        var spans = new List<Span> { new(ShelfStart, ShelfEnd, Surface.Ice) };
        var props = new List<Prop>();
        double x = ShelfEnd;
        while (x < length)
        {
            double gap = 5 + rng.NextDouble() * 12 + Math.Min(x * 0.012, 14);
            spans.Add(new Span(x, x + gap, Surface.Water));
            x += gap;
            double floe = 12 + rng.NextDouble() * 34 - Math.Min(x * 0.006, 6);
            spans.Add(new Span(x, x + floe, Surface.Ice));
            double roll = rng.NextDouble();
            if (floe > 16 && roll < 0.28)
                props.Add(new Prop(PropKind.Seal, x + floe * (0.35 + rng.NextDouble() * 0.3)));
            else if (floe > 14 && roll > 0.82 && x > 80)
                props.Add(new Prop(PropKind.Drift, x + floe * (0.6 + rng.NextDouble() * 0.25)));
            x += floe;
        }

        // Sand eels hang in the air where a good throw passes.
        double ex = 45 + rng.NextDouble() * 20;
        while (ex < length)
        {
            props.Add(new Prop(PropKind.Eel, ex, 6 + rng.NextDouble() * 26));
            ex += 35 + rng.NextDouble() * 45;
        }
        return new Course(spans, props);
    }
}
