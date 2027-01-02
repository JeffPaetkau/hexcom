using System.Collections.Generic;
using Godot;
using Hexcom.Rules;

namespace Hexcom.Game.Fx;

/// <summary>
/// Everything the grid on the ground shows at one moment. The battle side fills it, <see cref="Marks.ShowGrid"/> draws it. No rules in here:
/// a hex is an address and a height, and whoever fills this has already decided what may be known and what is allowed.
/// </summary>
/// <remarks>
/// Hand it over as often as you like, every frame if need be. What is the very same object as last time costs nothing, so keep the lists that have
/// not changed (<c>view with { Pointer = … }</c>) and never alter one that was handed over. What is null or empty is taken away.
/// </remarks>
public sealed record GridView
{
    /// <summary>Where the chosen soldier can go. The thin lines lie on this, and its two borders round it.</summary>
    public GridReach? Reach { get; init; }

    /// <summary>The hex under the pointer.</summary>
    public GridPointer? Pointer { get; init; }

    /// <summary>The way there, from the hex the soldier stands in to the one pointed at, both included.</summary>
    public IReadOnlyList<GridStep> Path { get; init; } = [];

    /// <summary>The sides that have cover, of the hex pointed at and of those within 2 m of it. Sides without any may be left out; if the hex has none at all and is flanked, give one of them.</summary>
    public IReadOnlyList<CoverSide> Cover { get; init; } = [];

    /// <summary>Where a known guard would notice the soldier. Each hex once, with the worse of the two.</summary>
    public IReadOnlyList<NoticedHex> Zones { get; init; } = [];

    /// <summary>The hexes of a way out from which he can still leave this turn: those he gets to with the price of leaving to spare. A light green, apart from the rest of the way out.</summary>
    public IReadOnlyList<GridHex> Leaves { get; init; } = [];

    /// <summary>Everybody who is drawn, each with a quiet ring under him.</summary>
    public IReadOnlyList<GridUnit> Units { get; init; } = [];

    public AimLine? Aim { get; init; }

    public BlastArea? Blast { get; init; }
}

/// <summary>A hex and the height of the ground to stand on in it.</summary>
public readonly record struct GridHex(Hex Hex, float Y)
{
    public Vector3 At => Hex.Centre is var c ? new Vector3((float)c.X, Y, (float)c.Z) : default;
}

/// <summary>What getting to a hex leaves him.</summary>
public enum ReachClass
{
    /// <summary>He can still fire a standard shot from there.</summary>
    Fires,

    /// <summary>He gets there, and no more.</summary>
    Arrives,
}

public readonly record struct ReachHex(GridHex Place, ReachClass Class);

/// <summary>Every hex he can get to, his own included.</summary>
/// <param name="Hexes">Leave out what is taken or blocked: it gets no lines, and that is how one sees it is not free.</param>
/// <param name="Beyond">Free hexes outside, those within 4 m are enough: the lines fade out over them, and only towards them is a border drawn strongly. Towards
/// a wall it is faint, as there it is the wall that stops him.</param>
public sealed record GridReach(IReadOnlyList<ReachHex> Hexes, IReadOnlyList<GridHex> Beyond);

/// <summary>What a click there would do.</summary>
public enum PointerKind { Look, Move, Attack, Refused }

public sealed record GridPointer(GridHex Place, PointerKind Kind = PointerKind.Move);

/// <summary>How a hex of the way is got to from the one before.</summary>
public enum StepBy
{
    Walk,

    /// <summary>Hands on it and across: an arch over it.</summary>
    Vault,

    /// <summary>A ladder, up or down.</summary>
    Ladder,

    /// <summary>A door that has to be opened: a frame stands in the line.</summary>
    Door,
}

/// <param name="Place">The hex arrived at.</param>
/// <param name="By">How, from the hex before.</param>
/// <param name="Over">How high what he goes over stands above the ground, metres. For a vault; 0 if it is not known.</param>
public readonly record struct GridStep(GridHex Place, StepBy By = StepBy.Walk, float Over = 0f);

/// <summary>One side of a hex.</summary>
/// <param name="Side">0 to 5, as in <see cref="Hex.Directions"/>.</param>
/// <param name="Quarters">How much of somebody it hides, 0 none to 4 all of him: so far its shield is filled, from below.</param>
/// <param name="Flanked">A known enemy has him without cover in this hex, as things stand: its shields and its outline turn yellow, so say it on each of its sides.</param>
public readonly record struct CoverSide(GridHex Place, int Side, int Quarters, bool Flanked = false);

public enum NoticeLevel { Suspicious, Alerted }

public readonly record struct NoticedHex(GridHex Place, NoticeLevel Level);

public enum UnitKind { Ours, Chosen, Theirs }

/// <param name="Level">For theirs: what he has noticed; null while he suspects nothing.</param>
/// <param name="At">Where his feet are while he is on his way between two hexes; null for the middle of his own.</param>
/// <param name="Facing">Which way he looks, compass degrees: an arrowhead on that side of his ring. Null for none, where nobody can say.</param>
/// <param name="Next">Which way he will look after that: a smaller, paler one. Not without the first.</param>
public readonly record struct GridUnit(GridHex Place, UnitKind Kind, NoticeLevel? Level = null, Vector3? At = null, float? Facing = null, float? Next = null);

/// <summary>From the muzzle to where the round goes; both in the air.</summary>
/// <param name="Clear">False: there is no shot, and the line ends at <paramref name="StoppedAt"/> if that is known.</param>
public sealed record AimLine(Vector3 From, Vector3 To, bool Clear = true, Vector3? StoppedAt = null);

/// <summary>What a blast would cover.</summary>
/// <param name="At">Where it goes off, on the ground.</param>
/// <param name="Hexes">The hexes it reaches, not those behind a wall.</param>
/// <param name="HitsOurs">One of ours stands in it.</param>
public sealed record BlastArea(Vector3 At, float Radius, IReadOnlyList<GridHex> Hexes, bool HitsOurs = false);
