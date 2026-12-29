using Godot;

namespace Hexcom.Game.Soldiers;

public enum Faction { Squad, Enemy }

/// <summary>Who he is. The first four are the squad's, the rest theirs: a trooper is off duty and without helmet or webbing. All others are dressed
/// alike, and only by what they carry are any two of them different; see <see cref="SoldierLook.Outfit"/>.</summary>
public enum SoldierRole { Leader, Scout, Gunner, Marksman, Sentry, Watchman, Patrolman, Trooper, Officer, Relief, Sergeant }

public enum WeaponKind { EnergyCarbine, Smg, AutoRifle, MarksmanRifle, KineticRifle, EnergyRifle, SquadRifle, GuardRifle }

public enum SoldierStance { Standing, Crouched }

/// <summary>How he carries himself: weapon low and eyes wandering, or up and ready.</summary>
public enum SoldierMood { Relaxed, Wary, Alert, Combat }

/// <summary>How a walk looks. The speeds are in <see cref="Soldier.PaceOf"/>.</summary>
public enum SoldierPace { Patrol, Walk, Run }

public enum SoldierHighlight
{
    /// <summary>A solid man.</summary>
    None,

    /// <summary>A flat shape with a thin line round it: somebody else sees him, you do not.</summary>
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

    /// <summary>Which of the men of his kind he is: any number. It decides his kit, his face, his size and how dusty he is.</summary>
    public int Variant { get; init; }

    /// <summary>The leader as a plain figure like the others, even where the photoreal Morgan is there to be drawn.</summary>
    public bool StandIn { get; init; }

    /// <summary>For his portrait: whoever goes with the visor down has it up, for his face is what he is known by.</summary>
    internal bool Raised { get; init; }

    /// <summary>How his idle movements fall. Any number.</summary>
    public int Seed { get; init; }

    /// <summary>Each army has one rifle for everybody. The others wait for the specialists.</summary>
    public WeaponKind WeaponOrDefault => Weapon ?? (Faction == Faction.Squad ? WeaponKind.SquadRifle : WeaponKind.GuardRifle);

    /// <summary>What he has on: the name of a mesh, and of an entry in <c>WEARS</c> in <c>art/characters/tactical/gear.py</c>.</summary>
    public string Outfit => (Faction, Role) switch
    {
        (Faction.Squad, _) when Morgan.Plays(this) => "a0",
        (Faction.Squad, _) => (Raised && Kit is 2 or 3 ? "p" : "a") + Kit,
        (_, SoldierRole.Trooper) => "off" + (1 + Mathf.PosMod(Variant, 3)),
        (_, SoldierRole.Officer) => "officer",
        _ => "b" + (1 + Mathf.PosMod(Role switch { SoldierRole.Watchman => 4, SoldierRole.Patrolman => 1, SoldierRole.Relief => 3, SoldierRole.Sergeant => 2, _ => 0 } + Variant, 6)),
    };

    private int Kit => 1 + Mathf.PosMod(Role switch { SoldierRole.Scout => 2, SoldierRole.Gunner => 1, SoldierRole.Marksman => 3, _ => 0 } + Variant, 5);

    /// <summary>A number from 0 to 1 that is always the same for this man and this question.</summary>
    internal float Chance(int question)
    {
        uint h = (uint)((int)Faction * 7349 + (int)Role * 1597 + Variant * 211 + question * 89 + 13);
        h ^= h >> 7; h *= 0x5bd1e995; h ^= h >> 15; h *= 0x5bd1e995; h ^= h >> 13;
        return (h & 0xffff) / 65535f;
    }

    /// <summary>How tall he is against the man the meshes were made from: within three in a hundred.</summary>
    public float Stature => 0.972f + 0.05f * Chance(1);

    public static SoldierLook Squad(SoldierRole role) => new(Faction.Squad, role);
    public static SoldierLook Enemy(SoldierRole role) => new(Faction.Enemy, role);
}
