using Godot;

namespace Hexcom.Game.Soldiers;

public enum Faction { Squad, Enemy }

/// <summary>Who he is, as far as his outline goes. The first four are the squad's, the rest theirs.</summary>
/// <summary>Who he is. Of theirs: a trooper is off duty and out of his armour, the relief and its sergeant come fully armoured.</summary>
public enum SoldierRole { Leader, Scout, Gunner, Marksman, Sentry, Watchman, Patrolman, Trooper, Officer, Relief, Sergeant }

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

    /// <summary>The outline again, only just there: for a picture that is to be what one man sees.</summary>
    Faint,
}

public enum SoldierSign { Halt, Forward, GetDown }

/// <summary>Everything that decides what a soldier looks like. Leave a field out and the role's own choice is used.</summary>
public sealed record SoldierLook(Faction Faction, SoldierRole Role)
{
    public WeaponKind? Weapon { get; init; }

    /// <summary>The marking and lamp colour: cyan for the squad, a red of his own for each kind of enemy, unless given.</summary>
    public Color? Accent { get; init; }

    /// <summary>Which of the men of his kind he is, for those who show their faces: any number. The off-duty troopers have three heads between them.</summary>
    public int Variant { get; init; }

    /// <summary>The leader as a plain figure like the others, even where the photoreal Morgan is there to be drawn.</summary>
    public bool StandIn { get; init; }

    /// <summary>Varies height a little and how his idle movements fall. Any number.</summary>
    public int Seed { get; init; }

    public WeaponKind WeaponOrDefault => Weapon ?? Role switch
    {
        SoldierRole.Leader => WeaponKind.EnergyCarbine,
        SoldierRole.Scout => WeaponKind.Smg,
        SoldierRole.Gunner => WeaponKind.AutoRifle,
        SoldierRole.Marksman => WeaponKind.MarksmanRifle,
        SoldierRole.Sentry or SoldierRole.Patrolman or SoldierRole.Watchman => WeaponKind.KineticRifle,
        _ => WeaponKind.EnergyRifle,
    };

    public Color AccentOrDefault => Accent ?? (Faction == Faction.Squad ? new Color(0.10f, 0.85f, 1.0f) : Role switch
    {
        // All in the red family, so that red goes on meaning enemy; what they do to it is their own.
        SoldierRole.Patrolman => new Color(1.0f, 0.25f, 0.03f),
        SoldierRole.Watchman => new Color(1.0f, 0.36f, 0.05f),
        SoldierRole.Officer => new Color(1.0f, 0.07f, 0.04f),
        _ => new Color(1.0f, 0.17f, 0.02f),
    });

    public static SoldierLook Squad(SoldierRole role) => new(Faction.Squad, role);
    public static SoldierLook Enemy(SoldierRole role) => new(Faction.Enemy, role);
}
