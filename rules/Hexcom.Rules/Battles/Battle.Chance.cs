using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

/// <summary>What a term of a chance to hit is about.</summary>
public enum ChanceKind
{
    /// <summary>What the weapon does at that range, fired that way by him.</summary>
    Weapon,

    /// <summary>He had his weapon up and was waiting for it.</summary>
    Held,
    Cover,
    Crouching,
    Height,
    Moving,
    Smoke,
    EarlierShot,

    /// <summary>A pane takes the first round. Of a burst the next is that much wilder; a single shot hits nobody.</summary>
    Glass,

    /// <summary>Somebody stands in the way and may take it instead.</summary>
    InTheWay,

    /// <summary>No chance is worse than the least or better than the best.</summary>
    Limit,
}

/// <summary>One of the numbers a chance to hit is the sum of, in points of a hundred. The first is the weapon's, and the rest are added to it.</summary>
public sealed record ChanceTerm(ChanceKind Kind, string Label, int Points);

// The chance to hit: whole points, added up, the same for both sides, for shots out of turn and for every forecast. Geometry only says whether there is a line.
public sealed partial class Battle
{
    /// <summary>All that a chance is made of.</summary>
    internal readonly record struct Aiming(Firearm Weapon, FireMode Mode, double Metres, int Skill)
    {
        /// <summary>What he has against it where he stands. Nothing for somebody who suspects nothing.</summary>
        public Cover Cover { get; init; }

        public bool Crouching { get; init; }

        /// <summary>The shooter stands well above him.</summary>
        public bool FromAbove { get; init; }

        /// <summary>How he goes, if he is on the move.</summary>
        public Gait? Goes { get; init; }

        /// <summary>How much the smoke takes of him, 0 to 1.</summary>
        public double Smoke { get; init; }

        /// <summary>What a held arc or an ambush makes of his aim, as a factor less one.</summary>
        public double Held { get; init; }

        public int Fired { get; init; }
    }

    /// <summary>Within arm's reach and nothing to get behind: nobody misses.</summary>
    private bool CannotMiss(in Aiming a) => a.Metres <= Rules.Shooting.Adjacent && a.Cover == Cover.None;

    private static int Points(double share) => (int)Math.Round(100 * share);

    /// <summary>Everything but what comes of having fired before, in points, and not yet kept between the least and the best.</summary>
    private int Aimed(in Aiming a)
    {
        if (CannotMiss(a)) return 100;
        var r = Rules.Shooting;
        var weapon = r.WeaponPoints(a.Weapon, a.Mode, a.Metres, a.Skill);
        return weapon + Points(weapon / 100.0 * a.Held) - r.CoverPoints(a.Cover, a.Crouching)
               + (a.FromAbove ? r.HighGround : 0) - r.OnTheMove(a.Goes) - Points(a.Smoke * r.Smoke / 100.0);
    }

    /// <summary>The chance of a round, the first being 0. Whether there is a line to him at all is for whoever asks.</summary>
    internal double Chance(in Aiming a, int round = 0)
    {
        if (a.Metres > a.Weapon.Range) return 0;
        var r = Rules.Shooting;
        var points = Aimed(a) - round * Points(r.PerFurtherRound) - a.Fired * Points(r.PerFurtherShot);
        return Math.Clamp(points, Points(r.Least), CannotMiss(a) ? 100 : Points(r.Most)) / 100.0;
    }

    /// <summary>The same as a list that adds up to it, for whoever wants to know why.</summary>
    /// <param name="first">Which round of the burst it is the chance of: not the first if that goes on a pane.</param>
    /// <param name="inTheWay">Those who stand in the line, as the player would call them, and the share of him they take.</param>
    private IReadOnlyList<ChanceTerm> Terms(in Aiming a, int first, string? inTheWay, double share)
    {
        var r = Rules.Shooting;
        if (a.Metres > a.Weapon.Range) return Array.Empty<ChanceTerm>();
        var terms = new List<ChanceTerm>();
        if (CannotMiss(a)) terms.Add(new(ChanceKind.Weapon, "Close enough to touch", 100));
        else
        {
            var weapon = r.WeaponPoints(a.Weapon, a.Mode, a.Metres, a.Skill);
            terms.Add(new(ChanceKind.Weapon, a.Mode.Name, weapon));
            Add(ChanceKind.Held, a.Held > 0 ? "Waiting for him" : "Hurried", Points(weapon / 100.0 * a.Held));
            Add(ChanceKind.Cover, a.Cover.Name(), -r.CoverPoints(a.Cover));
            if (a.Crouching) Add(ChanceKind.Crouching, "Crouching behind it", r.CoverPoints(a.Cover) - r.CoverPoints(a.Cover, true));
            if (a.FromAbove) Add(ChanceKind.Height, "Height", r.HighGround);
            Add(ChanceKind.Moving, a.Goes == Gait.Run ? "Running" : "On the move", -r.OnTheMove(a.Goes));
            Add(ChanceKind.Smoke, "Smoke", -Points(a.Smoke * r.Smoke / 100.0));
        }

        Add(ChanceKind.EarlierShot, a.Fired switch { 1 => "Second attack this turn", 2 => "Third attack this turn", 3 => "Fourth attack this turn", _ => "One more attack this turn" }, -a.Fired * Points(r.PerFurtherShot));
        Add(ChanceKind.Glass, "First round on the glass", -first * Points(r.PerFurtherRound));
        var (sum, chance) = (terms.Sum(t => t.Points), Chance(a, first));
        if (first >= a.Mode.Rounds)
        {
            terms.RemoveAll(t => t.Kind == ChanceKind.Glass);
            Add(ChanceKind.Glass, "Only breaks the glass", -terms.Sum(t => t.Points));
            return terms;
        }

        Add(ChanceKind.Limit, sum < Points(chance) ? "Never less" : "Never more", Points(chance) - sum);
        if (share > 0) Add(ChanceKind.InTheWay, $"{inTheWay ?? "Somebody"} in the way", Points(chance * (1 - share)) - Points(chance));
        return terms;

        void Add(ChanceKind kind, string label, int points)
        {
            if (points != 0) terms.Add(new(kind, label, points));
        }
    }

    /// <summary>
    /// What somebody has against a shot from a place. Who puts only his head out has whatever he is behind, from wherever it is that he can be got at; who suspects nothing stands
    /// beside his wall and not behind it.
    /// </summary>
    internal static Cover CoverOf(Field field, Where shooter, Where target, Look look, OffGuard off, out int side)
    {
        side = -1;
        if (off == OffGuard.Unsuspecting) return Cover.None;
        var cover = field.CoverAgainst(target.Hex, field.Stand(shooter).Plan, out side);
        // Nothing of him shows, and the round would have to go through what hides him, a thin door it may be: no cover hides more.
        if (look.Rounds > 0 && look.Eyes <= 0.02 * look.Rounds) return Cover.Full;
        if (!look.AtLeaning || field.CoverOf(target.Hex) is not { Any: true } his || his.Best <= cover) return cover;
        side = his.Strongest;
        return his.Best;
    }

    private bool FromAbove(Field field, Where shooter, Where target) => field.Stand(shooter).Y - field.Stand(target).Y >= Rules.Shooting.HighGroundMetres;

    /// <summary>The chance of the first round that could hit somebody standing somewhere, as <see cref="ShotPlan.Chance"/> has it, if there is a line. Asks nothing that a battle under way changes.</summary>
    internal double FirstRound(Field field, Firearm weapon, FireMode mode, int skill, Where from, Where at, Stance stance, Look look, double metres, int fired = 0, Gait? goes = null)
        => look.For(weapon.Family) <= 0 || metres > weapon.Range || look.Glass && mode.Rounds <= 1 ? 0
            : Chance(new Aiming(weapon, mode, metres, skill)
            {
                Cover = CoverOf(field, from, at, look, OffGuard.No, out _), Crouching = stance == Stance.Crouching, FromAbove = FromAbove(field, from, at), Goes = goes, Smoke = look.Haze,
                Fired = fired,
            }, look.Glass ? 1 : 0);
}
