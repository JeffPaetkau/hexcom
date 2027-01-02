using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Minds;
using Hexcom.Rules.Sites;
using Xunit;

namespace Hexcom.Rules.Tests;

/// <summary>The shot that comes back: who could fire it, said before the order, and how ready he is for it. And what the station makes of having lost a man.</summary>
public class BackTests
{
    /// <summary>One of ours at 20 m from a guard who faces him, both with a turn behind them, so that he has points saved.</summary>
    private static Battle Facing(Alertness alertness, int seed, double metres = 20, params RosterEntry[] more)
    {
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new Point(0, 0), 90, Armoury.ServiceRifle) with { Stance = Stance.Crouching }, QuietTests.Guard(metres, 0, 270, alertness) }.Concat(more).ToList(), seed);
        CombatTests.Until(battle, 0);
        return battle;
    }

    [Fact]
    public void Somebody_only_suspicious_who_is_shot_at_stares_first_and_then_has_no_more_than_a_snap_shot()
    {
        var asked = 0;
        for (var seed = 1; seed <= 12; seed++)
        {
            var battle = Facing(Alertness.Alert, seed);
            Assert.Equal(Alertness.Alert, battle.Everyone[1].Alertness);
            var fire = battle.Plan(new FireOrder(1, "Snap"));
            Assert.True(fire.Allowed, fire.Refusal);
            Assert.Equal("Snap", Assert.Single(fire.Back).Mode.Name);
            battle.Commit(fire.Order);
            if (battle.Window is not { Asked: Side.Hostile } window) continue;
            asked++;
            var shots = window.Open.Single().Options.Where(o => o.Action == ReactionAction.Fire).ToList();
            Assert.All(shots, o => Assert.Equal("Snap", o.Shot!.Mode.Name));
            Assert.All(shots, o => Assert.Equal(fire.Back[0].Chance, o.Shot!.Chance, 2));
            QuietTests.Settle(battle, guards: ReactionAction.Fire);
            Assert.Contains(battle.Log, e => e is Stared { Soldier: 1, Ticks: 20 });
            Assert.DoesNotContain(battle.Log, e => e is ShotFired { Shooter: 1 });
        }

        Assert.True(asked > 3, $"{asked}");
    }

    [Fact]
    public void Who_is_alerted_may_take_aim_and_the_plan_says_so_until_he_has_been_seen_to_fire()
    {
        var battle = Facing(Alertness.Combat, 1);
        var back = Assert.Single(battle.Plan(new FireOrder(1, "Standard")).Back);
        Assert.NotEqual("Snap", back.Mode.Name);
        Assert.True(back is { InView: true, IfLooking: false, Chance: > 0.2, Damage: > 0 });
        Assert.Equal(FiresBack.Yes, battle.View(Side.Player).MayFireBack(1));
        Assert.Null(battle.View(Side.Hostile).MayFireBack(0));
    }

    [Fact]
    public void A_guard_who_has_been_seen_to_fire_out_of_turn_has_no_second_shot_to_warn_of()
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            var battle = Facing(Alertness.Combat, seed, 14);
            battle.Commit(new EndTurnOrder());
            while (battle.Active!.Side == Side.Hostile && battle.Phase != Phase.Over)
            {
                if (battle.Window is not null) { QuietTests.Settle(battle); continue; }
                battle.Commit(battle.Plan(new OverwatchOrder(270, 90)) is { Allowed: true } hold ? hold.Order : new EndTurnOrder());
            }

            if (battle.Phase == Phase.Over || battle.Everyone[1].Held is null) continue;
            var way = new MoveOrder(QuietTests.At(battle, 0, 6), Gait.Walk);
            Assert.Equal(1, Assert.Single(battle.Plan(way).Back).Enemy);
            Assert.NotNull(battle.Plan(way).Back[0].At);
            battle.Commit(way);
            QuietTests.Settle(battle, guards: ReactionAction.Fire);
            if (battle.Phase == Phase.Over || !battle.Everyone[0].InPlay) continue;
            Assert.Contains(battle.Log, e => e is ShotFired { Shooter: 1 });
            Assert.Equal(FiresBack.No, battle.View(Side.Player).MayFireBack(1));
            Assert.Empty(battle.Plan(new FireOrder(1, "Snap")).Back);
            return;
        }

        Assert.Fail("he never fired");
    }

    [Fact]
    public void Nobody_is_warned_of_who_would_learn_nothing_of_it()
    {
        // He looks away, and a few steps forty metres behind his back are nothing to him.
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new Point(0, 0), 90, Armoury.ServiceRifle), QuietTests.Guard(30, 0, 90) }, 1);
        CombatTests.Until(battle, 0);
        Assert.Empty(battle.Plan(new MoveOrder(QuietTests.At(battle, 3, 0), Gait.Crouched)).Back);
    }

    [Fact]
    public void A_silenced_kill_in_plain_view_of_his_mate_is_said_to_alert_the_mate_and_does()
    {
        var alerted = 0;
        for (var seed = 1; seed <= 8; seed++)
        {
            // The mate stands 20 m behind him and looks the same way: at his back.
            var battle = QuietTests.On(Plans.Empty(60), null, QuietTests.Ours(0, 0, 90), QuietTests.Guard(9, 0, 90), QuietTests.Guard(29, 0, 270, name: "Mate"), QuietTests.Guard(40, 0, 90, name: "Away"));
            QuietTests.Study(battle);
            QuietTests.Study(battle, 2);
            // With a turn behind him he has enough saved to snap off a round.
            CombatTests.Until(battle, 0);
            var shot = battle.Plan(new FireOrder(1, "Aimed", true));
            Assert.True(shot.Allowed, shot.Refusal);
            Assert.Contains(shot.Witnesses, w => w is { Enemy: 2, Sees: true, After: Rung.Alerted, IfLooking: false });
            Assert.DoesNotContain(shot.Witnesses, w => w.Enemy == 3 && w.After >= Rung.Alerted);
            Assert.Contains(shot.Back, b => b.Enemy == 2);
            battle.Commit(shot.Order);
            if (!battle.Everyone[1].Down) continue;
            alerted++;
            Assert.Equal(Alertness.Combat, battle.Everyone[2].Alertness);
        }

        Assert.True(alerted > 3, $"{alerted}");
    }

    [Fact]
    public void A_sentry_who_has_no_idea_of_us_is_not_said_to_fire_out_of_turn_before_he_has_noticed_somebody()
    {
        // In his view at 20 m: he stands a good way off before him, and he would notice.
        var battle = Facing(Alertness.Relaxed, 1, 30);
        Assert.Equal(FiresBack.No, battle.View(Side.Player).MayFireBack(1));
        var far = battle.Plan(new MoveOrder(QuietTests.At(battle, 0, 4), Gait.Crouched));
        Assert.Empty(far.Back);
        var near = battle.Plan(new MoveOrder(QuietTests.At(battle, 14, 0), Gait.Walk));
        Assert.Contains(near.Witnesses, w => w is { Enemy: 1 });
        Assert.All(near.Back, b => Assert.True(b.IfHeNotices));
        Assert.All(Facing(Alertness.Combat, 1).Plan(new FireOrder(1, "Snap")).Back, b => Assert.False(b.IfHeNotices));
    }

    [Fact]
    public void Whoever_a_grenade_hurts_or_bursts_beside_is_said_to_answer_with_a_snap_shot()
    {
        var battle = Facing(Alertness.Alert, 1, 16);
        foreach (var off in new[] { 2.0, 5 })
        {
            var toss = battle.Plan(new ThrowOrder(QuietTests.At(battle, 16, off)));
            Assert.True(toss.Allowed, toss.Refusal);
            if (toss.Blast!.Victims.Any(v => v.Soldier == 1 && v.DownChance > 0.995)) continue;
            var back = Assert.Single(toss.Back);
            Assert.True(back is { Enemy: 1, IfHeNotices: false, Mode.Name: "Snap" }, $"{back}");
        }
    }

    // ---- the station ----

    [Fact]
    public void Nobody_who_knows_of_a_man_down_calms_down_again_and_who_only_saw_a_shape_does()
    {
        foreach (var lost in new[] { true, false })
        {
            var battle = QuietTests.On(Plans.Empty(80), null, QuietTests.Ours(-50, 0, 90), QuietTests.Guard(20, 0, 90), QuietTests.Guard(24, 0, 90, Alertness.Alert, "Mate"));
            if (lost) battle.Everyone[2].Shaken = true;
            for (var turn = 0; turn < 8; turn++)
            {
                battle.Commit(new EndTurnOrder());
                QuietTests.Settle(battle);
                while (battle.Active!.Side == Side.Hostile) battle.Commit(new EndTurnOrder());
            }

            Assert.Equal(lost ? Alertness.Alert : Alertness.Wary, battle.Everyone[2].Alertness);
        }
    }

    /// <summary>A night on which one of ours puts the sentry at the gate down from cover and then nobody does anything more.</summary>
    private static (Rehearsal Play, int Down) AManDown(int seed)
    {
        var station = Outpost.Build();
        var roster = OutpostRoster.Build(station, seed, force: Force.Trainees).Select(e => e.Name switch
        {
            "Vasik" => e with { Stats = e.Stats with { HitPoints = 1 } },
            "Lindqvist" => e with { At = new Point(-9.5, 34.6) },
            _ => e.Side == Side.Player ? e with { At = new Point(-51 + (e.Name[0] % 4), 42 - (e.Name[0] % 3)) } : e,
        }).ToList();
        var victim = roster.FindIndex(e => e.Name == "Vasik");
        var squad = new Puppet().Do("Lindqvist", 2, new StanceOrder(Stance.Standing), new FireOrder(victim, "Aimed"), new StanceOrder(Stance.Crouching));
        var play = new Rehearsal(station, roster, squad, new HostileMind(seed), seed, roundLimit: 9);
        return (play, play.Battle.Everyone[victim].Down ? 2 : 0);
    }

    [Fact]
    public void With_a_man_down_the_officer_sends_those_who_are_free_and_has_the_alarm_raised_within_about_three_rounds_though_nobody_calls_again()
    {
        var (nights, sent) = (0, 0);
        for (var seed = 1; seed <= 12; seed++)
        {
            var (play, down) = AManDown(seed);
            if (down == 0) continue;
            nights++;
            var known = play.Battle.Log.OfType<WordPassed>().Where(w => w.Topic == Topic.ManDown).Select(w => w.At).DefaultIfEmpty(-1).First();
            Assert.True(known >= 0 || play.Battle.Mission.AlarmRaised, $"night {seed}: nobody said that he is down");
            var round = 0;
            int? told = null, alarm = null;
            foreach (var e in play.Battle.Log)
            {
                if (e is SideTurnBegan t) round = t.Round;
                if (e is WordPassed { Topic: Topic.ManDown }) told ??= round;
                if (e is AlarmRaised) alarm ??= round;
            }

            Assert.True(alarm <= (told ?? 2) + 4, $"night {seed}: told in round {told}, alarm in {alarm}");
            if (play.Hostile.Trace.Thoughts.Any(t => t.Reason.Contains("sending"))) sent++;
            Assert.DoesNotContain(play.Battle.Everyone, s => s is { Side: Side.Hostile, InPlay: true, Shaken: true, Alertness: < Alertness.Alert });
        }

        Assert.True(nights > 4 && sent > nights / 2, $"{nights} {sent}");
    }

    [Fact]
    public void A_suspicious_man_looks_for_one_round_at_most_and_then_goes_to_see()
    {
        var looked = 0;
        var stood = new List<string>();
        for (var seed = 1; seed <= 8; seed++)
        {
            // At the far edge of what the sentry by the cooler can notice, in plain view, and there he stays.
            var play = MindsBehaviourTests.With(seed, 10, new Puppet().Do("Reyes", 1, new StanceOrder(Stance.Standing)), ("Reyes", -20, -27));
            foreach (var his in play.Hostile.Trace.Thoughts.Where(t => t.Mood == "Suspicious").GroupBy(t => t.Name))
            {
                looked++;
                var still = his.GroupBy(t => t.Round).Where(r => !r.Any(t => t.Order.Contains("to ("))).Select(r => r.Key).ToList();
                foreach (var r in still.Where(r => still.Contains(r + 1) && still.Contains(r + 2))) stood.Add($"night {seed}: {his.Key} from round {r}");
            }
        }

        Assert.True(looked > 0);
        Assert.Empty(stood);
    }
}
