using FloeFling.Core;

namespace FloeFling.Core.Tests;

[TestClass]
public class CourseTests
{
    [TestMethod]
    public void SameSeed_Generate_GivesTheSameLayout()
    {
        var a = Course.Generate(42);
        var b = Course.Generate(42);

        CollectionAssert.AreEqual(a.Spans.ToList(), b.Spans.ToList());
        CollectionAssert.AreEqual(a.Props.Select(p => (p.Kind, p.X, p.Y)).ToList(), b.Props.Select(p => (p.Kind, p.X, p.Y)).ToList());
    }

    [TestMethod]
    public void GeneratedCourse_Spans_AlternateWaterAndIceWithNoGaps()
    {
        var c = Course.Generate();

        for (int i = 1; i < c.Spans.Count; i++)
        {
            Assert.AreEqual(c.Spans[i - 1].End, c.Spans[i].Start, 1e-9);
            Assert.AreNotEqual(c.Spans[i - 1].Kind, c.Spans[i].Kind);
        }
    }

    [TestMethod]
    public void PointsOnTheCourse_SurfaceAt_ReportsShelfWaterAndPackIce()
    {
        var c = TestCourses.LongFloe();

        Assert.AreEqual(Surface.Ice, c.SurfaceAt(0));
        Assert.AreEqual(Surface.Water, c.SurfaceAt(50));
        Assert.AreEqual(Surface.Ice, c.SurfaceAt(250));
        Assert.AreEqual(Surface.Ice, c.SurfaceAt(5000));
    }
}

[TestClass]
public class RecordsTests
{
    [TestMethod]
    public void NoRecordsYet_AddAThrow_ItBecomesTheBest()
    {
        var r = new Records();

        Assert.AreEqual(1, r.Add(123.46));
        Assert.AreEqual(123.5, r.Best, 1e-9);
        Assert.AreEqual(1, r.Throws);
    }

    [TestMethod]
    public void FullTopList_AddAShortThrow_ItIsLeftOut()
    {
        var r = new Records();
        foreach (var d in new[] { 300.0, 250, 200, 150, 100 }) r.Add(d);

        Assert.AreEqual(0, r.Add(50));
        Assert.AreEqual(Records.TopCount, r.Top.Count);
        Assert.AreEqual(100, r.Top[^1], 1e-9);
    }

    [TestMethod]
    public void FullTopList_AddAMiddleThrow_ItSlotsInAndTheShortestDrops()
    {
        var r = new Records();
        foreach (var d in new[] { 300.0, 250, 200, 150, 100 }) r.Add(d);

        Assert.AreEqual(3, r.Add(220));
        CollectionAssert.AreEqual(new[] { 300.0, 250, 220, 200, 150 }, r.Top.ToArray());
    }

    [TestMethod]
    public void SavedRecords_ParseTheText_GetsEverythingBack()
    {
        var r = new Records { SoundOn = false, MusicOn = true };
        r.Add(310.2);
        r.Add(98.7);

        var back = Records.Parse(r.Serialize());

        CollectionAssert.AreEqual(r.Top.ToArray(), back.Top.ToArray());
        Assert.AreEqual(2, back.Throws);
        Assert.IsFalse(back.SoundOn);
        Assert.IsTrue(back.MusicOn);
    }

    [TestMethod]
    public void DamagedFile_Parse_SkipsTheBadLines()
    {
        var back = Records.Parse("top1=abc\ntop2=55.5\nsound=x\nnonsense\n");

        CollectionAssert.AreEqual(new[] { 55.5 }, back.Top.ToArray());
        Assert.IsTrue(back.SoundOn);
    }
}
