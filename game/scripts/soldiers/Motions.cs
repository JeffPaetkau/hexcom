using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>Something he does and finishes: one at a time, in the order asked for.</summary>
internal abstract class Motion
{
    public readonly TaskCompletionSource Done = new();
    public float Time;

    /// <summary>How far through it he is, 0 to 1, when somebody else keeps the clock; null when it runs by itself.</summary>
    public float? Share;

    /// <summary>Seconds it takes from end to end, for a motion that can be driven by <see cref="Share"/>.</summary>
    public virtual float Whole => 0;

    /// <summary>It keeps to the speed of play; otherwise he does it hardly faster than life, whatever that speed is.</summary>
    public virtual bool OnTheClock => false;

    /// <summary>It takes as long as it does in life, whatever the speed of play.</summary>
    public virtual bool AsInLife => false;

    public virtual void Begin(Soldier s) { }

    /// <summary>Moves on by <paramref name="dt"/>; true when finished.</summary>
    public abstract bool Step(Soldier s, float dt);

    /// <summary>Lays itself over the posture he would have without it.</summary>
    public virtual void Shape(Soldier s, ref Pose p) { }

    public virtual void End(Soldier s) { }
}

internal delegate void Edit(ref Pose p);

/// <summary>Key postures with times between them, each a change to whatever he was doing.</summary>
internal sealed class Clip : Motion
{
    public enum Way { Smooth, Out, In, Straight }

    private readonly List<(float At, Edit? Edit, Way Way)> _keys = new() { (0, null, Way.Smooth) };
    private readonly List<(float At, Action<Soldier> Do)> _events = new();
    private int _fired;
    private float _rate;

    public bool Timed { get; init; }

    /// <summary>He changes his magazine in it.</summary>
    public bool Reloads { get; init; }

    /// <summary>He reaches for something on himself or below him.</summary>
    public bool Reaching { get; init; }

    public override bool OnTheClock => Timed;

    public bool Slowly { get; init; }

    public override bool AsInLife => Slowly;

    public Clip Key(float at, Edit? edit, Way way = Way.Smooth) { _keys.Add((at, edit, way)); return this; }

    public Clip On(float at, Action<Soldier> what) { _events.Add((at, what)); return this; }

    public override bool Step(Soldier s, float dt)
    {
        if (_rate == 0) _rate = Timed ? 1 : s.AboutOne(0.07f);
        Time += dt * _rate;
        while (_fired < _events.Count && _events[_fired].At <= Time) _events[_fired++].Do(s);
        return Time >= _keys[^1].At;
    }

    /// <summary>Nothing of a man begins at once: he looks first, his hips go before his shoulders and those before his hands.</summary>
    public override void Shape(Soldier s, ref Pose p)
    {
        Pose hips = p, chest = p, head = p;
        At(Time, ref p);
        if (Timed || Time <= 0) return;
        // Reaching down for something is the other way about: he bends to it from the chest, and his hips give afterwards.
        At(Time + (Reaching ? -0.05f : 0.075f), ref hips); At(Time + (Reaching ? 0.10f : 0.035f), ref chest); At(Time + 0.13f, ref head);
        p.Pelvis = hips.Pelvis; p.Hip = hips.Hip; p.Chest = chest.Chest; p.Head = head.Head;
    }

    private void At(float time, ref Pose p)
    {
        int i = 0;
        while (i < _keys.Count - 2 && _keys[i + 1].At <= time) i++;
        (float a, Edit? from, _) = _keys[i];
        (float b, Edit? to, Way way) = _keys[i + 1];
        float t = Mathf.Clamp((time - a) / Mathf.Max(b - a, 1e-4f), 0, 1);
        t = way switch { Way.Out => 1 - (1 - t) * (1 - t), Way.In => t * t, Way.Straight => t, _ => t * t * (3 - 2 * t) };
        Pose x = p, y = p;
        from?.Invoke(ref x);
        to?.Invoke(ref y);
        p = Pose.Lerp(x, y, t);
    }
}

/// <summary>Along a route on foot.</summary>
internal sealed class WalkMotion : Motion
{
    private readonly IReadOnlyList<Vector3> _points;
    private readonly SoldierPace _pace;
    private Route _route = null!;
    private float _gone, _speed;

    public WalkMotion(IReadOnlyList<Vector3> points, SoldierPace pace) { _points = points; _pace = pace; }

    public override bool OnTheClock => true;

    public override void Begin(Soldier s)
    {
        var all = new List<Vector3>(_points.Count + 1);
        if ((_points[0] - s.Ground0).Length() > 0.05f) all.Add(s.Ground0);
        all.AddRange(_points);
        _route = new Route(all);
        s.WantsYaw = _route.Heading(0.1f);
    }

    public override bool Step(Soldier s, float dt)
    {
        float left = _route.Length - _gone;
        if (left <= 1e-3f)
        {
            s.StopWalking();
            Time += dt;
            return Time > 0.12f && s.FeetSettled || Time > 1f;
        }

        float top = Soldier.PaceOf(_pace, s.Stance);
        float off = Mathf.Abs(Mathf.AngleDifference(s.Yaw, _route.Heading(_gone)));
        if (off > 1.3f) top *= _gone > 0.05f ? 0.35f : 0.0f;
        float wanted = Mathf.Min(top, Mathf.Sqrt(2 * 5.5f * left) + 0.15f);
        _speed = wanted > _speed ? Mathf.Min(wanted, _speed + 6.5f * dt) : wanted;
        float step = Mathf.Min(_speed * dt, left);
        _gone += step;
        s.WantsYaw = _route.Heading(Mathf.Min(_gone + 0.22f, _route.Length));
        s.Stride(_route.At(_gone), step, s.Speed > 1 ? dt / s.Speed : dt, ahead =>
        {
            float to = _gone + ahead;
            Vector3 at = _route.At(to);
            // The last step comes up beside the other boot and not past it.
            return (at, _route.Heading(to));
        });
        return false;
    }

    public override void End(Soldier s) => s.StopWalking();
}

/// <summary>Turns on the spot, stepping round.</summary>
internal sealed class FaceMotion : Motion
{
    private readonly Func<Soldier, float> _yaw;

    public FaceMotion(Func<Soldier, float> yaw) => _yaw = yaw;

    public override bool OnTheClock => true;

    public override bool Step(Soldier s, float dt)
    {
        Time += dt;
        s.WantsYaw = _yaw(s);
        bool there = Mathf.Abs(Mathf.AngleDifference(s.Yaw, s.WantsYaw)) < 0.03f;
        return there && s.FeetSettled && Time > 0.1f || Time > 3f;
    }
}

/// <summary>Waits for a posture to be reached.</summary>
internal sealed class WaitMotion : Motion
{
    private readonly float _seconds;
    private readonly Action<Soldier>? _begin;

    public WaitMotion(float seconds, Action<Soldier>? begin = null) { _seconds = seconds; _begin = begin; }

    public override bool OnTheClock => true;

    public override void Begin(Soldier s) => _begin?.Invoke(s);

    public override bool Step(Soldier s, float dt) => (Time += dt) >= _seconds;
}

/// <summary>Over something, low and with a hand on it: a step up, a roll along the top or folded up through a window, whichever <see cref="Crossings"/> has for its height.</summary>
internal sealed class VaultMotion : Motion
{
    private const float Run = 1.6f;
    private readonly Vector3 _to;
    private readonly float _height, _middle, _thick, _clear;
    private Vector3 _from, _along;
    private Vector3? _offFrom, _offTo;
    private float _far, _wall, _yaw, _facing, _leaves, _side, _mid;
    private bool _planted, _landed;
    private Crossings? _over;

    /// <summary>Where the way over begins, if he was not quite there yet.</summary>
    public Vector3? Start { get; init; }

    /// <summary>Straight across the wall, the way he goes: he turns to it when his way is slanting.</summary>
    public Vector3? Square { get; init; }

    /// <summary>How far to his right he goes over it, where there is not enough of it on his left.</summary>
    public float Slide { get; init; }

    /// <summary>He steps up on it whatever its height: there is not enough of it to roll along.</summary>
    public bool Climbs { get; init; }

    private Vector3 _short, _right;

    /// <param name="middle">How far along the way the middle of the wall is, 0 to 1.</param>
    /// <param name="thick">How much of the way it takes up, metres.</param>
    /// <param name="clear">What is open above the top of it.</param>
    public VaultMotion(Vector3 to, float height, float middle = 0.5f, float thick = 0.3f, float clear = 9f) { _to = to; _height = height; _middle = middle; _thick = thick; _clear = clear; }

    public override float Whole => Run;

    public override void Begin(Soldier s)
    {
        _from = Start ?? s.Ground0;
        _short = (s.Ground0 - _from).LimitLength(1.5f);
        Vector3 d = _to - _from; d.Y = 0;
        _along = Square ?? d.Normalized(); _right = _along.Cross(Vector3.Up);
        _far = d.Dot(_along); _wall = _far * _middle; _side = d.Dot(_right); _mid = _side * _middle + Slide;
        _yaw = s.Yaw; _facing = Route.Heading(_along); _leaves = s.WantsYaw = Route.Heading(d.Normalized());
    }

    public override bool Step(Soldier s, float dt)
    {
        Time += dt;
        float t = Mathf.Clamp(Time / Run, 0, 1);
        float along = Along(t);
        Vector3 at = _from + _along * along + _right * Aside(t);
        at.Y = Mathf.Lerp(_from.Y, _to.Y, _far < 0.01f ? t : along / _far);
        s.Place(at + _short * (1 - Mathf.SmoothStep(0, 0.2f, t)));
        s.Yaw = Mathf.LerpAngle(Mathf.LerpAngle(_yaw, _facing, Mathf.SmoothStep(0, 0.12f, t)), _leaves, Mathf.SmoothStep(0.86f, 1, t));
        if (t > 0.72f && !_landed) { _landed = true; s.Say(SoldierCue.Step); }
        if (t > 0.86f && !_planted)
        {
            // Down, and where he will stand: he takes the last small step there while he straightens up.
            _planted = true;
            float yaw = s.Yaw;
            s.Yaw = _leaves; s.PlantFeet(false); s.Yaw = yaw;
        }

        return t >= 1;
    }

    /// <summary>What he stands off his way: back from the wall until he is up, and well clear of it when he comes down. It changes while no boot bears.</summary>
    public Vector3 Off(Func<Vector3, float, Vector3> away)
    {
        _offFrom ??= away(_from, 0.55f);
        _offTo ??= away(_to, 0.55f);
        float t = Mathf.Clamp(Time / Run, 0, 1);
        return _offFrom.Value * (1 - Mathf.SmoothStep(0.22f, 0.36f, t)) + _offTo.Value * Mathf.SmoothStep(0.56f, 0.72f, t);
    }

    /// <summary>How far to the side: to where he goes over while he is on his way up, and to where he will stand on the way down.</summary>
    private float Aside(float t) => _mid * Mathf.SmoothStep(0, 0.22f, t) + (_side - _mid) * Mathf.SmoothStep(0.56f, 0.78f, t);

    /// <summary>How far across his place is: up against it, over the top of it, and down.</summary>
    private float Along(float t) => _wall * Mathf.SmoothStep(0.10f, 0.46f, t) + (_far - _wall) * Mathf.SmoothStep(0.44f, 0.84f, t);

    public override void Shape(Soldier s, ref Pose p)
    {
        float t = Mathf.Clamp(Time / Run, 0, 1), size = s.Scale.X, z = (Along(t) + s.Aside.Dot(_along) - _wall) / size, aside = (_mid - Aside(t) - s.Aside.Dot(_right)) / size;
        // The wall lies as it lies, whichever way he is turned just now.
        float turned = Mathf.AngleDifference(s.Yaw, _facing);
        if (_over == null)
        {
            float end = (_far - _wall + (_offTo?.Dot(_along) ?? 0)) / size, stand = (_side - _mid + (_offTo?.Dot(_right) ?? 0)) / size;
            (Vector3 l, Vector3 r) = s.Ankles();
            (Vector3 toL, Vector3 toR) = s.WillStand();
            l = l.Rotated(Vector3.Up, -turned); r = r.Rotated(Vector3.Up, -turned);
            float last = Mathf.AngleDifference(_leaves, _facing);
            toL = toL.Rotated(Vector3.Up, -last); toR = toR.Rotated(Vector3.Up, -last);
            _over = new Crossings(_height / size, _thick / 2 / size, _clear / size, new(z, -aside), new(end, stand), new Vector2[] { new(z - l.Z, l.X - aside), new(z - r.Z, r.X - aside) }, new Vector2[] { new(end - toL.Z, stand + toL.X), new(end - toR.Z, stand + toR.X) }, Climbs);
        }

        float full = Mathf.SmoothStep(0, 0.08f, t) * (1 - Mathf.SmoothStep(0.88f, 1f, t));
        // His weapon comes down while he still gives at the knees, not when he has done with it.
        float hands = Mathf.SmoothStep(0, 0.10f, t) * (1 - Mathf.SmoothStep(0.86f, 1f, t));
        // How much of a window it is: there he goes through folded up, the weapon level ahead of him.
        float low = _over.Rolls ? 0 : Mathf.Clamp((1.75f - _clear) / 0.4f, 0, 1);
        BodyShift own = Recordings.Over.At(Warp(t)).Mirrored().Times(_over.Rolls ? 0.35f : 0.6f * (1 - 0.5f * low));
        WholeBody body = _over.Shape(t, z, aside, own);
        body.Turn(turned);
        Pose q = p;
        q.Aiming = 0; q.Slung = 0;
        q.Pelvis = body.Pelvis;
        q.Hip = q.Chest = _over.Chest(t) + new Vector3(0, Mathf.RadToDeg(turned), 0); q.Head = new(12, 0, 0);
        q.RightOn = 1;
        Soldier.HoldUpright(ref q);
        // Level already when he comes up to it: upright it would be in the lintel.
        float level = low * (1 - Mathf.SmoothStep(0.80f, 0.90f, t));
        if (level > 0)
        {
            Pose flat = q;
            flat.Hold(new(0.16f, -0.16f, -0.16f), 6, 2, 0);
            q = Pose.Lerp(q, flat, level);
        }

        // Rolling he has it beside him, along his trunk on the far side: not between him and the wall.
        float beside = _over.Beside(t);
        if (beside > 0)
        {
            Pose along = q;
            // Higher against the shoulder until his hand is past the edge.
            along.Gun = new(0.29f, -0.20f + 0.13f * (1 - Mathf.SmoothStep(0.26f, 0.38f, t)), 0.02f);
            along.GunTurn = Rig.Turn(-84, 4, 0).GetRotationQuaternion();
            q = Pose.Lerp(q, along, beside);
        }

        // The left palm goes to the top of it first, from above, and leaves it when his arm is at its end.
        Vector3 shoulders = body.Pelvis + new Basis(body.Chest) * (Rig.Shoulders - Rig.Rest[Rig.Pelvis]);
        Vector3 socket = shoulders + new Basis(body.Chest) * new Vector3(-0.2114f, 0, 0);
        float reach = (body.Hand[0] - socket).Length();
        float on = _over.HandOn(t) * Mathf.SmoothStep(0, 1, Mathf.Clamp((0.92f - reach) / 0.34f, 0, 1));
        // What it cannot reach any more it has let go of, and comes along.
        if (reach > 0.62f) { Vector3 back = (socket - body.Hand[0]) * (1 - 0.62f / reach); body.Hand[0] += back; body.Elbow[0] += back; }
        body.Hand[0].Y += 0.26f * (1 - on); body.Elbow[0].Y += 0.30f * (1 - on);
        // Before and after, his hands are where they are when he stands.
        body.Arm[0] = Mathf.SmoothStep(0.02f, 0.10f, t) * (1 - Mathf.SmoothStep(0.76f, 0.88f, t)); body.Arm[1] = 0.5f * body.Arm[0];
        q.LeftOpen = on; q.LeftPlaced = 0;
        q.LeftOn = 1 - on;
        q.Body = body;
        Pose free = Pose.Lerp(p, q, hands);
        p = Pose.Lerp(p, q, full);
        p.Body = body; p.Real = full;
        (p.Gun, p.GunTurn, p.LeftOn, p.RightOn, p.LeftHand, p.LeftTurn, p.RightHand, p.RightTurn, p.Aiming, p.Slung, p.Butted, p.LeftPlace, p.LeftPlaced) = (free.Gun, free.GunTurn, free.LeftOn, free.RightOn, free.LeftHand, free.LeftTurn, free.RightHand, free.RightTurn, free.Aiming, free.Slung, free.Butted, free.LeftPlace, free.LeftPlaced);
    }

    /// <summary>The recorded one took his time over other parts of it: his boot on top, the other past it, down.</summary>
    private static float Warp(float t) => t < 0.38f ? t / 0.38f * 0.30f : t < 0.62f ? Mathf.Lerp(0.30f, 0.66f, (t - 0.38f) / 0.24f) : t < 0.86f ? Mathf.Lerp(0.66f, 0.84f, (t - 0.62f) / 0.24f) : Mathf.Lerp(0.84f, 1, (t - 0.86f) / 0.14f);
}

/// <summary>Up or down a ladder, hand over hand, the weapon on his back.</summary>
internal sealed class ClimbMotion : Motion
{
    private const float Rung = 0.30f, Sling = 0.45f;
    private readonly Vector3 _to;
    private readonly float _yaw;
    private readonly bool _yawGiven;
    private Vector3 _from, _short;
    private float _rise, _run;

    public ClimbMotion(Vector3 to, float? yaw) { _to = to; _yaw = yaw ?? 0; _yawGiven = yaw != null; }

    public override void Begin(Soldier s)
    {
        _from = s.Post;
        _short = (s.Ground0 - _from).LimitLength(1.5f);
        _rise = _to.Y - _from.Y;
        _run = Mathf.Max(Mathf.Abs(_rise) / 1.1f, 0.5f);
        Vector3 d = _to - _from; d.Y = 0;
        if (_yawGiven) s.WantsYaw = _yaw;
        else if (d.Length() > 0.05f) s.WantsYaw = Route.Heading(_rise >= 0 ? d : -d);
    }

    public override float Whole => Sling + _run + Sling + 0.25f;

    /// <summary>As if he went up evenly: hands and boots go by this.</summary>
    private float Evenly => _rise * Mathf.Clamp((Time - Sling) / _run, 0, 1);

    /// <summary>He goes up by pushing: a boot is on its rung, his weight rises over it, and hangs a moment while the other comes after. Recorded stepping up on to a block, a third of the time is that moment.</summary>
    private float Up
    {
        get
        {
            float c = Mathf.Abs(Evenly) / Rung, n = Mathf.Floor(c), all = Mathf.Abs(_rise) / Rung;
            float pushed = Mathf.Min(all, n + Mathf.SmoothStep(0, 0.68f, c - n));
            // The last piece of a rung is no push, or he would arrive late.
            return Mathf.Sign(_rise) * Rung * Mathf.Lerp(pushed, c, Mathf.SmoothStep(all - 1, all, c));
        }
    }

    public override bool Step(Soldier s, float dt)
    {
        Time += dt;
        float end = Mathf.SmoothStep(Sling + _run, Sling + _run + 0.5f, Time), start = Mathf.SmoothStep(0, Sling, Time);
        // Down: he steps out over the edge first. Up: he steps over the top last.
        float across = _rise >= 0 ? end : start;
        Vector3 at = _from.Lerp(_to, across);
        at.Y = _from.Y + Up;
        s.Place(at + _short * (1 - Mathf.SmoothStep(0, Sling * 0.9f, Time)));
        if (Time < Sling + _run + Sling + 0.25f) return false;
        s.PlantFeet();
        return true;
    }

    public override void Shape(Soldier s, ref Pose p)
    {
        float t = Time, on = Mathf.SmoothStep(0, Sling, t) * (1 - Mathf.SmoothStep(Sling + _run + 0.1f, Sling + _run + Sling + 0.2f, t));
        float climbed = Mathf.Abs(Evenly), up = Up, goes = Evenly, push = Mathf.Abs(up) - climbed;
        Pose q = p;
        q.Slung = 1;
        q.Pelvis = new(0.02f * Mathf.Sin(climbed / Rung * Mathf.Pi), 0.93f, 0.12f - 0.25f * push);
        q.Hip = new(4 + 45 * push, 0, 5 * Mathf.Sin(climbed / Rung * Mathf.Pi)); q.Chest = new(9, 0, 0); q.Head = new(_rise > 0 ? -24 : 22, 0, 0);
        const float ladder = -0.36f;
        Basis chest = Rig.Turn(q.Chest);
        Vector3 shoulders = q.Pelvis + chest * (Rig.Shoulders - Rig.Rest[0]);
        q.Right(chest.Inverse() * (Hold(goes, up, 0, 1.52f, 0.19f, ladder + 0.02f) - shoulders), new(-0.15f, 0.55f, -0.8f), new(0, -0.7f, -0.7f));
        q.Left(chest.Inverse() * (Hold(goes, up, 1, 1.52f, -0.19f, ladder + 0.02f) - shoulders), new(0.15f, 0.55f, -0.8f), new(0, -0.7f, -0.7f));
        q.Loose = 1;
        q.LooseL = Hold(goes, up, 0, 0.24f, -0.13f, ladder + 0.17f); q.LooseR = Hold(goes, up, 1, 0.24f, 0.13f, ladder + 0.17f);
        q.PointL = q.PointR = 12;
        q.KneeL = new(-0.55f, 0.3f, -1); q.KneeR = new(0.55f, 0.3f, -1);
        p = Pose.Lerp(p, q, on);
    }

    /// <summary>A hand or boot that holds a rung while he passes it, then goes to the next but one.</summary>
    private static Vector3 Hold(float goes, float up, int turn, float height, float side, float out_)
    {
        float c = goes / (2 * Rung) + turn * 0.5f, n = Mathf.Floor(c), f = c - n;
        float at = n + Mathf.SmoothStep(0.5f, 1f, f);
        float free = Mathf.Sin(Mathf.Clamp((f - 0.5f) * 2, 0, 1) * Mathf.Pi);
        return new Vector3(side, height + ((at - turn * 0.5f) * 2 * Rung - up) + Rung * 0.5f, out_ + free * 0.09f);
    }
}
