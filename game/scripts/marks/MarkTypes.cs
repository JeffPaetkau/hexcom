using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>Three ways of drawing how far the active soldier can go. One is meant to win.</summary>
public enum ReachStyle
{
    /// <summary>A: a faint fill, a crisp glowing edge, and a lighter line where the bank drops a band.</summary>
    Edge,

    /// <summary>B: no fill at all, only thin lines of equal cost, like a topographic scan of the ground.</summary>
    Contours,

    /// <summary>C: a pool of light that is strongest at the soldier and fades as the points run out. No lines.</summary>
    Pool,
}

/// <summary>What is left to bank after walking somewhere, best first.</summary>
public enum ReachBand
{
    /// <summary>An aimed shot can still be banked.</summary>
    Aimed,

    /// <summary>A snap shot can still be banked.</summary>
    Snap,

    /// <summary>Everything is spent on getting there.</summary>
    Spent,
}

/// <summary>Whose a mark is: it decides the colour.</summary>
public enum MarkSide { Ours, Theirs, Neutral }

/// <summary>One place the soldier can reach: the centre of its hex on the ground, what it costs, and what that leaves.</summary>
public readonly record struct ReachCell(Vector3 At, float Cost, ReachBand Band);

/// <summary>
/// A straight line on the plan (x, z) that nobody walks through, so no mark spills across it. A box is four of them: see <see cref="Box"/>.
/// </summary>
public readonly record struct Barrier(Vector2 A, Vector2 B, float Thickness = 0.3f)
{
    /// <summary>The four sides of a box on the plan, turned clockwise seen from above.</summary>
    public static IEnumerable<Barrier> Box(Vector2 centre, float width, float depth, float turnDegrees = 0f)
    {
        var turn = Mathf.DegToRad(turnDegrees);
        var corners = new Vector2[4];
        for (var i = 0; i < 4; i++)
        {
            var corner = new Vector2(i is 0 or 3 ? -width / 2f : width / 2f, i < 2 ? -depth / 2f : depth / 2f);
            corners[i] = centre + corner.Rotated(turn);
        }

        for (var i = 0; i < 4; i++) yield return new Barrier(corners[i], corners[(i + 1) % 4], 0.02f);
    }
}

/// <summary>One stop of a path, and what is left to bank if the soldier stopped there.</summary>
public readonly record struct PathStop(Vector3 At, ReachBand Band);

/// <summary>What pointing at a place would do.</summary>
public enum CursorKind { Neutral, Move, Attack, Refused }

/// <summary>How well one place sees another.</summary>
public enum SightKind { Clear, Partly, Blocked }

/// <summary>
/// One line of sight for the picture. <paramref name="From"/> is always the eye that looks and <paramref name="To"/> what it looks at,
/// both in the air, not on the ground. <paramref name="Side"/> says whose eye it is; give both ways if both can see. <paramref name="BlockedAt"/> is where it stops, if known.
/// </summary>
public readonly record struct SightLine(Vector3 From, Vector3 To, SightKind Kind, MarkSide Side = MarkSide.Ours, Vector3? BlockedAt = null);

/// <summary>What is known of somebody who is not in sight.</summary>
public enum ContactMark
{
    /// <summary>An enemy who has been recognised and is not in sight, at the best place known: a flat faded figure.</summary>
    LastSeen,

    /// <summary>Something moved there.</summary>
    Movement,

    /// <summary>Something was heard there.</summary>
    Sound,

    /// <summary>Where an enemy thinks one of ours is.</summary>
    Believed,
}

public enum BeaconKind { Exit, Objective, Alarm }
