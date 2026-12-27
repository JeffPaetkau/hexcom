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
        // The hands lie on it as they do on Morgan's carbine, which is the same rifle.
        [WeaponKind.ServiceRifle] = new(WeaponKind.ServiceRifle, "service_rifle")
        {
            Butt = new(-0.0013f, 0.000f, 0.221f), Muzzle = new(0, 0.090f, -0.619f), Ring = new(-0.0013f, 0.1474f, -0.0143f), Post = new(-0.0013f, 0.1528f, -0.428f), ForeEnd = new(-0.0223f, 0.068f, -0.290f), Magazine = new(-0.012f, -0.055f, -0.142f), Burst = 3, Gap = 0.085f, Kick = new(0.026f, 1.9f, 0.6f),
            Right = new Transform3D(new Basis(new Vector3(-0.0633f, 0.0847f, -0.9944f), new Vector3(0.0375f, -0.9955f, -0.0872f), new Vector3(-0.9973f, -0.0428f, 0.0598f)).Orthonormalized(), new Vector3(0.0211f, 0, 0.008f)),
            Left = new Transform3D(new Basis(new Vector3(0.6474f, -0.5926f, -0.4792f), new Vector3(-0.6096f, -0.0252f, -0.7923f), new Vector3(0.4574f, 0.8051f, -0.3776f)).Orthonormalized(), new Vector3(-0.0223f, 0.068f, -0.290f)),
        },
    };

    public static WeaponSpec Of(WeaponKind kind) => All[kind];
}
