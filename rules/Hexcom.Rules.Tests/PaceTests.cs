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
    public void A_metre_at_a_run_costs_two_thirds_of_one_at_a_walk_and_crouched_it_costs_nine()
    {
        var view = Alone().View(Side.Player);
        double Metre(Gait gait)
        {
            var plan = view.Plan(new MoveOrder(new Point(0, 9).Hex(), gait));
            var steps = plan.Move!.Steps;
            return (double)(plan.Cost - plan.Move.StanceCost) / steps.Zip(steps.Skip(1), (a, b) => a.Spot.DistanceTo(b.Spot)).Sum();
        }

        Assert.Equal(6.5 * 2 / 3, Metre(Gait.Run), 0.2);
        Assert.Equal(6.5, Metre(Gait.Walk), 0.2);
        Assert.Equal(9, Metre(Gait.Crouched), 0.3);
    }

    [Fact]
    public void With_the_core_in_his_arms_he_walks_and_cannot_run()
    {
        OrderPlan To(Gait gait, bool core)
        {
            var battle = Alone();
            battle.Everyone[0].CarriesCore = core;
            return battle.Plan(new MoveOrder(new Point(0, 9).Hex(), gait));
        }

        Assert.True(To(Gait.Run, false).Cost < 0.7 * To(Gait.Walk, false).Cost);
        Assert.True(To(Gait.Walk, true).Allowed && To(Gait.Crouched, true).Allowed);
        Assert.Equal("Cannot run with the core", To(Gait.Run, true).Refusal);
    }

    [Fact]
    public void After_a_run_there_is_no_aimed_shot_that_turn_and_the_others_are_as_good_as_ever()
    {
        Battle After(Gait gait)
        {
            var battle = Facing();
            var plan = battle.Commit(new MoveOrder(Aside(battle), gait));
            Assert.Equal(gait == Gait.Run ? "Running: heard to 12 m, no aimed shot this turn" : null, plan.Running);
            Assert.DoesNotContain(plan.Move!.Shots, s => gait == Gait.Run && s.Mode.Careful);
            while (battle.Phase == Phase.Reaction)
                foreach (var o in battle.Window!.Open.ToList()) battle.Answer(o.Reactor, o.Options.First(x => x.Action == ReactionAction.Hold));
            return battle;
        }

        var (walked, ran) = (After(Gait.Walk), After(Gait.Run));
        Assert.Equal(walked.Plan(new FireOrder(1)).Shot!.Chance, ran.Plan(new FireOrder(1)).Shot!.Chance, 0.02);
        Assert.NotEqual("No aimed shot after a run", walked.Plan(new FireOrder(1, "Aimed")).Refusal);
        Assert.Equal("No aimed shot after a run", ran.Plan(new FireOrder(1, "Aimed")).Refusal);
        ran.Commit(new EndTurnOrder());
        CombatTests.Until(ran, 0);
        Assert.Equal(100, ran.Active!.Ap);
        Assert.NotEqual("No aimed shot after a run", ran.Plan(new FireOrder(1, "Aimed")).Refusal);
    }

    [Fact]
    public void Somebody_who_runs_is_harder_to_hit_than_somebody_who_walks()
    {
        var battle = Facing();
        double At(Gait? goes) => battle.Shot(battle.Field, battle.Everyone[1], battle.Everyone[1].Where, Stance.Standing, battle.Everyone[0], battle.Everyone[0].Where, Stance.Standing, battle.Everyone[1].Weapon.Mode("Standard")!, goes: goes).Chance;
        Assert.Equal(0.10, At(null) - At(Gait.Walk), 6);
        Assert.Equal(0.10, At(Gait.Walk) - At(Gait.Run), 6);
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

    [Fact]
    public void Somebody_right_behind_a_door_is_found_by_opening_it_and_the_way_is_not_tried_again_for_nothing()
    {
        var site = Plans.Empty(40, new Wall("n", new(3, -30), new(3, -0.7), 2.5), new Wall("s", new(3, 0.7), new(3, 30), 2.5)) with { Doors = new[] { new Door("d", new(3, -0.7), new(3, 0.7)) } };
        var battle = new Battle(site, new[] { Rosters.Ours(new(0, 0), 90), Rosters.Theirs(new(3.6, 0), 90) }, 1);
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
