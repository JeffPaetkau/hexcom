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
                        Assert.Equal(b.IfHeNotices, view.MayFireBack(b.Enemy) == FiresBack.No);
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

        // All of them, and the nearest is the first. Of a way where nobody of theirs has been seen nothing is said.
        var ways = battle.View(Side.Player).WaysOut(Id(battle, "Morgan"));
        Assert.Equal(Station.Places.Count(p => p.Kind == PlaceKind.Exit), ways.Count);
        Assert.Equal((exit, metres), (ways[0].Exit, ways[0].Metres));
        Assert.Equal(ways.OrderBy(w => w.Metres), ways);
        Assert.All(ways, w => Assert.True(w is { Manned: false, OrderedClosed: null }));
        Assert.Empty(battle.View(Side.Hostile).WaysOut(Id(battle, "Morgan")));
    }

    [Fact]
    public void A_way_out_by_which_somebody_of_theirs_is_seen_is_marked_as_manned()
    {
        var exit = Station.Places.First(p => p.Kind == PlaceKind.Exit);
        var squad = OutpostRoster.Build(Station, 1, force: Force.Trainees);
        var beside = new Point(exit.At.X * 0.93, exit.At.Z * 0.93);
        var battle = new Battle(Station, squad.Where(e => e.Name is "Morgan" or "Vasik").Select(e => e.Name == "Morgan" ? e with { At = exit.At } : e with { At = beside }).ToList(), 1);
        var ways = battle.View(Side.Player).WaysOut(0);
        Assert.True(ways[0].Exit.Id == exit.Id && ways[0].Manned, string.Join(", ", ways));
        Assert.All(ways.Skip(1), w => Assert.False(w.Manned));
    }

    [Fact]
    public void The_squad_hears_on_the_radio_what_is_ordered_once_the_core_is_out_and_never_where_anybody_is()
    {
        var closed = 0;
        foreach (var seed in new[] { 1, 2, 3 })
        {
            var squad = new Puppet().Do("Morgan", 1, new UseOrder("core-stand")).Do("Morgan", 2, new UseOrder("core-stand")).Do("Morgan", 3, new UseOrder("core-stand"));
            var play = new Rehearsal(Station, Inside(), squad, new HostileMind(seed), seed, roundLimit: 9);
            var heard = play.Battle.View(Side.Player).EventsFrom(0).OfType<OrdersHeard>().ToList();
            Assert.NotEmpty(heard);
            Assert.DoesNotContain(play.Battle.View(Side.Hostile).EventsFrom(0), e => e is OrdersHeard);
            Assert.Equal(heard.Count, heard.Select(h => h.Round).Distinct().Count());
            var silent = play.Battle.Log.OfType<RelaySilent>().First().At;
            Assert.All(heard, h => Assert.True(h.At > silent));
            foreach (var order in heard.SelectMany(h => h.Orders))
            {
                Assert.Equal(order.What == Said.Close, order.ExitId is not null && order.Where is null);
                if (order.What == Said.Close) Assert.True(order.People > 0);
                else Assert.False(string.IsNullOrEmpty(order.Where));
            }

            // Ways to be closed come first, and what was said is what the ways out show from then on, with the round.
            Assert.All(heard, h => Assert.Equal(h.Orders.OrderBy(o => o.What), h.Orders));
            var last = heard.SelectMany(h => h.Orders.Where(o => o.What == Said.Close).Select(o => (o.ExitId, h.Round))).GroupBy(x => x.ExitId!).ToDictionary(g => g.Key, g => g.Max(x => x.Round));
            closed += last.Count;
            if (play.Battle.Everyone[0].InPlay) Assert.All(play.Battle.View(Side.Player).WaysOut(0), w => Assert.Equal(last.TryGetValue(w.Exit.Id, out var round) ? round : null, w.OrderedClosed));
        }

        Assert.True(closed >= 3, $"{closed}");
    }

    [Fact]
    public void What_they_order_before_the_alarm_and_the_core_is_not_heard_and_with_nobody_left_to_lead_there_is_silence()
    {
        foreach (var seed in new[] { 1, 2, 3, 4 })
        {
            var battle = MindsPlay.Raid(seed, "gap").Battle;
            var from = battle.Log.Where(e => e is RelaySilent or AlarmRaised or CoreTaken).Select(e => (int?)e.At).FirstOrDefault() ?? int.MaxValue;
            Assert.DoesNotContain(battle.Log, e => e is OrdersHeard && e.At < from);
            var orders = battle.Log.OfType<WordPassed>().Where(w => w.Topic == Topic.Orders).Select(w => w.At).ToList();
            Assert.All(battle.Log.OfType<OrdersHeard>(), h => Assert.Contains(orders, at => at <= h.At));
        }
    }

    [Fact]
    public void With_the_lights_out_everybody_is_suspicious_and_somebody_goes_to_look_to_the_core_and_calls_it_in_if_it_is_gone()
    {
        var found = 0;
        foreach (var seed in new[] { 1, 2, 3 })
        {
            var power = Station.Places.First(p => p.Kind == PlaceKind.Power);
            var squad = new Puppet().Do("Reyes", 1, new UseOrder(power.Id)).Do("Morgan", 1, new UseOrder("core-stand")).Do("Morgan", 2, new UseOrder("core-stand")).Do("Morgan", 3, new UseOrder("core-stand"));
            var play = new Rehearsal(Station, Inside().Select(e => e.Name == "Reyes" ? e with { At = power.At } : e).ToList(), squad, new HostileMind(seed), seed, roundLimit: 9);
            var cut = play.Battle.Log.OfType<PowerCut>().First();
            Assert.Equal(play.Battle.Log.OfType<PowerCut>().First().ReliefRound, 1 + play.Battle.Rules.Mission.ReliefAfterPower);
            var guards = play.Battle.Everyone.Where(s => s.Side == Side.Hostile && !s.Waiting).Select(s => s.Id).ToList();
            Assert.Contains(play.Battle.Log.OfType<AlertnessChanged>(), a => a.At == cut.At && a.After == Alertness.Alert);
            if (play.Hostile.Trace.Thoughts.Any(t => t.Reason.Contains("the stand is empty", StringComparison.Ordinal))) found++;
        }

        Assert.True(found > 0);

        // With nobody about it is the one who should be with it, or whoever is nearest if he is down.
        foreach (var without in new[] { "", "Ilic" })
        {
            var power = Station.Places.First(p => p.Kind == PlaceKind.Power);
            var play = new Rehearsal(Station, OutpostRoster.Build(Station, 1, force: Force.Trainees).Where(e => e.Name != without && (e.Side != Side.Player || e.Name == "Reyes")).Select(e => e.Name == "Reyes" ? e with { At = power.At } : e).ToList(),
                new Puppet().Do("Reyes", 1, new UseOrder(power.Id)), new HostileMind(1), 1, roundLimit: 5);
            var looks = play.Hostile.Trace.Thoughts.Where(t => t.Reason.Contains("looking to the core", StringComparison.Ordinal)).ToList();
            Assert.True(looks.Count > 0, string.Join("\n", play.Hostile.Trace.Thoughts.Where(t => t.Name != "Drum").Take(30)));
        }
    }

    [Fact]
    public void With_lamps_in_the_dark_a_guard_sees_one_who_crouches_before_him_as_if_he_stood()
    {
        foreach (var lamps in new[] { 15.0, 0 })
        {
            // One is at the switch behind the guard's back, the other crouches 13 m before him: too far for one who crouches, near enough for one who stands.
            var site = Plans.Empty(60) with { Places = new[] { new Place("power", PlaceKind.Power, new(-20, 20)) } };
            var book = new RuleBook();
            var battle = QuietTests.On(site, book with { Noticing = book.Noticing with { LampMetres = lamps } },
                Rosters.Ours(new(-20, 20), 90, name: "Reyes"), QuietTests.Guard(0, 0, 90), Rosters.Ours(new(13, 0), 270, name: "Other") with { Stance = Stance.Crouching });
            CombatTests.Turn(battle, 0);
            Assert.NotEqual(Alertness.Combat, battle.Everyone[1].Alertness);
            Assert.True(battle.Commit(new UseOrder("power")).Allowed);
            while (battle.Turn == Side.Player)
            {
                battle.Commit(new EndTurnOrder());
                QuietTests.Settle(battle);
            }

            Assert.Equal(lamps > 0, battle.Everyone[1].Alertness == Alertness.Combat);
        }
    }
}
