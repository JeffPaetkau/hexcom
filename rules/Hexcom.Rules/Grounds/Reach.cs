using System;
using System.Collections.Generic;

namespace Hexcom.Rules.Grounds;

/// <summary>How one hex is got to from the last.</summary>
public enum StepKind
{
    Walk,

    /// <summary>Over something low: hands on it and across.</summary>
    Vault,

    Ladder,
    Stairs,

    /// <summary>Through a door that has to be opened first.</summary>
    Doorway,
}

/// <summary>One point on a way through the ground.</summary>
/// <param name="Hex">The hex arrived at.</param>
/// <param name="Spot">Where in it a soldier's feet are: its centre, or a little off it beside a wall.</param>
/// <param name="Tick">Points spent from the start of the move to get here; also the time.</param>
/// <param name="Facing">The compass bearing he arrives with.</param>
/// <param name="Door">The door opened on the way in, if one was.</param>
public sealed record PathStep(Hex Hex, Spot Spot, int Tick, double Facing, StepKind Kind, string? Door = null)
{
    /// <summary>He goes to that very spot, and not to where one stands in the hex.</summary>
    public bool Free { get; init; }

    public Where Where => Free ? new Where(Hex, Spot) : Hex;

    /// <summary>The friend he has to squeeze past on this step, there being no way round worth the walk: the step into his hex and the one out of it, or the one close by him.</summary>
    public int? Squeezes { get; init; }

    /// <summary>With <see cref="Squeezes"/>: on which side of the friend there is most room, as the walker goes. That is where he gets by.</summary>
    public Hand Room { get; init; }

    /// <summary>With <see cref="Squeezes"/>, for a walk by hand: how he gets by.</summary>
    public Passing Passing { get; init; }

    /// <summary>Somebody fallen lies in the way, and he steps over him.</summary>
    public int? Over { get; init; }
}

/// <summary>A side, as somebody walking has it.</summary>
public enum Hand
{
    Right,
    Left,
}

/// <summary>Somebody in a hex, standing or fallen.</summary>
internal readonly record struct Occupant(int Id, Hex Hex, Spot? Free = null);

/// <summary>A hex that can be got to, and what it leaves.</summary>
public readonly record struct Reached(Hex Hex, int Cost, int ApAfter, int BankAfter);

/// <summary>Everywhere a soldier can get to with what he has, and how.</summary>
public sealed class Reach
{
    private readonly Dictionary<Hex, Reached> _reached;
    private readonly Func<Hex, IReadOnlyList<PathStep>> _path;

    internal Reach(Hex start, Dictionary<Hex, Reached> reached, Func<Hex, IReadOnlyList<PathStep>> path)
    {
        Start = start;
        _reached = reached;
        _path = path;
    }

    public Hex Start { get; }

    public int Count => _reached.Count;

    public IEnumerable<Reached> All => _reached.Values;

    public bool Contains(Hex hex) => _reached.ContainsKey(hex);

    public Reached? At(Hex hex) => _reached.TryGetValue(hex, out var r) ? r : null;

    /// <summary>The cheapest way there, starting with where he stands; empty if it is out of reach.</summary>
    public IReadOnlyList<PathStep> PathTo(Hex hex) => _reached.ContainsKey(hex) ? _path(hex) : Array.Empty<PathStep>();
}
