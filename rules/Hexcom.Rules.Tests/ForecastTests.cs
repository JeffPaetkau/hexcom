using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

/// <summary>What the player is told before he gives an order, beyond its price and who would notice.</summary>
public sealed class ForecastTests
{
    private readonly ITestOutputHelper _out;

    public ForecastTests(ITestOutputHelper @out) => _out = @out;

    /// <summary>One of ours with one of theirs in plain view, at the start of our turn.</summary>
    private static Battle Seen(double metres, Alertness theirs, params Wall[] walls)
    {
        var battle = Rosters.Duel(metres, theirs, walls: walls);
        CombatTests.Until(battle, 0);
        return battle;
    }

    private static Hex At(Battle battle, double x, double z) => battle.Field.Nearest(new(x, z))!.Value;

    [Fact]
    public void A_move_tells_the_shot_he_would_have_from_its_end_with_the_points_he_would_have_left()
    {
        var battle = Seen(25, Alertness.Relaxed);
        var plan = battle.Plan(new MoveOrder(At(battle, 0, 4), Gait.Walk));
        Assert.True(plan.Allowed, plan.Refusal);
        var shot = Assert.Single(plan.Move!.Shots);
        Assert.Equal((1, true, Stopper.None, 0, (string?)null), (shot.Enemy, shot.Affordable, shot.StoppedBy, shot.RoundsOld, shot.Refusal));
        Assert.True(shot.TurnCost > 0);

        // Once there it is as was said.
        Assert.True(battle.Commit(plan.Order).Allowed);
        battle.AnswerSuggested();
        Assert.True(battle.Active is { Id: 0 });
        var there = battle.Plan(new FireOrder(1, shot.Mode.Name));
        Assert.True(there.Allowed, there.Refusal);
        Assert.Equal(shot.Chance, there.Shot!.Chance, 6);
    }

    [Fact]
    public void A_move_too_long_to_shoot_after_says_so_and_one_out_of_sight_offers_no_shot()
    {
        var battle = Seen(25, Alertness.Relaxed, new Wall("w", new(5, -20), new(5, -4), 3));
        var longest = battle.View(Side.Player).Reach(battle.Active!).All.Where(r => Math.Abs(battle.Field.Stand(r.Hex).Plan.X) < 2 && battle.Field.Stand(r.Hex).Plan.Z > 0).MaxBy(r => r.Cost).Hex;
        var far = battle.Plan(new MoveOrder(longest, Gait.Walk));
        Assert.False(Assert.Single(far.Move!.Shots).Affordable);
        Assert.Empty(battle.Plan(new MoveOrder(At(battle, 3, -12), Gait.Walk)).Move!.Shots);
    }

    [Theory]
    [InlineData(Matter.Field, Stopper.EnergyFence)]
    [InlineData(Matter.Glass, Stopper.Glass)]
    public void What_can_be_seen_through_and_not_shot_through_is_named(Matter matter, Stopper stopper)
    {
        var battle = Seen(20, Alertness.Alert, new Wall("w", new(10, -20), new(10, 20), 3, matter));
        var shot = battle.Plan(new MoveOrder(At(battle, 0, 2), Gait.Walk)).Move!.Shots.Single();
        Assert.Equal(stopper, shot.StoppedBy);
        var line = battle.View(Side.Player).Report(At(battle, 0, 2), Stance.Standing).Lines.Single();
        Assert.Equal(stopper, line.StoppedBy);
        if (stopper != Stopper.EnergyFence) return;
        Assert.Equal((0.0, 0.0), (shot.Chance, line.HitChance));
        Assert.Equal("The energy fence stops it", battle.Plan(new FireOrder(1)).Refusal);
    }

    [Fact]
    public void Every_order_names_whoever_has_him_in_his_sights()
    {
        var unaware = Rosters.Duel(20, Alertness.Relaxed, theyFace: 90);
        CombatTests.Until(unaware, 0);
        foreach (var quiet in new Order[] { new EndTurnOrder(), new StanceOrder(Stance.Crouching), new TurnOrder(0) }) Assert.Empty(unaware.Plan(quiet).Threats);

        // This one has shot at him, and there is nothing left to guess.
        var battle = Seen(20, Alertness.Alert, new Wall("w", new(10, -30), new(10, -3), 3), new Wall("low", new(2, -3), new(2, 3), 1));
        battle.Commit(new EndTurnOrder());
        for (var i = 0; i < 400 && !battle.Log.OfType<ShotFired>().Any(s => s.Shooter == 1); i++)
        {
            if (battle.Phase == Phase.Reaction) battle.AnswerSuggested();
            else if (battle.Active!.Id == 1 && battle.Plan(new FireOrder(0, "Snap")).Allowed) battle.Commit(new FireOrder(0, "Snap"));
            else battle.Commit(new EndTurnOrder());
        }

        CombatTests.Until(battle, 0);
        var here = Assert.Single(battle.Plan(new StanceOrder(Stance.Crouching)).Threats);
        Assert.Equal(1, here.Enemy);
        Assert.True(here.Chance > 0 && here.OnTheWay > here.Chance, $"{here}");
        foreach (var order in new Order[] { new EndTurnOrder(), new TurnOrder(0), new ThrowOrder(At(battle, 12, 5)), new FireOrder(1) })
        {
            var plan = battle.Plan(order);
            Assert.True(plan.Allowed, $"{order}: {plan.Refusal}");
            Assert.Equal(1, Assert.Single(plan.Threats).Enemy);
        }

        // Behind the wall he is out of it, though not on the way there.
        var away = Assert.Single(battle.Plan(new MoveOrder(At(battle, 5, -12), Gait.Walk)).Threats);
        Assert.Equal(0, away.Chance);
        Assert.True(away.OnTheWay > 0);
    }

    [Fact]
    public void A_grenade_at_somebody_out_of_view_reckons_with_his_having_gone()
    {
        // The wall hides him from everywhere but where our man starts.
        var battle = Seen(14, Alertness.Relaxed, new Wall("w", new(8, 1.5), new(8, 30), 3));
        var at = new ThrowOrder(At(battle, 14, 0));
        var seen = battle.Plan(at).Blast!.Victims.Single(v => v.Soldier == 1);
        Assert.Equal((1.0, 0), (seen.StillThere, seen.RoundsOld));

        battle.Commit(new MoveOrder(At(battle, 3, 10), Gait.Walk));
        BlastVictim? last = null;
        for (var round = 0; round < 3; round++)
        {
            battle.AnswerSuggested();
            var contact = battle.View(Side.Player).ContactOn(1);
            if (contact is not { InView: false, Rung: >= Rung.Searching }) break;
            var plan = battle.Plan(at);
            if (plan.Blast?.Victims.SingleOrDefault(v => v.Soldier == 1) is { } now)
            {
                _out.WriteLine($"{now}");
                Assert.Equal((contact.RoundsOld, 0), (now.RoundsOld, now.Least));
                Assert.True(now.StillThere < (last?.StillThere ?? 1) && now.Chance <= now.StillThere);
                last = now;
            }

            battle.Commit(new EndTurnOrder());
            CombatTests.Until(battle, 0);
        }

        Assert.True(last is { RoundsOld: >= 1 });
    }

    [Fact]
    public void A_shot_promised_from_the_end_of_a_move_is_there_when_he_arrives()
    {
        int kept = 0, broken = 0, rightlyNot = 0, tooModest = 0;
        var seeds = (Environment.GetEnvironmentVariable("HEXCOM_STRESS") ?? "6-8").Split('-').Select(int.Parse).ToArray();
        for (var seed = seeds[0]; seed <= seeds[1]; seed++)
        {
            var battle = new Battle(Rosters.Station, Rosters.Outpost(Rosters.Station), seed);
            var dice = new Random(seed);
            var mind = new Wanderer(seed);
            for (var i = 0; i < 260 && battle.Phase != Phase.Over; i++)
            {
                if (battle.Phase == Phase.Reaction) { battle.AnswerSuggested(); continue; }
                var me = battle.Active!;
                var view = battle.View(me.Side);
                var ways = view.Reach(me).All.Select(r => r.Hex).Where(h => h != me.Hex).ToList();
                if (ways.Count == 0 || !view.Contacts.Any(c => c.Rung >= Rung.Searching))
                {
                    if (!battle.Commit(mind.Decide(view, me)).Allowed) battle.Commit(new EndTurnOrder());
                    continue;
                }

                var plan = battle.Plan(new MoveOrder(ways[dice.Next(ways.Count)], (Gait)dice.Next(2)));
                if (!plan.Allowed) { battle.Commit(new EndTurnOrder()); continue; }
                var stood = battle.Everyone.Select(s => (s.Hex, s.Stance)).ToList();
                var mark = battle.Log.Count;
                battle.Commit(plan.Order);

                // Only where nothing else happened on the way.
                var quiet = battle.Phase == Phase.Order && battle.Active == me && me.Hex == plan.Move!.Steps[^1].Hex && battle.Everyone.All(s => s == me || (s.Hex, s.Stance) == stood[s.Id])
                            && !battle.Log.Skip(mark).Any(e => e is Reacted or DoorMoved or GlassBroken or SmokeThinned);
                if (quiet)
                    foreach (var shot in plan.Move!.Shots.Where(s => s.InView && s.Affordable))
                    {
                        var there = battle.Plan(new FireOrder(shot.Enemy, shot.Mode.Name));
                        if (shot.Refusal is null && there.Allowed) kept++;
                        else if (shot.Refusal is null) { broken++; _out.WriteLine($"{seed}: {me.Name} {shot}: {there.Refusal}"); }

                        // He may turn and fire at where he himself last had the man, but the others can see that he has gone from there.
                        else if (!there.Allowed || view.ContactsOf(me.Id).Single(c => c.Subject == shot.Enemy).Place != battle.Everyone[shot.Enemy].Hex) rightlyNot++;
                        else { tooModest++; _out.WriteLine($"{seed}: {me.Name} {shot}: could after all"); }
                        if (there.Allowed && shot.Refusal is null) Assert.True(Math.Abs(shot.Chance - there.Shot!.Chance) < 1e-6, $"{seed}: {me} {plan.Move.EndFacing}/{me.Facing}\n{shot}\n{there.Shot}\n{view.ContactOn(shot.Enemy)}\n{string.Join("\n", battle.Log.Skip(mark).Where(e => e is not Stepped))}");
                    }

                if (battle.Phase == Phase.Order) battle.Commit(new EndTurnOrder());
            }
        }

        _out.WriteLine($"{kept} kept, {broken} broken, {rightlyNot} rightly not promised, {tooModest} that he had after all");
        Assert.Equal(0, broken);
        Assert.True(kept > 20 && rightlyNot > 2);
        Assert.InRange(tooModest, 0, (kept + rightlyNot) / 50);
    }

    /// <summary>Two of one side and one of the other in the open, and a long wall that keeps the second from seeing what the first has in plain view.
    /// The first watches an arc, so he has not been on the radio; the second has his back to him.</summary>
    private static Battle Pair(double metres, Alertness second = Alertness.Alert, bool guards = false)
    {
        var walls = Plans.Empty(80, new Wall("w", new(6, 3), new(6, 30), 3));
        var battle = new Battle(walls, guards
            ? new[]
            {
                Rosters.Theirs(new(0, 0), 90, alertness: Alertness.Combat, initiative: 30), Rosters.Theirs(new(0, 7), 180, alertness: second, name: "Second", initiative: 20),
                Rosters.Ours(new(metres, 0), 90, initiative: 1),
            }
            : new[]
            {
                Rosters.Ours(new(0, 0), 90, initiative: 30), Rosters.Ours(new(0, 7), 180, alertness: second, name: "Second", initiative: 20), Rosters.Theirs(new(metres, 0), 90, initiative: 1),
            }, 1);
        battle.Commit(new OverwatchOrder(90, 60));
        Assert.True(battle.Active is { Id: 1 });
        var side = battle.Everyone[0].Side;
        Assert.True(battle.View(side).ContactOn(2) is { InView: true });
        Assert.DoesNotContain(battle.View(side).ContactsOf(1), c => c.InView);
        return battle;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Whoever_walks_round_a_corner_and_faces_a_man_a_mate_has_in_view_makes_him_out_as_he_arrives(bool guards)
    {
        var battle = Pair(30, guards: guards);
        var plan = battle.Plan(new MoveOrder(At(battle, 3, 1.5), Gait.Walk));
        var shot = Assert.Single(plan.Move!.Shots);
        Assert.Equal((null, 0, true), (shot.Refusal, shot.FindCost, shot.Affordable));
        battle.Commit(plan.Order);
        Assert.True(battle.Plan(new FireOrder(2, shot.Mode.Name)).Allowed);

        // Walking away from the man he comes into the open with his back to him: he still has to turn and look, unless it is only to his side.
        battle = Pair(30, guards: guards);
        plan = battle.Plan(new MoveOrder(At(battle, -7, 4), Gait.Walk));
        shot = Assert.Single(plan.Move!.Shots);
        Assert.Equal(("He will not have picked him out yet", shot.TurnCost), (shot.Refusal, shot.FindCost));
        battle.Commit(plan.Order);
        Assert.Equal("He cannot see him", battle.Plan(new FireOrder(2, "Snap")).Refusal);
        battle.Commit(new TurnOrder(90));
        Assert.True(battle.Plan(new FireOrder(2, "Snap")).Allowed);
    }

    [Theory]
    [InlineData(60, Alertness.Alert)]
    [InlineData(30, Alertness.Relaxed)]
    public void Far_off_or_half_asleep_he_has_to_find_the_man_for_himself(double metres, Alertness second)
    {
        var battle = Pair(metres, second, guards: true);
        battle.Commit(new MoveOrder(At(battle, 3, 1.5), Gait.Walk));
        battle.Commit(new TurnOrder(90));
        Assert.Equal("He cannot see him", battle.Plan(new FireOrder(2, "Snap")).Refusal);
    }

    [Fact]
    public void A_dash_across_the_open_past_an_alert_man_warns_of_the_shot_and_not_only_of_being_noticed()
    {
        // He is behind the first wall, seen by a mate; the way to the second is in the open before him.
        var walls = new[] { new Wall("a", new(8, -3), new(8, 3), 3), new Wall("b", new(8, 14), new(8, 20), 3) };
        var battle = new Battle(Plans.Empty(60, walls), new[]
        {
            Rosters.Ours(new(5, 0), 90, initiative: 20), Rosters.Ours(new(5, -25), 90, alertness: Alertness.Combat, name: "Mate", initiative: 30),
            Rosters.Theirs(new(35, 5), 270, alertness: Alertness.Alert, initiative: 1),
        }, 1);
        CombatTests.Until(battle, 0);
        Assert.True(battle.View(Side.Player).ContactOn(2) is { InView: true, Mind.Alertness: >= Alertness.Alert });

        var across = battle.Plan(new MoveOrder(At(battle, 5, 16), Gait.Walk));
        Assert.True(across.Allowed, across.Refusal);
        var shot = Assert.Single(across.CouldFire);
        Assert.Equal((2, false, 0.0), (shot.Enemy, shot.IfLooking, shot.Chance));
        Assert.True(shot.OnTheWay > 0.2, $"{shot}");
        Assert.DoesNotContain(across.Threats, t => t.Enemy == 2);

        // A step behind the wall is safe, and so is the same way past somebody who is half asleep.
        Assert.Empty(battle.Plan(new MoveOrder(At(battle, 5, 1), Gait.Walk)).CouldFire);
        var dull = Seen(25, Alertness.Relaxed);
        Assert.Empty(dull.Plan(new MoveOrder(At(dull, 0, 6), Gait.Walk)).CouldFire);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Opening_a_door_shows_who_would_have_a_line_through_it_and_whether_anybody_has_looked_in(bool known)
    {
        // A room with a door in its west wall and a window in its south wall. The guard inside looks at the door; a mate may be at the window.
        Building room = new("b", "Hut", new Point[] { new(5, -6), new(20, -6), new(20, 6), new(5, 6) }, 3);
        var walls = new[]
        {
            new Wall("w1", new(5, -6), new(5, -0.7), 3), new Wall("w2", new(5, 0.7), new(5, 6), 3), new Wall("n", new(5, -6), new(20, -6), 3), new Wall("e", new(20, -6), new(20, 6), 3),
            new Wall("s1", new(5, 6), new(9, 6), 3), new Wall("sill", new(9, 6), new(16, 6), 0.8), new Wall("s2", new(16, 6), new(20, 6), 3),
        };
        var site = Plans.Empty(40, walls) with { Doors = new[] { new Door("d", new(5, -0.7), new(5, 0.7), Building: "b") }, Buildings = new[] { room } };
        var battle = new Battle(site, new[]
        {
            Rosters.Ours(new(3.5, 0), 90, initiative: 20), Rosters.Ours(known ? new(11, 9) : new(-20, 9), 0, alertness: Alertness.Combat, name: "Mate", initiative: 30),
            Rosters.Theirs(new(15, 0), 90, initiative: 1),
        }, 1);
        CombatTests.Until(battle, 0);
        Assert.Equal(known, battle.View(Side.Player).ContactOn(2) is { InView: true });

        foreach (var order in new Order[] { new DoorOrder("d"), new MoveOrder(At(battle, 6.5, 0), Gait.Walk) })
        {
            var plan = battle.Plan(order);
            Assert.True(plan.Allowed, plan.Refusal);
            Assert.Equal(("d", !known), (plan.Door!.DoorId, plan.Door.Unseen));
            if (!known) Assert.Empty(plan.Door.Lines);
            else Assert.True(Assert.Single(plan.Door.Lines) is { Enemy: 2, Chance: > 0.3, InView: true });
        }

        // Asking has opened nothing. Once it is open there is nothing more to say, nor about a move that goes through no door.
        Assert.False(battle.Field.IsOpen("d"));
        Assert.Null(battle.Plan(new MoveOrder(At(battle, 0, 3), Gait.Walk)).Door);
        battle.Commit(new DoorOrder("d"));
        battle.AnswerSuggested();
        Assert.Null(battle.Plan(new DoorOrder("d")).Door);
    }

    /// <summary>One of ours walks north past the end of a wall in the west. To the east of him, unseen until he is past it, stand one or two of theirs.</summary>
    private static Battle PastAWall(Alertness ours = Alertness.Combat, bool second = false, Wall? another = null)
    {
        var walls = new[] { new Wall("w", new(4, 0.5), new(4, 30), 3) }.Concat(another is null ? Array.Empty<Wall>() : new[] { another }).ToArray();
        var people = new List<RosterEntry> { Rosters.Ours(new(0, 8), 0, alertness: ours, initiative: 40), Rosters.Theirs(new(18, -3), 90, initiative: 2) };
        if (second) people.Add(Rosters.Theirs(new(16, -9), 90, initiative: 1, name: "Other"));
        return new Battle(Plans.Empty(40, walls), people, 1);
    }

    [Fact]
    public void Somebody_who_comes_upon_one_man_on_his_way_ends_the_move_facing_him_for_nothing()
    {
        var battle = PastAWall();
        var plan = battle.Commit(new MoveOrder(At(battle, 0, -5), Gait.Walk));
        battle.AnswerSuggested();
        var (me, him) = (battle.Everyone[0], battle.Everyone[1]);
        Assert.True(Bearing.Apart(me.Facing, Bearing.Of(me.Hex, him.Hex)!.Value) < 1);
        Assert.True(battle.View(Side.Player).ContactsOf(0).Single() is { InView: true });
        Assert.Equal(plan.ApAfter, me.Ap);
        Assert.Equal(0, Assert.Single(battle.Log.OfType<Turned>()).Ticks);

        // He may still be turned, as at any other time, and walking on he does not turn back to a man he has had in view all along.
        Assert.True(battle.Plan(new TurnOrder(0)).Allowed);
        battle.Commit(new MoveOrder(At(battle, 0, -7), Gait.Walk));
        Assert.Single(battle.Log.OfType<Turned>());
    }

    [Theory]
    [InlineData("two of them")]
    [InlineData("no longer to be seen")]
    [InlineData("relaxed")]
    public void He_keeps_his_front_if_there_are_two_or_the_one_is_out_of_sight_again_or_he_is_off_his_guard(string why)
    {
        var battle = PastAWall(why == "relaxed" ? Alertness.Relaxed : Alertness.Combat, second: why == "two of them", why == "no longer to be seen" ? new Wall("x", new(4, -30), new(4, -3.5), 3) : null);
        battle.Commit(new MoveOrder(At(battle, 0, -6), Gait.Walk));
        battle.AnswerSuggested();
        if (why == "no longer to be seen") Assert.Contains(battle.View(Side.Player).EventsFrom(0), e => e is ContactChanged { Contact: { InView: true, Subject: 1 } });
        if (why == "two of them") Assert.Equal(2, battle.View(Side.Player).ContactsOf(0).Count(c => c.InView));
        Assert.Empty(battle.Log.OfType<Turned>());
        Assert.True(Bearing.Apart(battle.Everyone[0].Facing, 0) < 31);
    }

    [Fact]
    public void The_forecast_of_a_move_is_quick_enough_to_follow_the_pointer()
    {
        var battle = new Battle(Rosters.Station, Rosters.Outpost(Rosters.Station), 3);
        var minds = new Wanderer(3);
        var clock = new Stopwatch();
        double worst = 0, all = 0;
        int count = 0, most = 0;
        for (var i = 0; i < 1500 && battle.Phase != Phase.Over && count < 1500; i++)
        {
            if (battle.Phase == Phase.Reaction) { battle.AnswerSuggested(); continue; }
            var me = battle.Active!;
            var view = battle.View(me.Side);
            if (i % 3 == 0 && view.Contacts.Count > 1)
                foreach (var to in view.Reach(me).All.Select(r => r.Hex).Where((_, k) => k % 23 == 0))
                {
                    clock.Restart();
                    battle.Plan(new MoveOrder(to, Gait.Walk));
                    clock.Stop();
                    (worst, all, count, most) = (Math.Max(worst, clock.Elapsed.TotalMilliseconds), all + clock.Elapsed.TotalMilliseconds, count + 1, Math.Max(most, view.Contacts.Count));
                }

            if (!battle.Commit(minds.Decide(view, me)).Allowed) battle.Commit(new EndTurnOrder());
        }

        _out.WriteLine($"{count} plans, up to {most} contacts: {all / count:0.00} ms each, {worst:0.0} at worst");
        Assert.True(count > 100);
        Assert.InRange(all / count, 0, 8);
    }
}
