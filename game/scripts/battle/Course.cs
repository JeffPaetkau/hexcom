using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Play;

/// <summary>His body turning at one speed over however many slices, gathering way and coming to rest softly; never further than what was ordered.</summary>
public sealed class EvenTurn
{
    /// <summary>One order to turn: the least the rules sell, a point.</summary>
    public const float Slice = 15f;

    private const float Fast = 100f, Gathers = 500f;
    private float _speed;

    /// <param name="off">Degrees still to go to where he is ordered to face.</param>
    /// <param name="goesOn">Another slice the same way is on its way: he need not slow down for this one.</param>
    public float Step(float off, bool goesOn, float delta)
    {
        var left = Mathf.Abs(off) + (goesOn ? Slice : 0f);
        var want = Mathf.Sign(off) * Mathf.Min(Fast, Mathf.Sqrt(2f * Gathers * left));
        _speed = Mathf.MoveToward(_speed, want, Gathers * delta);
        var by = _speed * delta;
        if (Mathf.Abs(by) < Mathf.Abs(off) && Mathf.Abs(off) > 0.05f) return by;
        if (!goesOn) _speed = 0;
        return off;
    }
}

/// <summary>
/// Which hex comes next on a line the hexes know nothing of. How far he is beside it is kept from step to step, so that a heading between two of their
/// directions is walked in turns to this side and that, and straight on the whole.
/// </summary>
public sealed class Course
{
    private float _beside, _bearing;
    private bool _set;

    public void Forget() => _set = false;

    /// <summary>The free place next to him that leaves him nearest to the line.</summary>
    public T? Next<T>(float bearing, Vector2 from, IEnumerable<(T Place, Vector2 At)> free) where T : struct
    {
        Turn(bearing);
        T? best = null;
        var least = float.MaxValue;
        foreach (var (place, at) in free)
        {
            var by = at - from;
            var (ahead, across) = Split(bearing, by);
            // Anything within a direction and a half of it is ahead; straighter wins where both are as near.
            if (ahead < 0.45f * by.Length()) continue;
            var worth = Mathf.Abs(_beside + across) + 0.05f * Mathf.Abs(across);
            if (worth < least) (best, least) = (place, worth);
        }
        return best;
    }

    public void Went(float bearing, Vector2 by)
    {
        Turn(bearing);
        _beside += Split(bearing, by).Across;
    }

    // The hand is never quite still, and a new line at every tremble would lead off along one of the six directions.
    private void Turn(float bearing)
    {
        if (!_set || Mathf.Abs(Mathf.AngleDifference(Mathf.DegToRad(_bearing), Mathf.DegToRad(bearing))) > Mathf.DegToRad(8f)) (_beside, _bearing, _set) = (0f, bearing, true);
    }

    private static (float Ahead, float Across) Split(float bearing, Vector2 by)
    {
        var (s, c) = (Mathf.Sin(Mathf.DegToRad(bearing)), Mathf.Cos(Mathf.DegToRad(bearing)));
        return (by.X * s - by.Y * c, by.X * c + by.Y * s);
    }
}
