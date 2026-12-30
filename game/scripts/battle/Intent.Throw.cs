using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;

namespace Hexcom.Game.Play;

// Something to throw in his hand, seen with him. Where the dot meets the ground is no way to say how far: from the height of a man's eyes a degree up or down is
// four metres at fifteen, and a wall under the dot takes it. So the hand says how far, a metre for a degree, whatever stands between, and the wheel how high.
public sealed partial class Intent
{
    private const float Nearest = 3f, MetresPerDegree = 1f;

    /// <summary>The landing keeps to its hex until another is nearer by so much, metres: he breathes, and the lens with him.</summary>
    private const float Holds = 0.2f;

    private float? _reaches;
    private Hex? _lands;
    private double? _peak;
    private Order? _asks;
    private double _unseen;

    /// <summary>He has it in his hand and one sees with him.</summary>
    public bool InTheHand => Open && Mode == Mode.Grenade && Keyed;

    /// <summary>The hand says how far. Not in at a door, where the rules pick the place, and not when a place was given.</summary>
    public bool Throws => InTheHand && ThrowsIn is null && CursorAt is null && Pinned is null;

    /// <summary>How far he means to throw, metres.</summary>
    public float? Far => Throws ? _reaches : null;

    /// <summary>Told to throw with one of ours in it he asks once: the next click does it.</summary>
    public bool AsksToThrow => _asks is not null && InTheHand && Landing is { } at && _asks.Equals(ThrowAt(at));

    /// <summary>Something stands between his eyes and where it lands.</summary>
    public bool LandsUnseen { get; private set; }

    /// <summary>The hand moved by so many degrees, up is further.</summary>
    public void Reaches(float up)
    {
        if (_reaches is { } far && Throws) _reaches = Mathf.Clamp(far + up * MetresPerDegree, Nearest, Farthest);
    }

    private float Farthest => (float)_survey.ThrowReach;

    /// <summary>Flat or high, of the ways that go there: one further up or down from the one it takes now.</summary>
    private void Higher(int by)
    {
        if (Landing is not { } at || _survey.ThrowPeaks(Hex.At(at.X, at.Z)) is not { Count: > 0 } goes) return;
        var now = _survey.Plan(ThrowAt(at)).Throw?.Peak ?? goes[0];
        _peak = goes[Math.Clamp(goes.ToList().IndexOf(now) + by, 0, goes.Count - 1)];
        Version++;
    }

    /// <summary>In how many ways it goes there.</summary>
    public int WaysToThrow => Throws && Landing is { } at ? _survey.ThrowPeaks(Hex.At(at.X, at.Z)).Count : 0;

    /// <summary>As high as he was told, or as near to that as it goes there. Null: whatever goes first.</summary>
    private double? PeakTo(Hex at)
        => _peak is { } wanted && InTheHand && _survey.ThrowPeaks(at) is { Count: > 0 } goes ? goes.MinBy(p => Math.Abs(p - wanted)) : null;

    private void EmptyHand() => (_reaches, _lands, _peak, _asks, _unseen, LandsUnseen) = (null, null, null, null, 0, false);

    /// <summary>Where the hand has it land, on the line in the middle of the picture; of the hexes there the nearest one can stand on, or every crate would be a hole.</summary>
    private Vector3? ByHand()
    {
        if (!Throws || Me is not { } me) return null;
        var feet = _footing.At(me);
        // It begins where he looks, as far as he can be said to look anywhere near.
        _reaches ??= Mathf.Clamp(Cursor is { } at ? new Vector2(at.X - feet.X, at.Z - feet.Z).Length() : 9f, 6f, 15f);
        var lens = _camera.Lens.GlobalPosition;
        var way = Heading is { } looks ? Bearings.Ahead(looks) : (-_camera.Lens.GlobalBasis.Z with { Y = 0 }).Normalized();
        // The lens stands beside his head: the landing is to be so far from him, and under the middle of the picture.
        var off = new Vector2(lens.X - feet.X, lens.Z - feet.Z);
        var along = off.Dot(new Vector2(way.X, way.Z));
        var meant = lens + way * (-along + Mathf.Sqrt(Mathf.Max(0f, along * along - off.LengthSquared() + _reaches.Value * _reaches.Value)));

        var here = Hex.At(meant.X, meant.Z);
        var best = Enumerable.Range(0, 6).Select(here.Neighbour).Prepend(here).Where(Lands).Cast<Hex?>().MinBy(h => Off(h!.Value));
        if (_lands is { } kept && best is { } nearer && Lands(kept) && Off(kept) < Off(nearer) + Holds) best = kept;
        _lands = best;
        return best is { } hex ? _footing.At(hex) : meant with { Y = _site.HeightAt(meant.X, meant.Z) };

        bool Lands(Hex hex) => _field.CanStand(hex) && _field.Stand(me.Where).DistanceTo(_field.Stand(hex)) <= _survey.ThrowReach;
        float Off(Hex hex) => new Vector2((float)hex.Centre.X - meant.X, (float)hex.Centre.Z - meant.Z).Length();
    }

    /// <summary>Whether he could see it land; not to and fro for a moment behind a post.</summary>
    private void SeesItLand(double delta)
    {
        if (!InTheHand || Aimed3() is not { } at) { (_unseen, LandsUnseen) = (0, false); return; }
        _unseen = Math.Clamp(_unseen + (Covered(at + Vector3.Up * 0.2f) ? delta : -delta), 0, 0.2);
        var was = LandsUnseen;
        LandsUnseen = _unseen >= 0.2 || LandsUnseen && _unseen > 0;
        if (was != LandsUnseen) Version++;
    }

    private Vector3? Aimed3() => ThrowsIn?.Order is ThrowInOrder { At: var inside } ? _footing.At(inside) : Landing;

    private bool Covered(Vector3 at)
    {
        var from = _camera.Lens.GlobalPosition;
        var (way, far) = (from.DirectionTo(at), from.DistanceTo(at));
        if (Stops?.Invoke(from, way) is { } wall && wall < far - 0.3f) return true;
        for (var t = 1f; t < far - 0.5f; t += 0.5f)
            if (from + way * t is var p && p.Y < _site.GroundAt(p.X, p.Z)) return true;
        return false;
    }

    /// <summary>One of ours could be hurt by it, or would breathe it.</summary>
    private bool TouchesOurs(OrderPlan plan)
        => plan.Blast?.Victims.Any(v => _stage.IsOurs(v.Soldier) && v.Chance >= 0.02) == true || plan.Gas?.Inside.Any(v => _stage.IsOurs(v.Soldier) && v.Chance >= 0.02) == true;

    /// <summary>A click with it in his hand. True: he only asks, or says why not.</summary>
    private bool AsksFirst(ThrowOrder toss)
    {
        if (!InTheHand || AsksToThrow || _survey.Plan(toss) is not { Allowed: true } plan || !TouchesOurs(plan)) return false;
        _asks = toss;
        Version++;
        return true;
    }
}
