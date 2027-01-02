using System;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Tests;

/// <summary>A side knows how a door stands when one of its own has seen or heard it, and not before.</summary>
public class OpeningTests
{
    /// <summary>A long wall with a door in it, ours beside the door on the west and a guard on the east a long way off.</summary>
    private static Battle Behind(double guardFaces, double guardAt = 25, bool indoors = false, params RosterEntry[] more)
    {
        var site = Plans.Empty(40, new Wall("l", new(5, -39), new(5, -0.9), 3), new Wall("r", new(5, 0.9), new(5, 39), 3)) with
        {
            Doors = new[] { new Door("d", new(5, -0.9), new(5, 0.9)) },
            Buildings = indoors ? new[] { new Building("b", "Hall", new Point[] { new(-5, -9), new(12, -9), new(12, 9), new(-5, 9) }, 3) } : Array.Empty<Building>(),
        };
        return new Battle(site, new[] { Rosters.Ours(new(4.3, 0.5)), Rosters.Theirs(new(guardAt, 0), guardFaces) }.Concat(more).ToList(), 1);
    }

    /// <summary>A long wall with a window in it: a sill of a metre, and glass over it.</summary>
    private static Battle Glazed(double guardAt, params RosterEntry[] more) => new(Plans.Empty(40,
        new Wall("l", new(5, -39), new(5, -1), 3), new Wall("r", new(5, 1), new(5, 39), 3), new Wall("sill", new(5, -1), new(5, 1), 1),
        new Wall("win", new(5, -1), new(5, 1), 1.2, Matter.Glass, 0.08, 1)), new[] { Rosters.Ours(new(4.4, 0), 270), Rosters.Theirs(new(guardAt, 0), 90) }.Concat(more).ToList(), 1);

    [Fact]
    public void A_window_is_broken_and_climbed_through_in_one_order_and_is_heard_close_by_only()
    {
        foreach (var (guardAt, hears) in new[] { (14.0, true), (30.0, false) })
        {
            var battle = Glazed(guardAt);
            CombatTests.Until(battle, 0);
            var me = battle.Everyone[0];
            var from = me.Hex;
            var plan = battle.Plan(new WindowOrder("win"));
            Assert.True(plan.Allowed, plan.Refusal);
            Assert.InRange(plan.Cost, 13, 40);
            Assert.Contains("glass", plan.Warning);
            Assert.Equal(StepKind.Vault, plan.Move!.Steps[^1].Kind);

            var before = me.Ap;
            battle.Commit(plan.Order);
            battle.AnswerSuggested();
            Assert.Equal(before - plan.Cost, me.Ap);
            Assert.Equal(plan.Move.Steps[^1].Hex, me.Hex);
            Assert.True(me.Hex.Point().X > 5 && from.Point().X < 5);
            Assert.True(battle.View(Side.Player).Field.IsBroken("win"));
            Assert.Equal(hears, battle.Everyone[1].Alertness > Alertness.Relaxed);
            Assert.False(battle.Plan(new WindowOrder("win")).Allowed);
        }
    }

    [Fact]
    public void Every_window_of_the_outpost_can_be_broken_and_climbed_from_within_and_from_without()
    {
        var site = Rosters.Station;
        var field = new Field(site);
        foreach (var pane in site.Walls.Where(w => w.Matter == Matter.Glass && w.Foot is > 0.5 and < 1.3))
        {
            var middle = new Point((pane.A.X + pane.B.X) / 2, (pane.A.Z + pane.B.Z) / 2);
            var sides = Enumerable.Range(-3, 7).SelectMany(q => Enumerable.Range(-3, 7).Select(r => new Hex(middle.Hex().Q + q, middle.Hex().R + r)))
                .Where(h => h.Point().DistanceTo(middle) < 1.6 && field.ThroughPane(h, pane.Id) is not null)
                .Select(h => Math.Sign((pane.B.X - pane.A.X) * (h.Point().Z - pane.A.Z) - (pane.B.Z - pane.A.Z) * (h.Point().X - pane.A.X))).Distinct().Count();
            Assert.True(sides == 2, $"{pane.Id} from {sides} sides");
        }
    }

    [Fact]
    public void Nobody_goes_through_a_window_he_does_not_stand_before_and_no_way_leads_through_one_by_itself()
    {
        var battle = new Battle(Glazed(30).Site, new[] { Rosters.Ours(new(0, 0), 90), Rosters.Theirs(new(30, 0), 90) }, 1);
        CombatTests.Until(battle, 0);
        Assert.Equal("Too far away", battle.Plan(new WindowOrder("win")).Refusal);
        Assert.DoesNotContain(battle.View(Side.Player).Reach(battle.Everyone[0], Gait.Run).All, r => r.Hex.Point().X > 5.2);
    }

    private static void Next(Battle battle)
    {
        battle.AnswerSuggested();
        battle.Commit(new EndTurnOrder());
        battle.AnswerSuggested();
    }

    [Fact]
    public void A_door_opened_out_of_sight_and_hearing_stays_shut_in_the_other_sides_mind()
    {
        var battle = Behind(guardFaces: 90);
        Assert.True(battle.Commit(new DoorOrder("d")).Allowed);
        Assert.True(battle.View(Side.Player).Field.IsOpen("d"));
        Assert.False(battle.View(Side.Hostile).Field.IsOpen("d"));
        Assert.DoesNotContain(battle.View(Side.Hostile).EventsFrom(0), e => e is DoorMoved);
        Assert.Equal(Alertness.Relaxed, battle.Everyone[1].Alertness);
    }

    /// <summary>Where the way he faces takes him through the wall the door is in, along the wall.</summary>
    private static double Through(Soldier s)
    {
        var (dx, dz) = Bearing.Vector(s.Facing);
        var (x, z) = s.Hex.Centre;
        Assert.True((5 - x) * dx > 0, $"{s.Facing} is away from the door");
        return z + dz * (5 - x) / dx;
    }

    [Theory]
    [InlineData(4.3, 0.5)]
    [InlineData(4.3, 1.5)]
    [InlineData(4.3, -1.5)]
    [InlineData(4.3, -0.5)]
    public void Whoever_opens_or_shuts_a_door_first_turns_to_look_in_through_it_for_nothing(double x, double z)
    {
        foreach (var facing in new[] { 0.0, 90, 180, 270 })
        foreach (var side in new[] { Side.Player, Side.Hostile })
        {
            var entry = side == Side.Player ? Rosters.Ours(new(x, z), facing) : Rosters.Theirs(new(x, z), facing);
            var other = side == Side.Player ? Rosters.Theirs(new(30, 20), 90) : Rosters.Ours(new(30, 20), 90);
            var battle = new Battle(Behind(90).Site, new[] { entry, other }, 1);
            CombatTests.Turn(battle, 0);
            for (var open = true; ; open = false)
            {
                var plan = battle.Commit(new DoorOrder("d"));
                Assert.True(plan.Allowed, plan.Refusal);
                Assert.Equal((open, 100 - battle.Active!.Ap), (battle.Field.IsOpen("d"), plan.Cost * (open ? 1 : 2)));
                Assert.Equal(plan.TurnsTo!.Value, battle.Active.Facing, 6);
                Assert.InRange(Through(battle.Active), -0.65, 0.65);
                if (!open) break;

                // The picture is told in the order it happens.
                var told = battle.Log.Where(e => e is Turned or DoorMoved { By: not null }).ToList();
                Assert.IsType<DoorMoved>(told[^1]);
                if (told.Count > 1) Assert.True(told[0] is Turned t && t.At <= told[^1].At);
                Assert.Equal(Bearing.Apart(facing, plan.TurnsTo.Value) > 1, told.Count > 1);
                battle.Commit(new TurnOrder(facing));
                battle.Active.Ap = 100 - plan.Cost;
            }
        }
    }

    [Theory]
    [InlineData(4.3, 0.5)]
    [InlineData(4.3, 1.5)]
    public void He_sees_at_once_who_is_behind_the_door_he_opens(double x, double z)
    {
        // From beside it, slantwise, it is a man on the other side of the room.
        var battle = new Battle(Behind(90).Site, new[] { Rosters.Ours(new(x, z), 270), Rosters.Theirs(z < 1 ? new(12, 0) : new(9, -6.4), 90) }, 1);
        battle.Commit(new DoorOrder("d"));
        battle.AnswerSuggested();
        Assert.True(battle.View(Side.Player).ContactOn(1) is { InView: true });
    }

    [Fact]
    public void Opening_a_door_lets_go_of_the_arc_he_held()
    {
        var battle = Behind(90);
        CombatTests.Until(battle, 0);
        Assert.True(battle.Commit(new OverwatchOrder(180, 60)).Allowed);
        CombatTests.Until(battle, 0);
        Assert.NotNull(battle.Active!.Watches);
        battle.Commit(new DoorOrder("d"));
        Assert.Null(battle.Active!.Watches);
        Assert.Null(battle.Plan(new EndTurnOrder()).Keeps);
    }

    [Fact]
    public void Walking_through_a_door_he_keeps_to_his_way()
    {
        var battle = new Battle(Behind(90).Site, new[] { Rosters.Ours(new(3, 2), 90), Rosters.Theirs(new(-30, 20), 270) }, 1);
        var plan = battle.Commit(new MoveOrder(battle.Field.Nearest(new(8, 0))!.Value));
        Assert.True(plan.Allowed, plan.Refusal);
        Assert.True(battle.Field.IsOpen("d"));
        Assert.Null(plan.TurnsTo);
        Assert.Equal(plan.Move!.EndFacing, battle.Active!.Facing);
        Assert.DoesNotContain(battle.Log, e => e is Turned);
    }

    [Theory]
    [InlineData(PlaceKind.Objective, Side.Player)]
    [InlineData(PlaceKind.Power, Side.Player)]
    [InlineData(PlaceKind.Alarm, Side.Player)]
    [InlineData(PlaceKind.Alarm, Side.Hostile)]
    public void Whoever_puts_his_hand_to_something_turns_to_it(PlaceKind kind, Side side)
    {
        foreach (var facing in new[] { 0.0, 200 })
        {
            var site = Plans.Empty(40) with { Places = new[] { new Place("it", kind, new Point(0.7, 0.7)) } };
            var battle = new Battle(site, new[]
            {
                side == Side.Player ? Rosters.Ours(new(0, 0), facing) : Rosters.Theirs(new(0, 0), facing),
                side == Side.Player ? Rosters.Theirs(new(30, 20), 90) : Rosters.Ours(new(30, 20), 90),
            }, 1);
            CombatTests.Turn(battle, 0);
            var plan = battle.Commit(new UseOrder("it"));
            Assert.True(plan.Allowed, plan.Refusal);
            Assert.Equal(135, battle.Everyone[0].Facing, 6);
            Assert.Equal(135, plan.TurnsTo!.Value, 6);
        }
    }

    [Fact]
    public void A_guard_who_finds_a_door_open_that_was_shut_grows_suspicious_of_the_place()
    {
        var battle = Behind(guardFaces: 90);
        battle.Commit(new DoorOrder("d"));
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(2, 8))!.Value));
        Next(battle);
        battle.Commit(new TurnOrder(270));

        var found = battle.View(Side.Hostile).EventsFrom(0).OfType<DoorMoved>().Single();
        Assert.True(found.FoundSo && found.Open && found.By is null);
        Assert.True(battle.View(Side.Hostile).Field.IsOpen("d"));
        var contact = Assert.Single(battle.View(Side.Hostile).ContactsOf(1));
        Assert.Equal(LearnedBy.Sign, contact.How);
        Assert.Equal(Rung.Suspicious, contact.Rung);
        Assert.False(contact.Identified);
        Assert.True(battle.Field.Stand(contact.Place).Plan.DistanceTo(new Point(5, 0)) < 1.5);
        Assert.Equal(Alertness.Alert, battle.Everyone[1].Alertness);
    }

    [Fact]
    public void A_guard_near_enough_hears_which_door_it_was()
    {
        var battle = Behind(guardFaces: 90, guardAt: 9);
        battle.Commit(new DoorOrder("d"));
        Assert.True(battle.View(Side.Hostile).Field.IsOpen("d"));
        Assert.True(battle.View(Side.Hostile).EventsFrom(0).OfType<DoorMoved>().Single() is { FoundSo: false, By: null });
    }

    [Fact]
    public void His_own_sides_doors_do_not_trouble_him()
    {
        var battle = Behind(90, 25, false, Rosters.Theirs(new(6, 0), 270, name: "Friend"));
        Next(battle);
        while (battle.Active!.Id != 2 && !battle.Choose(2)) Next(battle);
        battle.Commit(new DoorOrder("d"));
        Assert.True(battle.View(Side.Hostile).Field.IsOpen("d"));
        Assert.DoesNotContain(battle.View(Side.Hostile).ContactsOf(1), c => c.How == LearnedBy.Sign);
    }

    [Fact]
    public void A_way_through_a_door_thought_open_stops_at_it_when_it_is_shut()
    {
        // A screen between the door and the place he goes to.
        var site = Behind(90, 8).Site;
        site = site with { Walls = site.Walls.Append(new Wall("screen", new(2.5, 6), new(4.95, 6), 3)).ToArray() };
        var battle = new Battle(site, new[] { Rosters.Ours(new(4.3, 0.5)), Rosters.Theirs(new(8, 0), 90) }, 1);
        battle.Commit(new DoorOrder("d"));
        battle.AnswerSuggested();
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(4, 11))!.Value, Gait.Run));
        Next(battle);
        while (battle.Active!.Id != 1 && !battle.Choose(1)) Next(battle);

        // The guard goes to the door and shuts it, too far off for ours to hear and out of his sight.
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(6, 0.5))!.Value, Gait.Run));
        battle.AnswerSuggested();
        battle.Commit(new DoorOrder("d"));
        battle.AnswerSuggested();
        Assert.False(battle.Field.IsOpen("d"));
        Assert.True(battle.View(Side.Player).Field.IsOpen("d"));
        Assert.DoesNotContain(battle.View(Side.Player).EventsFrom(0).OfType<DoorMoved>(), d => !d.Open);

        Next(battle);
        var beyond = battle.Commit(new MoveOrder(battle.Field.Nearest(new(6.8, -2))!.Value, Gait.Run));
        Assert.True(beyond.Allowed, beyond.Refusal);
        battle.AnswerSuggested();
        Assert.False(battle.View(Side.Player).Field.IsOpen("d"));
        Assert.True(battle.Field.Stand(battle.Everyone[0].Hex).X < 5);
        Assert.True(battle.Everyone[0].Ap > beyond.ApAfter);
    }

    [Fact]
    public void Throwing_the_switch_drops_the_fence_and_the_alarm_and_sends_somebody_to_look()
    {
        var site = Plans.Empty(40, new Wall("fence", new(10, -39), new(10, 39), 2.8, Matter.Field)) with
        {
            Places = new[] { new Place("switch", PlaceKind.Power, new(1, 0)), new Place("panel", PlaceKind.Alarm, new(30, 1)) },
        };
        var battle = new Battle(site, new[] { Rosters.Ours(new(0, 0)), Rosters.Theirs(new(30, 0.5), 90), Rosters.Theirs(new(20, 20), 90, name: "Nearer") }, 1);
        var across = battle.Field.Nearest(new(12, 0))!.Value;
        Assert.False(battle.Plan(new MoveOrder(across, Gait.Run)).Allowed);
        Assert.True(battle.Commit(new UseOrder()).Allowed);

        Assert.True(battle.Mission.PowerCut);
        Assert.True(battle.Plan(new MoveOrder(across, Gait.Run)).Allowed || battle.Active!.Ap < 75);
        Assert.Equal("The power is already off", battle.Plan(new UseOrder()).Refusal);
        Assert.All(battle.Everyone.Where(s => s.Side == Side.Hostile), s => Assert.True(s.Alertness >= Alertness.Wary));
        Assert.True(battle.View(Side.Hostile).EventsFrom(0).OfType<PowerCut>().Single().By is null);

        Assert.Empty(battle.View(Side.Hostile).ContactsOf(1));
        var goes = Assert.Single(battle.View(Side.Hostile).ContactsOf(2));
        Assert.Equal((LearnedBy.Sign, Rung.Searching), (goes.How, goes.Rung));

        Next(battle);
        while (battle.Active!.Id != 1 && !battle.Choose(1)) Next(battle);
        Assert.Equal("There is no power", battle.Plan(new UseOrder()).Refusal);
    }

    [Fact]
    public void A_man_facing_away_does_not_make_out_somebody_who_crosses_far_behind_him()
    {
        var battle = new Battle(Plans.Empty(40), new[] { Rosters.Ours(new(0, -8)), Rosters.Theirs(new(20, 0), 90) }, 1);
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(0, 7))!.Value, Gait.Run));
        Assert.Empty(battle.View(Side.Hostile).ContactsOf(1));
    }

    [Theory]
    [InlineData(25, false)]
    [InlineData(17, true)]
    public void A_door_between_two_rooms_means_nothing_to_a_guard_a_long_way_off(double guardAt, bool notices)
    {
        var battle = Behind(90, guardAt, indoors: true);
        battle.Commit(new DoorOrder("d"));
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(2, 8))!.Value));
        Next(battle);
        battle.Commit(new TurnOrder(270));
        Assert.Equal(notices, battle.View(Side.Hostile).Field.IsOpen("d"));
        Assert.Equal(notices ? Alertness.Alert : Alertness.Relaxed, battle.Everyone[1].Alertness);
    }

    [Fact]
    public void A_station_that_stops_answering_brings_the_relief_and_the_player_is_told()
    {
        var site = Plans.Empty(40) with
        {
            Places = new[] { new Place("switch", PlaceKind.Power, new(1, 0)), new Place("road", PlaceKind.Relief, new(30, 30), Name: "The south road") },
        };
        var battle = new Battle(site, new[] { Rosters.Ours(new(0, 0)), Rosters.Theirs(new(30, 0.5), 90), Rosters.Theirs(new(30, 30), name: "Relief") with { Relief = true } }, 1);
        Assert.Contains("5 rounds, by the south road", battle.Plan(new UseOrder("switch")).Warning);
        Assert.Equal("road", battle.Mission.ReliefBy?.Id);
        battle.Commit(new UseOrder("switch"));
        var cut = battle.View(Side.Player).EventsFrom(0).OfType<PowerCut>().Single();
        Assert.Equal((6, "The south road"), (cut.ReliefRound, cut.From));
        while (battle.Round < 6)
        {
            Assert.False(battle.Everyone[2].InPlay);
            Next(battle);
        }

        Assert.True(battle.Everyone[2].InPlay);
        Assert.False(battle.Mission.AlarmRaised);
    }
}
