using System.Globalization;
using FloeFling.Core.Graphics;

namespace FloeFling.Core;

public enum GameKey { Action, Enter, Escape, Help, ToggleSound, ToggleMusic, Pause, Restart }

public enum Screen { Title, Help, Play }

public enum Medal { None, Bronze, Silver, Gold, Aurora }

/// <summary>
/// The whole game: title, help, and throwing. The host feeds it time and input and shows
/// the 480x270 picture it draws.
/// </summary>
public sealed class Game
{
    public const int ScreenWidth = 480;
    public const int ScreenHeight = 270;
    public const double PxPerMetre = 4;
    private const int BaseGroundY = 232;
    private const double StartCamX = -34;

    private readonly IRecordStore _store;
    private readonly ISoundOut _sound;
    private readonly Func<double> _chuteFriction;
    private readonly List<Particle> _particles = new();
    private readonly Random _fx = new(7);

    private double _acc;
    private double _clock;
    private double _camX = StartCamX;
    private double _lift;
    private double _doneTime;
    private bool _recorded;
    private string _popup = "";
    private double _popupTime = 99;
    private int _popupColor;
    private Screen _helpReturn = Screen.Title;
    private double _sealBounceTime = 99;
    private Prop? _lastSeal;
    private double _previousBest;
    private double _meetX = Throw.SweetX;

    public Game(IRecordStore store, ISoundOut sound, Func<double>? chuteFriction = null, Course? course = null)
    {
        _store = store;
        _sound = sound;
        var rng = new Random();
        _chuteFriction = chuteFriction ?? (() => 0.04 + rng.NextDouble() * 0.14);
        Course = course ?? Course.Generate();
        Records = store.Load();
        _sound.SoundOn = Records.SoundOn;
        _sound.MusicOn = Records.MusicOn;
        Throw = new Throw(Course, _chuteFriction());
    }

    public Course Course { get; }
    public Records Records { get; }
    public Throw Throw { get; private set; }
    public Screen Screen { get; private set; } = Screen.Title;
    public bool Paused { get; private set; }
    public bool WantsQuit { get; private set; }

    /// <summary>Place of the last finished throw in the top list (1 = new best, 0 = not in the list).</summary>
    public int LastPlace { get; private set; }

    public bool ShowingResults => Screen == Screen.Play && Throw.IsOver && _doneTime > 0.9;

    /// <summary>Where the bear stands (its feet), in metres.</summary>
    public const double BearFeetX = -6.5;

    public static Medal MedalFor(double distance) => distance switch
    {
        >= 400 => Medal.Aurora,
        >= 300 => Medal.Gold,
        >= 200 => Medal.Silver,
        >= 100 => Medal.Bronze,
        _ => Medal.None,
    };

    // ---------------------------------------------------------------- input

    public void KeyDown(GameKey key)
    {
        switch (key)
        {
            case GameKey.ToggleSound:
                Records.SoundOn = !Records.SoundOn;
                _sound.SoundOn = Records.SoundOn;
                _store.Save(Records);
                _sound.Play(SoundId.Click);
                return;
            case GameKey.ToggleMusic:
                Records.MusicOn = !Records.MusicOn;
                _sound.MusicOn = Records.MusicOn;
                _store.Save(Records);
                _sound.Play(SoundId.Click);
                return;
        }

        switch (Screen)
        {
            case Screen.Title:
                if (key is GameKey.Action or GameKey.Enter) StartPlaying();
                else if (key == GameKey.Help) OpenHelp();
                else if (key == GameKey.Escape) WantsQuit = true;
                break;
            case Screen.Help:
                _sound.Play(SoundId.Click);
                Screen = _helpReturn;
                break;
            case Screen.Play:
                PlayKey(key);
                break;
        }
    }

    private void PlayKey(GameKey key)
    {
        if (key == GameKey.Escape)
        {
            _sound.Play(SoundId.Click);
            Paused = false;
            NewThrow();
            Screen = Screen.Title;
            return;
        }
        if (key == GameKey.Help)
        {
            Paused = true;
            OpenHelp();
            return;
        }
        if (key == GameKey.Restart)
        {
            Paused = false;
            NewThrow();
            return;
        }
        if (key == GameKey.Pause)
        {
            if (!Throw.IsOver) Paused = !Paused;
            return;
        }
        if (Paused)
        {
            if (key is GameKey.Action or GameKey.Enter) Paused = false;
            return;
        }
        if (Throw.IsOver)
        {
            if (key is GameKey.Action or GameKey.Enter && _doneTime > 0.5) NewThrow();
            return;
        }
        if (key == GameKey.Action) Throw.Act();
    }

    public void MouseDown(int x, int y, bool right)
    {
        if (right) return;
        KeyDown(GameKey.Action);
    }

    public void MouseMove(int x, int y) { }

    public void Wheel(int notches) { }

    /// <summary>Called when the window loses focus.</summary>
    public void PauseIfPlaying()
    {
        if (Screen == Screen.Play && !Throw.IsOver && Throw.Phase != Phase.Perched) Paused = true;
    }

    private void OpenHelp()
    {
        _sound.Play(SoundId.Click);
        _helpReturn = Screen == Screen.Help ? Screen.Title : Screen;
        Screen = Screen.Help;
    }

    private void StartPlaying()
    {
        _sound.Play(SoundId.Click);
        Screen = Screen.Play;
        Paused = false;
        NewThrow();
    }

    public void NewThrow()
    {
        Throw = new Throw(Course, _chuteFriction());
        _recorded = false;
        _doneTime = 0;
        _popupTime = 99;
        _particles.Clear();
        _camX = StartCamX;
        _lift = 0;
        _sealBounceTime = 99;
        _lastSeal = null;
        LastPlace = 0;
    }

    // ---------------------------------------------------------------- time

    public void Advance(double seconds)
    {
        seconds = Math.Clamp(seconds, 0, 0.1);
        _clock += seconds;
        if (Screen != Screen.Play || Paused) return;

        _acc += seconds;
        while (_acc >= Throw.Dt)
        {
            _acc -= Throw.Dt;
            StepOnce();
        }
        if (Throw.IsOver) _doneTime += seconds;
        UpdateEffects(seconds);
    }

    /// <summary>Runs exactly one physics step (used by Advance, tests and the snapshot tool).</summary>
    public void StepOnce()
    {
        Throw.Step();
        SprayPowder();
        foreach (var ev in Throw.TakeEvents()) OnEvent(ev);
        if (Throw.IsOver && !_recorded) Record();
    }

    private void Record()
    {
        _recorded = true;
        _previousBest = Records.Best;
        double d = Throw.Distance;
        LastPlace = Records.Add(d);
        _store.Save(Records);
        if (LastPlace == 1 && Records.Throws > 1) _sound.Play(SoundId.Fanfare);
        else if (MedalFor(d) != Medal.None) _sound.Play(SoundId.Medal);
    }

    private void Popup(string text, int color)
    {
        _popup = text;
        _popupColor = color;
        _popupTime = 0;
    }

    private void OnEvent(ThrowEvent ev)
    {
        var t = Throw;
        switch (ev)
        {
            case ThrowEvent.Slide:
                _sound.Play(SoundId.Slide);
                break;
            case ThrowEvent.Swing:
                _sound.Play(SoundId.Whoosh);
                break;
            case ThrowEvent.Hit:
                _sound.Play(SoundId.Thwack);
                Burst(t.X, t.Y + 1.2, 14, Canvas.Hex(0xFFFFFF), 10, 1.2);
                Burst(t.X, t.Y + 1.2, 5, Canvas.Hex(0x15161C), 7, 1.5);
                switch (t.Grade)
                {
                    case HitGrade.Perfect: Popup("PERFECT SWING!", Canvas.Hex(0xFFE066)); break;
                    case HitGrade.Great: Popup("GREAT HIT!", Canvas.Hex(0x9BF0C8)); break;
                    case HitGrade.Good: Popup("GOOD HIT", Canvas.Hex(0xE6F2FF)); break;
                    default: Popup("THIN HIT...", Canvas.Hex(0xC9D3DE)); break;
                }
                break;
            case ThrowEvent.Miss:
                Popup("MISSED!", Canvas.Hex(0xFF9A8A));
                break;
            case ThrowEvent.Bounce:
                _sound.Play(SoundId.Bounce);
                Burst(t.X, 0.2, 6, Canvas.Hex(0xF2F8FF), 5, 0.8);
                break;
            case ThrowEvent.Skip:
                _sound.Play(SoundId.Skip);
                Burst(t.X, 0.1, 7, Canvas.Hex(0x9ED6F5), 6, 0.9);
                Popup(t.Skips > 1 ? $"SKIP X{t.Skips}!" : "SKIP!", Canvas.Hex(0x9ED6F5));
                break;
            case ThrowEvent.Splash:
                _sound.Play(SoundId.Splash);
                Burst(t.X, 0.1, 22, Canvas.Hex(0xBFE7FF), 9, 1.3);
                Burst(t.X, 0.1, 8, Canvas.Hex(0xFFFFFF), 6, 1.0);
                break;
            case ThrowEvent.Flap:
                _sound.Play(SoundId.Flap);
                Burst(t.X - 0.5, t.Y + 1.5, 3, Canvas.Hex(0x15161C), 3, 0.7);
                break;
            case ThrowEvent.Eel:
                _sound.Play(SoundId.Eel);
                Burst(t.X, t.Y + 1.5, 8, Canvas.Hex(0xD9E6EE), 5, 0.6);
                Popup("SAND EEL! +1 FLAP", Canvas.Hex(0xBFE8FF));
                break;
            case ThrowEvent.Seal:
                _sound.Play(SoundId.Boing);
                _sealBounceTime = 0;
                _lastSeal = Course.Props.Where(p => p.Kind == PropKind.Seal && p.Used)
                    .OrderBy(p => Math.Abs(p.X - t.X)).FirstOrDefault();
                Popup("SEAL BOUNCE!", Canvas.Hex(0xFFD08A));
                break;
            case ThrowEvent.Drift:
                _sound.Play(SoundId.Thud);
                Burst(t.X, 0.8, 18, Canvas.Hex(0xF7FBFF), 7, 1.0);
                break;
            case ThrowEvent.Stopped:
                _sound.Play(SoundId.Bounce);
                break;
        }
    }

    private void Burst(double x, double y, int count, int color, double speed, double life)
    {
        for (int i = 0; i < count; i++)
        {
            double a = _fx.NextDouble() * Math.PI;
            double s = speed * (0.4 + _fx.NextDouble() * 0.8);
            _particles.Add(new Particle
            {
                X = x,
                Y = y,
                Vx = Math.Cos(a) * s + Throw.Vx * 0.15,
                Vy = Math.Sin(a) * s,
                Life = life * (0.6 + _fx.NextDouble() * 0.6),
                Color = color,
            });
        }
    }

    private void SprayPowder()
    {
        if (Throw.Phase != Phase.Sliding || Throw.X is < Throw.PowderStartX or > Throw.PowderEndX) return;
        if (_fx.NextDouble() < 0.35) Burst(Throw.X + 2.5, 0.3, 1, White, 5, 0.45);
    }

    private void UpdateEffects(double dt)
    {
        _popupTime += dt;
        _sealBounceTime += dt;
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Age += dt;
            p.Vy -= 14 * dt;
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            if (p.Age >= p.Life) _particles.RemoveAt(i);
        }

        // Camera keeps the puffin in the left part of the view and lifts to follow it up.
        var t = Throw;
        double targetX = Math.Max(StartCamX, t.X - 40);
        double follow = Math.Min(1, dt * 7);
        _camX += (targetX - _camX) * follow;
        if (_camX < targetX - 30) _camX = targetX - 30;
        double puffinPx = t.Y * PxPerMetre;
        double targetLift = Math.Max(0, puffinPx - (BaseGroundY - 60));
        _lift += (targetLift - _lift) * Math.Min(1, dt * 6);
    }

    private sealed class Particle
    {
        public double X, Y, Vx, Vy, Age, Life;
        public int Color;
    }

    // ---------------------------------------------------------------- drawing

    private int GroundY => BaseGroundY + (int)Math.Round(_lift);

    private int Sx(double wx) => (int)Math.Round((wx - _camX) * PxPerMetre);

    private int Sy(double wy) => GroundY - (int)Math.Round(wy * PxPerMetre);

    private static readonly int White = Canvas.Hex(0xFFFFFF);
    private static readonly int Ink = Canvas.Hex(0x0C1426);
    private static readonly int Pale = Canvas.Hex(0xDCE9F5);
    private static readonly int Gold = Canvas.Hex(0xFFD45C);

    public void Render(Canvas c)
    {
        if (Screen == Screen.Title)
        {
            // the title sits over the home shelf scene
            var saveCam = _camX;
            _camX = StartCamX;
            DrawWorld(c, idleScene: true);
            _camX = saveCam;
            DrawTitle(c);
            return;
        }
        if (Screen == Screen.Help)
        {
            DrawWorld(c, idleScene: _helpReturn == Screen.Title);
            DrawHelp(c);
            return;
        }
        DrawWorld(c, idleScene: false);
        DrawHud(c);
        if (ShowingResults) DrawResults(c);
        if (Paused) DrawPaused(c);
    }

    private void DrawWorld(Canvas c, bool idleScene)
    {
        DrawSky(c);
        DrawFarSea(c);
        DrawCourse(c);
        DrawMarkers(c);
        DrawProps(c);
        DrawBear(c, idleScene);
        DrawPuffin(c, idleScene);
        DrawParticles(c);
    }

    private static uint Hash(int n)
    {
        unchecked
        {
            uint h = (uint)n * 2654435761u;
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            return h;
        }
    }

    private void DrawSky(Canvas c)
    {
        int horizon = GroundY - 16;
        int top = Canvas.Hex(0x080C24), mid = Canvas.Hex(0x1B2A5A), low = Canvas.Hex(0x3E6F8F);
        for (int y = 0; y < Math.Min(ScreenHeight, horizon); y++)
        {
            double t = (y + _lift * 0.25) / (double)(BaseGroundY - 16 + _lift * 0.25);
            int col = t < 0.55 ? Canvas.Mix(top, mid, t / 0.55) : Canvas.Mix(mid, low, (t - 0.55) / 0.45);
            c.FillRect(0, y, ScreenWidth, 1, col);
        }

        // stars
        double shift = _camX * PxPerMetre * 0.03;
        for (int i = 0; i < 90; i++)
        {
            uint h = Hash(i + 101);
            int x = (int)((h % 960 - shift) % ScreenWidth);
            if (x < 0) x += ScreenWidth;
            int y = (int)((h >> 10) % 150) - (int)(-_lift * 0.25);
            y = (int)((h >> 10) % 150) + (int)(_lift * 0.25) - 20;
            if (y >= horizon - 6) continue;
            double tw = Math.Sin(_clock * (1 + (h % 7) * 0.3) + i);
            if (tw > -0.3) c.Blend(x, y, White, 0.35 + 0.4 * (tw + 0.3) / 1.3);
        }

        // aurora ribbons
        double ax = _camX * PxPerMetre * 0.05;
        int green = Canvas.Hex(0x4BE3A2), violet = Canvas.Hex(0x9C6BE6);
        for (int x = 0; x < ScreenWidth; x++)
        {
            double u = x + ax;
            double centre = 58 + 16 * Math.Sin(u * 0.018 + _clock * 0.25) + 9 * Math.Sin(u * 0.047 - _clock * 0.18) + _lift * 0.25;
            double strength = 0.55 + 0.45 * Math.Sin(u * 0.011 + _clock * 0.12);
            for (int k = 0; k < 34; k++)
            {
                int y = (int)(centre - k);
                if (y < 0 || y >= horizon) continue;
                double f = k / 34.0;
                double a = (k < 3 ? k / 3.0 : 1 - f) * 0.32 * strength;
                c.Blend(x, y, Canvas.Mix(green, violet, f * 1.2), a);
            }
        }

        // far glaciers
        double fx = _camX * PxPerMetre * 0.1;
        int snow = Canvas.Hex(0xB9CCE2), snowShade = Canvas.Hex(0x7F98B7), cap = Canvas.Hex(0xEAF2FB);
        for (int x = 0; x < ScreenWidth; x++)
        {
            double u = x + fx;
            double h = 14 + 9 * Math.Sin(u * 0.021) + 6 * Math.Sin(u * 0.057 + 1.3) + 4 * Math.Abs(Math.Sin(u * 0.13));
            int hy = horizon - (int)h;
            for (int y = Math.Max(0, hy); y < horizon && y < ScreenHeight; y++)
            {
                double slope = Math.Cos(u * 0.021) + Math.Cos(u * 0.057 + 1.3);
                int col = y < hy + 2 ? cap : slope > 0.3 ? snowShade : snow;
                c.Set(x, y, col);
            }
        }

        // mid-distance icebergs
        double mx = _camX * PxPerMetre * 0.35;
        int bergLight = Canvas.Hex(0xE4F0FA), bergShade = Canvas.Hex(0xA4C3DF);
        int cell = 260;
        int first = (int)Math.Floor((mx - 80) / cell);
        for (int k = first; k < first + 4; k++)
        {
            uint h = Hash(k * 7 + 3);
            if (h % 3 == 0) continue;
            double bx = k * cell + (h % 120) - mx;
            int w = 50 + (int)(h % 60), ht = 22 + (int)((h >> 8) % 30);
            int peak = (int)((h >> 4) % (uint)(w / 2)) + w / 4;
            var pts = new List<(double, double)>
            {
                (bx, horizon + 1), (bx + w * 0.15, horizon - ht * 0.5), (bx + peak, horizon - ht),
                (bx + peak + w * 0.12, horizon - ht * 0.75), (bx + w * 0.85, horizon - ht * 0.35), (bx + w, horizon + 1),
            };
            c.FillPoly(pts, bergLight);
            var shade = new List<(double, double)>
            {
                (bx + peak, horizon - ht), (bx + peak + w * 0.12, horizon - ht * 0.75), (bx + w * 0.85, horizon - ht * 0.35),
                (bx + w, horizon + 1), (bx + peak + 3, horizon + 1),
            };
            c.FillPoly(shade, bergShade);
        }
    }

    private void DrawFarSea(Canvas c)
    {
        int horizon = GroundY - 16;
        int far = Canvas.Hex(0x2F6488), near = Canvas.Hex(0x0F2C48);
        for (int y = Math.Max(0, horizon); y < ScreenHeight; y++)
        {
            double t = (y - horizon) / (double)Math.Max(1, ScreenHeight - horizon);
            c.FillRect(0, y, ScreenWidth, 1, Canvas.Mix(far, near, t));
        }
        // glints on the water, moving slower near the horizon
        int glint = Canvas.Hex(0x7FB4D6);
        for (int i = 0; i < 60; i++)
        {
            uint h = Hash(i + 999);
            int row = (int)(h % 40);
            int y = horizon + 2 + row * Math.Max(1, ScreenHeight - horizon) / 42;
            if (y >= ScreenHeight || Math.Abs(y - GroundY) < 3) continue;
            double depth = 0.3 + 0.9 * row / 40.0;
            double x = ((h >> 6) % 1200) - _camX * PxPerMetre * depth + Math.Sin(_clock * 0.8 + i) * 3;
            int xi = (int)(((x % 600) + 600) % 600) - 60;
            int len = 2 + (int)(row / 8);
            c.BlendRect(xi, y, len, 1, glint, 0.45);
        }
    }

    private void DrawCourse(Canvas c)
    {
        double left = _camX - 4, right = _camX + ScreenWidth / PxPerMetre + 4;
        int gy = GroundY;
        int top = Canvas.Hex(0xF4F9FF), face = Canvas.Hex(0xA9D3EE), faceDark = Canvas.Hex(0x6FA6CC), under = Canvas.Hex(0x1C4E73);
        int waterLine = Canvas.Hex(0x5E9CC6);

        // water surface line with little waves
        for (int x = 0; x < ScreenWidth; x++)
        {
            double wx = _camX + x / PxPerMetre;
            if (Course.SurfaceAt(wx) == Surface.Water || wx < Course.ShelfStart)
            {
                int wave = (int)Math.Round(Math.Sin(wx * 1.3 + _clock * 2.2) * 0.8);
                c.Set(x, gy + wave, waterLine);
                c.Blend(x, gy + 1 + wave, waterLine, 0.4);
            }
        }

        foreach (var s in Course.Spans)
        {
            if (s.Kind != Surface.Ice || s.End < left || s.Start > right) continue;
            bool home = s.Start <= Course.ShelfStart;
            int x0 = Sx(s.Start), x1 = Sx(s.End);
            int depth = home ? 18 : 6;
            // underwater bulk
            c.BlendRect(x0 + 2, gy + depth, x1 - x0 - 4, home ? 10 : 6, under, 0.6);
            c.FillRect(x0, gy + 1, x1 - x0, depth - 1, face);
            c.FillRect(x0 + 1, gy + depth - 2, x1 - x0 - 2, 2, faceDark);
            c.FillRect(x0 + 1, gy - 2, x1 - x0 - 2, 3, top);
            c.FillRect(x0, gy - 1, x1 - x0, 2, top);
            // cracks and sparkle
            for (int x = x0 + 4; x < x1 - 4; x += 9)
            {
                uint h = Hash((int)(s.Start * 10) + x - x0);
                if (h % 3 == 0) c.Set(x, gy + 2 + (int)(h % 3), faceDark);
                if (h % 5 == 0) c.Set(x + 2, gy - 2, Canvas.Hex(0xFFFFFF));
            }
        }

        DrawHome(c);
    }

    private void DrawHome(Canvas c)
    {
        int gy = GroundY;
        // puffin cliff: dark rocks with a grassy top and a burrow
        double cliffLeft = -42, cliffRight = Throw.ChuteTopX;
        int rock = Canvas.Hex(0x4A4F5E), rockLight = Canvas.Hex(0x6B7183), grass = Canvas.Hex(0x5E9B4E), grassLight = Canvas.Hex(0x86C267);
        int cx0 = Sx(cliffLeft), cx1 = Sx(cliffRight), ctop = Sy(Throw.PerchY);
        if (cx1 < -10) return;
        var cliff = new List<(double, double)>
        {
            (cx0 - 6, gy + 1), (cx0, ctop + 6), (cx0 + 6, ctop), (cx1 + 1, ctop), (cx1 + 3, ctop + 8), (cx1 + 8, gy + 1),
        };
        c.FillPoly(cliff, rock);
        for (int i = 0; i < 26; i++)
        {
            uint h = Hash(i + 4242);
            int x = cx0 + (int)(h % (uint)Math.Max(1, cx1 - cx0 + 4));
            int y = ctop + 4 + (int)((h >> 9) % (uint)Math.Max(1, gy - ctop - 4));
            c.FillRect(x, y, 3, 2, rockLight);
        }
        c.FillRect(cx0 + 4, ctop - 2, cx1 - cx0 - 3, 3, grass);
        for (int x = cx0 + 5; x < cx1; x += 3) c.Set(x, ctop - 3, grassLight);
        // burrow
        c.FillEllipse(cx0 + 22, ctop + 4, 6, 3, Canvas.Hex(0x1E2027));

        // the snow chute from the cliff top down to the shelf
        int sx0 = Sx(Throw.ChuteTopX), sx1 = Sx(Throw.ChuteBottomX);
        int snowTop = Canvas.Hex(0xF4F9FF), snowFace = Canvas.Hex(0xC4DDF0), groove = Canvas.Hex(0x8DB4D6);
        var chute = new List<(double, double)> { (sx0 - 2, ctop), (sx1 + 6, gy), (sx0 - 2, gy) };
        c.FillPoly(chute, snowFace);
        for (int x = sx0 - 2; x <= sx1 + 6; x++)
        {
            double t = (x - (sx0 - 2)) / (double)(sx1 + 8 - sx0);
            int y = (int)Math.Round(ctop + (gy - ctop) * t);
            c.FillRect(x, y, 1, 2, snowTop);
            c.Set(x, y + 2, groove);
        }

        // the soft powder that slows the puffin
        for (int x = Sx(Throw.PowderStartX); x <= Sx(Throw.PowderEndX); x++)
        {
            double wx = (x - Sx(Throw.PowderStartX)) / PxPerMetre;
            int h = 2 + (int)Math.Round(1.2 * Math.Abs(Math.Sin(wx * 1.9)));
            c.FillRect(x, gy - 1 - h, 1, h, (x & 3) == 0 ? snowFace : White);
        }
        DrawCue(c);
    }

    /// <summary>The gold strip that shows where the puffin should be when you press. It lights up at the right moment.</summary>
    private void DrawCue(Canvas c)
    {
        int gy = GroundY;
        int x0 = Sx(Throw.CueX - Throw.CueHalfWidth), x1 = Sx(Throw.CueX + Throw.CueHalfWidth);
        bool lit = Screen == Screen.Play && Throw.OverCue;
        int edge = Canvas.Hex(0x9A6A12), strip = lit ? Canvas.Hex(0xFFF3A8) : Canvas.Hex(0xE8B437);
        if (lit)
        {
            c.BlendRect(x0 - 10, gy - 30, x1 - x0 + 21, 30, Gold, 0.18);
            c.BlendRect(x0 - 3, gy - 34, x1 - x0 + 7, 34, Gold, 0.22);
        }
        c.FillRect(x0, gy - 2, x1 - x0 + 1, 5, strip);
        c.FillRect(x0, gy + 3, x1 - x0 + 1, 1, edge);
        if (Screen == Screen.Play && Throw.Phase is Phase.Perched or Phase.Sliding)
            PixelFont.DrawCentered(c, Sx(Throw.CueX), gy + 7, "SWING", lit ? Gold : Canvas.Hex(0x2A5C82), 1, lit ? Ink : null);
    }

    private void DrawMarkers(Canvas c)
    {
        double left = _camX - 10, right = _camX + ScreenWidth / PxPerMetre + 10;
        int gy = GroundY;
        int first = Math.Max(1, (int)Math.Floor(left / 50));
        for (int k = first; k * 50 <= right; k++)
        {
            double wx = k * 50;
            int x = Sx(wx);
            bool water = Course.SurfaceAt(wx) == Surface.Water;
            if (water)
            {
                int bob = (int)Math.Round(Math.Sin(_clock * 2 + k) * 1);
                c.FillCircle(x, gy - 1 + bob, 2, Canvas.Hex(0xE24C3B));
                c.FillRect(x - 2, gy - 1 + bob, 5, 1, White);
                c.FillRect(x, gy - 8 + bob, 1, 5, Canvas.Hex(0x2B2F3A));
            }
            else
            {
                c.FillRect(x, gy - 9, 1, 9, Canvas.Hex(0x2B2F3A));
                c.FillRect(x + 1, gy - 9, 4, 3, Canvas.Hex(0xE24C3B));
            }
            string label = (k * 50).ToString(CultureInfo.InvariantCulture) + "M";
            PixelFont.DrawCentered(c, x, gy - 19, label, Pale, 1, Ink);
        }

        double best = Records.Best;
        if (best > 0 && best >= left && best <= right)
        {
            int x = Sx(best);
            c.FillRect(x, gy - 16, 1, 16, Canvas.Hex(0x2B2F3A));
            c.FillRect(x + 1, gy - 16, 7, 5, Gold);
            c.FillRect(x + 1, gy - 12, 5, 1, Canvas.Hex(0xC99A22));
            PixelFont.DrawCentered(c, x, gy - 26, "BEST", Gold, 1, Ink);
        }
    }

    private void DrawProps(Canvas c)
    {
        double left = _camX - 10, right = _camX + ScreenWidth / PxPerMetre + 10;
        int gy = GroundY;
        foreach (var p in Course.Props)
        {
            if (p.X < left) continue;
            if (p.X > right) break;
            int x = Sx(p.X);
            switch (p.Kind)
            {
                case PropKind.Seal:
                    bool squish = p == _lastSeal && _sealBounceTime < 0.35;
                    var rows = squish ? Sprites.SealUp : Sprites.Seal;
                    int hop = p == _lastSeal && _sealBounceTime < 0.6 && !squish ? -(int)(Math.Sin(_sealBounceTime / 0.6 * Math.PI) * 3) : 0;
                    c.Sprite(x - 18, gy - 14 + hop + (squish ? 2 : 0), rows, Sprites.SealPalette, false, 2);
                    if (!p.Used && (int)(_clock * 0.7 + p.X) % 4 == 0)
                        PixelFont.Draw(c, x - 20, gy - 26 - (int)(_clock * 4 % 4), "Z", Canvas.Hex(0xB9C3CF));
                    break;
                case PropKind.Drift:
                    Sprites.DrawDrift(c, x, gy);
                    break;
                case PropKind.Eel:
                    if (!p.Used) Sprites.DrawEel(c, x, Sy(p.Y), _clock + p.X);
                    break;
            }
        }
    }

    /// <summary>The oar's angle in degrees (0 = pointing right, 90 = up) for the bear's current pose.</summary>
    public double OarAngle()
    {
        double ready = 140 + 4 * Math.Sin(_clock * 3);
        double s = Throw.SwingTime;
        if (s < 0) return ready;
        const double follow = -100;
        double contact = ContactAngle();
        if (s < Throw.ContactDelay)
        {
            double p = s / Throw.ContactDelay;
            return 140 + (contact - 140) * p * p;
        }
        if (Throw.ContactTime < 0) return contact; // swung early: the blade waits on the ice
        double after = s - Throw.ContactTime;
        if (after < 0.1) return contact + (follow - contact) * (after / 0.1);
        if (after < 0.9) return follow;
        if (after < 1.4)
        {
            double p = (after - 0.9) / 0.5;
            p = p * p * (3 - 2 * p);
            return follow + (ready - 360 - follow) * p + 0;
        }
        return ready;
    }

    /// <summary>The angle that puts the blade on the puffin, wherever in the oar's reach it is.</summary>
    private double ContactAngle()
    {
        if (Throw.ContactTime < 0 || !Throw.WasHit)
            _meetX = Math.Clamp(Throw.X, Throw.SweetX - Throw.Reach, Throw.SweetX + Throw.Reach);
        double dx = (_meetX - BearFeetX) * PxPerMetre + 24 - Sprites.BearShoulderX * 2;
        double dy = Sprites.Bear.Length * 2 - Sprites.BearShoulderY * 2 - 8;
        return -Math.Atan2(dy, dx) * 180 / Math.PI;
    }

    private void DrawBear(Canvas c, bool idle)
    {
        int feetX = Sx(BearFeetX), gy = GroundY;
        if (feetX < -40 || feetX > ScreenWidth + 40) return;
        int left = feetX - 24, top = gy - Sprites.Bear.Length * 2;
        double angle = OarAngle() * Math.PI / 180;
        double px = left + Sprites.BearShoulderX * 2, py = top + Sprites.BearShoulderY * 2;
        double dx = Math.Cos(angle), dy = -Math.Sin(angle);

        // the oar: a driftwood shaft with a broad blade
        int shaft = Canvas.Hex(0x8A5A2B), shaftDark = Canvas.Hex(0x5E3B1A), blade = Canvas.Hex(0xC48D52);
        bool behind = dx < -0.2;
        void Oar()
        {
            c.ThickLine(px - dx * 10, py - dy * 10, px + dx * 32, py + dy * 32, 3, shaft);
            c.ThickLine(px - dx * 10 + 1, py - dy * 10 + 1, px + dx * 32 + 1, py + dy * 32 + 1, 1, shaftDark);
            for (int w = -4; w <= 4; w++)
            {
                double ox = -dy * w * 0.8, oy = dx * w * 0.8;
                c.ThickLine(px + dx * 30 + ox, py + dy * 30 + oy, px + dx * 47 + ox, py + dy * 47 + oy, 1, Math.Abs(w) == 4 ? shaftDark : blade);
            }
        }
        if (behind) Oar();
        c.Sprite(left, top, Sprites.Bear, Sprites.BearPalette, false, 2);
        if (!behind) Oar();
        // paw and arm over the oar
        c.ThickLine(px, py, px + dx * 10, py + dy * 10, 6, Canvas.Hex(0xF4F7FB));
        c.FillCircle((int)Math.Round(px + dx * 12), (int)Math.Round(py + dy * 12), 3, Canvas.Hex(0xF4F7FB));
        c.FillCircle((int)Math.Round(px + dx * 12), (int)Math.Round(py + dy * 12) + 1, 1, Canvas.Hex(0xC5D3E2));
    }

    private void DrawPuffin(Canvas c, bool idle)
    {
        var t = Throw;
        double wx = idle ? Throw.PerchX : t.X, wy = idle ? Throw.PerchY : t.Y;
        int x = Sx(wx), y = Sy(wy);

        if (!idle && t.IsOver && t.EndReason == EndReason.Splash)
        {
            // bobbing in the water, only the head above the surface
            int bob = (int)Math.Round(Math.Sin(_clock * 3) * 1);
            int gy = GroundY;
            for (int r = 0; r < 5; r++)
                c.Sprite(x - 13, gy - 10 + bob + r * 2, new[] { Sprites.Puffin[r] }, Sprites.PuffinPalette, false, 2);
            int ring = (int)(_doneTime * 10) % 12;
            c.BlendRect(x - 14 - ring * 2, gy + 1, 3, 1, White, 0.6);
            c.BlendRect(x + 12 + ring * 2, gy + 1, 3, 1, White, 0.6);
            return;
        }
        if (!idle && t.IsOver && t.EndReason == EndReason.Drift)
        {
            // stuck head first in the drift, feet waving
            int wave = (int)Math.Round(Math.Sin(_clock * 10));
            c.SpriteRotated(x, GroundY - 20, Sprites.Puffin, Sprites.PuffinPalette, Math.PI, false, 2);
            Sprites.DrawDrift(c, x, GroundY);
            c.FillRect(x - 5 + wave, GroundY - 31, 3, 2, Canvas.Hex(0xF5822A));
            c.FillRect(x + 3 - wave, GroundY - 31, 3, 2, Canvas.Hex(0xF5822A));
            return;
        }

        bool flying = !idle && t.Phase == Phase.Flying;
        // shadow on the ice or water below a flying puffin
        if (flying && t.Y < 40)
        {
            double a = Math.Max(0.1, 0.45 - t.Y * 0.01);
            c.BlendRect(x - 8, GroundY - 1, 17, 2, Ink, a);
        }

        string[] rows = Sprites.Puffin;
        double angle = 0;
        double cy = y - 13;
        if (idle || t.Phase == Phase.Perched)
        {
            int bob = (int)Math.Round(Math.Abs(Math.Sin(_clock * 2.5)) * -1);
            c.Sprite(x - 13, y - 26 + bob * 2, rows, Sprites.PuffinPalette, false, 2);
            return;
        }
        switch (t.Phase)
        {
            case Phase.Sliding:
                angle = t.X >= Throw.ChuteTopX && t.X < Throw.ChuteBottomX ? -Math.PI / 2 - 0.69 + Math.PI : 0;
                if (t.X >= Throw.ChuteTopX)
                {
                    // belly first, beak forward
                    angle = -Math.PI / 2 + (t.X < Throw.ChuteBottomX ? -0.69 : 0);
                    cy = y - 8;
                }
                break;
            case Phase.Flying:
                if (t.SinceFlap < 0.45)
                {
                    rows = ((int)(t.SinceFlap / 0.07)) % 2 == 0 ? Sprites.PuffinWingUp : Sprites.PuffinWingDown;
                    angle = Math.Atan2(t.Vy, Math.Max(1, t.Vx)) * 0.6;
                }
                else angle = t.Spin;
                break;
            case Phase.Skidding:
                angle = -Math.PI / 2;
                cy = y - 8;
                break;
            case Phase.Done:
                angle = 0;
                if (t.EndReason == EndReason.Stopped && t.WasHit)
                {
                    // dizzy stars
                    for (int i = 0; i < 3; i++)
                    {
                        double a = _clock * 4 + i * 2.1;
                        c.FillRect(x + (int)(Math.Cos(a) * 10), y - 32 + (int)(Math.Sin(a) * 3), 2, 2, Gold);
                    }
                }
                break;
        }
        c.SpriteRotated(x, cy, rows, Sprites.PuffinPalette, angle, false, 2);
    }

    private void DrawParticles(Canvas c)
    {
        foreach (var p in _particles)
        {
            double a = 1 - p.Age / p.Life;
            int x = Sx(p.X), y = Sy(p.Y);
            c.Blend(x, y, p.Color, a);
            c.Blend(x + 1, y, p.Color, a * 0.7);
        }
    }

    // ---------------------------------------------------------------- overlays

    private static string Metres(double d) => d.ToString("0.0", CultureInfo.InvariantCulture) + " M";

    private static void Panel(Canvas c, int x, int y, int w, int h, double alpha = 0.72)
    {
        c.BlendRect(x, y, w, h, Ink, alpha);
        c.Rect(x, y, w, h, Canvas.Hex(0x5C7FA6));
    }

    private void DrawHud(Canvas c)
    {
        var t = Throw;
        Panel(c, 4, 4, 128, 30, 0.55);
        PixelFont.Draw(c, 9, 8, "DISTANCE", Canvas.Hex(0x9DB7CF));
        PixelFont.Draw(c, 9, 18, Metres(t.Distance), White, 2, Ink);

        Panel(c, ScreenWidth - 112, 4, 108, 20, 0.55);
        PixelFont.Draw(c, ScreenWidth - 107, 10, "BEST " + Metres(Records.Best), Gold, 1, Ink);

        if (t.WasHit && !t.IsOver)
        {
            PixelFont.Draw(c, 8, 40, "HEIGHT " + Math.Max(0, t.Y).ToString("0", CultureInfo.InvariantCulture) + " M", Pale, 1, Ink);
            double sp = Math.Sqrt(t.Vx * t.Vx + t.Vy * t.Vy);
            PixelFont.Draw(c, 8, 50, "SPEED " + sp.ToString("0", CultureInfo.InvariantCulture) + " M/S", Pale, 1, Ink);
            PixelFont.Draw(c, 8, 62, "FLAPS", Pale, 1, Ink);
            for (int i = 0; i < t.FlapsLeft && i < 9; i++)
                DrawWingIcon(c, 42 + i * 11, 61);
        }

        string hint = t.Phase switch
        {
            Phase.Perched => "SPACE OR CLICK: SEND THE PUFFIN DOWN",
            Phase.Sliding when t.OverCue => "SWING NOW!",
            Phase.Sliding when t.SwingTime < 0 && t.X < Throw.CueX => "PRESS WHEN THE PUFFIN IS ON THE GOLD STRIP",
            Phase.Flying when t.FlapsLeft > 0 => "PRESS TO FLAP",
            _ => "",
        };
        if (hint.Length > 0 && !Paused)
        {
            int w = PixelFont.Measure(hint) + 12;
            Panel(c, (ScreenWidth - w) / 2, ScreenHeight - 17, w, 13, 0.6);
            PixelFont.DrawCentered(c, ScreenWidth / 2, ScreenHeight - 14, hint, White);
        }

        if (_popupTime < 1.6)
        {
            double a = _popupTime < 1.1 ? 1 : 1 - (_popupTime - 1.1) / 0.5;
            int rise = (int)(_popupTime * 6);
            int col = Canvas.Mix(Ink, _popupColor, a);
            PixelFont.DrawCentered(c, ScreenWidth / 2, 74 - rise, _popup, col, 2, a > 0.5 ? Ink : null);
        }
    }

    private static void DrawWingIcon(Canvas c, int x, int y)
    {
        int k = Canvas.Hex(0x15161C), w = Canvas.Hex(0xF6F6F2);
        c.FillRect(x, y + 3, 8, 3, k);
        c.FillRect(x + 2, y + 1, 6, 2, k);
        c.FillRect(x + 5, y, 3, 1, k);
        c.FillRect(x + 1, y + 6, 6, 1, w);
    }

    private static int MedalColor(Medal m) => m switch
    {
        Medal.Bronze => Canvas.Hex(0xCD8740),
        Medal.Silver => Canvas.Hex(0xD3DCE6),
        Medal.Gold => Canvas.Hex(0xF5C842),
        Medal.Aurora => Canvas.Hex(0x5FF0B5),
        _ => Canvas.Hex(0x6B7A8C),
    };

    private void DrawResults(Canvas c)
    {
        var t = Throw;
        int w = 270, h = 132, x = (ScreenWidth - w) / 2, y = 64;
        Panel(c, x, y, w, h, 0.82);

        string title = t.Grade == HitGrade.Miss ? "THE OAR MISSED!" : t.EndReason switch
        {
            EndReason.Splash => "SPLASHDOWN!",
            EndReason.Drift => "STUCK IN A SNOW DRIFT!",
            _ => "SKIDDED TO A STOP",
        };
        PixelFont.DrawCentered(c, ScreenWidth / 2, y + 7, title, Pale);
        PixelFont.DrawCentered(c, ScreenWidth / 2, y + 20, Metres(t.Distance), White, 3, Ink);

        var medal = MedalFor(t.Distance);
        int mcol = MedalColor(medal);
        string mtext = medal switch
        {
            Medal.None => "NEXT MEDAL AT 100 M",
            Medal.Aurora => "AURORA MEDAL!",
            _ => medal.ToString().ToUpperInvariant() + " MEDAL",
        };
        int mw = PixelFont.Measure(mtext) + 14;
        int mx = ScreenWidth / 2 - mw / 2;
        if (medal != Medal.None)
        {
            c.FillCircle(mx + 3, y + 50, 4, mcol);
            c.FillCircle(mx + 3, y + 50, 2, Canvas.Shade(mcol, 0.8));
        }
        PixelFont.Draw(c, mx + 11, y + 47, mtext, mcol);

        if (LastPlace == 1 && t.Distance > 0)
        {
            bool blink = (int)(_clock * 3) % 2 == 0;
            string nb = _previousBest > 0 ? "NEW BEST! (WAS " + Metres(_previousBest) + ")" : "YOUR FIRST RECORD!";
            PixelFont.DrawCentered(c, ScreenWidth / 2, y + 61, nb, blink ? Gold : Canvas.Hex(0xFFF2C2));
        }
        else if (LastPlace > 1)
            PixelFont.DrawCentered(c, ScreenWidth / 2, y + 61, "NUMBER " + LastPlace + " IN YOUR TOP " + Records.TopCount, Pale);
        else
            PixelFont.DrawCentered(c, ScreenWidth / 2, y + 61, "BEST SO FAR: " + Metres(Records.Best), Pale);

        string grade = t.Grade switch
        {
            HitGrade.Perfect => "PERFECT",
            HitGrade.Great => "GREAT",
            HitGrade.Good => "GOOD",
            HitGrade.Thin => "THIN",
            _ => "MISSED",
        };
        string line1 = "SWING " + grade + (t.WasHit ? "   ANGLE " + t.LaunchAngle.ToString("0", CultureInfo.InvariantCulture) : "");
        string line2 = "BOUNCES " + t.Bounces + "  SKIPS " + t.Skips + "  SEALS " + t.SealBounces + "  EELS " + t.EelsCaught;
        PixelFont.DrawCentered(c, ScreenWidth / 2, y + 78, line1, Canvas.Hex(0x9DB7CF));
        PixelFont.DrawCentered(c, ScreenWidth / 2, y + 89, line2, Canvas.Hex(0x9DB7CF));

        string tip = t.Grade == HitGrade.Miss
            ? (t.MissedEarly ? "TIP: TOO EARLY, WAIT FOR THE GOLD STRIP" : "TIP: TOO LATE, SWING ON THE GOLD STRIP")
            : t.Grade is HitGrade.Thin or HitGrade.Good
                ? (t.LaunchAngle > 40 ? "TIP: THAT WAS EARLY, SWING A HAIR LATER" : "TIP: THAT WAS LATE, SWING A HAIR SOONER")
                : t.FlapsLeft > 0 ? "TIP: FLAP WHEN FALLING TO STAY UP LONGER" : "TIP: SEALS ARE BOUNCY, SNOW DRIFTS ARE NOT";
        PixelFont.DrawCentered(c, ScreenWidth / 2, y + 103, tip, Canvas.Hex(0xBFE8FF));
        PixelFont.DrawCentered(c, ScreenWidth / 2, y + h - 13, "SPACE / CLICK: THROW AGAIN    ESC: MENU", White);
    }

    private void DrawPaused(Canvas c)
    {
        c.BlendRect(0, 0, ScreenWidth, ScreenHeight, Ink, 0.45);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 110, "PAUSED", White, 3, Ink);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 140, "PRESS SPACE OR P TO CARRY ON", Pale);
    }

    private void DrawTitle(Canvas c)
    {
        int bob = (int)Math.Round(Math.Sin(_clock * 1.5) * 2);
        PixelFont.DrawCentered(c, ScreenWidth / 2 + 2, 22 + bob + 3, "FLOE FLING", Canvas.Hex(0x0A2340), 5);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 22 + bob, "FLOE FLING", White, 5);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 22 + bob + 42, "A POLAR BEAR, A PUFFIN AND ONE GOOD OAR", Canvas.Hex(0xBFE8FF), 1, Ink);

        int px = 272, py = 104, pw = 190, ph = 92;
        Panel(c, px, py, pw, ph, 0.7);
        PixelFont.DrawCentered(c, px + pw / 2, py + 6, "YOUR LONGEST THROWS", Gold);
        if (Records.Top.Count == 0)
        {
            PixelFont.DrawCentered(c, px + pw / 2, py + 34, "NO THROWS YET", Pale);
            PixelFont.DrawCentered(c, px + pw / 2, py + 46, "SEE HOW FAR YOU GET!", Pale);
        }
        for (int i = 0; i < Records.Top.Count; i++)
        {
            double d = Records.Top[i];
            int yy = py + 20 + i * 13;
            PixelFont.Draw(c, px + 14, yy, (i + 1) + ".", Pale);
            PixelFont.Draw(c, px + 34, yy, Metres(d), White);
            var m = MedalFor(d);
            if (m != Medal.None)
            {
                c.FillCircle(px + 112, yy + 3, 3, MedalColor(m));
                PixelFont.Draw(c, px + 120, yy, m.ToString().ToUpperInvariant(), MedalColor(m));
            }
        }

        bool blink = (int)(_clock * 2) % 2 == 0;
        int bw = 250;
        Panel(c, (ScreenWidth - bw) / 2, 76, bw, 16, 0.75);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 81, "PRESS SPACE OR CLICK TO PLAY", blink ? White : Canvas.Hex(0xBFE8FF));
        string status = "H: HOW TO PLAY   S: SOUND " + (Records.SoundOn ? "ON" : "OFF") + "   M: MUSIC " + (Records.MusicOn ? "ON" : "OFF") + "   ESC: QUIT";
        int sw = PixelFont.Measure(status) + 12;
        Panel(c, (ScreenWidth - sw) / 2, ScreenHeight - 16, sw, 13, 0.6);
        PixelFont.DrawCentered(c, ScreenWidth / 2, ScreenHeight - 13, status, Pale);
    }

    private static readonly string[] HelpLines =
    {
        "ONE BUTTON DOES IT ALL: SPACE, UP, Z, X OR LEFT CLICK.",
        "",
        "1. PRESS TO SEND THE PUFFIN SLIDING DOWN THE SNOW CHUTE.",
        "2. PRESS AGAIN TO SWING THE BEAR'S OAR WHEN THE PUFFIN IS",
        "   ON THE GOLD STRIP. THE MIDDLE IS A PERFECT SWING.",
        "   EARLY SENDS IT HIGH, LATE SENDS IT LOW AND FLAT.",
        "3. IN THE AIR, PRESS TO FLAP. YOU GET 3 FLAPS, AND EACH",
        "   SAND EEL YOU CATCH GIVES ONE MORE.",
        "",
        "ICE BOUNCES YOU. FAST, LOW LANDINGS SKIP ACROSS WATER.",
        "STEEP OR SLOW ONES END IN A SPLASH. SLEEPING SEALS ARE",
        "SUPER BOUNCY. SNOW DRIFTS STOP YOU DEAD.",
        "",
        "MEDALS: BRONZE 100, SILVER 200, GOLD 300, AURORA 400 M",
        "",
        "P: PAUSE   R: NEW THROW   S: SOUND   M: MUSIC",
        "F11 OR ALT+ENTER: FULL SCREEN   ESC: MENU",
    };

    private void DrawHelp(Canvas c)
    {
        int w = 380, h = 226, x = (ScreenWidth - w) / 2, y = 14;
        Panel(c, x, y, w, h, 0.86);
        PixelFont.DrawCentered(c, ScreenWidth / 2, y + 8, "HOW TO PLAY", Gold, 2, Ink);
        for (int i = 0; i < HelpLines.Length; i++)
            PixelFont.Draw(c, x + 14, y + 30 + i * 10, HelpLines[i], i == 0 ? White : Pale);
        PixelFont.DrawCentered(c, ScreenWidth / 2, y + h - 11, "PRESS ANY KEY TO GO BACK", Canvas.Hex(0xBFE8FF));
    }
}
