using System;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Tests;

public class MissionTests
{
    [Fact]
    public void One_can_leave_from_near_the_way_out_and_from_all_the_ground_beyond_it_and_is_told_why_not_elsewhere()
    {
        var site = Plans.Empty(40) with { Places = new[] { new Place("out", PlaceKind.Exit, new Point(20, 0), 8, 90, Name: "East") } };
        OrderPlan Leaving(double x, double z, int points = 100)
        {
            var battle = new Battle(site, new[] { Rosters.Ours(new(x, z), initiative: 40), Rosters.Theirs(new(-30, 30), 270) }, 1);
            battle.Everyone[0].Ap = points;
            var plan = battle.Plan(new LeaveOrder());
            Assert.Equal(plan.Refusal is null || points < 5, battle.View(Side.Player).ExitAt(battle.Everyone[0].Hex)?.Id == "out");
            Assert.True(plan.Cost > 0);
            return plan;
        }

        foreach (var (x, z) in new[] { (20.0, 0.0), (13, 0), (20, 7), (30, 0), (38, 0), (38, 20), (38, -24) }) Assert.Null(Leaving(x, z).Refusal);
        Assert.Matches("^[67] m short of the way out$", Leaving(6, 0).Refusal);
        Assert.Contains("m short of the way out", Leaving(20, 20).Refusal);
        var cost = Leaving(20, 0).Cost;
        Assert.Equal($"{cost} points needed, {cost - 2} left", Leaving(20, 0, cost - 2).Refusal);
        Assert.Equal(2, Leaving(20, 0, cost - 2).Short);
    }

    [Fact]
    public void The_core_slows_whoever_carries_it_and_nobody_else()
    {
        foreach (var heavy in new[] { 1.0, 1.5 })
        {
            var battle = new Battle(Small(), new[] { Rosters.Ours(new(3, 0), initiative: 40), Rosters.Theirs(new(25, 25), 90) }, 1, RuleBook.Default with { Moving = new MovePrices { Carrying = heavy } });
            var to = battle.Field.Nearest(new(3, 9))!.Value;
            var before = battle.Plan(new MoveOrder(to)).Cost;
            Assert.True(battle.Commit(new UseOrder("core")).Allowed);
            Assert.InRange(battle.Plan(new MoveOrder(to)).Cost - before * heavy, -0.51, 0.51);
        }
    }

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
        if (battle.Active!.Hex != to) Assert.True(battle.Commit(new MoveOrder(to, Gait.Run)).Allowed);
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
        Assert.EndsWith("m short of the way out", battle.Plan(new LeaveOrder()).Refusal);
        battle.Commit(new EndTurnOrder());
        Go(battle, -6, 0);
        battle.Commit(new LeaveOrder());
        Assert.Equal(Verdict.Won, battle.Mission.Verdict);
        Assert.Equal(Phase.Over, battle.Phase);
        Assert.IsType<MissionEnded>(battle.Log[^1]);
    }

    [Fact]
    public void Freeing_the_core_is_work_that_can_be_shared_and_left_and_is_heard_a_little()
    {
        var battle = new Battle(Small(), new[]
        {
            Rosters.Ours(new(3, 0), 90, initiative: 40), Rosters.Ours(new(5, 0), 270, initiative: 30, name: "Mate"),
            Rosters.Theirs(new(8, 3), 90, initiative: 2), Rosters.Theirs(new(20, 3), 90, initiative: 1, name: "Far"),
        }, 1, RuleBook.Default with { Prices = new PriceList { TakeCore = 150 } });
        battle.Commit(new TurnOrder(100));
        var had = battle.Active!.Ap;
        var plan = battle.Commit(new UseOrder("core"));
        Assert.True(plan.Allowed, plan.Refusal);
        Assert.Equal((had, 150 - had, 0), (plan.Cost, plan.WorkLeft, battle.Active!.Ap));
        Assert.StartsWith($"{150 - had} of 150 points of work left", plan.Warning);
        Assert.Equal((CoreState.InPlace, 150 - had, 150), (battle.Mission.Core, battle.Mission.WorkLeft, battle.Mission.WorkInAll));
        Assert.Equal("Not enough points", battle.Plan(new UseOrder("core")).Refusal);
        Assert.Contains(battle.View(Side.Hostile).EventsFrom(0), e => e is NoiseHeard { Noise: NoiseKind.Work, Listener: 2 });
        Assert.Empty(battle.View(Side.Hostile).ContactsOf(3));

        // His mate goes on where he left off, and has points over.
        battle.Commit(new EndTurnOrder());
        battle.AnswerSuggested();
        Assert.Equal(1, battle.Active!.Id);
        plan = battle.Commit(new UseOrder("core"));
        Assert.Equal((150 - had, 0), (plan.Cost, plan.WorkLeft));
        Assert.Equal((CoreState.Carried, 1), (battle.Mission.Core, battle.Mission.Carrier));
        Assert.Equal(had - 50, battle.Active!.Ap);
    }

    [Fact]
    public void So_much_of_the_work_can_be_done_in_a_round_however_many_hands_there_are()
    {
        var battle = new Battle(Small(), new[] { Rosters.Ours(new(3, 0), initiative: 40), Rosters.Ours(new(5, 0), initiative: 30, name: "Mate"), Rosters.Theirs(new(25, 25), 90, initiative: 1) }, 1,
            RuleBook.Default with { Prices = new PriceList { TakeCore = 95, CoreARound = 50 } });
        var first = battle.Commit(new UseOrder("core"));
        Assert.Equal((50, 45), (first.Cost, first.WorkLeft));
        Assert.Equal("45 of 95 points of work left after this, no more than 50 in a round. What is done stays done", first.Warning);
        Assert.Equal((45, 0), (battle.Mission.WorkLeft, battle.Mission.WorkNow));
        battle.Commit(new EndTurnOrder());
        Assert.Equal(1, battle.Active!.Id);
        Assert.Equal("The next lock lets go next round: 45 of 95 left", battle.Plan(new UseOrder("core")).Refusal);
        while (battle.Round == 1) battle.Commit(new EndTurnOrder());
        while (battle.Active!.Side != Side.Player) battle.Commit(new EndTurnOrder());
        Assert.Equal((45, 0), (battle.Commit(new UseOrder("core")).Cost, battle.Mission.WorkLeft));
        Assert.Equal(CoreState.Carried, battle.Mission.Core);
    }

    /// <summary>One of ours at the core, a mate near it, and a guard at the panel who goes first and raises the alarm.</summary>
    private static Battle Alarmed(RuleBook? rules = null)
    {
        var battle = new Battle(Small(), new[] { Rosters.Ours(new(3, 0), initiative: 40), Rosters.Ours(new(5, 0), initiative: 30, name: "Mate"), Rosters.Theirs(new(20, 0), 90, initiative: 90) }, 1, rules ?? RuleBook.Default with { Mission = new MissionRules { StandLocks = true } });
        while (battle.Active!.Id != 2) Next(battle);
        Assert.True(battle.Commit(new UseOrder()).Allowed);
        Assert.True(battle.Mission.AlarmRaised);
        while (battle.Active!.Id != 0) Next(battle);
        return battle;
    }

    [Fact]
    public void After_the_alarm_the_stand_is_locked_and_the_core_is_his_as_his_next_turn_begins()
    {
        var battle = Alarmed();
        Assert.True(battle.Mission.StandLocked);
        var plan = battle.Commit(new UseOrder("core"));
        Assert.Equal((true, 100, 0, "Alarm: the stand is locked. Free at his next turn"), (plan.FreeNextTurn, plan.Cost, battle.Active!.Ap, plan.Warning));
        Assert.Equal((CoreState.InPlace, 0), (battle.Mission.Core, battle.Mission.Unlocking));
        while (battle.Active!.Id != 1) Next(battle);
        Assert.Equal("Ours is at it", battle.Plan(new UseOrder("core")).Refusal);
        while (battle.Active!.Id != 0) Next(battle);
        Assert.Equal((CoreState.Carried, 0, 100), (battle.Mission.Core, battle.Mission.Carrier, battle.Active!.Ap));
        Assert.False(battle.Mission.StandLocked);
    }

    [Fact]
    public void Whoever_goes_down_at_the_locked_stand_leaves_it_for_the_next()
    {
        var battle = Alarmed();
        battle.Commit(new UseOrder("core"));
        battle.Everyone[0].HitPoints = 0;
        while (battle.Active!.Id != 1) Next(battle);
        Assert.Null(battle.Mission.Unlocking);
        Assert.True(battle.Plan(new UseOrder("core")).Allowed);
    }

    [Fact]
    public void Without_that_rule_the_core_is_taken_at_once_whatever_the_alarm()
    {
        var off = Alarmed(RuleBook.Default);
        Assert.Equal((false, 20), (off.Plan(new UseOrder("core")).FreeNextTurn, off.Commit(new UseOrder("core")).Cost));
        Assert.Equal(CoreState.Carried, off.Mission.Core);
    }

    private static void Next(Battle battle)
    {
        battle.Commit(new EndTurnOrder());
        battle.AnswerSuggested();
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

        // The squad has him in view and might have stopped him: it goes when he is through with it.
        Assert.False(battle.Mission.AlarmRaised);
        battle.Commit(new EndTurnOrder());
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
    public void Everybody_acts_once_a_round_in_an_order_that_changes_and_the_strip_names_no_stranger()
    {
        var battle = Raid(Rosters.Ours(new(0, 3), initiative: 19), Rosters.Ours(new(0, -3), initiative: 18), Rosters.Theirs(new(25, -20), 0));
        var orders = Enumerable.Range(0, 6).Select(_ =>
        {
            var round = battle.Round;
            var order = "";
            Assert.All(battle.View(Side.Player).Strip.Where(e => e.Side == Side.Hostile), e => Assert.True(battle.View(Side.Player).ContactOn(e.Soldier) is not null || e is { Name: null, Role: null }));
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

    // ---- news ----

    private static CallOrder News(Topic topic) => new(Channel.Radio, Topic: topic);

    [Fact]
    public void Only_a_guard_who_has_seen_the_empty_stand_or_been_told_can_say_the_core_is_gone()
    {
        // One guard with his back to the stand, two more behind a wall; ours takes it unseen.
        var site = Small() with { Walls = new[] { new Wall("w", new Point(17, -30), new Point(17, 30), 3) } };
        var battle = new Battle(site, new[]
        {
            Rosters.Ours(new(3, 0)) with { Stance = Stance.Crouching }, Rosters.Theirs(new(14, 0), 90, initiative: 10, name: "Keeper"),
            Rosters.Theirs(new(25, 0), 90, initiative: 5, name: "Second"), Rosters.Theirs(new(25, 8), 90, name: "Third"),
        }, 1);
        Assert.True(battle.Commit(new UseOrder()).Allowed);
        battle.Commit(new EndTurnOrder());

        Assert.Equal(1, battle.Active!.Id);
        Assert.Equal("Nothing to tell them", battle.Plan(News(Topic.CoreGone)).Refusal);
        battle.Commit(new TurnOrder(270));
        battle.AnswerSuggested();
        var before = battle.Everyone[1].Ap;
        var contacts = battle.View(Side.Hostile).ContactsOf(2).Count;
        var call = battle.Commit(News(Topic.CoreGone));
        Assert.True(call.Allowed, call.Refusal);
        Assert.Equal(before - 8, battle.Everyone[1].Ap);
        battle.AnswerSuggested();
        battle.Commit(new EndTurnOrder());

        var word = Assert.Single(battle.View(Side.Hostile).EventsFrom(0).OfType<WordPassed>(), w => w.Topic == Topic.CoreGone);
        Assert.Equal((-1, battle.Everyone[1].Hex), (word.About, word.Place));
        Assert.Equal(new[] { 2, 3 }, word.Reached);
        Assert.Equal(contacts, battle.View(Side.Hostile).ContactsOf(2).Count);
        Assert.DoesNotContain(battle.View(Side.Player).EventsFrom(0), e => e is WordPassed);

        // He has not seen it, but he has been told.
        while (battle.Active!.Id != 2)
        {
            battle.AnswerSuggested();
            battle.Commit(new EndTurnOrder());
        }

        Assert.True(battle.Plan(News(Topic.CoreGone)).Allowed);
    }

    [Fact]
    public void Shooting_and_a_man_down_are_told_by_those_who_heard_or_saw_and_the_shooting_grows_old()
    {
        var battle = new Battle(Plans.Empty(60, new Wall("w", new Point(30, -50), new Point(30, 50), 3)), new[]
        {
            Rosters.Ours(new(0, 0), weapon: Armoury.AutoRifle), Rosters.Theirs(new(1.7, 0), 90, initiative: 3) with { Stats = new SoldierStats { Initiative = 3, HitPoints = 5 } },
            Rosters.Theirs(new(8, 3), 90, initiative: 10, name: "Near"), Rosters.Theirs(new(50, 0), 90, initiative: 5, name: "Far"),
        }, 1);
        battle.Commit(new TurnOrder(92));
        Assert.True(battle.Commit(new FireOrder(1)).Allowed);
        Hold(battle);
        Assert.True(battle.Everyone[1].Down);
        Assert.Equal("Nothing to tell them", battle.Plan(News(Topic.Shooting)).Refusal); // the squad has no such call

        Until(battle, 2);
        Assert.True(battle.Plan(News(Topic.ManDown)).Allowed);
        Assert.True(battle.Plan(News(Topic.Shooting)).Allowed);
        Assert.False(battle.Plan(News(Topic.CoreGone)).Allowed);

        Until(battle, 3);
        Assert.False(battle.Plan(News(Topic.ManDown)).Allowed);
        Assert.True(battle.Plan(News(Topic.Shooting)).Allowed);

        while (battle.Round < 4 || battle.Active!.Id != 3) Until(battle, 3);
        Assert.False(battle.Plan(News(Topic.Shooting)).Allowed);
    }

    [Fact]
    public void Orders_go_to_whoever_can_hear_them_and_need_somebody_who_can()
    {
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(-50, 0), 270), Rosters.Theirs(new(0, 0), 90, initiative: 10), Rosters.Theirs(new(40, 0), 90, name: "Far") }, 1);
        Until(battle, 1);
        Assert.Equal("Nobody would hear", battle.Plan(new CallOrder(Channel.Shout, Topic: Topic.Orders)).Refusal);
        var there = Hex.At(20, 10);
        Assert.True(battle.Commit(new CallOrder(Channel.Radio, Topic: Topic.Orders, Place: there)).Allowed);
        var word = Assert.Single(battle.Log.OfType<WordPassed>());
        Assert.Equal((Topic.Orders, there), (word.Topic, word.Place));
        Assert.Equal(new[] { 2 }, word.Reached);
        Assert.Empty(battle.View(Side.Hostile).ContactsOf(2));
    }

    private static void Hold(Battle battle)
    {
        while (battle.Window is { } window) battle.Answer(window.Open.First().Reactor, window.Open.First().Options.First(o => o.Action == ReactionAction.Hold));
    }

    /// <summary>Everybody passes until it is somebody's turn; if it is his already, his next.</summary>
    private static void Until(Battle battle, int soldier)
    {
        do
        {
            battle.Commit(new EndTurnOrder());
            Hold(battle);
            Assert.True(battle.Round < 20);
        }
        while (battle.Active!.Id != soldier);
    }
}
