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
    /// <summary>How much the fore-end drops for every metre towards him, where his hand is.</summary>
    public float Falls { get; init; }
    /// <summary>His left hand that much further back on it.</summary>
    public Vector3 Along(float back) => new(0, -Falls * back, back);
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
        [WeaponKind.EnergyCarbine] = new(WeaponKind.EnergyCarbine, "energy_carbine") { Fingers = "energy_carbine", Muzzle = new(0, 0.075f, -0.47f), ForeEnd = new(-0.024f, 0.022f, -0.29f), Kick = new(0.020f, 1.6f, 0.2f), Energy = true, Burst = 1, Magazine = new(-0.02f, 0.02f, -0.12f),
            Right = new Transform3D(new Basis(new Vector3(-0.1040f, 0.1040f, -0.9891f), new Vector3(-0.0109f, -0.9946f, -0.1034f), new Vector3(-0.9945f, -0.0000f, 0.1045f)).Orthonormalized(), new Vector3(0.0187f, -0.0120f, 0.0202f)),
            Left = new Transform3D(new Basis(new Vector3(0.8301f, -0.0408f, -0.5562f), new Vector3(-0.5507f, 0.0971f, -0.8290f), new Vector3(0.0878f, 0.9944f, 0.0581f)).Orthonormalized(), new Vector3(-0.0182f, 0.0355f, -0.2851f)) },
        [WeaponKind.Smg] = new(WeaponKind.Smg, "smg") { Fingers = "smg", Butt = new(0, 0.060f, 0.205f), Muzzle = new(0, 0.075f, -0.34f), ForeEnd = new(-0.018f, 0.010f, -0.215f), Magazine = new(-0.01f, -0.10f, -0.09f), Burst = 4, Gap = 0.075f, Kick = new(0.018f, 1.5f, 0.7f),
            Right = new Transform3D(new Basis(new Vector3(0.1040f, 0.1040f, -0.9891f), new Vector3(-0.1907f, -0.9740f, -0.1224f), new Vector3(-0.9761f, 0.2014f, -0.0814f)).Orthonormalized(), new Vector3(0.0137f, -0.0155f, 0.0332f)),
            Left = new Transform3D(new Basis(new Vector3(0.7226f, -0.0219f, -0.6909f), new Vector3(-0.6841f, 0.1206f, -0.7193f), new Vector3(0.0991f, 0.9925f, 0.0722f)).Orthonormalized(), new Vector3(-0.0298f, 0.0435f, -0.2148f)) },
        [WeaponKind.AutoRifle] = new(WeaponKind.AutoRifle, "auto_rifle") { Fingers = "auto_rifle", Muzzle = new(0, 0.075f, -0.68f), ForeEnd = new(-0.030f, 0.012f, -0.32f), Magazine = new(-0.03f, -0.09f, -0.13f), Burst = 6, Gap = 0.095f, Kick = new(0.028f, 1.5f, 0.8f),
            Right = new Transform3D(new Basis(new Vector3(0.1040f, 0.1040f, -0.9891f), new Vector3(-0.1907f, -0.9740f, -0.1224f), new Vector3(-0.9761f, 0.2014f, -0.0814f)).Orthonormalized(), new Vector3(0.0137f, -0.0155f, 0.0332f)),
            Left = new Transform3D(new Basis(new Vector3(0.7226f, -0.0219f, -0.6909f), new Vector3(-0.6841f, 0.1206f, -0.7193f), new Vector3(0.0991f, 0.9925f, 0.0722f)).Orthonormalized(), new Vector3(-0.0309f, 0.0396f, -0.3257f)) },
        [WeaponKind.MarksmanRifle] = new(WeaponKind.MarksmanRifle, "marksman_rifle") { Fingers = "marksman_rifle", Butt = new(0, 0.055f, 0.255f), Muzzle = new(0, 0.075f, -0.90f), ForeEnd = new(-0.022f, 0.030f, -0.33f), Magazine = new(-0.01f, -0.07f, -0.12f), Kick = new(0.060f, 5.0f, 1.0f),
            Right = new Transform3D(new Basis(new Vector3(0.1043f, -0.0696f, -0.9921f), new Vector3(-0.2091f, -0.9768f, 0.0465f), new Vector3(-0.9723f, 0.2026f, -0.1164f)).Orthonormalized(), new Vector3(0.0137f, -0.0155f, 0.0339f)),
            Left = new Transform3D(new Basis(new Vector3(0.9128f, -0.0554f, -0.4045f), new Vector3(-0.4006f, 0.0706f, -0.9135f), new Vector3(0.0792f, 0.9960f, 0.0423f)).Orthonormalized(), new Vector3(-0.0299f, 0.0415f, -0.3249f)) },
        [WeaponKind.KineticRifle] = new(WeaponKind.KineticRifle, "kinetic_rifle") { Fingers = "kinetic_rifle", Muzzle = new(0, 0.075f, -0.56f), Burst = 3, Gap = 0.09f, Kick = new(0.030f, 2.0f, 0.7f),
            Right = new Transform3D(new Basis(new Vector3(0.1016f, -0.2351f, -0.9666f), new Vector3(-0.2211f, -0.9527f, 0.2085f), new Vector3(-0.9699f, 0.1925f, -0.1488f)).Orthonormalized(), new Vector3(0.0137f, -0.0232f, 0.0243f)),
            Left = new Transform3D(new Basis(new Vector3(0.8301f, -0.0408f, -0.5562f), new Vector3(-0.5507f, 0.0971f, -0.8290f), new Vector3(0.0878f, 0.9944f, 0.0581f)).Orthonormalized(), new Vector3(-0.0181f, 0.0265f, -0.3001f)) },
        [WeaponKind.EnergyRifle] = new(WeaponKind.EnergyRifle, "energy_rifle") { Fingers = "energy_rifle", Muzzle = new(0, 0.080f, -0.62f), ForeEnd = new(-0.028f, 0.020f, -0.32f), Kick = new(0.022f, 1.8f, 0.2f), Energy = true, Magazine = new(-0.02f, 0.02f, -0.14f),
            Right = new Transform3D(new Basis(new Vector3(0.1040f, 0.1040f, -0.9891f), new Vector3(-0.1907f, -0.9740f, -0.1224f), new Vector3(-0.9761f, 0.2014f, -0.0814f)).Orthonormalized(), new Vector3(0.0128f, -0.0233f, 0.0332f)),
            Left = new Transform3D(new Basis(new Vector3(0.8301f, -0.0408f, -0.5562f), new Vector3(-0.5507f, 0.0971f, -0.8290f), new Vector3(0.0878f, 0.9944f, 0.0581f)).Orthonormalized(), new Vector3(-0.0181f, 0.0225f, -0.3151f)) },
        // The two armies' rifles. Palms and fingers are fitted to their surfaces by art/characters/hands/fit_hands.py; hand.json has the fingers.
        // Ours is a bullpup: the magazine is behind the grip. A closed helmet keeps his cheek off the stock, so he sights over it through his visor.
        [WeaponKind.SquadRifle] = new(WeaponKind.SquadRifle, "squad_rifle")
        {
            Fingers = "squad_rifle", Falls = 0.15f, Butt = new(0, 0.012f, 0.266f), Muzzle = new(0, 0.085f, -0.476f), Ring = new(-0.050f, 0.195f, -0.030f), Post = new(-0.050f, 0.195f, -0.176f), Relief = 0.16f, ForeEnd = new(-0.012f, 0.040f, -0.255f),
            Magazine = new(-0.012f, -0.050f, 0.135f), Burst = 3, Gap = 0.085f, Kick = new(0.026f, 1.9f, 0.6f),
            Right = new Transform3D(new Basis(new Vector3(-0.1040f, 0.1040f, -0.9891f), new Vector3(-0.0109f, -0.9946f, -0.1034f), new Vector3(-0.9945f, -0.0000f, 0.1045f)).Orthonormalized(), new Vector3(0.0177f, -0.0280f, 0.0203f)),
            Left = new Transform3D(new Basis(new Vector3(0.7281f, 0.1714f, -0.6637f), new Vector3(-0.6841f, 0.1206f, -0.7193f), new Vector3(-0.0432f, 0.9778f, 0.2051f)).Orthonormalized(), new Vector3(-0.0300f, 0.0265f, -0.2621f)),
        },
        [WeaponKind.GuardRifle] = new(WeaponKind.GuardRifle, "guard_rifle")
        {
            Fingers = "guard_rifle", Butt = new(0, 0.010f, 0.270f), Muzzle = new(0, 0.090f, -0.680f), Ring = new(0, 0.148f, 0.030f), Post = new(0, 0.146f, -0.120f), Relief = 0.09f, ForeEnd = new(-0.018f, 0.055f, -0.285f),
            Magazine = new(-0.012f, -0.095f, -0.142f), Burst = 3, Gap = 0.085f, Kick = new(0.026f, 1.9f, 0.6f),
            Right = new Transform3D(new Basis(new Vector3(0.3073f, 0.1040f, -0.9459f), new Vector3(0.0321f, -0.9946f, -0.0989f), new Vector3(-0.9511f, -0.0000f, -0.3090f)).Orthonormalized(), new Vector3(0.0087f, -0.0200f, 0.0365f)),
            Left = new Transform3D(new Basis(new Vector3(0.7226f, -0.0219f, -0.6909f), new Vector3(-0.6841f, 0.1206f, -0.7193f), new Vector3(0.0991f, 0.9925f, 0.0722f)).Orthonormalized(), new Vector3(-0.0297f, 0.0435f, -0.2847f)),
        },
    };

    public static WeaponSpec Of(WeaponKind kind) => All[kind];
}
