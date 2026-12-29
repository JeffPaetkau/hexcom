using System.Collections.Generic;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Battles;

/// <summary>Somebody to put on the field.</summary>
public sealed record RosterEntry
{
    public required string Name { get; init; }

    public required Side Side { get; init; }

    public required Role Role { get; init; }

    /// <summary>What he is called on paper, if his role alone would say too much of him: "Trainee". Null for the role's own word.</summary>
    public string? Title { get; init; }

    public required Firearm Weapon { get; init; }

    /// <summary>Where he starts; the nearest free standable hex to it is his.</summary>
    public required Point At { get; init; }

    public double Facing { get; init; }

    public Stance Stance { get; init; }

    public SoldierStats Stats { get; init; } = SoldierStats.Default;

    public Alertness Alertness { get; init; } = Alertness.Relaxed;

    public Activity Activity { get; init; } = Activity.Idle;

    public Assignment Assignment { get; init; } = new();

    public int Grenades { get; init; }

    /// <summary>Smoke grenades.</summary>
    public int Smokes { get; init; }

    /// <summary>A second weapon, on his belt: he starts with the other in his hands.</summary>
    public Firearm? Sidearm { get; init; }

    /// <summary>Magazines for it beside the one in it.</summary>
    public int SidearmMagazines { get; init; }

    /// <summary>Canisters of gas.</summary>
    public int Gases { get; init; }

    /// <summary>He has a set on the other side's channel: he hears them call round wherever he is.</summary>
    public bool Listens { get; init; }

    /// <summary>He waits off the map until the alarm brings him.</summary>
    public bool Relief { get; init; }
}
