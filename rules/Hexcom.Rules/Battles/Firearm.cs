using System.Collections.Generic;
using System.Linq;

namespace Hexcom.Rules.Battles;

public enum WeaponFamily
{
    /// <summary>Loud, hard-hitting, fed by magazines.</summary>
    Kinetic,

    /// <summary>Quiet, steady at distance, points a bright line at whoever fired it, and heats up.</summary>
    Energy,
}

/// <summary>One way of firing a weapon.</summary>
/// <param name="Aim">Multiplier on the chance to hit, each round.</param>
/// <param name="Rounds">How many rounds go down the range, each rolled for.</param>
public sealed record FireMode(string Name, int Ap, double Aim, int Rounds = 1)
{
    /// <summary>It wants a steady hand: not for somebody who has run this turn.</summary>
    public bool Careful => Aim >= 1.2;
}

/// <summary>A weapon and everything the rules want to know about it.</summary>
public sealed record Firearm
{
    public required string Name { get; init; }

    public required WeaponFamily Family { get; init; }

    public required IReadOnlyList<FireMode> Modes { get; init; }

    /// <summary>Average damage of a round that hits; each hit is up to <see cref="Spread"/> either side.</summary>
    public required int Damage { get; init; }

    public double Spread { get; init; } = 0.15;

    /// <summary>The chance to hit a man in the open at <see cref="Optimal"/> metres with an unhurried shot.</summary>
    public double Accuracy { get; init; } = 0.8;

    /// <summary>Out to here distance costs little.</summary>
    public required double Optimal { get; init; }

    /// <summary>Beyond here it does not reach.</summary>
    public required double Range { get; init; }

    /// <summary>The share of <see cref="Accuracy"/> left at <see cref="Range"/>.</summary>
    public double FarShare { get; init; } = 0.35;

    /// <summary>How quickly a long weapon loses its aim inside this distance: it is a nuisance in a corridor. 0 for none.</summary>
    public double Clumsy { get; init; }

    /// <summary>Rounds in a magazine; 0 for a weapon that has none.</summary>
    public int Magazine { get; init; }

    /// <summary>Reloading, or venting the cell.</summary>
    public int ReadyAp { get; init; } = 30;

    public int HeatPerRound { get; init; }

    public int HeatLimit { get; init; }

    /// <summary>Heat lost at the start of each of his turns.</summary>
    public int CoolsPerTurn { get; init; }

    /// <summary>How far the shot is heard, metres.</summary>
    public double Loudness { get; init; }

    /// <summary>How plainly a shot shows the shooter to somebody looking his way, 0 to 1.</summary>
    public double Flash { get; init; }

    /// <summary>
    /// It has a silencer. Nobody further off than <see cref="Loudness"/> hears it, nobody sees where it came from, and it does not end the secret of a raid.
    /// </summary>
    public bool Silenced { get; init; }

    public FireMode? Mode(string name) => Modes.FirstOrDefault(m => m.Name == name);
}

/// <summary>The weapons of the mission. Balance lives here.</summary>
public static class Armoury
{
    /// <summary>
    /// What everybody carries who has been given nothing better: one round at a time, sure enough across a yard and a poor bet beyond twenty-five
    /// metres. Two hits put an ordinary man down.
    /// </summary>
    public static readonly Firearm ServiceRifle = new()
    {
        Name = "Service rifle", Family = WeaponFamily.Kinetic, Damage = 14, Accuracy = 0.80, Optimal = 10, Range = 50, FarShare = 0.05,
        Modes = new[] { new FireMode("Snap", 25, 0.7), new FireMode("Standard", 40, 1.0), new FireMode("Aimed", 60, 1.25) },
        Magazine = 12, ReadyAp = 30, Loudness = 250, Flash = 0.4,
    };

    public static readonly Firearm Carbine = new()
    {
        Name = "Energy carbine", Family = WeaponFamily.Energy, Damage = 14, Spread = 0.1, Accuracy = 0.76, Optimal = 28, Range = 80, FarShare = 0.55,
        Modes = new[] { new FireMode("Snap", 25, 0.75), new FireMode("Standard", 40, 1.0), new FireMode("Aimed", 60, 1.25) },
        HeatPerRound = 20, HeatLimit = 100, CoolsPerTurn = 25, ReadyAp = 25, Loudness = 18, Flash = 0.9,
    };

    public static readonly Firearm Smg = new()
    {
        Name = "Submachine gun", Family = WeaponFamily.Kinetic, Damage = 12, Accuracy = 0.74, Optimal = 12, Range = 45, FarShare = 0.2,
        Modes = new[] { new FireMode("Snap", 20, 0.8), new FireMode("Standard", 35, 1.05), new FireMode("Burst", 45, 0.75, 3) },
        Magazine = 18, ReadyAp = 25, Loudness = 150, Flash = 0.3,
    };

    public static readonly Firearm AutoRifle = new()
    {
        Name = "Automatic rifle", Family = WeaponFamily.Kinetic, Damage = 15, Accuracy = 0.70, Optimal = 25, Range = 80, FarShare = 0.35, Clumsy = 5,
        Modes = new[] { new FireMode("Snap", 28, 0.7), new FireMode("Standard", 40, 1.0), new FireMode("Burst", 55, 0.65, 4) },
        Magazine = 24, ReadyAp = 40, Loudness = 250, Flash = 0.5,
    };

    public static readonly Firearm LongRifle = new()
    {
        Name = "Long rifle", Family = WeaponFamily.Kinetic, Damage = 22, Accuracy = 0.78, Optimal = 50, Range = 140, FarShare = 0.5, Clumsy = 12,
        Modes = new[] { new FireMode("Snap", 30, 0.6), new FireMode("Standard", 45, 0.95), new FireMode("Aimed", 65, 1.25) },
        Magazine = 6, ReadyAp = 35, Loudness = 300, Flash = 0.4,
    };

    public static readonly Firearm GuardRifle = new()
    {
        Name = "Guard rifle", Family = WeaponFamily.Kinetic, Damage = 14, Accuracy = 0.66, Optimal = 22, Range = 75, FarShare = 0.35,
        Modes = new[] { new FireMode("Snap", 25, 0.7), new FireMode("Standard", 40, 1.0), new FireMode("Aimed", 60, 1.25) },
        Magazine = 12, ReadyAp = 30, Loudness = 250, Flash = 0.4,
    };

    public static readonly Firearm GuardBeam = new()
    {
        Name = "Beam rifle", Family = WeaponFamily.Energy, Damage = 13, Spread = 0.1, Accuracy = 0.70, Optimal = 35, Range = 100, FarShare = 0.6,
        Modes = new[] { new FireMode("Snap", 25, 0.7), new FireMode("Standard", 40, 1.0), new FireMode("Aimed", 60, 1.25) },
        HeatPerRound = 25, HeatLimit = 100, CoolsPerTurn = 25, ReadyAp = 25, Loudness = 18, Flash = 0.9,
    };

    /// <summary>
    /// What each of the squad carries beside the rifle. An aimed shot puts down somebody who suspects nothing; in a fight it is a third of a rifle, and past
    /// fifteen metres it is luck. See <see cref="QuietRules.Unsuspecting"/>.
    /// </summary>
    public static readonly Firearm QuietPistol = new()
    {
        Name = "Silenced pistol", Family = WeaponFamily.Kinetic, Damage = 10, Accuracy = 0.74, Optimal = 6, Range = 25, FarShare = 0.05,
        Modes = new[] { new FireMode("Snap", 18, 0.75), new FireMode("Standard", 30, 1.0), new FireMode("Aimed", 45, 1.3) },
        Magazine = 8, ReadyAp = 18, Loudness = 14, Flash = 0, Silenced = true,
    };

    public static readonly Firearm Sidearm = new()
    {
        Name = "Pistol", Family = WeaponFamily.Kinetic, Damage = 12, Accuracy = 0.68, Optimal = 10, Range = 35, FarShare = 0.2,
        Modes = new[] { new FireMode("Snap", 18, 0.75), new FireMode("Standard", 32, 1.05) },
        Magazine = 8, ReadyAp = 18, Loudness = 150, Flash = 0.3,
    };
}
