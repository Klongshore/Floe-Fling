using FloeFling.Core;

namespace FloeFling.Core.Tests;

[TestClass]
public class ThrowTests
{
    [TestMethod]
    public void PuffinStillOnItsPerch_SwingPressed_NothingHappens()
    {
        var t = new Throw(TestCourses.OpenWater());

        Assert.IsFalse(t.Swing());
        Assert.AreEqual(Phase.Perched, t.Phase);
    }

    [TestMethod]
    public void PuffinPerched_ActPressed_PuffinStartsSliding()
    {
        var t = new Throw(TestCourses.OpenWater());

        Assert.IsTrue(t.Act());

        Assert.AreEqual(Phase.Sliding, t.Phase);
        CollectionAssert.Contains(t.TakeEvents(), ThrowEvent.Slide);
    }

    [TestMethod]
    public void SwingTimedToTheSweetSpot_Contact_PerfectHitAtFullPower()
    {
        var t = TestCourses.SwingAt(TestCourses.OpenWater(), 0);

        Assert.AreEqual(HitGrade.Perfect, t.Grade);
        Assert.AreEqual(Phase.Flying, t.Phase);
        Assert.IsTrue(t.LaunchSpeed > Throw.MaxHitSpeed * 0.9, $"speed {t.LaunchSpeed}");
        Assert.AreEqual(38, t.LaunchAngle, 6);
    }

    [TestMethod]
    public void EarlyAndLateSwings_Contact_EarlyGoesHigherAndLateGoesFlatter()
    {
        var early = TestCourses.SwingAt(TestCourses.OpenWater(), -0.15);
        var late = TestCourses.SwingAt(TestCourses.OpenWater(), 0.15);

        Assert.IsTrue(early.WasHit && late.WasHit);
        Assert.IsTrue(early.LaunchAngle > 45, $"early {early.LaunchAngle}");
        Assert.IsTrue(late.LaunchAngle < 30, $"late {late.LaunchAngle}");
    }

    [TestMethod]
    public void SwingWayTooEarly_Contact_CountsAsAMiss()
    {
        var t = TestCourses.SwingAt(TestCourses.OpenWater(), -1.0);

        Assert.AreEqual(HitGrade.Miss, t.Grade);
        Assert.IsTrue(t.MissedEarly);
        Assert.IsFalse(t.WasHit);
    }

    [TestMethod]
    public void NoSwingAtAll_PuffinSlidesPast_MissAndAShortSlide()
    {
        var t = new Throw(TestCourses.OpenWater(), 0.1);
        t.Start();

        t.RunToEnd();

        Assert.AreEqual(HitGrade.Miss, t.Grade);
        Assert.IsTrue(t.IsOver);
        Assert.IsTrue(t.Distance < Course.ShelfEnd, $"distance {t.Distance}");
    }

    [TestMethod]
    public void PuffinInTheAirWithFlaps_Flap_GainsLiftAndSpendsAFlap()
    {
        var t = new Throw(TestCourses.OpenWater());
        t.PlaceInFlight(100, 20, 20, -10, flaps: 2);

        Assert.IsTrue(t.Flap());

        Assert.AreEqual(1, t.FlapsLeft);
        Assert.AreEqual(Throw.FlapLift, t.Vy, 1e-9);
    }

    [TestMethod]
    public void NoFlapsLeft_Flap_DoesNothing()
    {
        var t = new Throw(TestCourses.OpenWater());
        t.PlaceInFlight(100, 20, 20, -10, flaps: 0);

        Assert.IsFalse(t.Flap());
        Assert.AreEqual(-10, t.Vy, 1e-9);
    }

    [TestMethod]
    public void SteepDropIntoWater_Landing_EndsInASplash()
    {
        var t = new Throw(TestCourses.OpenWater());
        t.PlaceInFlight(200, 1, 5, -20, flaps: 0);

        t.RunToEnd();

        Assert.AreEqual(EndReason.Splash, t.EndReason);
        Assert.AreEqual(0, t.Skips);
    }

    [TestMethod]
    public void FastLowLandingOnWater_Landing_SkipsOffTheSurface()
    {
        var t = new Throw(TestCourses.OpenWater());
        t.PlaceInFlight(200, 0.5, 25, -4, flaps: 0);

        for (int i = 0; i < 30; i++) t.Step();

        Assert.AreEqual(1, t.Skips);
        Assert.AreEqual(Phase.Flying, t.Phase);
        Assert.IsTrue(t.Vy > 0);
    }

    [TestMethod]
    public void SleepingSealBelow_Landing_BouncesHighOffTheSeal()
    {
        var seal = new Prop(PropKind.Seal, 150);
        var t = new Throw(TestCourses.LongFloe(seal));
        t.PlaceInFlight(150, 0.5, 15, -8, flaps: 0);

        for (int i = 0; i < 20; i++) t.Step();

        Assert.IsTrue(seal.Used);
        Assert.AreEqual(1, t.SealBounces);
        Assert.IsTrue(t.Vy >= 10, $"vy {t.Vy}");
    }

    [TestMethod]
    public void SnowDriftAhead_SkiddingIntoIt_StopsDead()
    {
        var t = new Throw(TestCourses.LongFloe(new Prop(PropKind.Drift, 160)));
        t.PlaceInFlight(140, 0.2, 12, -1, flaps: 0);

        t.RunToEnd();

        Assert.AreEqual(EndReason.Drift, t.EndReason);
        Assert.AreEqual(160, t.X, 2.5);
    }

    [TestMethod]
    public void SlowSkidOnALongFloe_Sliding_StopsOnTheIce()
    {
        var t = new Throw(TestCourses.LongFloe());
        t.PlaceInFlight(120, 0.2, 8, -1, flaps: 0);

        t.RunToEnd();

        Assert.AreEqual(EndReason.Stopped, t.EndReason);
        Assert.IsTrue(t.X is > 120 and < 400);
    }

    [TestMethod]
    public void SandEelInThePath_FlyingThroughIt_CatchesItForAnExtraFlap()
    {
        var eel = new Prop(PropKind.Eel, 105, 20);
        var t = new Throw(TestCourses.OpenWater(eel));
        t.PlaceInFlight(100, 20, 20, 0, flaps: 1);

        for (int i = 0; i < 60; i++) t.Step();

        Assert.IsTrue(eel.Used);
        Assert.AreEqual(1, t.EelsCaught);
        Assert.AreEqual(2, t.FlapsLeft);
    }

    [TestMethod]
    public void PerfectSwingOnTheRealCourse_RunToEnd_GoesPastTheBronzeMark()
    {
        var t = TestCourses.SwingAt(Course.Generate(), 0);

        t.RunToEnd();

        Assert.IsTrue(t.IsOver);
        Assert.IsTrue(t.Distance >= 100, $"distance {t.Distance}");
    }
}
