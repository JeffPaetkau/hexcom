using System;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Grounds;

/// <summary>How a door stands.</summary>
public enum DoorState
{
    Shut,

    /// <summary>A hand's breadth between its two leaves. Nobody gets through, and an eye close to it sees a narrow slice of what is behind.</summary>
    Crack,
    Open,
}

// A door that stands a crack open is shut for whoever walks, for gas and for the ear. Only lines go through the gap: looks, rounds and beams.
public sealed partial class Field
{
    /// <summary>How wide a crack is, metres; how far from the gap somebody may stand to put his eye to it; how far beside it he can hold his head; and the widest door for it.</summary>
    internal const double Gap = 0.12, ToTheGap = 0.95, BesideTheGap = 0.22, WidestCracked = 3;

    /// <summary>Half the thickness of a leaf at the gap. A thick one would leave nothing to be seen slantwise.</summary>
    internal const double LeafHalf = 0.025;

    public bool IsCracked(string doorId) => _openings.TryGetValue(doorId, out var d) && d is { Gone: false, Ajar: not null };

    public DoorState StateOf(string doorId) => IsOpen(doorId) ? DoorState.Open : IsCracked(doorId) ? DoorState.Crack : DoorState.Shut;

    internal double WidthOf(string openingId) => 2 * _openings[openingId].HalfLength;

    /// <summary>The way straight in at a door from the side somebody stands on.</summary>
    internal double Into(string doorId, Point from) => Bearing.Of(_openings[doorId].Centre, Beyond(doorId, from, 1))!.Value;

    /// <summary>
    /// Where somebody holds his eyes to look through the gap of a door that stands a crack open, or would. Straight before it he looks straight in; beside it, slantwise to the
    /// other side. Null if he stands too far off to put his head there.
    /// </summary>
    /// <param name="aside">-1 as far as he can to the left of the gap, 1 to the right.</param>
    internal Spot? EyesAtTheGap(string doorId, Where at, Stance stance, double aside)
    {
        var box = _openings[doorId];
        var feet = Stand(at);
        var eye = Body.Eye(feet, stance);
        var (fx, fz) = Bearing.Vector(Into(doorId, feet.Plan));
        double off = box.HalfThickness + Leaning.Head + 0.03, along = aside * Math.Min(BesideTheGap, box.HalfLength - Leaning.Head);
        double gapX = box.Centre.X - fx * off, gapZ = box.Centre.Z - fz * off;
        if (feet.Plan.DistanceTo(new Point(gapX, gapZ)) > ToTheGap) return null;
        var to = new Spot(gapX - fz * along, eye.Y, gapZ + fx * along);
        return HeadFits(eye, to) ? to : null;
    }

    /// <summary>
    /// Of somebody beyond the gap of a door, how much of his breadth shows through it: from close by all of him, from far off a strip no wider than the gap. The few points a body
    /// is looked for at would find either nothing or nearly all.
    /// </summary>
    private double Strip(Spot eye, Spot feet)
    {
        var strip = 1.0;
        foreach (var door in _gaps)
            if (door.Crosses(eye.X, eye.Z, feet.X, feet.Z, 0, out var t, out _)) strip = Math.Min(strip, Gap / Math.Max(1e-6, t * 2 * Body.Shoulder));
        return strip;
    }

    /// <summary>Whoever puts his eye to a gap stands beside it, and no more of him than that shows through it.</summary>
    private bool ThroughAGap(Spot eye, Spot feet)
    {
        Gather(eye.X, eye.Z, feet.X, feet.Z);
        return _gaps.Exists(d => d.Crosses(eye.X, eye.Z, feet.X, feet.Z, 0, out _, out _));
    }
}
