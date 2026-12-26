namespace FloeFling.Core;

public enum Phase { Perched, Sliding, Flying, Skidding, Done }

public enum EndReason { None, Splash, Stopped, Drift }

public enum HitGrade { None, Miss, Thin, Good, Great, Perfect }

public enum ThrowEvent { Slide, Swing, Hit, Miss, Bounce, Skip, Splash, Flap, Eel, Seal, Drift, Stopped }

/// <summary>
/// One throw: the puffin slides down the chute, the bear swings its oar, and the puffin
/// flies, bounces, skips and skids as far as it can. Units are metres and seconds; y is up.
/// </summary>
public sealed class Throw
{
    public const double Dt = 1.0 / 120;
    public const double Gravity = 12;

    // The chute: from the puffin's burrow down to the shelf, then a short flat run to the bear.
    public const double PerchX = -27, PerchY = 10;
    public const double ChuteTopX = -26, ChuteBottomX = -14;
    public const double ChuteDrop = PerchY;

    // Soft powder at the foot of the chute eases the puffin down towards PowderSpeed, so there's
    // time to see it coming and it always passes the bear at much the same speed.
    public const double PowderStartX = -13, PowderEndX = -5;
    public const double PowderSpeed = 7.8;
    public const double PowderDrag = 2.6;

    // The bear's oar meets the puffin here. Reach is how far either side still connects.
    public const double SweetX = 1.2;
    public const double Reach = 3.2;
    public const double ContactDelay = 0.09;

    // An early swing leaves the blade down on the ice this long, so the puffin can still run into it.
    public const double BladeLinger = 0.3;

    // How cleanly the oar connects: 1 at the sweet spot, 0 at the end of its reach.
    public const double PerfectQuality = 0.9, GreatQuality = 0.65, GoodQuality = 0.4;

    // The gold strip on the ice: press while the puffin's middle is over it for a good hit.
    // It sits before the sweet spot by the distance the puffin covers during the swing (0.09 s)
    // plus about 0.05 s of screen and keyboard lag.
    public const double CueX = 0.1;
    public const double CueHalfWidth = (1 - GoodQuality) * Reach;

    public const double MaxHitSpeed = 42.3;
    public const double PowerCurve = 2.0;
    public const double Drag = 0.0018;
    public const double IceFriction = 2.6;
    public const double ShelfFriction = 6.5;
    public const int StartFlaps = 3;
    public const double FlapLift = 8;

    private readonly Course _course;
    private readonly double _chuteFriction;
    private readonly List<ThrowEvent> _events = new();

    public Throw(Course course, double chuteFriction = 0.1)
    {
        _course = course;
        _chuteFriction = Math.Clamp(chuteFriction, 0, 0.4);
        course.ResetProps();
        X = PerchX;
        Y = PerchY;
    }

    public Course Course => _course;
    public Phase Phase { get; private set; } = Phase.Perched;
    public EndReason EndReason { get; private set; }
    public HitGrade Grade { get; private set; }

    public double X { get; private set; }
    public double Y { get; private set; }
    public double Vx { get; private set; }
    public double Vy { get; private set; }
    public double Spin { get; private set; }

    /// <summary>True when the swing was over before the puffin got there.</summary>
    public bool MissedEarly { get; private set; }

    /// <summary>True once the puffin is off the chute and the bear is ready to swing.</summary>
    public bool CanSwing => Phase == Phase.Sliding && X >= ChuteBottomX && SwingTime < 0 && Grade == HitGrade.None;

    /// <summary>True while the puffin is over the gold strip and the bear hasn't swung yet.</summary>
    public bool OverCue => CanSwing && Math.Abs(X - CueX) <= CueHalfWidth;

    /// <summary>SwingTime when the oar met the puffin or the swing ran out, or -1 before that.</summary>
    public double ContactTime { get; private set; } = -1;

    /// <summary>True while an early swing holds the blade down, waiting for the puffin.</summary>
    public bool BladeWaiting => Phase == Phase.Sliding && Grade == HitGrade.None && SwingTime >= ContactDelay;
    public double SpinRate { get; private set; }
    public double Time { get; private set; }

    /// <summary>Seconds since the bear started its swing, or -1 if it hasn't.</summary>
    public double SwingTime { get; private set; } = -1;
    public double LaunchAngle { get; private set; }
    public double LaunchSpeed { get; private set; }
    public double MaxHeight { get; private set; }
    public double TopSpeed { get; private set; }
    public int Skips { get; private set; }
    public int Bounces { get; private set; }
    public int SealBounces { get; private set; }
    public int FlapsLeft { get; private set; }
    public int FlapsUsed { get; private set; }
    public int EelsCaught { get; private set; }

    /// <summary>Seconds since the last flap (large if never).</summary>
    public double SinceFlap { get; private set; } = 99;

    public double Distance => Math.Max(0, X);
    public bool IsOver => Phase == Phase.Done;
    public bool WasHit => Grade is not (HitGrade.None or HitGrade.Miss);

    /// <summary>Events since the last call, for sounds and effects.</summary>
    public List<ThrowEvent> TakeEvents()
    {
        var copy = new List<ThrowEvent>(_events);
        _events.Clear();
        return copy;
    }

    /// <summary>Sends the puffin down the chute.</summary>
    public bool Start()
    {
        if (Phase != Phase.Perched) return false;
        Phase = Phase.Sliding;
        _events.Add(ThrowEvent.Slide);
        return true;
    }

    /// <summary>
    /// The bear swings. One swing per throw. Presses while the puffin is still on the chute are
    /// ignored, so an eager press doesn't use the swing up.
    /// </summary>
    public bool Swing()
    {
        if (!CanSwing) return false;
        SwingTime = 0;
        _events.Add(ThrowEvent.Swing);
        return true;
    }

    /// <summary>The puffin flaps for a little lift, if it has flaps left.</summary>
    public bool Flap()
    {
        if (Phase != Phase.Flying || FlapsLeft <= 0) return false;
        FlapsLeft--;
        FlapsUsed++;
        Vy = Math.Max(Vy, 0) + FlapLift;
        Vx += 1;
        SpinRate = 0;
        Spin = 0;
        SinceFlap = 0;
        _events.Add(ThrowEvent.Flap);
        return true;
    }

    /// <summary>The single button: start, swing or flap, whichever fits the moment.</summary>
    public bool Act() => Phase switch
    {
        Phase.Perched => Start(),
        Phase.Sliding => Swing(),
        Phase.Flying => Flap(),
        _ => false,
    };

    public void Step()
    {
        if (Phase is Phase.Perched or Phase.Done) return;
        Time += Dt;
        SinceFlap += Dt;
        if (SwingTime >= 0) SwingTime += Dt;

        switch (Phase)
        {
            case Phase.Sliding: StepSliding(); break;
            case Phase.Flying: StepFlying(); break;
            case Phase.Skidding: StepSkidding(); break;
        }

        double speed = Math.Sqrt(Vx * Vx + Vy * Vy);
        if (Phase is Phase.Flying or Phase.Skidding && speed > TopSpeed) TopSpeed = speed;
        if (Y > MaxHeight && WasHit) MaxHeight = Y;
        if (Time > 180 && Phase != Phase.Done) End(EndReason.Stopped, ThrowEvent.Stopped);
    }

    private void StepSliding()
    {
        double slope = Math.Atan2(ChuteDrop, ChuteBottomX - ChuteTopX);
        double speed = Math.Sqrt(Vx * Vx + Vy * Vy);
        if (X < ChuteTopX)
        {
            // waddle to the edge
            X += 3 * Dt;
            Vx = 3;
            Vy = 0;
        }
        else if (X < ChuteBottomX)
        {
            double along = Gravity * Math.Sin(slope) - _chuteFriction * Gravity * Math.Cos(slope);
            speed += along * Dt;
            Vx = speed * Math.Cos(slope);
            Vy = -speed * Math.Sin(slope);
            X += Vx * Dt;
            Y = Math.Max(0, ChuteDrop * (ChuteBottomX - X) / (ChuteBottomX - ChuteTopX));
            if (X >= ChuteBottomX)
            {
                Y = 0;
                Vy = 0;
                Vx = speed;
            }
        }
        else
        {
            double friction = X < PowderStartX ? _chuteFriction * Gravity
                : X < PowderEndX ? PowderDrag * Math.Max(0, Vx - PowderSpeed)
                : X <= SweetX + Reach ? 0
                : ShelfFriction;
            Vx = Math.Max(0, Vx - friction * Dt);
            Vy = 0;
            Y = 0;
            X += Vx * Dt;
        }
        Spin = X < ChuteBottomX && X >= ChuteTopX ? -slope : 0;

        if (BladeWaiting) TryContact();

        if (Phase == Phase.Sliding && Grade == HitGrade.None && SwingTime < 0 && X > SweetX + Reach)
        {
            Grade = HitGrade.Miss;
            _events.Add(ThrowEvent.Miss);
        }

        if (Phase == Phase.Sliding && X > ChuteBottomX)
        {
            if (X >= Course.ShelfEnd) End(EndReason.Splash, ThrowEvent.Splash);
            else if (Vx <= 0.05) End(EndReason.Stopped, ThrowEvent.Stopped);
        }
    }

    private void TryContact()
    {
        double d = X - SweetX;
        if (d < -Reach && SwingTime < ContactDelay + BladeLinger) return;
        ContactTime = SwingTime;
        if (Math.Abs(d) > Reach)
        {
            Grade = HitGrade.Miss;
            MissedEarly = d < 0;
            _events.Add(ThrowEvent.Miss);
            return;
        }
        double q = 1 - Math.Abs(d) / Reach;
        Grade = q > PerfectQuality ? HitGrade.Perfect : q > GreatQuality ? HitGrade.Great : q > GoodQuality ? HitGrade.Good : HitGrade.Thin;

        // Early contact (the puffin hasn't reached the sweet spot) scoops it up high;
        // late contact drives it low and flat.
        double lead = Math.Clamp(-d / Reach, -1, 1);
        double angle = 38 + (lead > 0 ? lead * 32 : lead * 32);
        double power = MaxHitSpeed * (0.32 + 0.68 * Math.Pow(q, PowerCurve)) + 0.25 * Vx;

        LaunchAngle = angle;
        LaunchSpeed = power;
        double rad = angle * Math.PI / 180;
        Vx = power * Math.Cos(rad);
        Vy = power * Math.Sin(rad);
        Y = Math.Max(Y, 0.3);
        SpinRate = -(6 + 18 * (1 - q));
        FlapsLeft = StartFlaps;
        Phase = Phase.Flying;
        _events.Add(ThrowEvent.Hit);
    }

    private void StepFlying()
    {
        double v = Math.Sqrt(Vx * Vx + Vy * Vy);
        Vx += -Drag * v * Vx * Dt;
        Vy += (-Gravity - Drag * v * Vy) * Dt;
        X += Vx * Dt;
        Y += Vy * Dt;
        Spin += SpinRate * Dt;
        if (SinceFlap < 0.5) Spin = Math.Atan2(Vy, Math.Max(1, Vx)) * 0.6;

        foreach (var p in _course.Props)
        {
            if (p.Kind != PropKind.Eel || p.Used) continue;
            if (p.X > X + 3) break;
            double dx = p.X - X, dy = p.Y - Y;
            if (dx * dx + dy * dy < 2.2 * 2.2)
            {
                p.Used = true;
                EelsCaught++;
                FlapsLeft++;
                _events.Add(ThrowEvent.Eel);
            }
        }

        if (Y > 0) return;
        Y = 0;
        Land();
    }

    private Prop? PropNear(PropKind kind, double reach)
    {
        foreach (var p in _course.Props)
        {
            if (p.Kind != kind || p.Used) continue;
            if (Math.Abs(p.X - X) <= reach) return p;
            if (p.X > X + reach) break;
        }
        return null;
    }

    private void SealBounce(Prop seal, double minUp)
    {
        seal.Used = true;
        SealBounces++;
        Vy = Math.Max(Math.Abs(Vy) * 1.05, minUp);
        Vx = Math.Max(Vx * 1.04, 8);
        Y = 0.4;
        SpinRate = -10;
        Phase = Phase.Flying;
        _events.Add(ThrowEvent.Seal);
    }

    private void Land()
    {
        if (PropNear(PropKind.Seal, 2.4) is { } seal)
        {
            SealBounce(seal, 15);
            return;
        }
        if (PropNear(PropKind.Drift, 2.0) is not null)
        {
            End(EndReason.Drift, ThrowEvent.Drift);
            return;
        }

        double impact = -Vy;
        if (_course.SurfaceAt(X) == Surface.Ice)
        {
            if (impact > 3)
            {
                Vy = impact * 0.45;
                Vx *= 0.84;
                SpinRate *= 0.7;
                Bounces++;
                _events.Add(ThrowEvent.Bounce);
            }
            else
            {
                Vy = 0;
                Phase = Phase.Skidding;
                Spin = 0;
                SpinRate = 0;
                _events.Add(ThrowEvent.Bounce);
            }
        }
        else if (Vx >= 9 && impact <= Vx * 0.9)
        {
            Vy = Math.Max(impact * 0.55, 2.5);
            Vx *= 0.8;
            Skips++;
            _events.Add(ThrowEvent.Skip);
        }
        else
        {
            End(EndReason.Splash, ThrowEvent.Splash);
        }
    }

    private void StepSkidding()
    {
        double v = Math.Abs(Vx);
        Vx = Math.Max(0, Vx - (IceFriction + Drag * v * v) * Dt);
        X += Vx * Dt;
        Y = 0;

        if (PropNear(PropKind.Seal, 1.2) is { } seal)
        {
            SealBounce(seal, 12);
            return;
        }
        if (PropNear(PropKind.Drift, 1.2) is not null)
        {
            End(EndReason.Drift, ThrowEvent.Drift);
            return;
        }
        if (_course.SurfaceAt(X) == Surface.Water)
        {
            if (Vx >= 9)
            {
                Phase = Phase.Flying;
                Vy = 3;
                Vx *= 0.8;
                Y = 0.05;
                Skips++;
                _events.Add(ThrowEvent.Skip);
            }
            else End(EndReason.Splash, ThrowEvent.Splash);
            return;
        }
        if (Vx <= 0.05) End(EndReason.Stopped, ThrowEvent.Stopped);
    }

    private void End(EndReason reason, ThrowEvent ev)
    {
        Phase = Phase.Done;
        EndReason = reason;
        Vx = 0;
        Vy = 0;
        SpinRate = 0;
        if (reason != EndReason.Splash) Y = 0;
        _events.Add(ev);
    }

    /// <summary>Puts the puffin straight into the air at a given spot (for tests).</summary>
    internal void PlaceInFlight(double x, double y, double vx, double vy, int flaps = StartFlaps)
    {
        X = x;
        Y = y;
        Vx = vx;
        Vy = vy;
        FlapsLeft = flaps;
        Grade = HitGrade.Good;
        SpinRate = 0;
        Phase = Phase.Flying;
    }

    /// <summary>Runs steps until the throw ends or the time limit passes. Handy for tests and tuning.</summary>
    public void RunToEnd(double maxSeconds = 200)
    {
        int n = (int)(maxSeconds / Dt);
        for (int i = 0; i < n && !IsOver; i++) Step();
    }
}
