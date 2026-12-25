using System;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Tests;

public class MissionTests
{
    private static Site Small() => Plans.Empty(30) with
    {
        Places = new[]
        {
            new Place("core", PlaceKind.Objective, new Point(4, 0)), new Place("out", PlaceKind.Exit, new Point(-6, 0), 2),
            new Place("panel", PlaceKind.Alarm, new Point(20, 1)), new Place("road", PlaceKind.Relief, new Point(25, 20)),
        },
    };

    private static Battle Raid(params RosterEntry[] more) => new(Small(), new[] { Rosters.Ours(new(0, 0)) }.Concat(more).ToList(), 1);

    private static void Go(Battle battle, double x, double z)
    {
        var to = battle.Field.Nearest(new Point(x, z))!.Value;
        if (battle.Active!.Hex != to) Assert.True(battle.Commit(new MoveOrder(to)).Allowed);
        battle.AnswerSuggested();
    }

    [Fact]
    public void Taking_the_core_out_by_an_exit_wins()
    {
        var battle = Raid();
        Assert.Equal("Too far away", battle.Plan(new UseOrder("core")).Refusal);
        Go(battle, 3, 0);
        Assert.True(battle.Commit(new UseOrder()).Allowed);
        Assert.Equal(CoreState.Carried, battle.Mission.Core);
        Assert.Equal("Not at an exit", battle.Plan(new LeaveOrder()).Refusal);
        Go(battle, -6, 0);
        battle.Commit(new LeaveOrder());
        Assert.Equal(Verdict.Won, battle.Mission.Verdict);
        Assert.Equal(Phase.Over, battle.Phase);
        Assert.IsType<MissionEnded>(battle.Log[^1]);
    }

    [Fact]
    public void Leaving_without_it_abandons_the_mission()
    {
        var battle = Raid();
        Go(battle, -6, 0);
        battle.Commit(new LeaveOrder());
        Assert.Equal(Verdict.Abandoned, battle.Mission.Verdict);
    }

    [Fact]
    public void The_core_falls_with_the_man_who_carries_it_and_can_be_picked_up()
    {
        var battle = new Battle(Small(), new[]
        {
            Rosters.Ours(new(3, 0), initiative: 40) with { Stats = new SoldierStats { Initiative = 40, HitPoints = 1 } },
            Rosters.Ours(new(3, 4), initiative: 1), Rosters.Theirs(new(4.7, 0), 270, alertness: Alertness.Combat, initiative: 20),
        }, 1);
        battle.Commit(new UseOrder());
        while (battle.Window is { } w) battle.Answer(2, w.Offers[0].Options[^1]);
        battle.Commit(new EndTurnOrder());
        Assert.Equal(2, battle.Active!.Id);
        Assert.True(battle.Commit(new FireOrder(0, "Snap")).Allowed);
        battle.AnswerSuggested();
        Assert.True(battle.Everyone[0].Down);
        Assert.Equal(CoreState.Dropped, battle.Mission.Core);
        Assert.Equal(battle.Everyone[0].Hex, battle.Mission.CoreAt);
    }

    [Fact]
    public void The_alarm_brings_a_relief_team_some_rounds_later()
    {
        var battle = Raid(Rosters.Theirs(new(20, 0), 90), Rosters.Theirs(new(25, 20)) with { Relief = true, Name = "Relief" });
        Assert.False(battle.Everyone[2].InPlay);
        battle.Commit(new EndTurnOrder());
        Assert.True(battle.Commit(new UseOrder()).Allowed);
        Assert.True(battle.Mission.AlarmRaised);
        while (battle.Round < 1 + battle.Rules.Mission.ReliefAfter)
        {
            Assert.False(battle.Everyone[2].InPlay);
            battle.Commit(new EndTurnOrder());
            battle.AnswerSuggested();
        }

        Assert.True(battle.Everyone[2].InPlay);
        Assert.Contains(battle.Log, e => e is ReliefArrived);
        Assert.DoesNotContain(battle.View(Side.Player).EventsFrom(0), e => e is ReliefArrived);
    }

    [Fact]
    public void Everybody_acts_once_a_round_in_an_order_that_changes_and_the_strip_hides_strangers()
    {
        var battle = Raid(Rosters.Ours(new(0, 3), initiative: 19), Rosters.Ours(new(0, -3), initiative: 18), Rosters.Theirs(new(25, -20), 0));
        var orders = Enumerable.Range(0, 6).Select(_ =>
        {
            var round = battle.Round;
            var order = "";
            Assert.DoesNotContain(battle.View(Side.Player).Strip, e => e.Side == Side.Hostile && battle.View(Side.Player).ContactOn(e.Soldier) is null);
            while (battle.Round == round)
            {
                order += battle.Active!.Id;
                battle.Commit(new EndTurnOrder());
                battle.AnswerSuggested();
            }

            return order;
        }).ToList();
        Assert.All(orders, o => Assert.Equal("0123", string.Concat(o.OrderBy(c => c))));
        Assert.True(orders.Distinct().Count() > 1);
    }

    [Fact]
    public void Unspent_points_are_banked_at_seventy_in_the_hundred()
    {
        var battle = Raid();
        battle.Commit(new TurnOrder(150));
        var left = battle.Active!.Ap;
        Assert.Equal((int)(left * 0.7), battle.Plan(new EndTurnOrder()).BankAfter);
    }

    [Fact]
    public void Walking_through_a_shut_door_opens_it_and_only_the_hostiles_have_keys()
    {
        var site = Plans.Empty(20, new Wall("l", new(5, -19), new(5, -0.7), 3), new Wall("r", new(5, 0.7), new(5, 19), 3)) with
        {
            Doors = new[] { new Door("d", new(5, -0.7), new(5, 0.7), Locked: true) },
        };
        var battle = new Battle(site, new[] { Rosters.Ours(new(3.8, 0)), Rosters.Theirs(new(12, 0), 90) }, 1);
        Assert.False(battle.Plan(new MoveOrder(battle.Field.Nearest(new(7, 0))!.Value)).Allowed);
        Assert.Contains("kick", battle.Plan(new DoorOrder("d")).Warning);
        battle.Commit(new EndTurnOrder());
        var walk = battle.Commit(new MoveOrder(battle.Field.Nearest(new(3, 1.6))!.Value));
        Assert.True(walk.Allowed, walk.Refusal);
        Assert.Contains(walk.Move!.Steps, s => s.Door == "d");
        Assert.True(battle.Field.IsOpen("d"));
        Assert.Contains(battle.Log, e => e is DoorMoved { DoorId: "d", Open: true, Forced: false });
    }

    [Theory]
    [InlineData("gap")]
    [InlineData("gate")]
    [InlineData("rear")]
    [InlineData("pad")]
    public void Each_way_into_the_outpost_has_a_spot_for_each_of_the_squad_where_nobody_sees_him(string way)
    {
        var battle = new Battle(Rosters.Station, Rosters.Outpost(Rosters.Station), 1, start: way);
        var spots = Rosters.Station.Places.Where(p => p.Kind == PlaceKind.Start && p.Group == way).ToList();
        var squad = battle.Everyone.Where(s => s.Side == Side.Player).ToList();
        Assert.Equal(4, squad.Count);
        for (var i = 0; i < 4; i++) Assert.True(squad[i].Hex.Point().DistanceTo(spots[i].At) < 1);

        // Everybody passes his first turn, and still no guard has an inkling.
        while (battle.Round == 1) battle.Commit(new EndTurnOrder());
        Assert.All(battle.Everyone.Where(s => s.Side == Side.Hostile), h => Assert.Empty(battle.View(Side.Hostile).ContactsOf(h.Id)));
    }
}
