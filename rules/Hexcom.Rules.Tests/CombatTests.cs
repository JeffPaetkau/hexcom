using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

public class CombatTests
{
    private readonly ITestOutputHelper _out;

    public CombatTests(ITestOutputHelper output) => _out = output;

    /// <summary>Let everybody end his turn, holding every reaction, until it is somebody's turn again.</summary>
    internal static void Until(Battle battle, int soldier)
    {
        do
        {
            battle.AnswerSuggested();
            battle.Commit(new EndTurnOrder());
            Assert.True(battle.Round < 50);
        }
        while (battle.Active!.Id != soldier && !battle.Choose(soldier));
    }

    /// <summary>Everybody passes until it is somebody's turn. If it is already, nobody does.</summary>
    internal static void Turn(Battle battle, int soldier)
    {
        if (battle.Active?.Id != soldier && !battle.Choose(soldier)) Until(battle, soldier);
    }

    private static Battle Seen(double metres, Firearm? weapon = null, Alertness theirs = Alertness.Relaxed, double theyFace = 270, int seed = 1, params Wall[] walls)
    {
        var battle = Rosters.Duel(metres, theirs, theyFace, seed, weapon, null, walls);
        Until(battle, 0);
        return battle;
    }

    [Fact]
    public void The_chance_falls_with_distance_and_with_what_is_hidden_and_rises_with_time_taken()
    {
        foreach (var weapon in new[] { Armoury.Carbine, Armoury.Smg, Armoury.AutoRifle, Armoury.LongRifle, Armoury.GuardRifle, Armoury.GuardBeam })
        {
            _out.WriteLine(weapon.Name);
            foreach (var mode in weapon.Modes)
            {
                var row = new List<double>();
                foreach (var metres in new[] { 2.0, 5, 10, 20, 30, 40, 60, 80 })
                    row.Add(RuleBook.Default.Shooting.WeaponPoints(weapon, mode, metres, 10) / 100.0);
                _out.WriteLine($"   {mode.Name,-9}{string.Join(" ", row.Select(c => $"{c,5:P0}"))}");
                for (var i = 4; i < row.Count; i++) Assert.True(row[i] <= row[i - 1] + 1e-9);
            }
        }

        var low = new Wall("w", new Point(19.1, -5), new Point(19.1, 5), 1.05, Thickness: 0.2);
        double open = Seen(20).Plan(new FireOrder(1)).Shot!.Chance, behind = Seen(20, walls: low).Plan(new FireOrder(1)).Shot!.Chance;
        Assert.True(behind < open - 0.1, $"{behind} against {open}");
        Assert.True(Seen(20).Plan(new FireOrder(1, "Aimed")).Shot!.Chance > open);
        Assert.True(Seen(20).Plan(new FireOrder(1, "Snap")).Shot!.Chance < open);
    }

    [Fact]
    public void Beside_a_man_in_the_open_nobody_misses()
        => Assert.Equal(1, Seen(1.7, theyFace: 90).Plan(new FireOrder(1, "Snap")).Shot!.Chance);

    [Fact]
    public void About_two_hits_put_a_man_down()
    {
        foreach (var weapon in new[] { Armoury.Carbine, Armoury.AutoRifle, Armoury.LongRifle, Armoury.GuardRifle, Armoury.GuardBeam, Armoury.Smg })
            Assert.InRange(30.0 / weapon.Damage, 1.3, 2.6);
    }

    [Fact]
    public void The_dice_agree_with_the_forecast()
    {
        int hits = 0, shots = 0;
        var forecast = 0.0;
        for (var seed = 0; seed < 300; seed++)
        {
            var battle = Seen(25, seed: seed);
            var plan = battle.Commit(new FireOrder(1));
            forecast += plan.Shot!.Chance;
            shots++;
            hits += battle.Log.OfType<ShotFired>().First().StruckSoldier == 1 ? 1 : 0;
        }

        _out.WriteLine($"{hits} of {shots}, forecast {forecast:F0}");
        Assert.InRange(hits / (double)shots, forecast / shots - 0.08, forecast / shots + 0.08);
    }

    [Fact]
    public void A_miss_lands_somewhere_and_says_what_it_struck()
    {
        var wall = new Wall("backstop", new Point(35, -20), new Point(35, 20), 4);
        var struck = new List<Struck>();
        for (var seed = 0; seed < 60; seed++)
        {
            var battle = Seen(30, seed: seed, walls: wall);
            battle.Commit(new FireOrder(1, "Snap"));
            struck.AddRange(battle.Log.OfType<ShotFired>().Where(s => s.StruckSoldier is null).Select(s => s.Struck));
        }

        _out.WriteLine(string.Join(" ", struck.GroupBy(s => s).Select(g => $"{g.Key} {g.Count()}")));
        Assert.True(struck.Count(s => s == Struck.Wall) > 5);
        Assert.DoesNotContain(Struck.Soldier, struck);
    }

    [Fact]
    public void A_friend_who_would_take_the_round_for_the_glass_is_said_before_the_glass()
    {
        var pane = new Wall("pane", new Point(10, -5), new Point(10, 5), 3, Matter.Glass, 0.08);
        var battle = new Battle(Plans.Empty(60, pane), new[] { Rosters.Ours(new(0, 0)), Rosters.Theirs(new(20.78, 0)), Rosters.Ours(new(5.2, 0), name: "Mate") }, 1);
        while (battle.Active!.Id != 0 && !battle.Choose(0) || (!battle.Plan(new FireOrder(1)).Allowed && battle.Round < 4))
        {
            battle.Commit(new EndTurnOrder());
            battle.AnswerSuggested();
        }

        var plan = battle.Plan(new FireOrder(1));
        Assert.True(plan.Shot!.BreaksGlass);
        Assert.Equal("May hit Mate 100%", plan.Warning);
    }

    [Fact]
    public void The_first_round_through_a_window_only_breaks_it()
    {
        var pane = new Wall("pane", new Point(10, -5), new Point(10, 5), 3, Matter.Glass, 0.08);
        var battle = Seen(20, Armoury.AutoRifle, walls: pane);
        var plan = battle.Plan(new FireOrder(1, "Burst"));
        Assert.True(plan.Shot!.BreaksGlass);
        Assert.Equal("The first round only breaks the glass", plan.Warning);
        battle.Commit(new FireOrder(1));
        battle.AnswerSuggested();
        Assert.Contains(battle.Log, e => e is GlassBroken { WallId: "pane" });
        Assert.Equal(30, battle.Everyone[1].HitPoints);
        Assert.False(battle.Plan(new FireOrder(1)).Shot!.BreaksGlass);
    }

    [Fact]
    public void A_magazine_empties_and_a_cell_heats_until_they_are_seen_to()
    {
        var battle = Seen(60, Armoury.LongRifle);
        var me = battle.Everyone[0];
        while (battle.Plan(new FireOrder(1)).Refusal != "Magazine empty")
        {
            Assert.True(battle.Round < 50);
            if (battle.Plan(new FireOrder(1)).Allowed) battle.Commit(new FireOrder(1));
            else battle.Commit(new EndTurnOrder());
            battle.AnswerSuggested();
            if (!battle.Everyone[1].InPlay || battle.Round > 12) return;
        }

        Assert.Equal(0, me.Loaded);
        battle.Commit(new ReadyWeaponOrder());
        Assert.Equal(6, me.Loaded);
    }

    // ---- acting out of turn ----

    [Fact]
    public void A_man_on_overwatch_catches_a_runner_in_the_open_during_his_move()
    {
        // The hostile holds the lane; ours runs across it.
        var battle = new Battle(Plans.Empty(40), new[]
        {
            Rosters.Ours(new(0, -8)), Rosters.Theirs(new(20, 0), 270, alertness: Alertness.Combat),
        }, 2);
        Turn(battle, 1);
        Assert.True(battle.Commit(new OverwatchOrder(270, 60)).Allowed);
        Turn(battle, 0);
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(0, 7))!.Value, Gait.Run));

        Assert.Equal(Phase.Reaction, battle.Phase);
        var offer = Assert.Single(battle.Window!.Offers);
        Assert.Equal(ReactionKind.Overwatch, offer.Kind);
        Assert.Contains(offer.Options, o => o.Action == ReactionAction.Hold);
        Assert.NotEmpty(offer.Stretches);

        var shot = offer.Options.First(o => o.Shot?.Mode.Name == "Snap");
        battle.Answer(1, shot);
        var fired = battle.Log.OfType<ShotFired>().First();
        var steps = battle.Log.OfType<Stepped>().ToList();
        Assert.Contains(steps, s => s.At >= fired.At);
        Assert.Equal(70 - 3 - shot.Cost, battle.Everyone[1].Bank + 0, 4.0);
    }

    [Fact]
    public void A_slow_shot_lands_after_the_runner_has_reached_cover_and_the_offer_says_so()
    {
        var wall = new Wall("w", new Point(3, 1), new Point(3, 20), 3);
        var battle = new Battle(Plans.Empty(40, wall), new[]
        {
            Rosters.Ours(new(0, -6)), Rosters.Theirs(new(20, 0), 270, alertness: Alertness.Combat),
        }, 2);
        Turn(battle, 1);
        battle.Commit(new OverwatchOrder(270, 60));
        Turn(battle, 0);
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(0, 8))!.Value));
        var offer = battle.Window!.Offers[0];
        Assert.Contains(offer.Options, o => o.Shot?.Mode.Name == "Snap" && o.Shot.Chance > 0.3);
        Assert.DoesNotContain(offer.Options, o => o.Shot?.Mode.Name == "Aimed" && o.Shot.Chance > 0.3);
    }

    [Fact]
    public void Somebody_surprised_has_half_his_bank_and_a_beat_to_lose()
    {
        // Ours has banked; a hostile comes round the corner in front of him. There is a fight already: before that nobody is asked about a man who walks by.
        var wall = new Wall("w", new Point(10, 1), new Point(10, 30), 3);
        var battle = new Battle(Plans.Empty(40, wall), new[] { Rosters.Ours(new(0, 0), 90), Rosters.Theirs(new(15, 8), 0), Rosters.Ours(new(-15, -25), 270) }, 5);
        Assert.True(battle.Choose(2) && battle.Commit(new ThrowOrder(battle.Field.Nearest(new(-30, -25))!.Value)).Allowed);
        Until(battle, 1);
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(15, -5))!.Value));

        Assert.Equal(Phase.Reaction, battle.Phase);
        Assert.Equal(Side.Player, battle.Window!.Asked);
        var offer = Assert.Single(battle.Window.Offers);
        Assert.Equal(ReactionKind.Surprise, offer.Kind);
        Assert.Equal(35, offer.Purse);
        Assert.All(offer.Options.Where(o => o.Action != ReactionAction.Hold), o => Assert.Equal(battle.Window.Tick + 5, o.Starts));

        battle.Answer(0, offer.Options.First(o => o.Action == ReactionAction.Hold));
        Assert.Equal(Phase.Order, battle.Phase);
        Assert.Contains(battle.Log, e => e is MoveEnded { Soldier: 1 });
    }

    [Fact]
    public void A_man_with_nothing_banked_is_not_asked()
    {
        var battle = new Battle(Plans.Empty(40), new[] { Rosters.Ours(new(0, 0), 90, alertness: Alertness.Relaxed), Rosters.Theirs(new(15, 8), 0) }, 5);
        battle.Active!.Ap = 14;
        battle.Commit(new EndTurnOrder());
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(8, 0))!.Value));
        Assert.Equal(Phase.Order, battle.Phase);
    }

    [Fact]
    public void An_ambush_fires_one_after_another_before_the_prey_can_answer()
    {
        var battle = new Battle(Plans.Empty(40), new[]
        {
            Rosters.Ours(new(0, 0), 90), Rosters.Ours(new(0, 6), 90), Rosters.Ours(new(0, -6), 90), Rosters.Theirs(new(18, 0), 90),
        }, 4);
        foreach (var mate in new[] { 1, 2 })
        {
            Assert.True(battle.Choose(mate));
            Assert.True(battle.Commit(new ArmAmbushOrder(90)).Allowed);
        }

        Turn(battle, 0);
        var spring = battle.Commit(new SpringAmbushOrder(3));
        Assert.True(spring.Allowed, spring.Refusal);
        for (var asked = 0; asked < 2; asked++)
        {
            Assert.Equal(ReactionKind.Ambush, Assert.Single(battle.Window!.Offers).Kind);
            Assert.Equal(asked, battle.Log.OfType<ShotFired>().Select(s => s.Shooter).Distinct().Count());
            battle.AnswerSuggested();
        }

        Assert.Equal(2, battle.Log.OfType<ShotFired>().Select(s => s.Shooter).Distinct().Count());
        Assert.DoesNotContain(battle.Log.OfType<Reacted>(), r => r.Soldier == 3);

        // The trap is sprung: nobody lies in it any more.
        Assert.All(battle.Everyone, s => Assert.Equal(((HeldArc?)null, (HeldArc?)null), (s.Held, s.Watches)));
    }

    [Fact]
    public void Nothing_else_can_be_ordered_while_an_answer_is_waited_for()
    {
        var battle = new Battle(Plans.Empty(40), new[]
        {
            Rosters.Ours(new(0, -8)), Rosters.Theirs(new(20, 0), 270, alertness: Alertness.Combat),
        }, 2);
        Turn(battle, 1);
        battle.Commit(new OverwatchOrder(270, 60));
        Turn(battle, 0);
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(0, 7))!.Value, Gait.Run));
        Assert.False(battle.Commit(new EndTurnOrder()).Allowed);
        Assert.Throws<ArgumentException>(() => battle.Answer(0, battle.Window!.Offers[0].Suggested));
    }

    [Fact]
    public void A_grenade_hurts_those_in_the_open_and_not_those_behind_a_wall()
    {
        var wall = new Wall("w", new Point(16.4, -3), new Point(16.4, 3), 3);
        var battle = new Battle(Plans.Empty(40, wall), new[]
        {
            Rosters.Ours(new(0, 0), 90), Rosters.Theirs(new(15, 1.5), 90, name: "Open"), Rosters.Theirs(new(17.6, 0), 90, name: "Behind"),
        }, 4);
        battle.Commit(new TurnOrder(91));
        var toss = battle.Commit(new ThrowOrder(battle.Field.Nearest(new(15, 0))!.Value));
        Assert.True(toss.Allowed, toss.Refusal);
        battle.AnswerSuggested();
        Assert.True(battle.Everyone[1].HitPoints < 20);
        Assert.Equal(30, battle.Everyone[2].HitPoints);
        Assert.Equal(0, battle.Everyone[0].Grenades);
    }

    [Fact]
    public void Walking_into_somebody_unseen_stops_the_move_and_introduces_them()
    {
        // A passage one man wide, and somebody half asleep going down it.
        var walls = new[] { new Wall("n", new Point(2, -0.75), new Point(12, -0.75), 3), new Wall("s", new Point(2, 0.75), new Point(12, 0.75), 3) };
        var battle = new Battle(Plans.Empty(40, walls), new[]
        {
            Rosters.Ours(new(0, 0), 90, alertness: Alertness.Relaxed) with { Stats = new SoldierStats { Perception = 1 } }, Rosters.Theirs(new(8, 0), 90),
        }, 4);
        var plan = battle.Commit(new MoveOrder(battle.Field.Nearest(new(11, 0))!.Value));
        Assert.True(plan.Allowed);
        battle.AnswerSuggested();
        Assert.True(battle.Everyone.Select(s => s.Hex).Distinct().Count() == 2);
        Assert.True(battle.View(Side.Player).ContactOn(1) is { InView: true });
    }

    [Fact]
    public void A_lucky_hit_can_down_a_man_an_average_one_would_not_and_the_plan_says_so()
    {
        // 22 a hit, give or take 15%, at a man of 24: a little over a quarter of the hits are enough.
        var battle = new Battle(Plans.Empty(40), new[] { Rosters.Ours(new(0, 0), 90, Armoury.LongRifle), Rosters.Theirs(new(20, 0), 90) with { Stats = new SoldierStats { HitPoints = 24 } } }, 1);
        Until(battle, 0);
        var shot = battle.Plan(new FireOrder(1)).Shot!;
        Assert.InRange(shot.DownChance / shot.Chance, 0.2, 0.35);
    }

    [Fact]
    public void The_bank_a_plan_promises_is_the_bank_he_gets_whether_or_not_he_goes_on_watching()
    {
        foreach (var watches in new[] { true, false })
        {
            var battle = new Battle(Plans.Empty(60, new Wall("w", new Point(-10, -30), new Point(-10, 30), 3)), new[]
            {
                Rosters.Ours(new(0, 0), 90), Rosters.Ours(new(-30, 0), 270, name: "Away"), Rosters.Theirs(new(20, 0), 90),
            }, 1);
            Assert.True(battle.View(Side.Player).ContactOn(2)!.InView);

            var plan = battle.Commit(watches ? new OverwatchOrder(90, 60) : new EndTurnOrder());
            Assert.True(plan.Allowed, plan.Refusal);
            if (watches) battle.Commit(new EndTurnOrder());
            Assert.Equal(plan.BankAfter, battle.Everyone[0].Bank);
        }
    }

    [Fact]
    public void A_stray_that_finds_somebody_nobody_knew_of_looks_like_a_miss()
    {
        // A man crouches behind the one being shot at, and the shooter has never noticed him.
        var strays = 0;
        for (var seed = 1; seed <= 150; seed++)
        {
            var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(0, 0), 90, Armoury.AutoRifle), Rosters.Theirs(new(20, 0), 90), Rosters.Theirs(new(55, 1), 90, name: "Behind") with { Stance = Stance.Crouching } }, seed);
            for (var i = 0; i < 6 && battle.View(Side.Player).ContactOn(1) is not { InView: true }; i++) battle.Commit(new TurnOrder(i % 2 == 0 ? 145 : 35));
            if (battle.View(Side.Player).ContactOn(2) is { InView: true } || !battle.Commit(new FireOrder(1, "Burst")).Allowed) continue;

            var truth = battle.Everyone[2].HitPoints < 30;
            foreach (var shot in battle.View(Side.Player).EventsFrom(0).OfType<ShotFired>()) Assert.Equal(shot.Struck == Struck.Soldier, shot.StruckSoldier is not null);
            if (truth && !battle.View(Side.Player).EventsFrom(0).Any(e => e is ShotFired { StruckSoldier: 2 })) strays++;

            // Nor does a round that stops short in the air give him away: it goes on to where it would have gone without him.
            foreach (var shot in battle.View(Side.Player).EventsFrom(0).OfType<ShotFired>().Where(s => s.StruckSoldier is null))
                Assert.True(shot.Struck != Struck.Nothing || shot.Muzzle.DistanceTo(shot.End) > 65, shot.ToString());
        }

        _out.WriteLine($"{strays} strays");
        Assert.True(strays > 0);
    }

    [Fact]
    public void A_grenade_forecast_covers_every_place_it_may_burst()
    {
        // A gap in a wall, just wide enough to throw through if it goes straight. A friend stands on this side of it.
        var walls = new[] { new Wall("n", new Point(10, -20), new Point(10, -0.7), 4), new Wall("s", new Point(10, 0.7), new Point(10, 20), 4), new Wall("lid", new Point(10, -0.7), new Point(10, 0.7), 2, Foot: 2.2) };
        int bursts = 0, hurt = 0, helped = 0, far = 0;
        var forecast = new BlastVictim[2];
        for (var seed = 1; seed <= 200; seed++)
        {
            var battle = new Battle(Plans.Empty(40, walls), new[]
            {
                Rosters.Ours(new(-4, 0), 90), Rosters.Ours(new(7.5, 1.5), 90, name: "Friend"), Rosters.Theirs(new(17, 0), 90) with { Stats = new SoldierStats { HitPoints = 60 } },
            }, seed);
            for (var i = 0; i < 6 && battle.View(Side.Player).ContactOn(2) is not { InView: true }; i++) battle.Commit(new TurnOrder(i % 2 == 0 ? 145 : 35));
            var plan = battle.Plan(new ThrowOrder(battle.Field.Nearest(new(16, 0))!.Value));
            Assert.True(plan.Allowed, plan.Refusal);
            Assert.Equal(1, plan.Blast!.Landings.Sum(l => l.Chance), 6);
            Assert.NotNull(plan.Warning);
            forecast[0] = Assert.Single(plan.Blast.Victims, v => v.Soldier == 1);
            forecast[1] = Assert.Single(plan.Blast.Victims, v => v.Soldier == 2);

            battle.Commit(plan.Order);
            bursts++;
            var at = battle.Log.OfType<GrenadeBurst>().Single().Centre.Plan.Hex();
            if (plan.Blast.Landings.All(l => l.At != at)) far++;
            for (var k = 0; k < 2; k++)
            {
                var lost = battle.Everyone[k + 1].Stats.HitPoints - battle.Everyone[k + 1].HitPoints;
                Assert.InRange(lost, forecast[k].Least, forecast[k].Most);
                if (lost > 0) _ = k == 0 ? hurt++ : helped++;
            }
        }

        _out.WriteLine($"friend {hurt}/{bursts} against {forecast[0]}, enemy {helped}/{bursts} against {forecast[1]}, {far} outside");
        Assert.InRange((double)hurt / bursts, forecast[0].Chance - 0.12, forecast[0].Chance + 0.12);
        Assert.InRange((double)helped / bursts, forecast[1].Chance - 0.12, forecast[1].Chance + 0.12);
        Assert.InRange(far, 0, bursts / 50);
    }

    // ---- settling down to shoot ----

    [Fact]
    public void Each_round_of_a_burst_is_wilder_than_the_last_and_so_is_each_shot_of_the_turn()
    {
        var battle = Seen(15, Armoury.Smg);
        var burst = battle.Plan(new FireOrder(1, "Burst")).Shot!;
        Assert.Equal(3, burst.Rounds.Count);
        Assert.Equal(burst.Chance, burst.Rounds[0]);
        Assert.Equal(0.12, burst.Rounds[0] - burst.Rounds[1], 6);
        Assert.Equal(0.12, burst.Rounds[1] - burst.Rounds[2], 6);
        Assert.Equal(burst.Rounds.Sum() * 12, burst.ExpectedDamage, 6);

        var first = battle.Plan(new FireOrder(1, "Snap")).Shot!.Chance;
        battle.Commit(new FireOrder(1, "Snap"));
        while (battle.Window is { } window) battle.Answer(window.Open.First().Reactor, window.Open.First().Options.First(o => o.Action == ReactionAction.Hold));
        Assert.Equal(first - 0.20, battle.Plan(new FireOrder(1, "Snap")).Shot!.Chance, 6);

        Until(battle, 0);
        Assert.Equal(first, battle.Plan(new FireOrder(1, "Snap")).Shot!.Chance, 6);
    }

    [Fact]
    public void Nobody_healthy_usually_dies_to_one_action()
    {
        foreach (var weapon in new[] { Armoury.Carbine, Armoury.Smg, Armoury.AutoRifle, Armoury.LongRifle, Armoury.GuardRifle, Armoury.GuardBeam, Armoury.Sidearm })
        foreach (var metres in new[] { 3, 8, 15, 25 })
        {
            var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(0, 0), 90, weapon), Rosters.Theirs(new(metres, 0), 90) with { Stats = new SoldierStats { HitPoints = 24 } } }, 1);
            Until(battle, 0);
            foreach (var mode in weapon.Modes)
            {
                if (battle.Plan(new FireOrder(1, mode.Name)).Shot is not { } shot) continue;
                _out.WriteLine($"{weapon.Name} {mode.Name} at {metres}: {string.Join(" ", shot.Rounds.Select(r => r.ToString("P0")))}, downs {shot.DownChance:P0}");
                Assert.True(shot.DownChance < 0.5);
            }
        }
    }

    [Fact]
    public void A_man_in_a_fight_has_his_whole_bank_for_somebody_who_comes_round_the_corner_on_top_of_him()
    {
        // The corner is at his elbow, or across the yard.
        foreach (var (at, purse, beat) in new[] { (new Point(12.5, -2), 50, 0), (new Point(-10, -5), 25, 5) })
        {
            var walls = new[] { new Wall("side", new Point(10, 1), new Point(10, 30), 3), new Wall("end", new Point(10, 1), new Point(14.2, 1), 3) };
            var battle = new Battle(Plans.Empty(60, walls), new[] { Rosters.Ours(new(15, 9), 0), Rosters.Theirs(at, at.X > 0 ? 170 : 110, alertness: Alertness.Combat) }, 3);
            Turn(battle, 1);
            battle.Active!.Ap = 73;
            battle.Commit(new TurnOrder(100));
            var bank = battle.Commit(new EndTurnOrder()).BankAfter;
            battle.Commit(new MoveOrder(battle.Field.Nearest(new(15, -6))!.Value, Gait.Run));
            var offer = battle.Window!.Offers.Single();
            Assert.Equal(ReactionKind.Surprise, offer.Kind);
            Assert.Equal(purse == 50 ? bank : bank / 2, offer.Purse);
            Assert.All(offer.Options.Where(o => o.Action != ReactionAction.Hold), o => Assert.Equal(battle.Window.Tick + beat, o.Starts));
        }
    }

    // ---- going on watching ----

    [Fact]
    public void Somebody_on_overwatch_who_does_nothing_else_goes_on_watching_at_the_same_price()
    {
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(0, 0), 90), Rosters.Theirs(new(40, 40), 180) }, 1);
        var first = battle.Commit(new OverwatchOrder(60, 120));
        Until(battle, 0);
        Assert.Null(battle.Everyone[0].Held);
        Assert.Equal(new HeldArc(60, 120), battle.Everyone[0].Watches);

        var plan = battle.Commit(new EndTurnOrder());
        Assert.Equal(new HeldArc(60, 120), plan.Keeps);
        Assert.Equal((first.Cost, first.BankAfter), (plan.Cost, plan.BankAfter));
        Assert.Equal(new HeldArc(60, 120), battle.Everyone[0].Held);
        Assert.Equal(plan.BankAfter, battle.Everyone[0].Bank);

        // Anything else he does ends it.
        Until(battle, 0);
        battle.Commit(new TurnOrder(90));
        Assert.Null(battle.Everyone[0].Watches);
        Assert.Null(battle.Commit(new EndTurnOrder()).Keeps);
        Assert.Null(battle.Everyone[0].Held);
    }

    [Fact]
    public void An_ambush_not_sprung_is_kept_up_at_the_same_price_until_he_does_something_else()
    {
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(0, 0), 90), Rosters.Theirs(new(40, 40), 180) }, 1);
        var first = battle.Commit(new ArmAmbushOrder(60, 120));
        for (var round = 0; round < 2; round++)
        {
            Until(battle, 0);
            var plan = battle.Commit(new EndTurnOrder());
            Assert.Equal(new HeldArc(60, 120, Ambush: true), plan.Keeps);
            Assert.Equal((first.Cost, first.BankAfter), (plan.Cost, plan.BankAfter));
            Assert.Equal(plan.Keeps, battle.Everyone[0].Held);
        }

        Until(battle, 0);
        battle.Commit(new StanceOrder(Stance.Crouching));
        Assert.Null(battle.Commit(new EndTurnOrder()).Keeps);
    }

    [Fact]
    public void Everybody_who_watched_or_lay_in_wait_goes_on_with_it_when_the_turn_ends_and_it_is_said_beforehand_at_what_price()
    {
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(0, 0), 90), Rosters.Ours(new(3, 0), 90, name: "Two"), Rosters.Ours(new(6, 0), 90, name: "Three"), Rosters.Theirs(new(40, 40), 180) }, 1);
        foreach (var (who, order) in new (int, Order)[] { (0, new OverwatchOrder(60, 120)), (1, new ArmAmbushOrder(90, 60)), (2, new StanceOrder(Stance.Crouching)) })
        {
            Assert.True(battle.Active!.Id == who || battle.Choose(who));
            Assert.True(battle.Commit(order).Allowed);
        }
        battle.Commit(new EndTurnOrder());

        for (var round = 0; round < 3; round++)
        {
            Until(battle, 2);
            var view = battle.View(Side.Player);
            var told = battle.Everyone.Take(3).Select(view.GoesOn).ToList();
            Assert.Equal(new HeldArc(60, 120), told[0]!.Value.Arc);
            Assert.Equal(new HeldArc(90, 60, Ambush: true), told[1]!.Value.Arc);
            Assert.Null(told[2]);
            battle.Commit(new EndTurnOrder());
            for (var i = 0; i < 2; i++) Assert.Equal(told[i]!.Value.Arc, battle.Everyone[i].Held);
        }
    }

    [Theory]
    [InlineData(12, true)]
    [InlineData(12, false)]
    [InlineData(-14, false)]
    [InlineData(24, true)]
    public void Somebody_hurt_out_of_sight_is_heard_to_cry_out_near_by_and_no_more_is_known_of_him(double at, bool wall)
    {
        // One of ours throws over a wall, or in the open, at where nobody is known to be. At 24 metres he is out of earshot.
        var walls = wall || at < 0 ? new[] { new Wall("w", new(6, -20), new(6, 20), 2.5), new Wall("v", new(-6, -20), new(-6, 20), 2.5) } : Array.Empty<Wall>();
        var battle = new Battle(Plans.Empty(60, walls), new[]
        {
            Rosters.Ours(new(0, 0), 90), Rosters.Theirs(new(at, 0), at > 0 ? 90 : 270) with { Stats = new SoldierStats { HitPoints = 60 } },
        }, 1);
        Until(battle, 0);
        var seen = battle.View(Side.Player).ContactOn(1);
        Assert.Equal(wall || at < 0, seen is null);
        Assert.True(battle.Commit(new ThrowOrder(battle.Everyone[1].Hex)).Allowed);
        Assert.True(battle.Everyone[1].HitPoints < 60);

        var cries = battle.View(Side.Player).EventsFrom(0).OfType<NoiseHeard>().Where(n => n.Noise == NoiseKind.Cry).ToList();
        if (seen is not null || at > 20)
        {
            Assert.Empty(cries);
            return;
        }

        var cry = Assert.Single(cries);
        Assert.InRange(battle.Field.Stand(cry.Place).Plan.DistanceTo(battle.Field.Stand(battle.Everyone[1].Hex).Plan), 0, cry.Blur + 1);
        Assert.Null(battle.View(Side.Player).ContactOn(1));
        Assert.DoesNotContain(battle.View(Side.Player).EventsFrom(0), e => e is Hurt or WentDown);
        Assert.DoesNotContain(battle.View(Side.Hostile).EventsFrom(0), e => e is NoiseHeard { Noise: NoiseKind.Cry });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void A_man_fires_out_of_turn_once_until_his_own_turn_comes_unless_the_rules_let_him_as_often_as_he_can_pay(int most)
    {
        // Two of ours walk across the arc of one guard who has all the points he could wish for.
        var book = RuleBook.Default with { Turns = new TurnRules { BankShare = 1.5 }, Reactions = new ReactionRules { ShotsBetweenTurns = most } };
        var battle = new Battle(Plans.Empty(60), new[]
        {
            Rosters.Theirs(new(0, 0), 90, alertness: Alertness.Combat), Rosters.Ours(new(18, -3), 270), Rosters.Ours(new(18, 3), 270, name: "Other"),
        }, 1, book);
        CombatTests.Until(battle, 0);
        battle.Commit(new OverwatchOrder(90, 120));
        foreach (var id in new[] { 1, 2 })
        {
            Assert.Equal(id, battle.Active!.Id);
            battle.Commit(new MoveOrder(new Point(12, id == 1 ? -6 : 6).Hex()));
            while (battle.Window is { } window) battle.Answer(0, window.Open.First().Options.FirstOrDefault(o => o.Action == ReactionAction.Fire) ?? window.Open.First().Suggested);
            if (battle.Phase == Phase.Order && battle.Active.Id == id) battle.Commit(new PassOrder());
        }

        var at = battle.Log.OfType<ShotFired>().Where(s => s.Shooter == 0).Select(s => s.Aimed).Distinct().Count();
        Assert.Equal(most == 1 ? 1 : 2, at);
        if (most == 1) Assert.Single(battle.Log.OfType<ShotFired>().Where(s => s.Shooter == 0));

        // And with his own turn he may again.
        while (battle.Active!.Id != 0 && !battle.Choose(0)) battle.Commit(new EndTurnOrder());
        Assert.True(battle.Commit(new OverwatchOrder(90, 180)).Allowed);
        Assert.NotNull(battle.Everyone[0].Held);
    }

    [Fact]
    public void A_frag_costs_more_than_smoke_and_the_old_price_can_be_had_back()
    {
        foreach (var (rules, price) in new[] { (RuleBook.Default, 45), (RuleBook.Default with { Grenades = new GrenadeRules { Ap = 30 } }, 30) })
        {
            var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(0, 0)), Rosters.Theirs(new(30, 30)) }, 1, rules);
            Until(battle, 0);
            var at = new Point(-14, 0).Hex();
            Assert.Equal((price, 30), (battle.Plan(new ThrowOrder(at)).Cost, battle.Plan(new ThrowOrder(at, GrenadeKind.Smoke)).Cost));
        }
    }

    [Theory]
    [InlineData(GrenadeKind.Frag, 0.20)]
    [InlineData(GrenadeKind.Smoke, 0)]
    public void A_grenade_counts_as_a_shot_and_smoke_does_not(GrenadeKind kind, double worse)
    {
        var battle = Seen(15);
        var before = battle.Plan(new FireOrder(1, "Snap")).Shot!.Chance;
        Assert.True(battle.Commit(new ThrowOrder(battle.Field.Nearest(new(-14, 0))!.Value, kind)).Allowed);
        battle.AnswerSuggested();
        Assert.Equal(before - worse, battle.Plan(new FireOrder(1, "Snap")).Shot!.Chance, 6);
    }
}
