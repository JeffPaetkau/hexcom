using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

/// <summary>The chance to hit as a sum of points.</summary>
public class ChanceTests
{
    private readonly ITestOutputHelper _out;

    public ChanceTests(ITestOutputHelper output) => _out = output;

    private static readonly Hex He = Hex.At(12, 0);

    /// <summary>A wall across the line, just on our side of him.</summary>
    private static Wall Before(double height, double from = -5, double to = 5) => new("w", new Point(He.Point().X - 0.6, from), new Point(He.Point().X - 0.6, to), height, Thickness: 0.2);

    private static ShotPlan Shot(Battle battle, Hex? from = null, Stance his = Stance.Standing, string mode = "Standard", bool leans = false, Gait? goes = null, double aim = 1, Battle.OffGuard off = Battle.OffGuard.No, Firearm? with = null)
    {
        var me = battle.Everyone[0];
        return battle.Shot(battle.Field, me, from ?? Hex.At(0, 0), Stance.Standing, battle.Everyone[1], He, his, (with ?? me.Weapon).Mode(mode)!, aim, goes, leans, with ?? me.Weapon, off);
    }

    private static Battle With(params Wall[] walls) => Rosters.Duel(12, Alertness.Alert, ourWeapon: Armoury.ServiceRifle, walls: walls);

    private static int Of(ShotPlan shot, ChanceKind kind) => shot.Terms.Where(t => t.Kind == kind).Sum(t => t.Points);

    [Fact]
    public void A_standard_shot_over_twelve_metres_of_open_ground_is_three_out_of_four()
    {
        var shot = Shot(With());
        Assert.InRange(shot.Chance, 0.75, 0.80);
        Assert.True(shot.Flanked);
        Assert.Equal(new[] { ChanceKind.Weapon }, shot.Terms.Select(t => t.Kind));
    }

    [Fact]
    public void Half_cover_takes_twenty_points_crouching_in_it_ten_more_and_crouching_in_the_open_nothing()
    {
        var open = Shot(With());
        var behind = Shot(With(Before(1.0)));
        Assert.Equal(open.Chance - 0.20, behind.Chance, 6);
        Assert.Equal((Cover.Half, false), (behind.Behind, behind.Flanked));
        Assert.Equal(-20, Of(behind, ChanceKind.Cover));
        Assert.Equal(open.Chance - 0.30, Shot(With(Before(0.9)), his: Stance.Crouching, leans: true).Chance, 6);
        Assert.Equal(open.Chance, Shot(With(), his: Stance.Crouching).Chance, 6);
    }

    [Fact]
    public void Who_leans_out_of_full_cover_can_be_shot_at_forty_points_worse_and_who_does_not_cannot()
    {
        var battle = With(Before(2.5, from: -0.3));
        Assert.Equal(0, Shot(battle).Chance);
        Assert.Empty(Shot(battle).Terms);
        var shot = Shot(battle, leans: true);
        Assert.Equal((Cover.Full, true), (shot.Behind, shot.AtLeaning));
        Assert.Equal(Shot(With()).Chance - 0.40, shot.Chance, 6);
    }

    [Fact]
    public void Got_round_he_has_no_cover_and_it_is_said()
    {
        var battle = With(Before(1.0));
        var round = Hex.At(12, 12);
        var shot = Shot(battle, round);
        Assert.True(shot.Flanked);
        Assert.Equal(0, Of(shot, ChanceKind.Cover));
    }

    [Fact]
    public void Who_suspects_nothing_has_no_cover_and_is_not_called_flanked()
    {
        var shot = Shot(With(Before(1.0)), off: Battle.OffGuard.Unsuspecting);
        Assert.Equal(Shot(With()).Chance, shot.Chance, 6);
        Assert.Equal((Cover.None, false), (shot.Behind, shot.Flanked));
    }

    [Fact]
    public void From_a_tower_it_is_ten_points_better()
    {
        var site = Plans.Empty(60) with { Decks = new[] { new Deck("t", new Point(0, 0), 4, 4, 3) } };
        var battle = new Battle(site, new[] { Rosters.Ours(new(0, 0), weapon: Armoury.ServiceRifle), Rosters.Theirs(new(12, 0), alertness: Alertness.Alert) }, 1);
        var shot = Shot(battle);
        Assert.Equal(10, Of(shot, ChanceKind.Height));
        Assert.Equal(0, Of(battle.Shot(battle.Field, battle.Everyone[1], He, Stance.Standing, battle.Everyone[0], Hex.At(0, 0), Stance.Standing, Armoury.GuardRifle.Mode("Standard")!), ChanceKind.Height));
    }

    [Fact]
    public void The_terms_add_up_to_the_chance_whatever_comes_together()
    {
        var mate = Rosters.Ours(new(6, 0.25), name: "Reyes");
        foreach (var walls in new[] { Array.Empty<Wall>(), new[] { Before(1.0) } })
            foreach (var friend in new[] { false, true })
            {
                var people = new List<RosterEntry> { Rosters.Ours(new(0, 0), weapon: Armoury.ServiceRifle), Rosters.Theirs(new(12, 0), alertness: Alertness.Alert) };
                if (friend) people.Add(mate);
                var battle = new Battle(Plans.Empty(60, walls), people, 1);
                foreach (var weapon in new[] { Armoury.ServiceRifle, Armoury.Smg, Armoury.LongRifle, Armoury.QuietPistol })
                    foreach (var mode in weapon.Modes)
                        foreach (var far in new[] { 1, 4, 11, 30, 50 })
                            foreach (var goes in new Gait?[] { null, Gait.Walk, Gait.Run })
                                foreach (var aim in new[] { 1, 1.25 })
                                {
                                    var shot = Shot(battle, Hex.At(12 - far, 0), goes: goes, aim: aim, mode: mode.Name, with: weapon);
                                    if (shot.Range > weapon.Range) { Assert.Equal(0, shot.Chance); continue; }
                                    Assert.InRange(shot.Terms.Sum(t => t.Points) - 100 * shot.Chance, -0.51, 0.51);
                                    if (!friend || shot.Covered * shot.Chance > 0.02) Assert.Equal(friend, shot.Terms.Any(t => t.Kind == ChanceKind.InTheWay && t.Label == "Reyes in the way"));
                                    if (shot.Terms.All(t => t.Kind != ChanceKind.InTheWay)) Assert.InRange(shot.Chance, 0.05, shot.Terms[0].Points == 100 ? 1 : 0.95);
                                }
            }
    }

    [Fact]
    public void Cover_towards_a_blast_halves_it_but_not_where_it_bursts()
    {
        var field = new Battle(Plans.Empty(60, Before(0.9)), new[] { Rosters.Ours(new(0, 0)), Rosters.Theirs(new(12, 0)) }, 1);
        var bare = With();
        double Hurt(Battle b, Hex at) => b.BlastDamage(b.Field, at, b.Everyone[1], He, Stance.Standing);
        var near = He.Neighbour(3).Neighbour(3);
        Assert.Equal(Hurt(bare, near) / 2, Hurt(field, near), 1);
        Assert.Equal(Hurt(bare, He.Neighbour(0).Neighbour(0)), Hurt(field, He.Neighbour(0).Neighbour(0)), 1);
        Assert.Equal(RuleBook.Default.Grenades.Damage, Hurt(field, He), 1);
    }

    /// <summary>Printed for the report.</summary>
    [Fact]
    public void A_table_of_every_weapon()
    {
        var r = RuleBook.Default.Shooting;
        var far = new[] { 3.0, 8, 12, 18, 25, 35, 50 };
        _out.WriteLine($"{"",-28}{string.Concat(far.Select(m => $"{m,14:0} m"))}");
        foreach (var (weapon, skill) in new[] { (Armoury.ServiceRifle, 10), (Armoury.QuietPistol, 10), (Armoury.Carbine, 11), (Armoury.Smg, 10), (Armoury.AutoRifle, 11), (Armoury.LongRifle, 14), (Armoury.GuardRifle, 2), (Armoury.GuardBeam, 1), (Armoury.Sidearm, 8) })
            foreach (var mode in weapon.Modes)
                _out.WriteLine($"{weapon.Name + " " + mode.Name.ToLowerInvariant(),-28}" + string.Concat(far.Select(m => m > weapon.Range ? $"{"-",16}" :
                    $"{string.Join("/", Enum.GetValues<Cover>().Select(c => Math.Clamp(r.WeaponPoints(weapon, mode, m, skill) - r.CoverPoints(c), 5, 95))),16}")));
        Assert.Equal(new[] { 0, 10, 20, 30, 40 }, Enum.GetValues<Cover>().Select(c => r.CoverPoints(c)));
        Assert.Equal(new[] { 0, 10, 30, 40, 50 }, Enum.GetValues<Cover>().Select(c => r.CoverPoints(c, crouching: true)));
        Assert.Equal(new[] { 1, 0.75, 0.5, 0.375, 0.25 }, Enum.GetValues<Cover>().Select(c => r.BlastBehind(c)));
    }
}
