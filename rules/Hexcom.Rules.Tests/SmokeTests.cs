using System;
using System.Diagnostics;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

/// <summary>Smoke: a thing to put between oneself and somebody else's eyes.</summary>
public class SmokeTests
{
    private readonly ITestOutputHelper _out;

    public SmokeTests(ITestOutputHelper output) => _out = output;

    private static Hex At(Battle battle, double x, double z) => battle.Field.Nearest(new Point(x, z))!.Value;

    private static void Hold(Battle battle)
    {
        while (battle.Window is { } window) battle.Answer(window.Open.First().Reactor, window.Open.First().Options.First(o => o.Action == ReactionAction.Hold));
    }

    private static void Pass(Battle battle)
    {
        Hold(battle);
        battle.Commit(new EndTurnOrder());
        Hold(battle);
    }

    private static Battle Seen(params Wall[] walls)
    {
        var battle = Rosters.Duel(18, Alertness.Combat, walls: walls);
        foreach (var look in new[] { 145, 35, 145, 35, 145, 35 })
        {
            battle.Commit(new TurnOrder(look));
            Hold(battle);
        }

        Assert.True(battle.View(Side.Player).ContactOn(1) is { InView: true });
        return battle;
    }

    [Fact]
    public void Two_metres_of_smoke_hide_a_man_and_less_only_dims_him()
    {
        var field = new Field(Plans.Empty(20));
        field.SetCloud(field.Fill(new Hex(0, 0), 3, 2.6).With(1, 1));
        double Shows(double from, double to) => field.Exposure(field.Nearest(new(from, 0))!.Value, Stance.Standing, field.Nearest(new(to, 0))!.Value, Stance.Standing);

        Assert.Equal(0, Shows(-8, 8), 3);
        Assert.Equal(0, Shows(0, 8), 3);
        Assert.InRange(Shows(0, 1), 0.3, 0.6);
        Assert.InRange(Shows(2, 8), 0.3, 0.8);
        Assert.Equal(1, Shows(4, 9), 3);

        field.SetCloud(field.Clouds[0].With(1, 0.4));
        Assert.InRange(Shows(1, 8), 0.4, 0.8);
        field.ClearCloud(1);
        Assert.Equal(1, Shows(-8, 8), 3);
    }

    [Fact]
    public void From_a_tower_one_looks_over_it_at_what_is_well_behind()
    {
        var site = Plans.Empty(30) with { Decks = new[] { new Deck("tower", new Point(-14, 0), 3, 3, 5.6, 0) } };
        var field = new Field(site);
        field.SetCloud(field.Fill(field.Nearest(new(0, 0))!.Value, 3, 2.6).With(1, 1));
        var deck = field.Nearest(new(-14, 0), onDeck: true)!.Value;
        var ground = field.Nearest(new(-19, 0))!.Value;
        var far = field.Nearest(new(20, 0))!.Value;
        Assert.True(field.OnDeck(deck));
        Assert.True(field.Exposure(deck, Stance.Standing, field.Nearest(new(2, 0))!.Value, Stance.Standing) < 0.05);
        Assert.True(field.Exposure(deck, Stance.Standing, far, Stance.Standing) > field.Exposure(ground, Stance.Standing, far, Stance.Standing));
    }

    [Fact]
    public void Walls_and_shut_doors_keep_it_in()
    {
        // A passage two metres wide with a door in one side of it.
        var site = Plans.Empty(20, new Wall("n", new(-10, -1), new(10, -1), 3), new Wall("s1", new(-10, 1), new(-0.7, 1), 3), new Wall("s2", new(0.7, 1), new(10, 1), 3)) with
        {
            Doors = new[] { new Door("d", new(-0.7, 1), new(0.7, 1)) },
        };
        var field = new Field(site);
        var middle = field.Nearest(new(0, 0))!.Value;
        var shut = field.Fill(middle, 3, 2.6);
        Assert.True(shut.Over(new(2.5, 0)) && shut.Over(new(-2.5, 0)));
        Assert.False(shut.Over(new(0, 2)) || shut.Over(new(0, -2)) || shut.Over(new(2, 1.8)));
        Assert.All(shut.Covers, h => Assert.InRange(field.Stand(h).Z, -1, 1));

        field.SetOpening("d", true);
        Assert.True(field.Fill(middle, 3, 2.6).Over(new(0, 2)));
    }

    [Fact]
    public void Thrown_between_two_who_see_each_other_it_breaks_the_view_and_the_plan_said_so()
    {
        var battle = Seen();
        var toss = new ThrowOrder(At(battle, 9, 0), GrenadeKind.Smoke);
        var plan = battle.Plan(toss);
        Assert.True(plan.Allowed, plan.Refusal);
        Assert.Null(plan.Blast);
        var cut = Assert.Single(plan.Smoke!.Cuts);
        Assert.True(cut is { Enemy: 1, Own: 0, Hidden: true } && cut.Before > 0.9);
        Assert.Empty(battle.Field.Clouds);

        Assert.True(battle.Commit(toss).Allowed);
        Assert.Equal((1, 0), (battle.Everyone[0].Grenades, battle.Everyone[0].Smokes));
        Assert.Equal("No smoke left", battle.Plan(toss).Refusal);
        Assert.False(battle.View(Side.Player).ContactOn(1)!.InView);
        Assert.False(battle.View(Side.Hostile).ContactOn(0)!.InView);
        Assert.Equal("Nobody sees him", battle.Plan(new FireOrder(1)).Refusal);
        Assert.Equal(0, battle.View(Side.Player).Report(battle.Everyone[0].Hex, Stance.Standing).Worst, 3);
        foreach (var side in new[] { Side.Player, Side.Hostile }) Assert.Single(battle.View(side).EventsFrom(0).OfType<SmokeGrew>());
    }

    [Fact]
    public void It_stands_three_rounds_hangs_thinly_for_one_and_is_gone()
    {
        var battle = Seen();
        battle.Commit(new ThrowOrder(At(battle, 9, 0), GrenadeKind.Smoke));
        var seen = new System.Collections.Generic.List<(int, double)>();
        while (battle.Round < 6)
        {
            var round = battle.Round;
            seen.Add((round, battle.Field.Clouds.Select(c => c.Density).FirstOrDefault()));
            while (battle.Round == round) Pass(battle);
        }

        Assert.Equal(new[] { (1, 1.0), (2, 1.0), (3, 1.0), (4, 0.4), (5, 0.0) }, seen);
        Assert.Equal(4, battle.Log.OfType<SmokeGrew>().First().ThinsRound);
        Assert.Equal(2, battle.Log.Count(e => e is SmokeThinned or SmokeGone));
    }

    [Fact]
    public void A_guard_who_sees_smoke_is_suspicious_and_looks_that_way_and_knows_nothing_of_who_threw_it()
    {
        // He stands with a wall between him and the thrower, looking past where the smoke comes down.
        var wall = new Wall("w", new Point(15, -3), new Point(15, 3), 3);
        var battle = new Battle(Plans.Empty(60, wall), new[] { Rosters.Ours(new(0, 0)), Rosters.Theirs(new(30, 0), 0) }, 1);
        Assert.True(battle.Commit(new ThrowOrder(At(battle, 14, -14), GrenadeKind.Smoke)).Allowed);
        var guard = battle.Everyone[1];
        Assert.Equal(Alertness.Alert, guard.Alertness);
        Assert.True(Bearing.Apart(guard.Facing, Bearing.Of(guard.Hex, At(battle, 14, -14))!.Value) < 10);
        Assert.Empty(battle.View(Side.Hostile).Contacts);
        Assert.DoesNotContain(battle.View(Side.Hostile).EventsFrom(0), e => e is GrenadeThrown);
        Assert.Single(battle.View(Side.Hostile).EventsFrom(0).OfType<SmokeGrew>());
    }

    [Fact]
    public void A_guard_who_can_neither_see_nor_hear_it_learns_of_it_when_he_comes_to_look()
    {
        var wall = new Wall("w", new Point(20, -30), new Point(20, -2), 3);
        var battle = new Battle(Plans.Empty(60, wall), new[] { Rosters.Ours(new(0, 0)), Rosters.Theirs(new(40, 0), 90) }, 1);
        battle.Commit(new ThrowOrder(At(battle, 8, -8), GrenadeKind.Smoke));
        Assert.Empty(battle.View(Side.Hostile).Field.Clouds);
        Assert.Equal(Alertness.Relaxed, battle.Everyone[1].Alertness);

        while (battle.Active!.Id != 1 && !battle.Choose(1)) Pass(battle);
        battle.Commit(new TurnOrder(260));
        battle.Commit(new MoveOrder(At(battle, 40, 13), Gait.Run));
        battle.Commit(new TurnOrder(300));
        Assert.True(Assert.Single(battle.View(Side.Hostile).EventsFrom(0).OfType<SmokeGrew>()).FoundSo);
        Assert.Single(battle.View(Side.Hostile).Field.Clouds);
    }

    [Fact]
    public void Smoke_makes_a_crossing_that_would_be_seen_go_unseen()
    {
        double Certainty(bool smoke)
        {
            var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(0, -2)), Rosters.Theirs(new(24, 0), 270, alertness: Alertness.Wary) }, 1);
            if (smoke) battle.Commit(new ThrowOrder(At(battle, 4, 0), GrenadeKind.Smoke));
            battle.Commit(new MoveOrder(At(battle, 0, 2)));
            Pass(battle);
            return battle.View(Side.Hostile).ContactOn(0)?.Certainty ?? 0;
        }

        Assert.True(Certainty(false) > 25);
        Assert.Equal(0, Certainty(true));
    }

    [Fact]
    public void A_forecast_with_smoke_about_stays_quick()
    {
        var battle = new Battle(Rosters.Station, Rosters.Outpost(Rosters.Station), 1);
        var view = battle.View(battle.Active!.Side);
        while (battle.Active!.Side != Side.Player) battle.Commit(new EndTurnOrder());
        view = battle.View(Side.Player);
        var me = battle.Active!;
        var near = view.Field.Standable().Where(h => view.Field.Stand(h).DistanceTo(view.Field.Stand(me.Hex)) is > 6 and < 18).Take(200).ToList();
        foreach (var h in near) view.Plan(new ThrowOrder(h, GrenadeKind.Smoke));
        var clock = Stopwatch.StartNew();
        foreach (var h in near) view.Plan(new ThrowOrder(h, GrenadeKind.Smoke));
        var toss = clock.Elapsed.TotalMilliseconds / near.Count;

        battle.Commit(new ThrowOrder(near.First(h => view.Plan(new ThrowOrder(h, GrenadeKind.Smoke)).Allowed), GrenadeKind.Smoke));
        var reach = view.Reach(me).All.Select(r => r.Hex).ToList();
        clock.Restart();
        foreach (var h in reach) view.Plan(new MoveOrder(h));
        _out.WriteLine($"{toss:F2} ms a smoke forecast, {clock.Elapsed.TotalMilliseconds / Math.Max(1, reach.Count):F2} ms a move forecast with smoke about ({reach.Count})");
        Assert.True(toss < 20);
    }
}
