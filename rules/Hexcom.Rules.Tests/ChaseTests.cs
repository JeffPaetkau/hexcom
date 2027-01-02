using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Minds;
using Hexcom.Rules.Sites;
using Xunit;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

/// <summary>The way home: with the core out the relay is silent, and they know that it is gone. And what the squad can say beforehand of somebody who may shoot.</summary>
public class ChaseTests
{
    private readonly ITestOutputHelper _out;

    public ChaseTests(ITestOutputHelper output) => _out = output;

    private static readonly Site Station = Outpost.Build();

    /// <summary>The squad stands in the core room, and nobody has noticed. The one at the core and the one at the back door have been seen to.</summary>
    private static List<RosterEntry> Inside()
    {
        var stand = Station.Places.First(p => p.Kind == PlaceKind.Objective).At;
        return OutpostRoster.Build(Station, 1, force: Force.Trainees).Where(e => e.Name is not ("Hale" or "Jansa")).Select(e => e.Side != Side.Player ? e
            : e with { At = new Point(stand.X + (e.Name == "Morgan" ? 0 : -2.5), stand.Z + (e.Name switch { "Morgan" => 0.3, "Reyes" => 1.2, "Okafor" => 2.4, _ => 3.6 })) }).ToList();
    }

    private static int Id(Battle battle, string name) => battle.Everyone.First(s => s.Name == name).Id;

    private static void Lift(Battle battle)
    {
        CombatTests.Turn(battle, Id(battle, "Morgan"));
        for (var turn = 0; turn < 4 && battle.Mission.Core == CoreState.InPlace; turn++)
        {
            var lift = battle.Plan(new UseOrder("core-stand"));
            Assert.True(lift.Allowed, lift.Refusal);
            Assert.Equal(lift.WorkLeft == 0 && !battle.Mission.PowerCut, lift.Silences);
            battle.Commit(lift.Order);
            if (battle.Mission.Core == CoreState.InPlace) CombatTests.Until(battle, Id(battle, "Morgan"));
        }

        Assert.Equal(CoreState.Carried, battle.Mission.Core);
    }

    [Fact]
    public void With_the_core_out_whoever_is_at_his_post_knows_that_it_is_gone_and_not_who_has_it_or_where()
    {
        var battle = new Battle(Station, Inside(), 1);
        var before = battle.Everyone.Where(s => s.Side == Side.Hostile).SelectMany(s => battle.View(Side.Hostile).ContactsOf(s.Id)).Select(c => (c.Observer, c.Subject, c.Place)).ToList();
        Lift(battle);
        var ours = battle.View(Side.Player).EventsFrom(0).OfType<RelaySilent>().Single();
        Assert.Equal(Id(battle, "Morgan"), ours.By);
        Assert.Empty(ours.Noticed);

        var theirs = battle.View(Side.Hostile).EventsFrom(0).OfType<RelaySilent>().Single();
        Assert.Null(theirs.By);
        Assert.Contains(Id(battle, "Vasik"), theirs.Noticed);
        Assert.Contains(Id(battle, "Drum"), theirs.Noticed);
        Assert.DoesNotContain(Id(battle, "Tomas"), theirs.Noticed);
        Assert.Equal(before, battle.Everyone.Where(s => s.Side == Side.Hostile).SelectMany(s => battle.View(Side.Hostile).ContactsOf(s.Id)).Select(c => (c.Observer, c.Subject, c.Place)).ToList());
    }

    [Fact]
    public void With_the_power_off_the_relay_is_silent_already_and_nobody_notices_the_core_go()
    {
        var squad = Inside();
        var power = Station.Places.First(p => p.Kind == PlaceKind.Power).At;
        var battle = new Battle(Station, squad.Select(e => e.Name == "Reyes" ? e with { At = power } : e).Where(e => e.Name is not "Sorel").ToList(), 1);
        CombatTests.Turn(battle, Id(battle, "Reyes"));
        battle.Commit(new UseOrder(Station.Places.First(p => p.Kind == PlaceKind.Power).Id));
        Assert.True(battle.Mission.PowerCut);
        Lift(battle);
        Assert.DoesNotContain(battle.Log, e => e is RelaySilent);
    }

    [Fact]
    public void Once_it_is_said_on_the_radio_whoever_leads_sends_people_to_every_way_out_and_some_after_them()
    {
        foreach (var seed in new[] { 1, 2, 3 })
        {
            var squad = new Puppet().Do("Morgan", 1, new UseOrder("core-stand")).Do("Morgan", 2, new UseOrder("core-stand")).Do("Morgan", 3, new UseOrder("core-stand"));
            var play = new Rehearsal(Station, Inside(), squad, new HostileMind(seed), seed, roundLimit: 9);
            var thoughts = play.Hostile.Trace.Thoughts;
            Assert.Contains(play.Battle.Log, e => e is RelaySilent);
            var said = thoughts.First(t => t.Order.Contains("CoreGone", StringComparison.Ordinal));
            var ordered = thoughts.First(t => t.Reason.StartsWith("giving orders: the core is gone", StringComparison.Ordinal));
            Assert.Equal("Lt. Brandt", ordered.Name);
            Assert.True(said.At < ordered.At);
            var goes = thoughts.Where(t => t.Reason.StartsWith("the core is gone: to the way out", StringComparison.Ordinal)).ToList();
            Assert.All(goes, g => Assert.True(g.At > ordered.At));
            Assert.Contains(thoughts, t => t.Reason.StartsWith("after whoever has the core", StringComparison.Ordinal));

            // Each way out has somebody nearer to it than to any other.
            var exits = Station.Places.Where(p => p.Kind == PlaceKind.Exit).ToList();
            var kept = goes.GroupBy(g => g.Soldier).Select(g => exits.MinBy(x => x.At.DistanceTo(play.Battle.Field.Stand(g.Last().Hex).Plan))!.Id).ToHashSet();
            Assert.True(kept.Count >= 2, string.Join(", ", kept));
        }
    }

    [Fact]
    public void Who_has_spent_his_turn_before_our_eyes_has_no_shot_left_and_who_did_it_unseen_may_have()
    {
        foreach (var seen in new[] { true, false })
        {
            // He walks up and down and gets down: with a wall before him nobody can say so.
            var site = Plans.Empty(60, new Wall("w", new(10, -12), new(10, 12), 2.5));
            var battle = new Battle(seen ? Plans.Empty(60) : site, new[] { Rosters.Ours(new(0, 0), 90, Armoury.ServiceRifle), QuietTests.Guard(20, 0, 270, Alertness.Combat), Rosters.Ours(new(20, 30), 180, name: "Other") with { Stance = Stance.Crouching } }, 1);
            battle.Commit(new EndTurnOrder());
            QuietTests.Settle(battle);
            foreach (var z in new[] { 4.0, 0, 4, 0 })
                if (battle.Turn == Side.Hostile && battle.Plan(new MoveOrder(battle.Field.Nearest(new(20, z))!.Value)) is { Allowed: true } walk)
                {
                    battle.Commit(walk.Order);
                    QuietTests.Settle(battle);
                }

            Assert.True(battle.Everyone[1].Ap < 30, $"{battle.Everyone[1].Ap}");
            battle.Commit(new EndTurnOrder());
            QuietTests.Settle(battle);
            if (seen)
            {
                Assert.Equal(FiresBack.No, battle.View(Side.Player).MayFireBack(1));
                Assert.Empty(battle.Plan(new FireOrder(1, "Snap")).Back);
            }
        }
    }

    [Fact]
    public void Of_somebody_out_of_sight_it_is_said_that_he_may_be_where_he_sees_the_way_and_no_chance_is_given()
    {
        var (asked, warned, named) = (0, 0, 0);
        Action<string> Watch(Battle battle)
        {
            var done = (-1, -1);
            return _ =>
            {
                if (battle.Turn != Side.Player || battle.Window is not null || battle.Active is not { Side: Side.Player } me || done == (battle.Round, me.Id)) return;
                done = (battle.Round, me.Id);
                var view = battle.View(Side.Player);
                foreach (var to in view.Reach(me, Gait.Walk).All.Where((_, i) => i % 41 == 7).Take(4))
                {
                    var back = battle.Plan(new MoveOrder(to.Hex)).Back;
                    asked++;
                    if (back.Any(b => b.Near is not null)) warned++;
                    Assert.Equal(back.Count, back.Select(b => b.Enemy).Distinct().Count());
                    foreach (var b in back)
                    {
                        Assert.NotEqual(FiresBack.No, b.May);
                        Assert.NotEqual(FiresBack.No, view.MayFireBack(b.Enemy));
                        if (b.Near is null) Assert.True(b.Chance > 0);
                        else
                        {
                            named++;
                            Assert.True(b is { Chance: 0, DownChance: 0, May: FiresBack.Perhaps, InView: false });
                            Assert.True(view.ContactOn(b.Enemy) is { InView: false, RoundsOld: <= 2 } c && c.Place == b.Near);
                        }
                    }
                }
            };
        }

        MindsPlay.Raid(3, "gap", watcher: Watch);
        _out.WriteLine($"{asked} ways, {warned} with somebody who may be about, {named} named");
        Assert.InRange(warned, 1, asked / 2);
    }

    [Fact]
    public void The_nearest_way_out_is_told_by_the_way_there()
    {
        var battle = new Battle(Station, Inside(), 1);
        var (exit, metres) = battle.View(Side.Player).NearestExit(Id(battle, "Morgan"))!.Value;
        var straight = exit.At.DistanceTo(battle.Field.Stand(battle.Everyone[Id(battle, "Morgan")].Hex).Plan);
        Assert.InRange(metres, straight - exit.Radius - 2, straight * 2);
        Assert.Null(battle.View(Side.Hostile).NearestExit(Id(battle, "Morgan")));
    }
}
