using FloeFling.Core;

namespace FloeFling.Core.Tests;

/// <summary>Holds the swing to a fair amount of time, from the slipperiest chute to the slowest.</summary>
[TestClass]
public class SwingTimingTests
{
    private const double StepMs = 1000 * Throw.Dt;

    /// <summary>The grade for a press at every moment of the slide, one entry per physics step.</summary>
    private static List<HitGrade> GradesByPressTime(double friction)
    {
        var course = TestCourses.OpenWater();
        var grades = new List<HitGrade>();
        for (int n = 0; ; n++)
        {
            var t = new Throw(course, friction);
            t.Start();
            for (int i = 0; i < n && !t.IsOver; i++) t.Step();
            if (t.IsOver) return grades;
            t.Swing();
            while (t.Phase == Phase.Sliding) t.Step();
            grades.Add(t.Grade);
        }
    }

    private static double Milliseconds(IEnumerable<HitGrade> grades, HitGrade atLeast) =>
        grades.Count(g => g >= atLeast) * StepMs;

    /// <summary>Swings a set time after the gold strip lights up, like someone who only reacts to it.</summary>
    private static Throw SwingAfterCue(double seconds, double friction)
    {
        var t = new Throw(TestCourses.OpenWater(), friction);
        t.Start();
        while (!t.OverCue) t.Step();
        for (int i = 0; i < (int)Math.Round(seconds / Throw.Dt); i++) t.Step();
        t.Swing();
        while (t.Phase == Phase.Sliding) t.Step();
        return t;
    }

    [TestMethod]
    [DataRow(0.04)]
    [DataRow(0.11)]
    [DataRow(0.18)]
    public void AnyChute_PressAtEveryMoment_GoodHitsLastAtLeast400Ms(double friction)
    {
        double ms = Milliseconds(GradesByPressTime(friction), HitGrade.Good);

        Assert.IsTrue(ms is >= 400 and <= 500, $"{ms:0} ms");
    }

    [TestMethod]
    [DataRow(0.04)]
    [DataRow(0.11)]
    [DataRow(0.18)]
    public void AnyChute_PressAtEveryMoment_PerfectStaysShortEnoughToTakeSkill(double friction)
    {
        double ms = Milliseconds(GradesByPressTime(friction), HitGrade.Perfect);

        Assert.IsTrue(ms is >= 60 and <= 95, $"{ms:0} ms");
    }

    [TestMethod]
    [DataRow(0.25, 0.04)]
    [DataRow(0.31, 0.11)]
    [DataRow(0.38, 0.18)]
    public void StripLightsUp_PressedAfterAnOrdinaryReaction_LandsAGoodHitOrBetter(double reaction, double friction)
    {
        var t = SwingAfterCue(reaction, friction);

        Assert.IsTrue(t.Grade >= HitGrade.Good, $"{t.Grade}");
    }

    [TestMethod]
    public void PuffinOnTheChute_SwingPressed_IsIgnoredAndTheSwingIsKept()
    {
        var t = new Throw(TestCourses.OpenWater());
        t.Start();
        while (t.X < Throw.ChuteTopX + 3) t.Step();

        Assert.IsFalse(t.Swing());

        while (!t.OverCue) t.Step();
        Assert.IsTrue(t.Swing());
    }

    [TestMethod]
    public void SwingHalfASecondEarly_PuffinRunsIntoTheWaitingBlade_ThinHighHitNotAMiss()
    {
        var t = TestCourses.SwingAt(TestCourses.OpenWater(), -0.5);

        Assert.AreEqual(HitGrade.Thin, t.Grade);
        Assert.IsTrue(t.LaunchAngle > 60, $"angle {t.LaunchAngle}");
    }

    [TestMethod]
    public void PuffinSlidesPastWithNoSwing_Miss_IsNotCalledEarly()
    {
        var t = new Throw(TestCourses.OpenWater());
        t.Start();
        t.RunToEnd();

        Assert.AreEqual(HitGrade.Miss, t.Grade);
        Assert.IsFalse(t.MissedEarly);
    }

    [TestMethod]
    public void SlipperyAndSlowChutes_PuffinReachesTheBear_PassesAtNearlyTheSameSpeed()
    {
        double SpeedAtBear(double friction)
        {
            var t = new Throw(TestCourses.OpenWater(), friction);
            t.Start();
            while (t.X < Throw.SweetX) t.Step();
            return t.Vx;
        }

        Assert.AreEqual(SpeedAtBear(0.04), SpeedAtBear(0.18), 0.6);
    }

    [TestMethod]
    public void BetterGrades_LaunchSpeed_KeepsRisingAndTopsOutWhereItUsedTo()
    {
        var course = TestCourses.OpenWater();
        double thin = TestCourses.SwingAt(course, -0.3).LaunchSpeed;
        double good = TestCourses.SwingAt(course, -0.18).LaunchSpeed;
        double great = TestCourses.SwingAt(course, -0.08).LaunchSpeed;
        double perfect = TestCourses.SwingAt(course, 0).LaunchSpeed;

        Assert.IsTrue(thin < good && good < great && great < perfect, $"{thin:0} {good:0} {great:0} {perfect:0}");
        Assert.AreEqual(43.5, perfect, 1.0); // version 1.0 topped out at 43 to 44 m/s, so old best throws still compare
    }
}
