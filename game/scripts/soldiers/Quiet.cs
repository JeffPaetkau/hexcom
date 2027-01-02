using System;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>What is done without a sound, or done to somebody: the knife, letting him down, a struggle, gas, coughing, staring.</summary>
internal static class Quiet
{
    /// <summary>He has breathed it: bent over, one hand to his mouth, in fits with a breath between them.</summary>
    public static Clip Cough()
    {
        Edit bent = (ref Pose p) =>
        {
            p.Aiming = 0; p.Hold(new(0.20f, -0.44f, -0.14f), 24, -56, 0);
            p.Left(new(0.015f, 0.135f, -0.215f), new(0.95f, 0.30f, 0.05f), new(0.1f, 0.1f, 1)); p.LeftElbow = new(-0.35f, -1, -0.35f); p.LeftOpen = 0.35f;
            p.Hip += new Vector3(12, 5, 0); p.Chest += new Vector3(24, 9, 3); p.Head = p.Head with { X = 34, Y = 8, Z = 4 }; p.Pelvis += new Vector3(0.01f, -0.06f, 0.05f);
        };
        // The belly does it: chest and head jerk down together, and come back half the way.
        Edit jerk(float hard) => (ref Pose p) => { bent(ref p); p.Hip.X += 3 * hard; p.Chest.X += 9 * hard; p.Head.X += 12 * hard; p.Pelvis += new Vector3(0, -0.015f, 0.02f) * hard; };
        Edit breath = (ref Pose p) => { bent(ref p); p.Chest.X -= 9; p.Head.X -= 15; p.Hip.X -= 3; };
        var c = new Clip().Key(0.30f, bent, Clip.Way.Out);
        float t = 0.30f;
        foreach (float hard in new[] { 0.7f, 1, 0.8f, 0.5f, -1, 1, 1.15f, 0.7f, -1, 0.8f, 0.5f })
        {
            if (hard < 0) { c.Key(t += 0.42f, breath); continue; }
            c.Key(t += 0.085f, jerk(hard), Clip.Way.Out).Key(t += 0.15f + 0.05f * hard, jerk(hard * 0.2f));
        }

        return c.Key(t + 0.55f, null);
    }

    /// <summary>He has just seen somebody who cannot be there: a start, and then nothing of him moves but his breath.</summary>
    public static Clip Stare(float seconds)
    {
        Edit still = (ref Pose p) =>
        {
            p.Aiming = 0; p.Head = new(-3, 0, 0); p.Chest = new(1, p.Chest.Y * 0.5f, 0); p.Hip = new(-2, p.Hip.Y * 0.5f, 0); p.Pelvis += new Vector3(0, 0.005f, 0.045f);
            p.Hold(new(0.13f, -0.25f, -0.24f), 34, -24, 0);
        };
        return new Clip()
            .Key(0.13f, (ref Pose p) => { still(ref p); p.Chest.X -= 5; p.Head.X -= 4; p.Pelvis += new Vector3(0, -0.02f, 0.025f); }, Clip.Way.Out)
            .Key(0.38f, still)
            .Key(Mathf.Max(0.6f, seconds - 0.35f), (ref Pose p) => { still(ref p); p.Head += new Vector3(4, 0, 2); p.Chest.X += 2; })
            .Key(seconds, null);
    }

    /// <summary>A canister through a door: low, from beside his hip, so that it slides and does not fly.</summary>
    public static Clip Toss()
    {
        Edit rifle = (ref Pose p) => { p.Aiming = 0; p.Hold(new(-0.10f, -0.36f, -0.22f), 34, 40, 0); };
        Edit low(float lean, float turn, float down, float ahead) => (ref Pose p) =>
        {
            rifle(ref p); p.Hip += new Vector3(lean * 0.4f, turn * 0.5f, 0); p.Chest += new Vector3(lean, turn, 0); p.Head = new(6, 0, 0); p.Pelvis += new Vector3(0, -down, -ahead);
        };
        return new Clip()
            .Key(0.30f, (ref Pose p) => { low(8, -6, 0.03f, 0)(ref p); p.Right(new(0.22f, -0.48f, -0.06f), new(-0.2f, -0.9f, -0.3f), Vector3.Left); p.Head = new(14, 6, 0); })
            .Key(0.62f, (ref Pose p) => { low(17, -20, 0.13f, -0.03f)(ref p); p.Right(new(0.30f, -0.46f, 0.28f), new(0.1f, -0.9f, 0.5f), new(-0.2f, -0.3f, -1)); p.RightElbow = new(0.5f, -0.4f, 1); })
            .Key(0.84f, (ref Pose p) => { low(26, 12, 0.20f, 0.10f)(ref p); p.Right(new(0.15f, -0.52f, -0.34f), new(-0.05f, -0.5f, -0.9f), new(0, 0.9f, -0.5f)); p.RightElbow = new(0.4f, -1, 0.4f); }, Clip.Way.In)
            .On(0.84f, s => s.Say(SoldierCue.Released))
            .Key(1.02f, (ref Pose p) => { low(20, 20, 0.16f, 0.11f)(ref p); p.Right(new(0.06f, -0.16f, -0.50f), new(-0.1f, 0.25f, -1), new(-0.2f, 1, 0.2f)); p.RightElbow = new(0.4f, -1, 0.2f); }, Clip.Way.Out)
            .Key(1.55f, null);
    }

    /// <summary>Held from behind, a hand over his mouth: his own hand goes to that arm, and after a moment nothing holds him up any more.</summary>
    /// <param name="caught">When the other has him, seconds from now.</param>
    public static Clip Held(Soldier me, Soldier by, float caught, float sinks = 0)
    {
        Edit back(float much, float side) => (ref Pose p) =>
        {
            p.Aiming = 0; p.Hold(new(0.22f, -0.46f, -0.10f), 20, -66, 0);
            p.Hip += new Vector3(4, side * 3, 0) * much; p.Chest = p.Chest.Lerp(new(-15, side * 9, side * 4), much); p.Head = p.Head.Lerp(new(-27, side * 16, 6), much); p.Pelvis += new Vector3(0.01f * side, -0.05f - sinks, -0.02f + 0.3f * sinks) * much;
            // To the arm that has him.
            Vector3 arm = by.At(Rig.LowerArmL, Vector3.Zero).Lerp(by.At(Rig.HandL, Vector3.Zero), 0.55f), ahead = -me.GlobalBasis.Z, right = me.GlobalBasis.X;
            me.Reaches(ref p, 0, arm + ahead * 0.055f - right * 0.02f, (right * 0.6f + Vector3.Up * 0.7f - ahead * 0.3f).Normalized(), -ahead);
            p.LeftElbow = new(-0.7f, -0.9f, -0.5f); p.LeftOpen = 0.3f;
        };
        return new Clip { Slowly = true, Timed = true }
            .Key(Mathf.Max(0.02f, caught - 0.10f), null).Key(caught + 0.06f, back(0.9f, 0.2f), Clip.Way.Out).Key(caught + 0.20f, back(1, -0.7f)).Key(caught + 0.34f, back(1, 0.6f)).Key(caught + 0.54f, back(0.8f, -0.1f)).Key(caught + 3, back(0.8f, -0.1f));
    }
}

/// <summary>Takes a man from behind with the knife and lets him down without a sound: a step up to him, and back again with his weight.</summary>
internal sealed class Takedown : Motion
{
    /// <summary>When he has him by the mouth, when the knife goes in, when the other gives, when he lies, and when it is over.</summary>
    public const float Has = 0.36f, In = 0.58f, Gives = 0.98f, Laid = 2.05f, Over = 2.75f;

    /// <summary>Where a palm lies that holds somebody's mouth shut, from the joint of the head: a hand below his eyes.</summary>
    private static readonly Vector3 Mouth = new(-0.012f, -0.036f, -0.142f);

    private float _clear;
    private const float Helmets = 0.335f;

    /// <summary>How near he comes: his chest at the other's back, past whatever that carries on it.</summary>
    private const float Close = 0.41f;

    private readonly Soldier _him;
    private Vector3 _hold, _down;
    private float _near, _stoops, _rises;
    private Vector3 _left, _right;

    /// <summary>For the tests: how far his hands are from where they should be while he has him.</summary>
    public (float, float)? Off(Soldier s) => !_begun || Time < Has + 0.05f || Time > Laid ? null : (s.Palm(0).DistanceTo(_left), s.Palm(1).DistanceTo(_right));
    private bool _gone;

    private readonly System.Action? _stroke, _lays;

    public Takedown(Soldier him, System.Action? stroke = null, System.Action? laid = null) => (_him, _stroke, _lays) = (him, stroke, laid);

    public override bool AsInLife => true;

    private bool _begun, _turned;

    public bool Begun => _begun;
    private float _waits;

    public override void Begin(Soldier s) => s.WantsYaw = s.YawTo(_him.GlobalPosition);

    /// <summary>He is there and stands square to him.</summary>
    private void Starts(Soldier s)
    {
        _begun = true;
        s.ShowKnife(true);
        _near = Mathf.Clamp((_him.GlobalPosition - s.GlobalPosition).Dot(-s.GlobalBasis.Z) - Close, 0, 1.45f);
        _rises = Mathf.Clamp(s.FloorAt(s.GlobalPosition - s.GlobalBasis.Z * _near) - s.GlobalPosition.Y, -0.5f, 0.5f);
        // Down to him where he kneels, sits or stands lower.
        _stoops = Mathf.Clamp((1.45f - (_him.At(Rig.Head, Vector3.Zero).Y - s.GlobalPosition.Y - _rises)) / 0.75f, 0, 0.8f);
        // Whoever stands above him is pulled down to him, as far as his knees let him.
        _him.Taken(s, Has, Mathf.Clamp(_him.At(Rig.Head, Vector3.Zero).Y - s.GlobalPosition.Y - _rises - 1.60f, 0, 0.36f));
        Tells = $"{Soldier.Flat(_him.GlobalPosition - s.GlobalPosition):0.00} m apart, step {_near:0.00}, rises {_rises:0.00}, stoops {_stoops:0.00}, his head {_him.At(Rig.Head, Vector3.Zero).Y - s.GlobalPosition.Y:0.00} up";
    }

    /// <summary>How he found him, for the tests.</summary>
    public string Tells = "";

    public override bool Step(Soldier s, float dt)
    {
        if (!_begun)
        {
            if ((_waits += dt) < 0.45f && (s.Walks || Mathf.Abs(Mathf.AngleDifference(s.Yaw, s.YawTo(_him.GlobalPosition))) > 0.10f)) return false;
            Starts(s);
        }

        Time += dt;
        // Two helmets side by side, and not one in the other.
        float heads = s.At(Rig.Head, new Vector3(0, 0.07f, 0.01f)).DistanceTo(_him.At(Rig.Head, new Vector3(0, 0.07f, 0.01f)));
        _clear = Mathf.MoveToward(_clear, Mathf.Clamp(_clear + Helmets - heads, 0, 0.30f), dt * 1.6f);
        if (!_turned && Time > Has - 0.22f) { _turned = true; _him.PulledRound(s.Yaw); }
        if (Time >= Laid - 0.25f && Time - dt < Laid - 0.25f) _lays?.Invoke();
        if (Time >= In && Time - dt < In) _stroke?.Invoke();
        if (Time >= In && Time - dt < In) _him.Bleed(_him.At(Rig.Neck, new Vector3(0.3f, 0, 0)), _him.At(Rig.Neck, new Vector3(0.08f, 0, 0)), 0.10f, 14);
        if (!_gone && Time >= Gives)
        {
            _gone = true;
            _hold = _him.At(Rig.Chest, new Vector3(0, 0.08f, 0));
            _down = s.GlobalPosition - s.GlobalBasis.Z * (0.48f + Back * _near) + s.GlobalBasis.X * 0.04f;
            _down.Y = _him.FloorAt(_down) + 0.20f;
            _him.GoesLimp(() => Time < Laid + 0.05f ? Bears(s) : null, () => Lies(s), () => Seat(s));
        }

        return Time >= Over;
    }

    /// <summary>How much of the step up to him he keeps while he lets him down.</summary>
    private const float Back = 0.15f;

    /// <summary>Where the other's chest is while he bears him: on its way down, and never further from him than his arms are long.</summary>
    private Vector3 Bears(Soldier s)
    {
        Vector3 on = _hold.Lerp(_down, Mathf.SmoothStep(0, 1, Mathf.Clamp((Time - Gives) / (Laid - Gives), 0, 1)));
        Vector3 from = s.At(Rig.UpperArmL, Vector3.Zero).Lerp(s.At(Rig.UpperArmR, Vector3.Zero), 0.5f), off = on - from;
        return from + off.LimitLength(Mathf.Lerp(off.Length(), 0.56f, Mathf.SmoothStep(0, 0.35f, Time - Gives)));
    }

    /// <summary>He is sat down first, close before the other's knee, with his legs going out in front of him.</summary>
    private (Vector3, Vector3) Seat(Soldier s)
    {
        Vector3 fore = -s.GlobalBasis.Z.Normalized(), seat = _down + fore * 0.40f, was = _hold + Vector3.Down * 0.42f * s.Scale.Y;
        seat.Y = _him.FloorAt(seat) + 0.15f;
        return (was.Lerp(seat, Mathf.SmoothStep(Gives + 0.08f, Gives + 0.72f, Time)), seat + fore * 0.84f);
    }

    /// <summary>His back against him while he sinks, and then down on it.</summary>
    private Quaternion Lies(Soldier s) => (new Basis(Vector3.Up, s.Yaw) * Rig.Turn(-Mathf.Lerp(14, 80, Mathf.SmoothStep(Gives + 0.45f, Laid, Time)), 0, 0)).GetRotationQuaternion();

    public override void End(Soldier s)
    {
        s.ShowKnife(false);
        // Whatever breaks it off, the other does not stand up again.
        if (!_gone && !_him.Dead) { _gone = true; _him.GoesLimp(() => null); }
    }

    public override void Shape(Soldier s, ref Pose p)
    {
        if (!_begun) return;
        float on = Mathf.SmoothStep(0, Has - 0.04f, Time) * (1 - Mathf.SmoothStep(Laid + 0.25f, Over, Time)), low = Mathf.SmoothStep(Gives, Laid, Time);
        low = _stoops + (1 - _stoops) * low;
        // Whoever crouched before it stays down after it; the other gets up.
        if (s.Stance != SoldierStance.Crouched) low *= 1 - Mathf.SmoothStep(Laid + 0.30f, Over, Time);
        float pulls = Mathf.SmoothStep(Has - 0.05f, In + 0.05f, Time) * (1 - Mathf.SmoothStep(Gives, Gives + 0.4f, Time));
        // Up to him with one long step, back with two short ones while he bears him.
        float near = _near * Mathf.SmoothStep(0.02f, Has + 0.02f, Time) * (1 - (1 - Back) * Mathf.SmoothStep(Gives + 0.1f, Laid - 0.2f, Time)) * (1 - Mathf.SmoothStep(Laid + 0.2f, Over, Time)), steps = Time < Gives ? _near * (Time > 0.04f ? 1 : 0) : near;
        Pose q = p;
        q.Aiming = 0; q.RightOn = q.LeftOn = 0;
        q.Hip = new(6 - 6 * pulls + 26 * low, -6, 0); q.Chest = new(14 - 8 * pulls + 50 * low, -14 + 12 * low, 3); q.Head = new(8 + 30 * low, -4 + 8 * low, 5); q.Tense = 1;
        // The rifle hangs from its sling at his right side.
        q.Hold(new(0.25f, -0.50f + 0.08f * low, 0.02f + 0.02f * low), 6, -80 + 25 * low, 0);
        q.DownR = Mathf.SmoothStep(0.6f, 0.95f, low);
        q.Pelvis = new Vector3(0.04f * pulls, 0.90f - 0.44f * low + (_near > 0 ? _rises * near / _near : 0), -0.03f + 0.05f * pulls + 0.16f * low - near + 0.5f * _clear);
        // His head goes past the other's ear, on the side of the knife.
        q.Chest.X -= 46 * _clear; q.Chest.Z -= 30 * _clear; q.Pelvis.X += 0.25f * _clear;
        s.Brace = (new(-0.18f, 8, -0.20f + 0.10f * low - steps), new(0.20f, -30, 0.22f + 0.24f * low - steps), 55 * low);

        // The left hand on his mouth until he lies; the right one with the knife at the side of his neck, then under his arm to carry him.
        float to = Mathf.SmoothStep(0.10f, Has, Time);
        Vector3 mouth = _him.At(Rig.Head, Mouth);
        // As he goes limp it slips from there to the front of his shoulder.
        float slips = Mathf.SmoothStep(Gives + 0.02f, Gives + 0.34f, Time);
        mouth = mouth.Lerp(_him.At(Rig.Chest, new Vector3(-0.13f, 0.06f, -0.15f)), slips);
        _left = mouth;
        s.Reaches(ref q, 0, mouth + (s.GlobalBasis.Z * 0.10f - s.GlobalBasis.X * 0.16f) * (1 - to), _him.WayOf(Rig.Head, new Vector3(0.96f, 0.12f, 0.12f)).Lerp(_him.WayOf(Rig.Chest, new Vector3(0.7f, -0.7f, 0)), slips), _him.WayOf(Rig.Head, new Vector3(0, 0, 1)).Lerp(_him.WayOf(Rig.Chest, new Vector3(0, 0, 1)), slips));
        float carries = Mathf.SmoothStep(Gives - 0.14f, Gives + 0.12f, Time);
        Vector3 neck = _him.At(Rig.Neck, new Vector3(0.115f, 0.03f, -0.02f)), under = _him.At(Rig.Chest, new Vector3(0.17f, 0.02f, -0.14f));
        // It comes from beside, goes in, and is out again before he gives.
        neck += s.GlobalBasis.X * (0.22f * (1 - Mathf.SmoothStep(In - 0.16f, In, Time)) + 0.10f * Mathf.SmoothStep(Gives - 0.34f, Gives - 0.16f, Time));
        _right = neck.Lerp(under, carries);
        s.Reaches(ref q, 1, _right, s.GlobalBasis * new Vector3(-0.5f, 0.45f, -0.75f).Lerp(new Vector3(-0.75f, -0.2f, -0.6f), carries), s.GlobalBasis * new Vector3(-0.55f, 0, 0.8f).Lerp(new Vector3(-0.3f, 0.3f, 0.9f), carries));
        q.LeftElbow = new(-0.8f, -0.8f, 0.1f); q.RightElbow = new(0.9f, -0.5f, 0.2f);
        q.LeftOpen = 0.75f; q.RightOpen = 0;
        p = Pose.Lerp(p, q, on);
    }
}
