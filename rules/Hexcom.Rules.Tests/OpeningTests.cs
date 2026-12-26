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
        var site = Plans.Empty(40, new Wall("l", new(5, -39), new(5, -0.7), 3), new Wall("r", new(5, 0.7), new(5, 39), 3)) with
        {
            Doors = new[] { new Door("d", new(5, -0.7), new(5, 0.7)) },
            Buildings = indoors ? new[] { new Building("b", "Hall", new Point[] { new(-5, -9), new(12, -9), new(12, 9), new(-5, 9) }, 3) } : Array.Empty<Building>(),
        };
        return new Battle(site, new[] { Rosters.Ours(new(4, 0)), Rosters.Theirs(new(guardAt, 0), guardFaces) }.Concat(more).ToList(), 1);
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
        Assert.Equal(Alertness.Wary, battle.Everyone[1].Alertness);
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
        while (battle.Active!.Id != 2) Next(battle);
        battle.Commit(new DoorOrder("d"));
        Assert.True(battle.View(Side.Hostile).Field.IsOpen("d"));
        Assert.DoesNotContain(battle.View(Side.Hostile).ContactsOf(1), c => c.How == LearnedBy.Sign);
    }

    [Fact]
    public void A_way_through_a_door_thought_open_stops_at_it_when_it_is_shut()
    {
        var battle = Behind(90, 8);
        battle.Commit(new DoorOrder("d"));
        battle.AnswerSuggested();
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(-10, 3))!.Value));
        Next(battle);
        while (battle.Active!.Id != 1) Next(battle);

        // The guard goes to the door and shuts it, too far off for ours to hear and with ours looking the other way.
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(6.2, 0))!.Value));
        battle.AnswerSuggested();
        battle.Commit(new DoorOrder("d"));
        battle.AnswerSuggested();
        Assert.False(battle.Field.IsOpen("d"));
        Assert.True(battle.View(Side.Player).Field.IsOpen("d"));
        Assert.DoesNotContain(battle.View(Side.Player).EventsFrom(0).OfType<DoorMoved>(), d => !d.Open);

        Next(battle);
        var beyond = battle.Commit(new MoveOrder(battle.Field.Nearest(new(6.8, -2))!.Value));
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
        var battle = new Battle(site, new[] { Rosters.Ours(new(0, 0)), Rosters.Theirs(new(30, 0), 90), Rosters.Theirs(new(20, 20), 90, name: "Nearer") }, 1);
        var across = battle.Field.Nearest(new(14, 0))!.Value;
        Assert.False(battle.Plan(new MoveOrder(across)).Allowed);
        Assert.True(battle.Commit(new UseOrder()).Allowed);

        Assert.True(battle.Mission.PowerCut);
        Assert.True(battle.Plan(new MoveOrder(across)).Allowed || battle.Active!.Ap < 75);
        Assert.Equal("The power is already off", battle.Plan(new UseOrder()).Refusal);
        Assert.All(battle.Everyone.Where(s => s.Side == Side.Hostile), s => Assert.True(s.Alertness >= Alertness.Wary));
        Assert.True(battle.View(Side.Hostile).EventsFrom(0).OfType<PowerCut>().Single().By is null);

        Assert.Empty(battle.View(Side.Hostile).ContactsOf(1));
        var goes = Assert.Single(battle.View(Side.Hostile).ContactsOf(2));
        Assert.Equal((LearnedBy.Sign, Rung.Searching), (goes.How, goes.Rung));

        Next(battle);
        while (battle.Active!.Id != 1) Next(battle);
        Assert.Equal("There is no power", battle.Plan(new UseOrder()).Refusal);
    }

    [Fact]
    public void A_man_facing_away_does_not_see_somebody_cross_far_behind_him()
    {
        var battle = new Battle(Plans.Empty(40), new[] { Rosters.Ours(new(0, -8)), Rosters.Theirs(new(20, 0), 90, alertness: Alertness.Combat) }, 1);
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(0, 8))!.Value));
        Assert.Empty(battle.View(Side.Hostile).ContactsOf(1));
    }

    [Fact]
    public void Turning_to_fire_at_a_man_who_has_gone_costs_only_the_turn()
    {
        var wall = new Wall("w", new Point(12, -3), new Point(12, 20), 3);
        var battle = new Battle(Plans.Empty(40, wall), new[] { Rosters.Ours(new(0, 0), 90), Rosters.Theirs(new(20, -9), 270) }, 1);
        Next(battle);
        Next(battle);
        Assert.True(battle.View(Side.Player).ContactOn(1) is { InView: true });
        battle.Commit(new TurnOrder(270));
        Next(battle);
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(20, 5))!.Value));
        Next(battle);

        Assert.Equal(0, battle.Active!.Id);
        var plan = battle.Commit(new FireOrder(1));
        Assert.True(plan.Allowed, plan.Refusal);
        Assert.Equal("He has to turn, and may find him gone", plan.Warning);
        Assert.DoesNotContain(battle.Log, e => e is ShotFired);
        Assert.InRange(battle.Active!.Ap, 80, 95);
        Assert.False(battle.Plan(new FireOrder(1)).Allowed);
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
        Assert.Equal(notices ? Alertness.Wary : Alertness.Relaxed, battle.Everyone[1].Alertness);
    }

    [Fact]
    public void A_station_that_stops_answering_brings_the_relief_and_the_player_is_told()
    {
        var site = Plans.Empty(40) with
        {
            Places = new[] { new Place("switch", PlaceKind.Power, new(1, 0)), new Place("road", PlaceKind.Relief, new(30, 30), Name: "The south road") },
        };
        var battle = new Battle(site, new[] { Rosters.Ours(new(0, 0)), Rosters.Theirs(new(30, 0), 90), Rosters.Theirs(new(30, 30), name: "Relief") with { Relief = true } }, 1);
        Assert.Contains("10 rounds, by the south road", battle.Plan(new UseOrder("switch")).Warning);
        Assert.Equal("road", battle.Mission.ReliefBy?.Id);
        battle.Commit(new UseOrder("switch"));
        var cut = battle.View(Side.Player).EventsFrom(0).OfType<PowerCut>().Single();
        Assert.Equal((11, "The south road"), (cut.ReliefRound, cut.From));
        while (battle.Round < 11)
        {
            Assert.False(battle.Everyone[2].InPlay);
            Next(battle);
        }

        Assert.True(battle.Everyone[2].InPlay);
        Assert.False(battle.Mission.AlarmRaised);
    }
}
