using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// The points of a weapon hands and shots need. Its origin is the middle of the pistol grip, barrel along -Z, up +Y.
/// The meshes are built to the same numbers in <c>art/characters/tactical/weapons.py</c>.
/// </summary>
public sealed record WeaponSpec(WeaponKind Kind, string Asset)
{
    /// <summary>The middle of the butt pad.</summary>
    public Vector3 Butt { get; init; } = new(0, 0.055f, 0.235f);
    public Vector3 Muzzle { get; init; } = new(0, 0.075f, -0.52f);
    /// <summary>What he looks through and over, back and front: the middle of the ring and the tip of the post.</summary>
    public Vector3? Ring { get; init; }
    public Vector3? Post { get; init; }
    /// <summary>How far behind that he likes to have his eye.</summary>
    public float Relief { get; init; } = 0.075f;
    public Vector3 RearSight => Ring ?? new(0, Muzzle.Y + 0.055f, -0.015f);
    public Vector3 FrontSight => Post ?? new(0, Muzzle.Y + 0.055f, Muzzle.Z * 0.7f);

    /// <summary>Where the left palm goes: under the fore-end, a little to the left.</summary>
    public Vector3 ForeEnd { get; init; } = new(-0.022f, 0.030f, -0.31f);
    /// <summary>Where the left hand goes to change the magazine or cell.</summary>
    public Vector3 Magazine { get; init; } = new(-0.01f, -0.09f, -0.10f);

    public int Burst { get; init; } = 1;
    /// <summary>Seconds between the rounds of a burst.</summary>
    public float Gap { get; init; } = 0.11f;
    /// <summary>Metres back, degrees up, degrees aside for each round.</summary>
    public Vector3 Kick { get; init; } = new(0.035f, 3.0f, 0.6f);
    public bool Energy { get; init; }

    /// <summary>The palms on a weapon that was measured in a man's hands, in place of the usual ones.</summary>
    public Transform3D? Right { get; init; }
    public Transform3D? Left { get; init; }

    /// <summary>Whose fingers in <c>hand.json</c> are fitted to it.</summary>
    public string Fingers { get; init; } = "service_rifle";

    public Transform3D GripRight => Right ?? new(new Basis(Pose.Palm(new Vector3(0, 0.12f, -1), new Vector3(-1, 0, 0))), new Vector3(0.022f, 0, 0.008f));
    public Transform3D GripLeft => Left ?? new(new Basis(Pose.Palm(new Vector3(0.10f, -0.05f, -1), new Vector3(0.75f, 0.66f, 0))), ForeEnd);

    private static readonly Dictionary<WeaponKind, WeaponSpec> All = new()
    {
        [WeaponKind.EnergyCarbine] = new(WeaponKind.EnergyCarbine, "energy_carbine") { Muzzle = new(0, 0.075f, -0.47f), ForeEnd = new(-0.024f, 0.022f, -0.29f), Kick = new(0.020f, 1.6f, 0.2f), Energy = true, Burst = 1, Magazine = new(-0.02f, 0.02f, -0.12f) },
        [WeaponKind.Smg] = new(WeaponKind.Smg, "smg") { Butt = new(0, 0.060f, 0.205f), Muzzle = new(0, 0.075f, -0.34f), ForeEnd = new(-0.018f, 0.010f, -0.215f), Magazine = new(-0.01f, -0.10f, -0.09f), Burst = 4, Gap = 0.075f, Kick = new(0.018f, 1.5f, 0.7f) },
        [WeaponKind.AutoRifle] = new(WeaponKind.AutoRifle, "auto_rifle") { Muzzle = new(0, 0.075f, -0.68f), ForeEnd = new(-0.030f, 0.012f, -0.32f), Magazine = new(-0.03f, -0.09f, -0.13f), Burst = 6, Gap = 0.095f, Kick = new(0.028f, 1.5f, 0.8f) },
        [WeaponKind.MarksmanRifle] = new(WeaponKind.MarksmanRifle, "marksman_rifle") { Butt = new(0, 0.055f, 0.255f), Muzzle = new(0, 0.075f, -0.90f), ForeEnd = new(-0.022f, 0.030f, -0.33f), Magazine = new(-0.01f, -0.07f, -0.12f), Kick = new(0.060f, 5.0f, 1.0f) },
        [WeaponKind.KineticRifle] = new(WeaponKind.KineticRifle, "kinetic_rifle") { Muzzle = new(0, 0.075f, -0.56f), Burst = 3, Gap = 0.09f, Kick = new(0.030f, 2.0f, 0.7f) },
        [WeaponKind.EnergyRifle] = new(WeaponKind.EnergyRifle, "energy_rifle") { Muzzle = new(0, 0.080f, -0.62f), ForeEnd = new(-0.028f, 0.020f, -0.32f), Kick = new(0.022f, 1.8f, 0.2f), Energy = true, Magazine = new(-0.02f, 0.02f, -0.14f) },
        // The two armies' rifles. Palms and fingers are fitted to their surfaces by art/characters/hands/fit_hands.py; hand.json has the fingers.
        // Ours is a bullpup: the magazine is behind the grip. A closed helmet keeps his cheek off the stock, so he sights over it through his visor.
        [WeaponKind.SquadRifle] = new(WeaponKind.SquadRifle, "squad_rifle")
        {
            Fingers = "squad_rifle", Butt = new(0, 0.012f, 0.266f), Muzzle = new(0, 0.085f, -0.476f), Ring = new(-0.050f, 0.195f, -0.030f), Post = new(-0.050f, 0.195f, -0.176f), Relief = 0.16f, ForeEnd = new(-0.012f, 0.040f, -0.255f),
            Magazine = new(-0.012f, -0.050f, 0.135f), Burst = 3, Gap = 0.085f, Kick = new(0.026f, 1.9f, 0.6f),
            Right = new Transform3D(new Basis(new Vector3(-0.2860f, -0.0953f, -0.9535f), new Vector3(-0.0388f, -0.9931f, 0.1110f), new Vector3(-0.9574f, 0.0688f, 0.2804f)).Orthonormalized(), new Vector3(0.0235f, -0.0057f, 0.0231f)),
            Left = new Transform3D(new Basis(new Vector3(0.7106f, -0.4873f, -0.5076f), new Vector3(-0.4231f, 0.2804f, -0.8616f), new Vector3(0.5621f, 0.8270f, -0.0069f)).Orthonormalized(), new Vector3(-0.0239f, 0.0258f, -0.2548f)),
        },
        [WeaponKind.GuardRifle] = new(WeaponKind.GuardRifle, "guard_rifle")
        {
            Fingers = "guard_rifle", Butt = new(0, 0.010f, 0.270f), Muzzle = new(0, 0.090f, -0.680f), Ring = new(0, 0.148f, 0.030f), Post = new(0, 0.146f, -0.120f), Relief = 0.09f, ForeEnd = new(-0.018f, 0.055f, -0.285f),
            Magazine = new(-0.012f, -0.095f, -0.142f), Burst = 3, Gap = 0.085f, Kick = new(0.026f, 1.9f, 0.6f),
            Right = new Transform3D(new Basis(new Vector3(-0.2860f, -0.0953f, -0.9535f), new Vector3(-0.0388f, -0.9931f, 0.1110f), new Vector3(-0.9574f, 0.0688f, 0.2804f)).Orthonormalized(), new Vector3(0.0235f, -0.0057f, 0.0231f)),
            Left = new Transform3D(new Basis(new Vector3(0.7106f, -0.4873f, -0.5076f), new Vector3(-0.4231f, 0.2804f, -0.8616f), new Vector3(0.5621f, 0.8270f, -0.0069f)).Orthonormalized(), new Vector3(-0.0235f, 0.0464f, -0.2848f)),
        },
    };

    public static WeaponSpec Of(WeaponKind kind) => All[kind];
}
