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

    public bool Holds { get; init; }

    public Clip Key(float at, Edit? edit, Way way = Way.Smooth) { _keys.Add((at, edit, way)); return this; }

    public Clip On(float at, Action<Soldier> what) { _events.Add((at, what)); return this; }

    public override bool Step(Soldier s, float dt)
    {
        Time += dt;
        while (_fired < _events.Count && _events[_fired].At <= Time) _events[_fired++].Do(s);
        return Time >= _keys[^1].At;
    }

    public override void Shape(Soldier s, ref Pose p)
    {
        int i = 0;
        while (i < _keys.Count - 2 && _keys[i + 1].At <= Time) i++;
        (float a, Edit? from, _) = _keys[i];
        (float b, Edit? to, Way way) = _keys[i + 1];
        float t = Mathf.Clamp((Time - a) / Mathf.Max(b - a, 1e-4f), 0, 1);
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
        s.Stride(_route.At(_gone), step, _pace, ahead =>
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

    public override void Begin(Soldier s) => _begin?.Invoke(s);

    public override bool Step(Soldier s, float dt) => (Time += dt) >= _seconds;
}

/// <summary>Over a waist-high wall: a hand on it, both legs across, down the other side.</summary>
internal sealed class VaultMotion : Motion
{
    private const float Run = 1.15f;
    private readonly Vector3 _to;
    private readonly float _height;
    private Vector3 _from;
    private Vector3 _along;
    private float _far, _wall;
    private readonly float _middle;

    /// <param name="middle">How far along the way the middle of the wall is, 0 to 1.</param>
    public VaultMotion(Vector3 to, float height, float middle = 0.5f) { _to = to; _height = height; _middle = middle; }

    public override float Whole => Run;

    public override void Begin(Soldier s)
    {
        _from = s.Ground0;
        Vector3 d = _to - _from; d.Y = 0;
        _far = d.Length(); _along = d.Normalized(); _wall = _far * _middle;
        s.Yaw = s.WantsYaw = Route.Heading(_along);
    }

    public override bool Step(Soldier s, float dt)
    {
        Time += dt;
        float t = Mathf.Clamp(Time / Run, 0, 1);
        float e = Mathf.Lerp(t, Mathf.SmoothStep(0, 1, t), 0.7f);
        Vector3 at = _from.Lerp(_to, e);
        s.Place(at);
        if (t < 1) return false;
        s.PlantFeet();
        return true;
    }

    public override void Shape(Soldier s, ref Pose p)
    {
        float t = Mathf.Clamp(Time / Run, 0, 1), e = Mathf.Lerp(t, Mathf.SmoothStep(0, 1, t), 0.7f);
        float over = Mathf.Pow(Arch(Mathf.Pi * Mathf.Clamp(t * 1.05f, 0, 1)), 1.3f), x = _far * e;
        float full = Mathf.SmoothStep(0, 0.16f, t) * (1 - Mathf.SmoothStep(0.86f, 1f, t));
        Pose q = p;
        q.Pelvis = new(0.10f * over, Mathf.Lerp(0.86f, _height + 0.42f, over), 0.05f);
        q.Hip = new(18 + 16 * over, 14 * over, 22 * over);
        q.Chest = new(22 + 20 * over, 6, 10 * over);
        q.Head = new(12, 0, 0);
        q.Hold(new(0.22f, -0.30f, -0.18f), 20, 12, 0);
        // The left palm stays on the top of the wall while the body passes it.
        var wall = new Vector3(-0.26f, _height, -(_wall - x) - 0.02f);
        Basis chest = Rig.Turn(q.Chest);
        Vector3 shoulders = q.Pelvis + chest * (Rig.Shoulders - Rig.Rest[0]);
        float on = Mathf.SmoothStep(0.08f, 0.25f, t) * (1 - Mathf.SmoothStep(0.62f, 0.80f, t));
        q.Left(chest.Inverse() * (wall - shoulders), chest.Inverse() * new Vector3(-0.3f, -0.1f, -1), chest.Inverse() * Vector3.Down);
        q.LeftOpen = 1;
        q.LeftOn = 1 - on;
        q.Loose = 1;
        // Right leg first, then the left, each lifted clear of the wall.
        q.LooseR = Swing(x, t - 0.02f, 0.16f); q.LooseL = Swing(x, t - Mathf.Lerp(0.09f, 0.20f, Mathf.Clamp((_far - 1f) / 0.9f, 0, 1)), -0.10f);
        q.PointR = q.PointL = 25 * over;
        q.KneeR = new(0.35f, 0.4f, -1); q.KneeL = new(-0.1f, 0.5f, -1);
        p = Pose.Lerp(p, q, full);
    }

    private static float Arch(float a) => Mathf.Max(0, Mathf.Sin(a));

    private Vector3 Swing(float x, float t, float side)
    {
        float s = Mathf.SmoothStep(0.06f, 0.72f, t);
        float at = Mathf.Lerp(0.10f, _far - 0.05f, s);
        // With no run at it the boots have to go straight up and straight down again to clear the edges.
        float steep = Mathf.Lerp(0.35f, 0.8f, Mathf.Clamp((_far - 1f) / 0.9f, 0, 1));
        return new Vector3(side + (side > 0 ? 0.12f : 0.18f) * Mathf.Sin(s * Mathf.Pi), 0.11f + (_height + 0.16f) * Mathf.Pow(Arch(s * Mathf.Pi), steep), x - at);
    }
}

/// <summary>Up or down a ladder, hand over hand, the weapon on his back.</summary>
internal sealed class ClimbMotion : Motion
{
    private const float Rung = 0.30f, Sling = 0.45f;
    private readonly Vector3 _to;
    private readonly float _yaw;
    private readonly bool _yawGiven;
    private Vector3 _from;
    private float _rise, _run;

    public ClimbMotion(Vector3 to, float? yaw) { _to = to; _yaw = yaw ?? 0; _yawGiven = yaw != null; }

    public override void Begin(Soldier s)
    {
        _from = s.Ground0;
        _rise = _to.Y - _from.Y;
        _run = Mathf.Max(Mathf.Abs(_rise) / 1.1f, 0.5f);
        Vector3 d = _to - _from; d.Y = 0;
        if (_yawGiven) s.WantsYaw = _yaw;
        else if (d.Length() > 0.05f) s.WantsYaw = Route.Heading(_rise >= 0 ? d : -d);
    }

    public override float Whole => Sling + _run + Sling + 0.25f;

    private float Up => _rise * Mathf.Clamp((Time - Sling) / _run, 0, 1);

    public override bool Step(Soldier s, float dt)
    {
        Time += dt;
        float end = Mathf.SmoothStep(Sling + _run, Sling + _run + 0.5f, Time), start = Mathf.SmoothStep(0, Sling, Time);
        // Down: he steps out over the edge first. Up: he steps over the top last.
        float across = _rise >= 0 ? end : start;
        Vector3 at = _from.Lerp(_to, across);
        at.Y = _from.Y + Up;
        s.Place(at);
        if (Time < Sling + _run + Sling + 0.25f) return false;
        s.PlantFeet();
        return true;
    }

    public override void Shape(Soldier s, ref Pose p)
    {
        float t = Time, on = Mathf.SmoothStep(0, Sling, t) * (1 - Mathf.SmoothStep(Sling + _run + 0.1f, Sling + _run + Sling + 0.2f, t));
        float climbed = Mathf.Abs(Up), up = Up;
        Pose q = p;
        q.Slung = 1;
        q.Pelvis = new(0.02f * Mathf.Sin(climbed / Rung * Mathf.Pi), 0.93f, 0.12f);
        q.Hip = new(4, 0, 5 * Mathf.Sin(climbed / Rung * Mathf.Pi)); q.Chest = new(9, 0, 0); q.Head = new(_rise > 0 ? -24 : 22, 0, 0);
        const float ladder = -0.36f;
        Basis chest = Rig.Turn(q.Chest);
        Vector3 shoulders = q.Pelvis + chest * (Rig.Shoulders - Rig.Rest[0]);
        q.Right(chest.Inverse() * (Hold(up, 0, 1.52f, 0.19f, ladder + 0.02f) - shoulders), new(-0.15f, 0.55f, -0.8f), new(0, -0.7f, -0.7f));
        q.Left(chest.Inverse() * (Hold(up, 1, 1.52f, -0.19f, ladder + 0.02f) - shoulders), new(0.15f, 0.55f, -0.8f), new(0, -0.7f, -0.7f));
        q.Loose = 1;
        q.LooseL = Hold(up, 0, 0.24f, -0.13f, ladder + 0.17f); q.LooseR = Hold(up, 1, 0.24f, 0.13f, ladder + 0.17f);
        q.PointL = q.PointR = 12;
        q.KneeL = new(-0.55f, 0.3f, -1); q.KneeR = new(0.55f, 0.3f, -1);
        p = Pose.Lerp(p, q, on);
    }

    /// <summary>A hand or boot that holds a rung while he passes it, then goes to the next but one.</summary>
    private static Vector3 Hold(float up, int turn, float height, float side, float out_)
    {
        float c = up / (2 * Rung) + turn * 0.5f, n = Mathf.Floor(c), f = c - n;
        float at = n + Mathf.SmoothStep(0.5f, 1f, f);
        float free = Mathf.Sin(Mathf.Clamp((f - 0.5f) * 2, 0, 1) * Mathf.Pi);
        return new Vector3(side, height + ((at - turn * 0.5f) * 2 * Rung - up) + Rung * 0.5f, out_ + free * 0.09f);
    }
}
