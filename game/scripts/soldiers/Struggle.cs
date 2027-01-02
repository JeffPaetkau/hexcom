using System;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// He goes with the knife for a man who is awake to it. Nothing of it is like the other way: that one has his arms up and is half round before he is there, they have
/// each other by the wrists, and it ends with a shove that parts them, or with the knife under his arm after all. One clock, his, drives both.
/// </summary>
internal sealed class Struggle : Motion
{
    /// <summary>When they have hold of each other, when it is decided, and when it is over; if he wins it, when the other gives and when he lies.</summary>
    public const float Meets = 0.34f, Ends = 1.16f, Over = 1.80f, Gives = 1.42f, Laid = 2.35f, Rises = 3.05f;

    private const float Close = 0.53f;
    private readonly Soldier _him;
    private readonly bool _wins;
    private readonly Action? _stroke, _lays;
    private bool _begun, _gone;

    public bool Begun => _begun;
    private float _waits, _near, _rises, _clear;
    private Vector3 _hold, _down, _left, _grip;

    public Struggle(Soldier him, bool wins, Action? stroke = null, Action? laid = null) => (_him, _wins, _stroke, _lays) = (him, wins, stroke, laid);

    public override bool AsInLife => true;

    /// <summary>How they stand to each other, for the tests.</summary>
    public string Tells(Soldier s) => $"{Time:0.00} s, {Soldier.Flat(_him.GlobalPosition - s.GlobalPosition):0.00} m apart, comes {_near:0.00}, heads {s.At(Rig.Head, new Vector3(0, 0.07f, 0.01f)).DistanceTo(_him.At(Rig.Head, new Vector3(0, 0.07f, 0.01f))) * 100:0} cm, hips {Soldier.Flat(_him.At(Rig.Pelvis, default) - s.At(Rig.Pelvis, default)):0.00} m";

    public override void Begin(Soldier s) => s.WantsYaw = s.YawTo(_him.GlobalPosition);

    /// <summary>For the tests: how far his left hand is from the other's arm, and the other's left from his wrist, while they have each other.</summary>
    public (float, float)? Off(Soldier s) => !_begun || Time < Meets + 0.12f || Time > Ends - 0.05f ? null : (s.Palm(0).DistanceTo(_left), _him.Palm(0).DistanceTo(_grip));

    public override bool Step(Soldier s, float dt)
    {
        if (!_begun)
        {
            if ((_waits += dt) < 0.5f && (s.Walks || Mathf.Abs(Mathf.AngleDifference(s.Yaw, s.YawTo(_him.GlobalPosition))) > 0.25f)) return false;
            _begun = true;
            s.ShowKnife(true);
            _near = Mathf.Clamp(Soldier.Flat(_him.GlobalPosition - s.GlobalPosition) - Close, 0, 1.3f);
            _rises = Mathf.Clamp(s.FloorAt(s.GlobalPosition - s.GlobalBasis.Z * _near) - s.GlobalPosition.Y, -0.5f, 0.5f);
            _him.Struggles(this, s);
        }

        float was = Time;
        Time += dt;
        float heads = s.At(Rig.Head, new Vector3(0, 0.07f, 0.01f)).DistanceTo(_him.At(Rig.Head, new Vector3(0, 0.07f, 0.01f)));
        _clear = Mathf.MoveToward(_clear, Mathf.Clamp(_clear + 0.345f - heads, 0, 0.30f), dt * 1.6f);
        // The other starts as he sees him, and is a little further off than he was.
        if (Time < Meets) _near = Mathf.MoveToward(_near, Mathf.Clamp(Soldier.Flat(_him.GlobalPosition - s.GlobalPosition) - Close, 0, 1.3f), dt);
        bool At(float t) => Time >= t && was < t;
        if (At(Meets + 0.1f)) _stroke?.Invoke();
        if (!_wins) return Time >= Over;
        if (At(Ends)) _him.Bleed(_him.At(Rig.Chest, new Vector3(-0.4f, 0, 0)), _him.At(Rig.Chest, new Vector3(-0.15f, 0, 0)), 0.10f, 14);
        if (At(Laid - 0.2f)) _lays?.Invoke();
        if (!_gone && Time >= Gives)
        {
            _gone = true;
            _hold = _him.At(Rig.Chest, new Vector3(0, 0.08f, 0));
            _down = s.GlobalPosition - s.GlobalBasis.Z * (0.80f + 0.5f * _near);
            _down.Y = _him.FloorAt(_down) + 0.20f;
            float yaw = s.Yaw + Mathf.Pi;
            // Face to face with him: down on his back, away from him.
            _him.GoesLimp(() => Time < Laid + 0.05f ? Bears(s) : null, () => (new Basis(Vector3.Up, yaw) * Rig.Turn(-Mathf.Lerp(-8, 76, Mathf.SmoothStep(Gives + 0.1f, Laid, Time)), 0, 0)).GetRotationQuaternion(), () =>
            {
                Vector3 back = -s.GlobalBasis.Z.Normalized(), seat = _down - back * 0.34f, was = _hold + Vector3.Down * 0.42f;
                seat.Y = _him.FloorAt(seat) + 0.15f;
                return (was.Lerp(seat, Mathf.SmoothStep(Gives, Gives + 0.55f, Time)), seat - back * 0.25f);
            });
        }

        return Time >= Rises;
    }

    private Vector3 Bears(Soldier s)
    {
        Vector3 on = _hold.Lerp(_down, Mathf.SmoothStep(0, 1, Mathf.Clamp((Time - Gives) / (Laid - Gives), 0, 1)));
        Vector3 from = s.At(Rig.UpperArmL, Vector3.Zero).Lerp(s.At(Rig.UpperArmR, Vector3.Zero), 0.5f), off = on - from;
        return from + off.LimitLength(Mathf.Lerp(off.Length(), 0.58f, Mathf.SmoothStep(0, 0.35f, Time - Gives)));
    }

    public override void End(Soldier s)
    {
        s.ShowKnife(false);
        if (_wins && !_gone && !_him.Dead) { _gone = true; _him.GoesLimp(() => null); }
    }

    /// <summary>To and fro and round: metres he is pushed back, metres to his right; the same push moves both.</summary>
    private (float Push, float Side, float Twist) Sways()
    {
        float on = Mathf.SmoothStep(Meets - 0.05f, Meets + 0.1f, Time) * (1 - Mathf.SmoothStep(Ends - 0.05f, Ends + 0.15f, Time)), t = Time - Meets;
        return ((0.055f * Mathf.Sin(t * 11.5f) + 0.05f * Mathf.Sin(t * 4.7f + 0.8f)) * on, 0.05f * Mathf.Sin(t * 7.3f + 0.6f) * on, 9 * Mathf.Sin(t * 8.9f) * on);
    }

    /// <summary>The parting: 0 until it is decided, then how far they are thrown from each other.</summary>
    private float Parts => _wins ? 0 : Mathf.SmoothStep(Ends, Ends + 0.24f, Time);

    public override void Shape(Soldier s, ref Pose p)
    {
        if (!_begun) return;
        float over = _wins ? Rises : Over, on = Mathf.SmoothStep(0, 0.22f, Time) * (1 - Mathf.SmoothStep(over - 0.45f, over, Time)), parts = Parts;
        float low = _wins ? Mathf.SmoothStep(Gives, Laid, Time) : 0, up = _wins ? Mathf.SmoothStep(Laid + 0.2f, Rises, Time) : 0;
        low *= s.Stance == SoldierStance.Crouched ? 1 : 1 - up;
        (float push, float side, float twist) = Sways();
        float near = _near * Mathf.SmoothStep(0.02f, Meets, Time) * (1 - (_wins ? 0.5f * Mathf.SmoothStep(Gives, Laid - 0.2f, Time) : 0)) * (_wins ? 1 - Mathf.SmoothStep(over - 0.5f, over, Time) : 1 - Mathf.SmoothStep(Ends - 0.02f, Ends + 0.34f, Time)) - 0.12f * parts * (1 - Mathf.SmoothStep(Ends + 0.3f, Over, Time));
        Pose q = p;
        q.Aiming = 0; q.RightOn = q.LeftOn = 0; q.Tense = 1; q.DownL = 0; q.DownR = Mathf.SmoothStep(0.6f, 0.95f, low);
        q.Hold(new(0.25f, -0.50f + 0.08f * low, 0.02f), 6, -80 + 25 * low, 0);
        q.Hip = new(11 - 14 * parts + 18 * low, -6 + twist * 0.4f, 0); q.Chest = new(15 - 27 * parts + 51 * low, -14 + twist + 12 * low, 4 * side / 0.05f); q.Head = new(10 - 4 * parts + 26 * low, 0, 0);
        q.Pelvis = new Vector3(side, 0.885f - 0.42f * low - 0.03f * parts + (_near > 0 ? _rises * near / _near : 0), -near - push + 0.14f * low + 0.6f * _clear);
        q.Chest.X -= 40 * _clear; q.Chest.Z -= 30 * _clear;
        float steps = _near * (Time > 0.04f ? 1 : 0) * (1 - (_wins ? 0.5f * Mathf.SmoothStep(Gives + 0.1f, Laid - 0.3f, Time) : 0));
        if (_wins && Time > over - 0.45f) steps = 0;
        s.Brace = (new(-0.19f, 8, -0.24f + 0.12f * low - steps), new(0.21f, -30, 0.24f + 0.20f * low - steps), 30 * (1 - low) + 58 * low);
        // Thrown off he is back on his own ground with two short steps, and they are where he will stand or kneel: one way, and no second one.
        if (parts > 0.04f) s.Brace = (p.FootL, p.FootR, p.HeelR);

        Basis b = s.GlobalBasis.Orthonormalized();
        Vector3 fore = -b.Z, right = b.X;
        // His left has the other by the upper arm; where the knife is, the other has him by the wrist.
        float reach = Mathf.SmoothStep(0.06f, Meets, Time);
        _left = _him.At(Rig.UpperArmR, new Vector3(0.02f, -0.11f, -0.045f));
        Vector3 wild = s.GlobalPosition + Vector3.Up * 1.25f - right * 0.55f + fore * (near + 0.28f);
        Vector3 under = _him.At(Rig.Chest, new Vector3(0.17f, 0.02f, 0));
        Vector3 left = _left.Lerp(_wins ? under : wild, _wins ? Mathf.SmoothStep(Gives - 0.1f, Gives + 0.15f, Time) : Mathf.SmoothStep(Ends, Ends + 0.16f, Time));
        s.Reaches(ref q, 0, left + (1 - reach) * (Vector3.Up * 0.12f - fore * 0.25f), (fore * 0.5f + Vector3.Up * 0.45f + right * 0.55f).Normalized(), (fore * 0.5f + right * 0.6f - Vector3.Up * 0.2f).Normalized());
        Vector3 knife = Knife(s, near + push, side, right, fore);
        Vector3 blade = (fore * 0.75f + Vector3.Up * 0.35f - right * 0.35f).Normalized();
        if (_wins)
        {
            float free = Mathf.SmoothStep(Ends - 0.16f, Ends, Time), carries = Mathf.SmoothStep(Gives - 0.12f, Gives + 0.14f, Time);
            knife = knife.Lerp(_him.At(Rig.Chest, new Vector3(-0.24f, -0.02f, -0.02f)) - fore * 0.06f, free).Lerp(_him.At(Rig.Chest, new Vector3(-0.17f, 0.02f, -0.05f)), carries);
            blade = blade.Lerp((fore * 0.5f - right * 0.8f + Vector3.Up * 0.2f).Normalized(), free).Normalized();
        }
        else knife = knife.Lerp(s.GlobalPosition + Vector3.Up * 1.02f + right * 0.50f + fore * (near + 0.20f), Mathf.SmoothStep(Ends, Ends + 0.2f, Time));
        s.Reaches(ref q, 1, knife, blade, (-right * 0.8f + fore * 0.2f - Vector3.Up * 0.25f).Normalized());
        q.LeftElbow = new(-0.8f, -0.7f, 0.1f); q.RightElbow = new(0.8f, -0.75f, 0.3f);
        q.LeftOpen = 0.25f + 0.5f * (1 - reach) + 0.5f * parts; q.RightOpen = 0;
        p = Pose.Lerp(p, q, on);
    }

    /// <summary>Where his knife hand is held, between the two of them and never still.</summary>
    private Vector3 Knife(Soldier s, float ahead, float side, Vector3 right, Vector3 fore)
    {
        float t = Time - Meets, comes = Mathf.SmoothStep(0.04f, Meets, Time);
        Vector3 raised = s.GlobalPosition + Vector3.Up * 1.42f + right * 0.34f + fore * (ahead + 0.10f);
        Vector3 held = s.GlobalPosition + Vector3.Up * (1.30f + 0.07f * Mathf.Sin(t * 9.1f) + _rises) + right * (0.16f + side + 0.05f * Mathf.Sin(t * 6.1f)) + fore * (ahead + 0.34f + 0.04f * Mathf.Sin(t * 12.3f));
        return raised.Lerp(held, comes);
    }

    /// <summary>The other one: round with his arms up at the first touch, his left on the wrist with the knife, his right against his chest; then he throws him off and has his weapon again.</summary>
    internal void Resists(Soldier him, Soldier by, ref Pose p)
    {
        if (!_begun || _gone) return;
        float on = Mathf.SmoothStep(0.03f, 0.20f, Time) * (1 - (_wins ? 0 : Mathf.SmoothStep(Ends + 0.28f, Over - 0.05f, Time))), parts = Parts, has = Mathf.SmoothStep(0.12f, Meets + 0.04f, Time);
        (float push, float side, float twist) = Sways();
        float struck = _wins ? Mathf.SmoothStep(Ends - 0.05f, Ends + 0.08f, Time) : 0;
        Pose q = p;
        q.Aiming = 0; q.RightOn = q.LeftOn = 0; q.Tense = 1; q.DownL = q.DownR = 0;
        q.Hold(new(0.22f, -0.46f, -0.08f), 20, -66, 0);
        // First he shrinks from it, then he puts his weight against him.
        float shrinks = 1 - Mathf.SmoothStep(Meets, Meets + 0.22f, Time);
        q.Hip = new(-4 * shrinks + 9 * (1 - shrinks) + 8 * parts, twist * 0.4f, 0); q.Chest = new(-12 * shrinks + 12 * (1 - shrinks) + 14 * parts + 16 * struck, twist, -4 * side / 0.05f - 7 * struck); q.Head = new(6 + 10 * (1 - shrinks) + 8 * struck, -8, 0);
        Basis b = him.GlobalBasis.Orthonormalized();
        // The same way in the world as the other, who stands before him.
        q.Pelvis = new Vector3(-side, 0.875f - 0.05f * struck, push + 0.05f * shrinks + 0.14f * parts);
        him.Brace = (new(-0.20f, 10, -0.18f + (parts > 0.1f ? 0.14f : 0)), new(0.21f, -30, 0.24f + (parts > 0.1f ? 0.12f : 0)), 24);
        Vector3 wrist = by.At(Rig.HandR, Vector3.Zero), elbow = by.At(Rig.LowerArmR, Vector3.Zero), fore = -b.Z, right = b.X;
        _grip = wrist.Lerp(elbow, 0.16f) - right * 0.035f;
        Vector3 up = (wrist - elbow).Normalized(), chest = by.At(Rig.Chest, new Vector3(-0.10f, 0.14f, -0.165f));
        Vector3 wild = him.GlobalPosition + Vector3.Up * 1.45f + fore * 0.30f;
        him.Reaches(ref q, 0, (wild - right * 0.16f).Lerp(_grip, has).Lerp(wild - right * 0.28f, parts), (Vector3.Up * 0.75f + right * 0.45f + fore * 0.1f).Normalized(), (right * 0.9f - up * 0.1f + fore * 0.2f).Normalized());
        him.Reaches(ref q, 1, (wild + right * 0.20f).Lerp(chest + fore * (0.22f * parts), has), (Vector3.Up * 0.9f - right * 0.3f).Normalized(), fore);
        q.LeftElbow = new(-0.8f, -0.7f, -0.1f); q.RightElbow = new(0.8f, -0.8f, 0);
        q.LeftOpen = 0.9f - 0.75f * has; q.RightOpen = 0.9f;
        p = Pose.Lerp(p, q, on);
    }

    internal bool Done_ => Time >= (_wins ? Gives : Over);
}

/// <summary>He is the one who was gone for.</summary>
internal sealed class Resisting : Motion
{
    private readonly Struggle _with;
    private readonly Soldier _by;

    public Resisting(Struggle with, Soldier by) => (_with, _by) = (with, by);

    public override bool AsInLife => true;

    public override bool Step(Soldier s, float dt) { Time += dt; return _with.Done_ || Time > Struggle.Rises + 1; }

    public override void Shape(Soldier s, ref Pose p) => _with.Resists(s, _by, ref p);
}
