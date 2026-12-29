using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Minds;
using Hexcom.Rules.Sites;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

/// <summary>What one guard knows of another, and what he makes of it: nobody knows of a fall that he has not seen, found or been told of.</summary>
public class ComradesTests
{
    private readonly ITestOutputHelper _out;

    public ComradesTests(ITestOutputHelper output) => _out = output;

    private static readonly Site Station = Rosters.Station;

    [Fact]
    public void Who_sees_a_friend_fall_is_who_has_his_face_that_way_or_stands_close_by()
    {
        var battle = new Battle(Plans.Empty(60), new[]
        {
            Rosters.Ours(new(-50, -50)), Rosters.Theirs(new(0, 0), name: "Falls"), Rosters.Theirs(new(30, 0), 270, name: "Looks"),
            Rosters.Theirs(new(-30, 0), 270, name: "Turned"), Rosters.Theirs(new(0, 9), 180, name: "Near"),
        }, 1);
        var view = battle.View(Side.Hostile);
        battle.Strike(battle.Everyone[1], 999);
        Assert.Equal(new[] { true, false, true }, new[] { 2, 3, 4 }.Select(id => view.SawFall(id, 1)));
        Assert.True(view.LooksOn(2, battle.Everyone[1].Hex));
        Assert.False(view.LooksOn(3, battle.Everyone[1].Hex));
    }

    /// <summary>A quiet night in which one of them drops without a sound before it begins. Ours lie a long way off and do nothing.</summary>
    private static Rehearsal Quiet(string falls, int seed, int rounds, Point? where = null)
    {
        var roster = OutpostRoster.Build(Station, seed, force: Force.Specialists)
            .Select(e => e.Side == Side.Player ? e with { At = new Point(-51 + (e.Name[0] % 4), 42 - (e.Name[0] % 3)) } : e.Name == falls && where is { } p ? e with { At = p } : e).ToList();
        return new Rehearsal(Station, roster, new Puppet(), new HostileMind(seed), seed, roundLimit: rounds, watcher: battle =>
        {
            battle.Strike(battle.Everyone.First(s => s.Name == falls), 999);
            return _ => { };
        });
    }

    [Fact]
    public void Smoke_outside_the_core_room_has_its_guard_hold_the_door_on_that_side_with_the_core_in_sight()
    {
        var stand = Station.Places.First(p => p.Kind == PlaceKind.Objective).At;
        var (near, words) = Rehearse(true);
        _out.WriteLine(string.Join("\n", words));
        Assert.Contains(words, w => w.Contains("holds") && w.Contains("smoke near the core") && w.Contains("watching the west door"));
        Assert.InRange(near, 0, 4);
        Assert.All(words.Where(w => w.Contains("watching the")), w => Assert.Contains("west door", w));
        Assert.Contains(Rehearse(false).Item2, w => w.Contains("watching the") && !w.Contains("west door"));

        (double, List<string>) Rehearse(bool keeps)
        {
            // Ours lie a long way off: there is the smoke and nothing else.
            var roster = OutpostRoster.Build(Station, 5, force: Force.Trainees).Select(e => e.Side == Side.Player ? e with { At = new Point(-51 + (e.Name[0] % 4), 42 - (e.Name[0] % 3)) } : e).ToList();
            var play = new Rehearsal(Station, roster, new Puppet(), new HostileMind(5, MindModel.Normal with { KeepsCoreInSmoke = keeps }), 5, roundLimit: 4, watcher: battle =>
            {
                var outside = battle.Field.Site.Doors.Where(d => d.Building == battle.Field.BuildingAt(battle.Field.Nearest(stand)!.Value)?.Id).Select(d => d.A).MinBy(a => a.DistanceTo(stand));
                battle.Grow(battle.Everyone[0], battle.Field.Nearest(new Point(2 * outside.X - stand.X, 2 * outside.Z - stand.Z))!.Value, battle.Clock);
                return _ => { };
            });
            var hale = play.Battle.Everyone.First(s => s.Name == "Hale");
            return (hale.Hex.Point().DistanceTo(stand), play.Hostile.Trace.Thoughts.Where(t => t.Soldier == hale.Id).Select(t => $"R{t.Round} {t.Order} {t.Reason}").ToList());
        }
    }

    [Fact]
    public void Smoke_by_the_core_that_others_told_of_does_not_confound_a_guard_who_knows_of_no_trouble()
    {
        var level = MindModel.Normal;
        var battle = new Battle(Station, OutpostRoster.Build(Station, 5, force: Force.Trainees), 5, level.Rules(RuleBook.Default, null));
        var core = battle.Mission.CoreAt!.Value;
        battle.Grow(battle.Everyone[0], core, battle.Clock);
        battle.FieldOf(Side.Hostile).SetCloud(battle.Field.Clouds.Single());
        var hale = battle.Everyone.First(s => s.Name == "Hale");
        var mind = new HostileMind(5, level);
        Assert.NotNull(mind.Decide(battle.View(Side.Hostile), hale));
    }

    [Fact]
    public void A_patrolman_waits_for_the_one_who_fell_then_goes_back_and_finds_him()
    {
        // He has fallen some way behind, where the other cannot hear it, and lies in the open by the north fence.
        var play = Quiet("Marek", 1, 16, new Point(-20, 30));
        Soldier ilic = play.Battle.Everyone.First(s => s.Name == "Ilic"), marek = play.Battle.Everyone.First(s => s.Name == "Marek");
        var thoughts = play.Hostile.Trace.Thoughts.Where(t => t.Soldier == ilic.Id).ToList();
        _out.WriteLine(string.Join("\n", thoughts.Select(t => $"R{t.Round} {t.Order} {t.Reason}")));
        Assert.Contains(thoughts, t => t.Reason == "waiting for Marek");
        Assert.Contains(thoughts, t => t.Reason == "going back for Marek");
        Assert.True(play.Hostile.Talk.KnowsDown(ilic.Id, marek.Id), "he never found out");
    }

    [Fact]
    public void Whoever_goes_to_relieve_a_dead_man_goes_all_the_way_and_does_not_change_places_with_him()
    {
        var play = Quiet("Sorel", 1, 24);
        _out.WriteLine(play.Story());
        Assert.DoesNotContain(play.Hostile.Trace.Plans, p => p.Words.Contains("has relieved Sorel"));
        var sorel = play.Battle.Everyone.First(s => s.Name == "Sorel");
        Assert.Contains(play.Hostile.Trace.Thoughts, t => t.Reason == "going out to relieve Sorel" || t.Reason.Contains("Sorel"));
        Assert.Contains(play.Battle.Everyone, s => s.Side == Side.Hostile && s.InPlay && play.Hostile.Talk.KnowsDown(s.Id, sorel.Id));
    }

    private static (Battle Battle, HostileMind Mind, SideView View) Garrison()
    {
        var battle = new Battle(Station, OutpostRoster.Build(Station, 1, force: Force.Specialists), 1);
        var view = battle.View(Side.Hostile);
        var mind = new HostileMind(1);
        mind.Prepare(view);
        mind.Talk.Everyone(1, view.Own.Where(s => s.InPlay).Select(s => s.Id));
        return (battle, mind, view);
    }

    [Fact]
    public void What_the_officer_said_goes_until_they_know_that_he_is_down()
    {
        var (battle, mind, view) = Garrison();
        var officer = view.Own.First(s => s.Role == Role.Officer);
        var men = view.Own.Where(s => s.InPlay && s.Role == Role.Trooper).Take(2).ToList();
        mind.Talk.For(view, men[0]);
        Assert.Equal(officer.Id, mind.Talk.InCharge);
        mind.Talk.Ordered(officer.Id, new Hex(0, 0), 1, men.Select(m => m.Id));
        battle.Strike(officer, 999);
        mind.Talk.Stir();
        mind.Talk.For(view, men[0]);
        Assert.NotEqual(officer.Id, mind.Talk.InCharge);
        Assert.All(men, m => Assert.True(mind.Talk.HasOrders(m.Id, 1)));
        mind.Talk.Fell(officer.Id, officer.Hex, 1, new[] { men[0].Id });
        Assert.False(mind.Talk.HasOrders(men[0].Id, 1));
        Assert.True(mind.Talk.HasOrders(men[1].Id, 1));
    }

    [Fact]
    public void A_searcher_keeps_off_where_another_is_going_but_not_where_one_was_going_who_never_got_there()
    {
        var (_, mind, view) = Garrison();
        var men = view.Own.Where(s => s.InPlay && s.Role == Role.Trooper).Take(2).ToList();
        var last = men[0].Hex.Point().DistanceTo(men[1].Hex.Point()) < 25 ? men[0].Hex : men[1].Hex;
        mind.Talk.For(view, men[0]);
        var alone = mind.Talk.NextSpot(men[0], last, 2, 3)!.Value;
        mind.Talk.GoesTo(men[1].Id, alone, 1);
        Assert.True(mind.Talk.NextSpot(men[0], last, 2, 3)!.Value.Point().DistanceTo(alone.Point()) >= 9);
        mind.Talk.GoesTo(men[1].Id, alone, -1);
        Assert.Equal(alone, mind.Talk.NextSpot(men[0], last, 2, 3));
    }

    [Fact]
    public void With_the_power_off_their_ways_go_through_the_dead_fence()
    {
        var field = new Field(Plans.Empty(40, new Wall("fence", new(10, -30), new(10, 30), 2.8, Matter.Field)));
        var lay = new Lay(field);
        Hex a = new Point(0, 0).Hex(), b = new Point(14, 0).Hex();
        Assert.True(lay.Walk(a, b) is null or > 50);
        field.CutPower();
        Assert.InRange(lay.Walk(a, b)!.Value, 12, 18);
    }

    [Fact]
    public void With_a_mate_in_the_way_of_one_shot_he_takes_the_other()
    {
        var battle = new Battle(Plans.Empty(40), new[]
        {
            Rosters.Ours(new(9, 0), 270, initiative: 1), Rosters.Ours(new(0, 14), 0, initiative: 1, name: "Other"),
            Rosters.Theirs(new(0, 0), 135, alertness: Alertness.Combat, initiative: 90, name: "Shooter"), Rosters.Theirs(new(4.5, 0), 90, alertness: Alertness.Combat, initiative: 2, name: "Mate"),
        }, 1);
        var view = battle.View(Side.Hostile);
        var mind = new HostileMind(1);
        mind.Prepare(view);
        var home = battle.Everyone[2].Hex;
        var orders = new List<string>();
        for (var i = 0; i < 60 && battle.Round <= 3 && battle.Everyone.All(s => s.InPlay); i++)
        {
            battle.AnswerSuggested();
            var me = battle.Active!;
            var order = me.Id == 2 ? mind.Decide(view, me) : new EndTurnOrder();
            if (me.Id == 2) orders.Add($"R{battle.Round} at {me.Hex}: {order}");
            if (me.Id == 2 && order is FireOrder fire)
            {
                _out.WriteLine(string.Join("\n", orders));
                Assert.True(fire.Target == 1 || me.Hex != home, "he fires past his mate's ear");
                return;
            }

            battle.Commit(order);
        }

        _out.WriteLine(string.Join("\n", orders));
        Assert.Fail("he had a clear shot at the other one and never took it");
    }

    [Fact]
    public void Somebody_on_his_own_watches_the_place_and_does_not_walk_up_to_it()
    {
        // All who would go and look are down but one. Ours shoot at him from the west and are gone.
        foreach (var seed in new[] { 1, 2, 3 })
        {
            var roster = OutpostRoster.Build(Station, seed, force: Force.Specialists).Where(e => e.Side == Side.Player || e.Role is not (Role.Trooper or Role.Patrolman) || e.Name == "Tomas")
                .Select(e => e.Side != Side.Player ? e : e with { At = e.Name == "Lindqvist" ? new Point(-9.5, 34.6) : new Point(-51 + (e.Name[0] % 4), 42 - (e.Name[0] % 3)) }).ToList();
            var gate = roster.FindIndex(e => e.Side == Side.Hostile);
            var run = new Puppet().Do("Lindqvist", 2, new StanceOrder(Stance.Standing), new FireOrder(gate, "Snap"), new MoveOrder(new Point(-22, 32).Hex()));
            for (var r = 3; r < 9; r++) run.Do("Lindqvist", r, new MoveOrder(new Point(-50, 40).Hex(), Gait.Walk));
            var play = new Rehearsal(Station, roster, run, new HostileMind(seed), seed, roundLimit: 14);
            var alone = play.Hostile.Trace.Thoughts.Where(t => t.Name == "Tomas" && t.Reason.StartsWith("on his own", StringComparison.Ordinal)).ToList();
            _out.WriteLine($"seed {seed}: {string.Join("\n  ", play.Hostile.Trace.Thoughts.Where(t => t.Name == "Tomas").Select(t => $"R{t.Round} {t.Mood} {t.Order} {t.Reason}"))}");
            if (alone.Count == 0) continue;
            Assert.All(alone.Where(t => t.Order.Contains("to (")), t => Assert.True(alone.Count(x => x.Order.Contains("to (")) <= 2, "he keeps moving up"));
            return;
        }

        Assert.Fail("nobody was ever on his own");
    }
}
