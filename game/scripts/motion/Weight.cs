using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Motion;

/// <summary>
/// Which leg he rests on: when the weight moves, how hips, trunk and shoulders answer, and what the feet do about it. Mostly he swaps
/// legs with his feet where they are; now and then one of them takes a small step, turns on its heel or rolls onto its edge.
/// </summary>
/// <remarks>
/// A shift is an order to a few <see cref="Glide"/>s, nothing more; the knees and the height of the hips are solved from it afterwards by
/// <see cref="Standing"/>. The feet are planted unless <see cref="Moving"/>, and a foot is only moved once the other leg has the load.
/// </remarks>
public sealed class Weight
{
    private readonly WeightTuning _set;
    private readonly Random _random;
    private readonly Turns _turns;
    private readonly Breath _breath;
    private readonly float _base;

    // Load share and millimetres forward; the same a moment later and slower, which is what the head follows.
    private readonly Glide _load, _late;
    // Which leg (0 left, 1 right), its knee, and how far he has left the base pose's own knees behind (0 to 1).
    private readonly Glide _leg;
    private readonly Glide _trunk = new(), _hips = new(), _answer = new(), _lift = new(), _back = new();
    private readonly Foot[] _feet;
    private Lean? _lean;
    private Footing? _footing;
    private double _nextShift, _nextLean, _nextStep, _nextSettle, _nextFidget;

    /// <param name="set">The numbers.</param>
    /// <param name="random">This man's chances.</param>
    /// <param name="turns">Keeps the larger movements apart.</param>
    /// <param name="breath">Some shifts end in a deep breath out.</param>
    /// <param name="baseLoad">Where the base pose has the hips between the feet: 0 over the left ankle, 1 over the right.</param>
    /// <param name="heels">From each ankle to the back of its heel, flat on the floor, right then left: what a foot turns on.</param>
    public Weight(WeightTuning set, Random random, Turns turns, Breath breath, float baseLoad, Vector3[] heels)
    {
        (_set, _random, _turns, _breath, _base) = (set, random, turns, breath, baseLoad);
        _load = new Glide(new Vector3(baseLoad, 0, 0));
        _late = new Glide(new Vector3(baseLoad, 0, 0));
        _leg = new Glide(new Vector3(baseLoad > 0.5f ? 1f : 0f, set.Knee, 0f));
        _feet = [new Foot(heels[0]), new Foot(heels[1])];
        Rest(0);
    }

    /// <summary>Hips between the feet (0 left, 1 right).</summary>
    public float Load { get; private set; }

    /// <summary>How much of that the head has not caught up with yet.</summary>
    public float Ahead { get; private set; }

    /// <summary>Hips forward of the line between the feet, metres, on top of the base pose.</summary>
    public float Forward { get; private set; }

    /// <summary>The leg that sets the height of the hips (0 left, 1 right), its knee, and how much of the base pose's knees is gone.</summary>
    public float Leg { get; private set; }
    public float Knee { get; private set; }
    public float Rested { get; private set; }

    /// <summary>Turns away from the base pose, degrees: pitch, yaw, roll.</summary>
    public Vector3 HipsTurn { get; private set; }
    public Vector3 ChestTurn { get; private set; }

    /// <summary>How far each shoulder is lifted and drawn back, degrees, right then left.</summary>
    public Vector2 Lifted { get; private set; }
    public Vector2 Drawn { get; private set; }

    public string Doing { get; private set; } = "";

    /// <summary>A foot's pose away from the base pose, right (0) or left (1).</summary>
    public FootPose FootAt(int side, double t) => _feet[side].At(t, _set);

    /// <summary>Whether any of a foot is off the floor or turning on it.</summary>
    public bool Moving(int side, double t) => _feet[side].Moving(t);

    /// <summary>Puts every wait back to a fresh one, counted from now.</summary>
    public void Rest(double t)
    {
        _nextShift = t + _random.Range(8f, 16f);
        _nextSettle = t + _random.Range(10f, 18f);
        _nextLean = t + _random.Range(16f, 30f);
        _nextStep = t + _random.Range(60f, 100f);
        _nextFidget = t + _random.Range(35f, 70f);
    }

    public void Advance(double t, bool free)
    {
        if (free && _set.Amount > 0f && _turns.Free(t))
        {
            if (t >= _nextLean) Swap(t);
            else if (t >= _nextStep) Step(t);
            else if (t >= _nextFidget) Fidget(t);
            else if (t >= _nextShift) Shift(t);
            else if (t >= _nextSettle) Settle(t);
        }

        var load = _load.At(t);
        Load = load.X;
        Ahead = Load - _late.At(t).X;
        Forward = load.Y / 1000f;
        var leg = _leg.At(t);
        (Leg, Knee, Rested) = (leg.X, leg.Y, leg.Z);
        var hips = _hips.At(t);
        HipsTurn = hips;
        ChestTurn = _trunk.At(t) + new Vector3(0f, hips.Y * 0.4f, _answer.At(t).X);
        var lift = _lift.At(t);
        var back = _back.At(t);
        Lifted = new Vector2(lift.X, lift.Y);
        Drawn = new Vector2(back.X, back.Y);
    }

    /// <summary>Does one thing now, by name, whatever the waits say. Returns whether it knows the name.</summary>
    public bool Do(string what, string? which, double t)
    {
        switch (what)
        {
            case "lean": Swap(t, _set.Leans.FirstOrDefault(l => l.Name == which)); return true;
            case "step": Step(t, _set.Footings.FirstOrDefault(f => f.Name == which)); return true;
            case "shift": Shift(t); return true;
            case "settle": Settle(t); return true;
            case "foot": Fidget(t, which); return true;
            case "shoulder": RollShoulder(t); return true;
            default: return false;
        }
    }

    /// <summary>From one leg to the other, feet where they are.</summary>
    private void Swap(double t, Lean? to = null)
    {
        _nextLean = t + _random.Wait(_set.LeanEvery, 18f);
        _nextShift = Math.Max(_nextShift, t + _random.Range(9f, 18f));
        _nextStep = Math.Max(_nextStep, t + _random.Range(14f, 22f));
        // With the feet still as wide as the base pose has them, neither leg can be rested on: he brings one in first.
        if (_footing is null && _set.Footings.Length > 0) { Step(t, null, to); return; }
        to ??= Draw(_set.Leans.Where(l => l != _lean).ToArray(), l => l.Chance);
        if (to is null) return;
        Doing = to.Name;
        Onto(to, t);
        if (_random.NextSingle() < _set.SighAfter) _breath.Deepen();
    }

    /// <summary>The weight settles where a lean wants it: a decision, a touch too far, and back. Returns when it is there.</summary>
    private double Onto(Lean lean, double t)
    {
        _lean = lean;
        var to = _base + (lean.Load + _random.Range(-0.5f, 0.5f) * lean.Spread) * _set.Amount;
        var seconds = Go(to, _random.Range(-6f, 6f), t);
        _leg.MoveTo(new Vector3(lean.Leg, lean.Knee + _random.Range(-1.2f, 1.8f), 1f), t + seconds * 0.1f, seconds * 1.15f);
        Trunk(t, seconds * 1.2f, lean.Drop * _random.Range(0.8f, 1.2f), lean.Turn);
        _turns.Take(t, seconds + 1f);
        return t + seconds;
    }

    /// <summary>Sends the hips to a load. The far end is overrun by a little and taken back; the head sets off later and arrives later.</summary>
    private float Go(float to, float forward, double t)
    {
        var from = _load.Target.X;
        var seconds = _random.Range(_set.ShiftSeconds) * (0.75f + 1.2f * MathF.Min(MathF.Abs(to - from), 0.4f));
        var past = to + (to - from) * _set.Overshoot;
        _load.MoveTo(new Vector3(past, forward, 0f), t, seconds);
        _load.MoveTo(new Vector3(to, forward, 0f), t + seconds * 0.8f, 1.1f);
        _late.MoveTo(new Vector3(to, 0f, 0f), t + 0.12, seconds * 1.5f);
        return seconds;
    }

    /// <summary>A little more or less on the leg he is on. One in four goes in two stages.</summary>
    private void Shift(double t)
    {
        _nextShift = t + _random.Wait(_set.ShiftEvery, 8f);
        var middle = _base + (_lean?.Load ?? 0f) * _set.Amount;
        var spread = _lean?.Spread ?? 0.05f;
        var from = _load.Target.X;
        var to = from;
        for (var i = 0; i < 12 && MathF.Abs(to - from) < _set.LeastShift; i++) to = middle + _random.Range(-1.5f, 1.5f) * spread;
        Doing = $"shift {from:F2} to {to:F2}";
        var forward = _random.Range(-9f, 9f);
        if (_random.NextSingle() < 0.25f)
        {
            var first = Go(Mathf.Lerp(from, to, _random.Range(0.45f, 0.65f)), forward * 0.6f, t);
            t += first + _random.Range(0.2f, 0.8f);
        }
        var seconds = Go(to, forward, t);
        Trunk(t, seconds * 1.2f, _hips.Target.Z, _hips.Target.Y);
        _turns.Take(t, seconds + 0.6f);
    }

    /// <summary>The hips tilt and turn as told, and the trunk takes a slightly different line each time.</summary>
    private void Trunk(double t, float seconds, float drop, float turn)
    {
        // The shoulders answer once the hips are nearly there; together they would throw the head across.
        _answer.MoveTo(new Vector3(-drop * _set.ShoulderAnswer, 0f, 0f), t + seconds * 0.3f, seconds * 1.35f);
        _hips.MoveTo(new Vector3(_random.Range(-1f, 1f), turn + _random.Range(-1.2f, 1.2f), drop), t, seconds);
        _trunk.MoveTo(new Vector3(_random.Range(-1.4f, 1.2f), _random.Range(-1.8f, 1.8f), _random.Range(-0.8f, 0.8f)), t + _random.Range(0f, 0.15f), seconds * _random.Range(1f, 1.3f));
    }

    /// <summary>A small resettling of the trunk, or the shoulders lifted and let go.</summary>
    private void Settle(double t)
    {
        _nextSettle = t + _random.Wait(_set.SettleEvery, 9f);
        var draw = _random.NextSingle();
        if (draw < 0.62f)
        {
            Doing = "settles";
            var seconds = _random.Range(1.4f, 2.6f);
            Trunk(t, seconds, _hips.Target.Z, _hips.Target.Y);
            _turns.Take(t, seconds);
        }
        else if (draw < 0.85f)
        {
            Doing = "shoulders";
            var up = _random.Range(1.4f, 2.8f);
            var rise = _random.Range(0.55f, 0.85f);
            _lift.MoveTo(new Vector3(up, up * _random.Range(0.6f, 1.2f), 0f), t, rise);
            _lift.MoveTo(new Vector3(_random.Range(-0.8f, 0.3f), _random.Range(-0.8f, 0.3f), 0f), t + rise * 0.85f, rise * 1.8f);
            _turns.Take(t, rise * 2.6f);
        }
        else RollShoulder(t);
    }

    /// <summary>One shoulder goes up, back and down again, to ease a strap.</summary>
    private void RollShoulder(double t)
    {
        Doing = "rolls a shoulder";
        var side = _random.NextSingle() < 0.5f ? new Vector3(1f, 0.15f, 0f) : new Vector3(0.15f, 1f, 0f);
        var up = _random.Range(3.5f, 5f);
        const float beat = 0.55f;
        _lift.MoveTo(side * up, t, beat);
        _back.MoveTo(side * up * 0.9f, t + beat * 0.55f, beat);
        _lift.MoveTo(-side * 0.6f, t + beat * 1.05f, beat * 1.6f);
        _back.MoveTo(Vector3.Zero, t + beat * 1.9f, beat * 2f);
        _turns.Take(t, beat * 4f);
    }

    /// <summary>One foot is moved, lazily, once the other leg has the weight; then he settles, usually on the leg he freed it from.</summary>
    private void Step(double t, Footing? to = null, Lean? then = null)
    {
        _nextStep = t + _random.Wait(_set.StepEvery, 45f);
        _nextLean = Math.Max(_nextLean, t + _random.Range(16f, 30f));
        _nextShift = Math.Max(_nextShift, t + _random.Range(12f, 20f));
        if (to is null)
        {
            // One foot at a time if there is such a footing: moving both sends the hips there and back, which looks unsteady.
            var others = _set.Footings.Where(f => f != _footing).ToArray();
            var near = others.Where(f => Far(f.RightFoot, 0) != Far(f.LeftFoot, 1)).ToArray();
            to = Draw(near.Length > 0 ? near : others, f => f.Chance);
        }
        if (to is null) return;
        _footing = to;
        Doing = $"steps: {to.Name}";

        var at = t;
        var last = -1;
        foreach (var side in _load.Target.X >= 0.5f ? new[] { 1, 0 } : [0, 1])
        {
            var goal = side == 0 ? to.RightFoot : to.LeftFoot;
            if (!Far(goal, side)) continue;
            var place = new Vector3(goal[0] + _random.Range(-6f, 6f), 0f, goal[1] + _random.Range(-6f, 6f)) / 1000f;
            // The right foot is freed by going left, the left by going right.
            var now = _load.Target.X;
            var clear = side == 0 ? MathF.Min(now, _set.RightFreeAt) : MathF.Max(now, _set.LeftFreeAt);
            if (MathF.Abs(clear - now) > 0.01f)
            {
                var lean = 0.55f + MathF.Abs(clear - now) * _random.Range(4f, 5.5f);
                _load.MoveTo(new Vector3(clear, _load.Target.Y, 0f), at, lean);
                _late.MoveTo(new Vector3(clear, 0f, 0f), at + 0.1, lean * 1.4f);
                at += lean * 0.85f;
            }
            var seconds = _set.StepSeconds * _random.Range(0.9f, 1.2f);
            _feet[side].Step(place, goal[2] + _random.Range(-1.5f, 1.5f), at, seconds);
            at += seconds * 0.8f;
            last = side;
        }
        // The weight stays off the foot that has just come down.
        var leg = last == 1 ? 1f : 0f;
        then ??= Draw(_set.Leans.Where(l => l.Leg == leg).ToArray(), l => l.Chance) ?? _lean;
        if (then is not null) at = Onto(then, at);
        _turns.Take(t, (float)(at - t) + 1f);
    }

    /// <summary>Whether a footing has a foot far enough from where it stands to be worth a step.</summary>
    private bool Far(float[] goal, int side) => new Vector3(goal[0], 0f, goal[1]).DistanceTo(_feet[side].Place * 1000f) > 26f;

    /// <summary>The resting foot is not nailed down: it turns on its heel, rolls to its outer edge for a while, or knocks its toe on the floor.</summary>
    private void Fidget(double t, string? which = null)
    {
        _nextFidget = t + _random.Wait(_set.FidgetEvery, 30f);
        if (_leg.Target.Z < 0.5f && which is null) return;
        var side = _leg.Target.X > 0.5f ? 1 : 0;
        var draw = _random.NextSingle();
        which ??= draw < 0.55f ? "turn" : draw < 0.88f ? "edge" : "tap";
        Doing = $"foot: {which}";
        switch (which)
        {
            case "turn":
                // Away from where it is, but never far from where the footing has it.
                var by = _random.Range(5f, 9f) * (_feet[side].Yaw > (_footing is null ? 0f : (side == 0 ? _footing.RightFoot : _footing.LeftFoot)[2]) ? -1f : 1f);
                _feet[side].TurnOnHeel(by, t, _random.Range(0.55f, 0.8f));
                _turns.Take(t, 1f);
                break;
            case "edge":
                var hold = _random.Range(4f, 9f);
                _feet[side].Roll(_random.Range(4f, 7f), t, 0.9f, hold);
                _turns.Take(t, 1.2f);
                _nextLean = Math.Max(_nextLean, t + hold + 3f);
                _nextStep = Math.Max(_nextStep, t + hold + 3f);
                break;
            default:
                _feet[side].Tap(_random.Next(2, 4), t);
                _turns.Take(t, 1.4f);
                break;
        }
    }

    private T? Draw<T>(IReadOnlyList<T> from, Func<T, float> chance) where T : class
    {
        if (from.Count == 0) return null;
        var draw = _random.NextSingle() * from.Sum(chance);
        return from.FirstOrDefault(f => (draw -= chance(f)) <= 0f) ?? from[^1];
    }
}

/// <summary>
/// A foot away from the base pose: where it has been moved to (metres), where the hips take it to be (they follow a step slowly, where the
/// foot is quick), how far it is turned; how high it is lifted; the heel, toe or inner edge raised, degrees.
/// </summary>
public readonly record struct FootPose(Vector3 Move, Vector3 Borne, float Yaw, float Lift, float HeelUp, float ToeUp, float InnerUp);

/// <summary>One foot: where it is planted, and whatever is taking it somewhere else.</summary>
public sealed class Foot(Vector3 heel)
{
    private readonly Glide _tilt = new(), _borne = new();
    private Vector3 _from, _to;
    private float _yawFrom, _yawTo;
    private double _start = double.NegativeInfinity, _seconds = 1, _tilted = double.NegativeInfinity, _level = double.NegativeInfinity;
    private bool _stepping;

    public Vector3 Place => _to;
    public float Yaw => _yawTo;

    public void Step(Vector3 place, float yaw, double start, double seconds)
    {
        (_from, _yawFrom) = (_to, _yawTo);
        (_to, _yawTo, _start, _seconds, _stepping) = (place, yaw, start, seconds, true);
        _borne.MoveTo(place, start + 0.18 * seconds, seconds + 1.0);
    }

    /// <summary>The toe swings round a planted heel, just clear of the floor.</summary>
    public void TurnOnHeel(float degrees, double start, float seconds)
    {
        var before = new Quaternion(Vector3.Up, Mathf.DegToRad(_yawTo)) * heel;
        var after = new Quaternion(Vector3.Up, Mathf.DegToRad(_yawTo + degrees)) * heel;
        Step(_to + before - after, _yawTo + degrees, start, seconds);
        _stepping = false;
        Tilt(new Vector3(3.5f, 0f, 0f), start, seconds * 0.5f);
        Tilt(Vector3.Zero, start + seconds * 0.5, seconds * 0.5f);
    }

    /// <summary>Onto the outer edge, a while there, and flat again.</summary>
    public void Roll(float degrees, double start, float seconds, float hold)
    {
        Tilt(new Vector3(0f, degrees, 0f), start, seconds);
        Tilt(Vector3.Zero, start + seconds + hold, seconds);
    }

    /// <summary>The toe lifts and knocks on the floor.</summary>
    public void Tap(int times, double start)
    {
        for (var i = 0; i < times; i++)
        {
            Tilt(new Vector3(6f, 0f, 0f), start, 0.24f);
            Tilt(Vector3.Zero, start + 0.24, 0.15f);
            start += 0.46;
        }
    }

    private void Tilt(Vector3 to, double start, float seconds)
    {
        // From leaving the floor until it is flat again, holds and knocks included.
        if (_tilt.Target == Vector3.Zero && start > _level + 1.0) _tilted = start;
        _level = start + seconds;
        _tilt.MoveTo(to, start, seconds);
    }

    public bool Moving(double t) => (t > _start && t < _start + _seconds) || (t > _tilted && t < _level);

    public FootPose At(double t, WeightTuning set)
    {
        var tilt = _tilt.At(t);
        var borne = _borne.At(t);
        var u = (float)((t - _start) / _seconds);
        if (u >= 1f) return new FootPose(_to, borne, _yawTo, 0f, 0f, tilt.X, tilt.Y);
        if (u <= 0f) return new FootPose(_from, borne, _yawFrom, 0f, 0f, tilt.X, tilt.Y);
        if (!_stepping)
        {
            var turn = Ease.Reach(u);
            return new FootPose(_from.Lerp(_to, turn), borne, Mathf.Lerp(_yawFrom, _yawTo, turn), 0f, 0f, tilt.X, tilt.Y);
        }
        // The heel peels first, the foot travels only while it is clear, and it is set down flat.
        var travel = Ease.Reach((u - 0.18f) / 0.64f);
        return new FootPose(_from.Lerp(_to, travel), borne, Mathf.Lerp(_yawFrom, _yawTo, travel),
            set.StepLiftMm / 1000f * Ease.Bump((u - 0.06f) / 0.94f), set.StepPeel * Ease.Bump(u / 0.8f), tilt.X, tilt.Y);
    }
}
