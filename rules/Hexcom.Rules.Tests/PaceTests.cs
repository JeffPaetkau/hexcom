using System;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Tests;

/// <summary>How somebody goes: at a walk, at a run or crouched, and what each costs him besides points.</summary>
public class PaceTests
{
    private static Battle Alone()
    {
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(0, 0)), Rosters.Theirs(new(50, 50)) }, 1);
        CombatTests.Until(battle, 0);
        return battle;
    }

    /// <summary>One of ours with one of theirs in view, 25 m off, who knows nothing.</summary>
    private static Battle Facing()
    {
        var battle = Rosters.Duel(25, Alertness.Relaxed);
        CombatTests.Until(battle, 0);
        return battle;
    }

    /// <summary>Three metres to the side, so that he is as far from the other as before.</summary>
    private static Hex Aside(Battle battle)
    {
        var (me, other) = (battle.Everyone[0].Hex.Point(), battle.Everyone[1].Hex.Point());
        return battle.Field.Nearest(new Point(me.X - 3 * (other.Z - me.Z) / 25, me.Z + 3 * (other.X - me.X) / 25))!.Value;
    }

    private static Hex Near(Battle battle, double x, double y) => battle.Field.Nearest(new Point(x, y))!.Value;

    [Fact]
    public void A_metre_costs_six_at_a_run_six_and_a_half_at_a_walk_and_nine_crouched()
    {
        var view = Alone().View(Side.Player);
        double Metre(Gait gait)
        {
            var plan = view.Plan(new MoveOrder(new Point(0, 9).Hex(), gait));
            var steps = plan.Move!.Steps;
            return (double)(plan.Cost - plan.Move.StanceCost) / steps.Zip(steps.Skip(1), (a, b) => a.Spot.DistanceTo(b.Spot)).Sum();
        }

        Assert.Equal(6, Metre(Gait.Run), 0.2);
        Assert.Equal(6.5, Metre(Gait.Walk), 0.2);
        Assert.Equal(9, Metre(Gait.Crouched), 0.3);
    }

    [Fact]
    public void After_a_run_his_next_shot_that_turn_is_worse_and_the_one_after_is_not_worse_for_it()
    {
        double Chance(Gait gait, out Battle battle, out ShotPlan shot)
        {
            battle = Facing();
            battle.Commit(new MoveOrder(Aside(battle), gait));
            while (battle.Phase == Phase.Reaction)
                foreach (var o in battle.Window!.Open.ToList()) battle.Answer(o.Reactor, o.Options.First(x => x.Action == ReactionAction.Hold));
            shot = battle.View(Side.Player).Plan(new FireOrder(1, "Snap")).Shot!;
            return shot.Chance;
        }

        var walked = Chance(Gait.Walk, out _, out var calm);
        var ran = Chance(Gait.Run, out var battle, out var shot);
        Assert.Equal(battle.Rules.Paces.OutOfBreath, walked - ran, 0.02);
        Assert.True(shot.Winded && !calm.Winded);
        Assert.StartsWith("Out of breath", shot.Worse);
        battle.Commit(new FireOrder(1, "Snap"));
        Assert.False(battle.Everyone[0].Winded);
    }

    [Fact]
    public void The_forecast_of_a_run_counts_the_breath_it_takes()
    {
        var battle = Facing();
        double After(Gait gait) => battle.View(Side.Player).Plan(new MoveOrder(Aside(battle), gait)).Move!.Shots.Single().Chance;
        Assert.True(After(Gait.Walk) - After(Gait.Run) > 0.1);
    }

    [Fact]
    public void Who_has_run_keeps_less_for_acting_out_of_turn_and_the_plan_says_so()
    {
        int Kept(Gait gait)
        {
            var battle = Alone();
            var plan = battle.Commit(new MoveOrder(new Point(0, 4).Hex(), gait));
            battle.Commit(new EndTurnOrder());
            var kept = battle.Log.OfType<TurnEnded>().Last(e => e.Soldier == 0).Banked;
            Assert.Equal(plan.BankAfter, kept);
            return kept;
        }

        Assert.True(Kept(Gait.Run) < Kept(Gait.Walk) * 0.7);
    }

    [Theory]
    [InlineData(Gait.Run, 8, true)]
    [InlineData(Gait.Walk, 8, false)]
    [InlineData(Gait.Walk, 4, true)]
    [InlineData(Gait.Crouched, 4, false)]
    public void A_run_is_heard_twice_as_far_as_a_walk_and_a_crouched_man_hardly_at_all(Gait gait, double metres, bool heard)
    {
        // Behind his back, and no nearer than that at any time.
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(-4, -metres)), Rosters.Theirs(new(0, 0), 180, alertness: Alertness.Wary) }, 1);
        CombatTests.Until(battle, 0);
        Assert.True(battle.Commit(new MoveOrder(Near(battle, 4, -metres), gait)).Allowed);
        Assert.Equal(heard, battle.Log.OfType<ContactChanged>().Any(c => c.Observer == 1 && c.Contact.How == LearnedBy.Sound));
    }

    [Theory]
    [InlineData(Gait.Run, 14, 80)]
    [InlineData(Gait.Run, 9, 100)]
    [InlineData(Gait.Walk, 13, 100)]
    public void A_long_run_costs_points_next_turn_and_says_so_before_and_after_and_a_dash_does_not(Gait gait, double metres, int next)
    {
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(0, 0)), Rosters.Theirs(new(50, 50)) }, 1);
        CombatTests.Until(battle, 0);
        var plan = battle.Commit(new MoveOrder(Near(battle, 0, metres), gait));
        Assert.True(plan.Allowed, plan.Refusal);
        Assert.Equal(100 - next, plan.TiresBy);
        Assert.Equal((100 - next, 0), (battle.View(Side.Player).TiresBy(battle.Active!), battle.Active!.TiredBy));
        CombatTests.Until(battle, 1);
        CombatTests.Until(battle, 0);
        Assert.Equal((next, 100 - next), (battle.Active!.Ap, battle.Active.TiredBy));
        Assert.Equal(0, battle.View(Side.Player).TiresBy(battle.Active));
        CombatTests.Until(battle, 1);
        CombatTests.Until(battle, 0);
        Assert.Equal(100, battle.Active!.Ap);
    }

    [Theory]
    [InlineData(-20, 34, -1, 0)]
    [InlineData(-38, -30, 0, 1)]
    [InlineData(48, -32, -1, 1)]
    public void Step_by_step_over_rising_ground_he_is_warned_of_a_long_run_once_and_at_the_step_that_does_it(double x, double z, int q, int r)
    {
        var battle = new Battle(Rosters.Station, new[] { Rosters.Ours(new(x, z)), Rosters.Theirs(new(-20, 1)) }, 1);
        CombatTests.Until(battle, 0);
        int steps = 0, warned = 0;
        while (true)
        {
            var me = battle.Active!;
            var before = battle.View(Side.Player).TiresBy(me);
            var next = new[] { new Hex(me.Hex.Q + q, me.Hex.R + r), new Hex(me.Hex.Q - q, me.Hex.R - r) }.Select(h => battle.Plan(new MoveOrder(h, Gait.Run))).FirstOrDefault(p => p.Allowed);
            if (next is null) break;
            battle.Commit(next.Order);
            steps++;
            if (next.TiresBy > 0) warned++;
            Assert.Equal(battle.View(Side.Player).TiresBy(me) - before, next.TiresBy);
        }

        Assert.True(steps > 12, $"{steps} steps");
        Assert.Equal(1, warned);
    }

    [Fact]
    public void Somebody_right_behind_a_door_is_found_by_opening_it_and_the_way_is_not_tried_again_for_nothing()
    {
        var site = Plans.Empty(40, new Wall("n", new(3, -30), new(3, -0.7), 2.5), new Wall("s", new(3, 0.7), new(3, 30), 2.5)) with { Doors = new[] { new Door("d", new(3, -0.7), new(3, 0.7)) } };
        var battle = new Battle(site, new[] { Rosters.Ours(new(0, 0), 90, initiative: 40), Rosters.Theirs(new(3.6, 0), 90, initiative: 1) }, 1);
        CombatTests.Until(battle, 0);
        var beyond = new MoveOrder(Near(battle, 7, 0), Gait.Run);
        Assert.True(battle.Commit(beyond).Allowed);
        battle.AnswerSuggested();
        Assert.True(battle.Field.IsOpen("d"));
        Assert.True(battle.View(Side.Player).ContactOn(1) is { InView: true });
        Assert.True(battle.Everyone[0].Hex.Point().X < 3);
        var left = battle.Everyone[0].Ap;
        Assert.InRange(left, 60, 95);
        Assert.False(battle.Plan(beyond) is { Allowed: true, Move.Steps: var way } && way.Any(p => p.Hex == battle.Everyone[1].Hex));
    }

    [Fact]
    public void Told_to_keep_facing_he_steps_back_with_his_eyes_where_they_were()
    {
        var battle = Alone();
        battle.Commit(new TurnOrder(90));
        var before = battle.Everyone[0].Facing;
        var back = new MoveOrder(new Point(-3, 0).Hex(), KeepFacing: true);
        Assert.Equal(before, battle.View(Side.Player).Plan(back).Move!.EndFacing);
        battle.Commit(back);
        Assert.Equal(before, battle.Everyone[0].Facing);
        Assert.Equal("He cannot run backwards", battle.View(Side.Player).Plan(new MoveOrder(new Point(-6, 0).Hex(), Gait.Run, KeepFacing: true)).Refusal);
    }
}
