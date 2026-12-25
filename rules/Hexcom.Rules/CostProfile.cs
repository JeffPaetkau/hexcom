using System;

namespace Hexcom.Rules;

/// <summary>What one soldier pays for things, as multipliers on the shared price list.</summary>
/// <remarks>
/// <para>
/// The price list in <see cref="MovementCosts"/> describes the world: a road is a road and a
/// slope is a slope. What a particular soldier pays to cross one is a question about them,
/// their training and what they are carrying, and it belongs here rather than in the ground.
/// It is what lets a scout and a heavy trooper spend the same fifty points on different things.
/// </para>
/// <para>
/// Movement, posture, firing and handling things each have a dial, so a scout can be quick on
/// their feet and slow to bring a weapon to bear.
/// </para>
/// </remarks>
public sealed record CostProfile
{
    public static readonly CostProfile Default = new();

    /// <summary>Quick over ground.</summary>
    public static readonly CostProfile Scout = new() { Movement = 0.8 };

    /// <summary>Ponderous.</summary>
    public static readonly CostProfile Gunner = new() { Movement = 1.5 };

    /// <summary>Multiplier on what every step costs this soldier.</summary>
    public double Movement { get; init; } = 1.0;

    /// <summary>Multiplier on what turning on the spot, and later changing stance, costs this soldier.</summary>
    /// <remarks>
    /// Its own dial rather than the movement one because the two are different things about a
    /// soldier: a gunner is slow over ground for the weight they carry, and no slower to turn
    /// their head. Nobody's differs yet.
    /// </remarks>
    public double Posture { get; init; } = 1.0;

    /// <summary>Multiplier on what bringing a weapon to bear and firing it costs this soldier.</summary>
    public double Fire { get; init; } = 1.0;

    /// <summary>Multiplier on reloading, throwing, doors, panels and the radio.</summary>
    public double Handling { get; init; } = 1.0;

    /// <summary>What a shot at a listed price costs this soldier.</summary>
    public int Shot(double listed) => Priced(listed, Fire);

    /// <summary>What a piece of work with the hands costs this soldier.</summary>
    public int Handle(double listed) => Priced(listed, Handling);

    private static int Priced(double listed, double by)
        => Math.Max(1, (int)Math.Round(listed * by, MidpointRounding.AwayFromZero));

    /// <summary>What turning through a listed price costs this soldier: nothing free, nothing fractional.</summary>
    public int Turn(double listed)
        => Math.Max(1, (int)Math.Round(listed * Posture, MidpointRounding.AwayFromZero));

    /// <summary>What a step at a listed price costs this soldier: nothing free, nothing fractional.</summary>
    /// <remarks>
    /// The listed price arrives unrounded, surface and slope already summed, so the soldier's
    /// multiplier and the ground's are rounded once together rather than twice apart. The floor
    /// of one is the turn's resolution showing: no multiplier can make a step free.
    /// </remarks>
    public int Move(double listed)
        => Math.Max(1, (int)Math.Round(listed * Movement, MidpointRounding.AwayFromZero));
}
