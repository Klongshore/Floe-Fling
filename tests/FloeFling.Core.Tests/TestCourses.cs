using FloeFling.Core;

namespace FloeFling.Core.Tests;

internal static class TestCourses
{
    /// <summary>The home shelf, then open water out to 1000 m, with optional extra pieces.</summary>
    public static Course OpenWater(params Prop[] props) => new(
        new[] { new Span(Course.ShelfStart, Course.ShelfEnd, Surface.Ice), new Span(Course.ShelfEnd, 1000, Surface.Water), new Span(1000, 1100, Surface.Ice) },
        props);

    /// <summary>The home shelf, then one long floe from 100 m to 400 m.</summary>
    public static Course LongFloe(params Prop[] props) => new(
        new[]
        {
            new Span(Course.ShelfStart, Course.ShelfEnd, Surface.Ice),
            new Span(Course.ShelfEnd, 100, Surface.Water),
            new Span(100, 400, Surface.Ice),
            new Span(400, 2000, Surface.Water),
        },
        props);

    /// <summary>Time (from the start of the slide) when the puffin reaches the sweet spot.</summary>
    public static double ArrivalTime(Course course, double friction)
    {
        var t = new Throw(course, friction);
        t.Start();
        while (t.X < Throw.SweetX) t.Step();
        return t.Time;
    }

    /// <summary>Starts a throw and swings so the oar meets the puffin <paramref name="offsetSeconds"/> after it reaches the sweet spot.</summary>
    public static Throw SwingAt(Course course, double offsetSeconds, double friction = 0.1)
    {
        double swingAt = ArrivalTime(course, friction) - Throw.ContactDelay + offsetSeconds;
        var t = new Throw(course, friction);
        t.Start();
        while (t.Time < swingAt - 1e-9) t.Step();
        t.Swing();
        while (t.Phase == Phase.Sliding) t.Step();
        return t;
    }
}
