using Godot;

namespace Hexcom.Game.Soldiers;

public enum Faction { Squad, Enemy }

/// <summary>Who he is, as far as his outline goes. The first four are the squad's, the rest theirs.</summary>
public enum SoldierRole { Leader, Scout, Gunner, Marksman, Sentry, Watchman, Patrolman, Trooper, Officer, Heavy }

public enum WeaponKind { EnergyCarbine, Smg, AutoRifle, MarksmanRifle, KineticRifle, EnergyRifle }

public enum SoldierStance { Standing, Crouched }

/// <summary>How he carries himself: weapon low and eyes wandering, or up and ready.</summary>
public enum SoldierMood { Relaxed, Wary, Alert, Combat }

/// <summary>How a walk looks. The speeds are in <see cref="Soldier.PaceOf"/>.</summary>
public enum SoldierPace { Patrol, Walk, Run }

public enum SoldierHighlight
{
    /// <summary>A solid man.</summary>
    None,

    /// <summary>A coloured outline with a faint hologram inside it: somebody else sees him, you do not.</summary>
    Outline,

    /// <summary>The last known place: a faint standing-still picture.</summary>
    Ghost,
}

public enum SoldierSign { Halt, Forward, GetDown }

/// <summary>Everything that decides what a soldier looks like. Leave a field out and the role's own choice is used.</summary>
public sealed record SoldierLook(Faction Faction, SoldierRole Role)
{
    public WeaponKind? Weapon { get; init; }

    /// <summary>The marking and lamp colour: cyan for the squad, amber for the enemy, unless given.</summary>
    public Color? Accent { get; init; }

    /// <summary>Varies height a little and how his idle movements fall. Any number.</summary>
    public int Seed { get; init; }

    public WeaponKind WeaponOrDefault => Weapon ?? Role switch
    {
        SoldierRole.Leader => WeaponKind.EnergyCarbine,
        SoldierRole.Scout => WeaponKind.Smg,
        SoldierRole.Gunner => WeaponKind.AutoRifle,
        SoldierRole.Marksman => WeaponKind.MarksmanRifle,
        SoldierRole.Sentry or SoldierRole.Patrolman or SoldierRole.Watchman => WeaponKind.KineticRifle,
        SoldierRole.Heavy => WeaponKind.AutoRifle,
        _ => WeaponKind.EnergyRifle,
    };

    public Color AccentOrDefault => Accent ?? (Faction == Faction.Squad ? new Color(0.10f, 0.85f, 1.0f) : new Color(1.0f, 0.24f, 0.035f));

    public static SoldierLook Squad(SoldierRole role) => new(Faction.Squad, role);
    public static SoldierLook Enemy(SoldierRole role) => new(Faction.Enemy, role);
}
