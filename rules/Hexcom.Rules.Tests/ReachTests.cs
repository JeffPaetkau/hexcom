using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

/// <summary>Hands on doors, windows and switches: an arm's length and nothing between, and going there first in the same order.</summary>
public class ReachTests
{
    private readonly ITestOutputHelper _out;

    public ReachTests(ITestOutputHelper output) => _out = output;

    private static readonly double Arm = new RuleBook().Mission.Reach;

    /// <summary>A house of two rooms in the open: a door to the south, the partition with a door, a window to the north, a switch on the west wall.</summary>
    private static Site House(bool locked = false) => Plans.Empty(40, new Wall("s1", new(-6, 4), new(-0.7, 4), 2.8), new Wall("s2", new(0.7, 4), new(6, 4), 2.8), new Wall("w", new(-6, -4), new(-6, 4), 2.8),
        new Wall("e", new(6, -4), new(6, 4), 2.8), new Wall("n1", new(-6, -4), new(-1, -4), 2.8), new Wall("n2", new(1, -4), new(6, -4), 2.8),
        new Wall("sill", new(-1, -4), new(1, -4), 0.9), new Wall("pane", new(-1, -4), new(1, -4), 1.2, Matter.Glass, 0.1, 0.9)) with
    {
        Doors = new[] { new Door("door", new(-0.7, 4), new(0.7, 4), Locked: locked) },
        Places = new[] { new Place("switch", PlaceKind.Power, new(-5.6, 0)) },
    };

    private static Battle At(Site site, double x, double z, params RosterEntry[] more)
    {
        var battle = QuietTests.On(site, null, new[] { Rosters.Ours(new(x, z), 0, name: "Reyes") }.Concat(more).ToArray());
        CombatTests.Turn(battle, 0);
        return battle;
    }

    private static Point Feet(Battle battle) => battle.Field.Stand(battle.Everyone[0].Hex).Plan;

    [Fact]
    public void A_door_more_than_an_arms_length_away_is_not_opened_from_there()
    {
        var site = House();
        var field = new Field(site);
        foreach (var hex in field.Standable().Where(h => field.ToDoor("door", field.Stand(h).Plan) < 2.5).Where((_, i) => i % 3 == 0))
        {
            var at = field.Stand(hex).Plan;
            var battle = At(site, at.X, at.Z);
            Assert.Equal(hex, battle.Everyone[0].Hex);
            var plan = battle.Plan(new DoorOrder("door"));
            Assert.Equal(field.ToTouch("door", hex) <= Arm, plan.Allowed);
            if (field.ToDoor("door", at) > Arm) Assert.Equal("Too far away", plan.Refusal);
        }
    }

    [Fact]
    public void Nothing_is_reached_through_a_wall()
    {
        // The switch hangs on the inside of the west wall. Right outside the wall he is as near to it as inside.
        var field = new Field(House());
        var outside = field.Nearest(new(-6.6, 0))!.Value;
        var inside = field.Nearest(new(-5.2, 0))!.Value;
        Assert.InRange(field.ToTouch(new Point(-5.6, 0), inside), 0, Arm);
        Assert.True(double.IsInfinity(field.ToTouch(new Point(-5.6, 0), outside)));
    }

    [Fact]
    public void From_further_off_he_goes_there_and_opens_it_in_one_order_at_the_price_of_both()
    {
        var battle = At(House(), 2, 12);
        Assert.Equal("Too far away", battle.Plan(new DoorOrder("door")).Refusal);
        var plan = battle.Plan(new GoToOrder(new DoorOrder("door")));
        Assert.True(plan.Allowed, plan.Refusal);
        var first = plan.First!;
        Assert.Equal(battle.Plan(new MoveOrder(first.At)).Cost, first.Cost);
        Assert.True(plan.Cost > first.Cost && plan.Door?.DoorId == "door" && plan.Move!.Steps[^1].Hex == first.At);

        // No place from which he could do it costs less to get to.
        var field = battle.Field;
        var reach = battle.View(Side.Player).Reach(battle.Everyone[0], Gait.Walk);
        Assert.Equal(reach.All.Where(r => r.Hex != battle.Everyone[0].Hex && field.ToTouch("door", r.Hex) <= Arm).Min(r => r.Cost), first.Cost);

        var had = battle.Everyone[0].Ap;
        battle.Commit(plan.Order);
        Assert.True(battle.Field.IsOpen("door"));
        Assert.Equal((first.At, had - plan.Cost), (battle.Everyone[0].Hex, battle.Everyone[0].Ap));
    }

    [Fact]
    public void He_goes_to_a_way_out_and_leaves_in_one_order()
    {
        Battle Near(double x, bool guard = false) => new(Plans.Empty(30, new Wall("w", new(-9, 1), new(-9, 29), 3)) with { Places = new[] { new Place("out", PlaceKind.Exit, new Point(-16, 0), 2) } },
            new[] { Rosters.Ours(new(x, 0), 270), Rosters.Theirs(guard ? new(-12, 9) : new(25, 25), 180), Rosters.Ours(new(20, 0), name: "Mate") }, 1);

        var battle = Near(-6);
        var nearest = battle.Plan(new GoToOrder(new LeaveOrder()));
        Assert.True(nearest.Allowed, nearest.Refusal);
        Assert.Equal("out", battle.View(Side.Player).ExitAt(nearest.First!.At)?.Id);
        Assert.Equal(nearest.First.Cost + battle.Rules.Prices.Leave, nearest.Cost);
        var pointed = battle.Field.Nearest(new(-17, 1))!.Value;
        var there = battle.Plan(new GoToOrder(new LeaveOrder(), To: pointed));
        Assert.True(there.Allowed && there.First!.At == pointed && there.Cost > nearest.Cost);
        Assert.Equal("No way out there", battle.Plan(new GoToOrder(new LeaveOrder(), To: battle.Field.Nearest(new(-8, 0))!.Value)).Refusal);
        battle.Commit(there.Order);
        Assert.Contains(battle.Log, e => e is SoldierLeft { Soldier: 0, ExitId: "out" });
        Assert.True(battle.Everyone[0].Left);

        // Too far for this turn: it says by how much.
        Assert.Matches(@"^Too far by \d+ points?$", Near(20).Plan(new GoToOrder(new LeaveOrder())).Refusal);

        // Past the end of a wall somebody comes into sight: he goes where he was sent, and stays.
        battle = Near(-6, guard: true);
        battle.Commit(new GoToOrder(new LeaveOrder()));
        battle.AnswerSuggested();
        Assert.False(battle.Everyone[0].Left);
        Assert.Contains(battle.Log, e => e is StoppedBefore { Soldier: 0, Then: LeaveOrder, Saw: 1 });
    }

    [Fact]
    public void Where_he_can_do_it_already_he_does_not_walk()
    {
        var battle = At(House(), 1.1, 4.7);
        var (order, direct) = (new GoToOrder(new DoorOrder("door")), battle.Plan(new DoorOrder("door")));
        Assert.True(direct.Allowed, direct.Refusal);
        Assert.Equal((direct.Cost, null), (battle.Plan(order).Cost, battle.Plan(order).First));
        var at = battle.Everyone[0].Hex;
        battle.Commit(order);
        Assert.True(battle.Field.IsOpen("door") && battle.Everyone[0].Hex == at);
    }

    [Fact]
    public void He_goes_to_a_switch_and_through_a_window_in_the_same_way()
    {
        var battle = At(House(), 2, 0);
        var dark = battle.Plan(new GoToOrder(new UseOrder("switch")));
        Assert.True(dark.Allowed, dark.Refusal);
        battle.Commit(dark.Order);
        Assert.True(battle.Mission.PowerCut);

        battle = At(House(), 2, 0);
        var climbs = battle.Plan(new GoToOrder(new WindowOrder("pane")));
        Assert.True(climbs.Allowed, climbs.Refusal);
        Assert.True(climbs.First!.Steps < climbs.Move!.Steps.Count);
        var had = battle.Everyone[0].Ap;
        battle.Commit(climbs.Order);
        Assert.True(battle.Field.IsBroken("pane") && Feet(battle).Z < -4, $"{Feet(battle)}");
        Assert.Equal(climbs.Move.Steps[^1].Hex, battle.Everyone[0].Hex);
        Assert.Equal(had - climbs.Cost, battle.Everyone[0].Ap);
    }

    [Fact]
    public void If_somebody_new_comes_into_sight_on_the_way_he_stops_at_the_door_with_what_he_has_left()
    {
        // Round the corner of the house stands a guard who looks away. From where he sets out the house hides him, from the door it does not.
        var battle = At(House(), -9, -3, QuietTests.Guard(14, 12, 90));
        var order = new GoToOrder(new DoorOrder("door"), Gait.Walk);
        var plan = battle.Plan(order);
        Assert.True(plan.Allowed, plan.Refusal);
        Assert.DoesNotContain(battle.View(Side.Player).Contacts, c => c.InView);
        var had = battle.Everyone[0].Ap;
        battle.Commit(order);
        QuietTests.Settle(battle);
        Assert.Equal(plan.First!.At, battle.Everyone[0].Hex);
        Assert.False(battle.Field.IsOpen("door"));
        Assert.Equal(had - plan.First.Cost, battle.Everyone[0].Ap);
        Assert.Contains(battle.View(Side.Player).EventsFrom(0), e => e is StoppedBefore { Soldier: 0, Saw: 1 });

        // Now he has seen him, and the same order is carried out.
        battle.Commit(order);
        QuietTests.Settle(battle);
        Assert.True(battle.Field.IsOpen("door"));
    }

    [Fact]
    public void If_one_of_ours_stands_where_he_would_have_to_the_plan_says_who()
    {
        // A passage one pace wide that ends at the door.
        var site = Plans.Empty(40, new Wall("l", new(-0.75, 4), new(-0.75, 12), 2.8), new Wall("r", new(0.75, 4), new(0.75, 12), 2.8), new Wall("n1", new(-8, 4), new(-0.7, 4), 2.8), new Wall("n2", new(0.7, 4), new(8, 4), 2.8),
            new Wall("bl", new(-8, 4), new(-8, -4), 2.8), new Wall("br", new(8, 4), new(8, -4), 2.8), new Wall("b", new(-8, -4), new(8, -4), 2.8)) with { Doors = new[] { new Door("door", new(-0.7, 4), new(0.7, 4), Locked: true) } };
        var field = new Field(site);
        var spots = field.Standable().Where(h => field.Stand(h).Z > 4 && field.ToTouch("door", h) <= Arm).ToList();
        var battle = At(site, 0, 10, spots.Select((h, i) => Rosters.Ours(field.Stand(h).Plan, 0, name: $"Okafor {i}")).ToArray());
        var plan = battle.Plan(new GoToOrder(new DoorOrder("door")));
        Assert.Contains("Okafor", plan.Refusal);
    }

    [Fact]
    public void Too_far_for_this_turn_is_said_with_the_points_he_lacks()
    {
        var battle = At(House(), 0, 36);
        var plan = battle.Plan(new GoToOrder(new DoorOrder("door")));
        Assert.True(plan is { Allowed: false, Short: > 0, First: not null }, plan.Refusal);
        Assert.StartsWith("Too far by", plan.Refusal);
    }

    /// <summary>The doors of the station that cannot be opened from beside the frame on one side, and why.</summary>
    private static readonly Dictionary<string, string> NotFromBeside = new()
    {
        ["main-west in"] = "the end of the corridor: its walls come up to the frame",
        ["main-front in"] = "the nearest place beside it is 1.15 m from the leaf",
        ["barracks-north out"] = "the nearest place beside it is 1.18 m from the leaf",
    };

    [Fact]
    public void Every_door_of_the_station_can_be_opened_from_beside_its_frame_on_either_side_but_for_three()
    {
        var site = Outpost.Build();
        var field = new Field(site);
        var all = field.Standable().ToList();
        var missing = new List<string>();
        foreach (var d in site.Doors)
        {
            Point a = d.A, b = d.B;
            bool South(Hex h) => (b.X - a.X) * (field.Stand(h).Z - a.Z) - (b.Z - a.Z) * (field.Stand(h).X - a.X) > 0;
            foreach (var side in all.Where(h => field.ToTouch(d.Id, h) <= Arm).GroupBy(South))
            {
                var inside = field.BuildingAt(side.First()) is not null;
                _out.WriteLine($"{d.Id} {(inside ? "in" : "out")}: {side.Count()} places, {side.Count(h => field.BesideFrame(d.Id, h))} beside the frame");
                if (!side.Any(h => field.BesideFrame(d.Id, h))) missing.Add($"{d.Id} {(inside ? "in" : "out")}");
            }

            Assert.Equal(2, all.Where(h => field.ToTouch(d.Id, h) <= Arm).GroupBy(South).Count());
        }

        Assert.Equal(NotFromBeside.Keys.OrderBy(k => k, StringComparer.Ordinal), missing.OrderBy(k => k, StringComparer.Ordinal));
        Assert.All(site.Places.Where(p => p.Kind is PlaceKind.Objective or PlaceKind.Power or PlaceKind.Alarm), p => Assert.True(all.Count(h => field.ToTouch(p.At, h) <= Arm) >= 2, p.Id));
        Assert.All(site.Walls.Where(w => w.Matter == Matter.Glass), w => Assert.Contains(all, h => field.ToTouch(w.Id, h) <= Arm && field.ThroughPane(h, w.Id) is not null));
    }
}
