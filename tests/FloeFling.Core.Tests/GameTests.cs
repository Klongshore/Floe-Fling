using FloeFling.Core;
using FloeFling.Core.Graphics;
using Moq;

namespace FloeFling.Core.Tests;

[TestClass]
public class GameTests
{
    private static (Game Game, Mock<IRecordStore> Store, Mock<ISoundOut> Sound) Make(Records? records = null)
    {
        var store = new Mock<IRecordStore>();
        store.Setup(s => s.Load()).Returns(records ?? new Records());
        var sound = new Mock<ISoundOut>();
        sound.SetupProperty(s => s.SoundOn);
        sound.SetupProperty(s => s.MusicOn);
        var game = new Game(store.Object, sound.Object, () => 0.1, TestCourses.OpenWater());
        return (game, store, sound);
    }

    private static void PlayPerfectThrow(Game game)
    {
        double swingAt = TestCourses.ArrivalTime(game.Course, 0.1) - Throw.ContactDelay;
        game.KeyDown(GameKey.Action); // title -> play
        game.KeyDown(GameKey.Action); // send the puffin
        while (game.Throw.Time < swingAt - 1e-9) game.StepOnce();
        game.KeyDown(GameKey.Action); // swing
        for (int i = 0; i < 120 * 120 && !game.Throw.IsOver; i++) game.StepOnce();
    }

    [TestMethod]
    public void TitleScreen_ActionPressed_StartsPlayingWithThePuffinOnItsPerch()
    {
        var (game, _, _) = Make();

        game.KeyDown(GameKey.Action);

        Assert.AreEqual(Screen.Play, game.Screen);
        Assert.AreEqual(Phase.Perched, game.Throw.Phase);
    }

    [TestMethod]
    public void TitleScreen_EscapePressed_AsksToQuit()
    {
        var (game, _, _) = Make();

        game.KeyDown(GameKey.Escape);

        Assert.IsTrue(game.WantsQuit);
    }

    [TestMethod]
    public void WellTimedSwing_BearHitsThePuffin_PlaysTheThwack()
    {
        var (game, _, sound) = Make();

        PlayPerfectThrow(game);

        sound.Verify(s => s.Play(SoundId.Thwack), Times.Once);
        Assert.AreEqual(HitGrade.Perfect, game.Throw.Grade);
    }

    [TestMethod]
    public void PuffinStillOnTheChute_ActionPressed_NoWhooshAndTheSwingIsStillThere()
    {
        var (game, _, sound) = Make();
        game.KeyDown(GameKey.Action); // title -> play
        game.KeyDown(GameKey.Action); // send the puffin
        for (int i = 0; i < 60; i++) game.StepOnce();

        game.KeyDown(GameKey.Action);
        game.StepOnce();
        sound.Verify(s => s.Play(SoundId.Whoosh), Times.Never);

        while (!game.Throw.OverCue) game.StepOnce();
        game.KeyDown(GameKey.Action);
        game.StepOnce();
        sound.Verify(s => s.Play(SoundId.Whoosh), Times.Once);
    }

    [TestMethod]
    public void SlightlyEarlySwing_BladeWaitingForThePuffin_OarStaysDownUntilTheHit()
    {
        var (game, _, sound) = Make();
        double swingAt = TestCourses.ArrivalTime(game.Course, 0.1) - Throw.ContactDelay - 0.5;
        game.KeyDown(GameKey.Action);
        game.KeyDown(GameKey.Action);
        while (game.Throw.Time < swingAt) game.StepOnce();
        game.KeyDown(GameKey.Action);
        while (!game.Throw.BladeWaiting) game.StepOnce();

        while (game.Throw.BladeWaiting)
        {
            Assert.IsTrue(game.OarAngle() is < -20 and > -75, $"angle {game.OarAngle()}");
            game.StepOnce();
        }

        Assert.IsTrue(game.Throw.WasHit);
        sound.Verify(s => s.Play(SoundId.Thwack), Times.Once);
    }

    [TestMethod]
    public void ThrowFinishes_Record_SavesTheDistanceOnce()
    {
        var (game, store, _) = Make();

        PlayPerfectThrow(game);
        for (int i = 0; i < 50; i++) game.StepOnce();

        store.Verify(s => s.Save(It.Is<Records>(r => r.Throws == 1 && r.Best > 0)), Times.Once);
        Assert.AreEqual(1, game.LastPlace);
    }

    [TestMethod]
    public void BeatingAnEarlierBest_ThrowFinishes_PlaysTheFanfare()
    {
        var old = new Records();
        old.Add(5);
        var (game, _, sound) = Make(old);

        PlayPerfectThrow(game);

        sound.Verify(s => s.Play(SoundId.Fanfare), Times.Once);
    }

    [TestMethod]
    public void SoundIsOn_SKeyPressed_TurnsSoundOffAndSavesTheSetting()
    {
        var (game, store, sound) = Make();

        game.KeyDown(GameKey.ToggleSound);

        Assert.IsFalse(sound.Object.SoundOn);
        store.Verify(s => s.Save(It.Is<Records>(r => !r.SoundOn)), Times.Once);
    }

    [TestMethod]
    public void ThrowInTheAir_WindowLosesFocus_GamePauses()
    {
        var (game, _, _) = Make();
        game.KeyDown(GameKey.Action);
        game.KeyDown(GameKey.Action);

        game.PauseIfPlaying();
        double before = game.Throw.Time;
        game.Advance(0.05);

        Assert.IsTrue(game.Paused);
        Assert.AreEqual(before, game.Throw.Time, 1e-9);
    }

    [TestMethod]
    public void FinishedThrow_ActionPressedAfterResults_StartsAFreshThrow()
    {
        var (game, _, _) = Make();
        PlayPerfectThrow(game);
        for (int i = 0; i < 70; i++) game.Advance(1.0 / 60);

        game.KeyDown(GameKey.Action);

        Assert.AreEqual(Phase.Perched, game.Throw.Phase);
    }

    [TestMethod]
    [DataRow(99.9, Medal.None)]
    [DataRow(100.0, Medal.Bronze)]
    [DataRow(250.0, Medal.Silver)]
    [DataRow(300.0, Medal.Gold)]
    [DataRow(512.0, Medal.Aurora)]
    public void ADistance_MedalFor_GivesTheRightMedal(double distance, Medal expected)
    {
        Assert.AreEqual(expected, Game.MedalFor(distance));
    }

    [TestMethod]
    public void EveryScreen_Render_DrawsWithoutErrors()
    {
        var (game, _, _) = Make();
        var canvas = new Canvas(Game.ScreenWidth, Game.ScreenHeight);
        game.Render(canvas);
        game.KeyDown(GameKey.Help);
        game.Render(canvas);
        game.KeyDown(GameKey.Enter);
        PlayPerfectThrow(game);
        for (int i = 0; i < 70; i++) game.Advance(1.0 / 60);
        game.Render(canvas);

        Assert.IsTrue(game.ShowingResults);
        Assert.IsTrue(canvas.Pixels.Distinct().Count() > 20);
    }
}

[TestClass]
public class PngEncoderTests
{
    [TestMethod]
    public void IconCanvas_Encode_ProducesAPngWithTheRightSize()
    {
        var png = PngEncoder.Encode(PngEncoder.IconCanvas(32));

        CollectionAssert.AreEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, png.Take(8).ToArray());
        Assert.AreEqual(32, (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19]);
    }
}
