using System;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Tests;

/// <summary>Leaning out by order: what he sees by it, what shows of him, what it costs and what ends it.</summary>
public class PeekTests
{
    /// <summary>He stands close behind a wall that ends a little to his right, looking along it to the north; the other is beyond, where only a look past the corner finds him.</summary>
    private static Battle Corner(double facing = 0, Alertness theirs = Alertness.Relaxed, double theyFace = 0)
        => new(Plans.Empty(30, new Wall("w", new(-12, -0.6), new(0.45, -0.6), 3)),
            new[] { Rosters.Ours(new(0, 0), facing, initiative: 40), Rosters.Theirs(new(-2, -12), theyFace, alertness: theirs) }, 1);

    private static double Seen(Battle battle, int by, int whom)
        => battle.Field.Exposure(battle.Everyone[by].Where, battle.Everyone[by].Stance, battle.Everyone[whom].Where, battle.Everyone[whom].Stance);

    /// <summary>He takes his time over it, and nobody does anything about it.</summary>
    private static void LooksAbout(Battle battle)
    {
        for (var i = 0; i < 8; i++)
        {
            battle.Commit(new TurnOrder(i % 2 == 0 ? 325 : 15));
            while (battle.Phase == Phase.Reaction)
                foreach (var o in battle.Window!.Open.ToList()) battle.Answer(o.Reactor, o.Options.First(x => x.Action == ReactionAction.Hold));
        }
    }

    [Fact]
    public void Leaning_out_past_a_corner_he_sees_who_is_behind_it_and_shows_no_more_than_his_head()
    {
        var battle = Corner();
        Assert.Equal(0, Seen(battle, 0, 1));
        Assert.Equal(0, Seen(battle, 1, 0));
        var plan = battle.Commit(new LeanOrder(Hand.Right));
        Assert.True(plan.Allowed, plan.Refusal);
        Assert.Equal(3, plan.Cost);
        Assert.Equal(plan.Eyes, battle.Everyone[0].Lean);
        Assert.InRange(battle.Everyone[0].Lean!.Value.Y, 1.6, 1.7);
        Assert.True(Seen(battle, 0, 1) > 0.9);
        Assert.Equal(Leaning.Shows, Seen(battle, 1, 0), 3);
        Assert.Equal(battle.Field.Stand(battle.Everyone[0].Hex), battle.Field.Stand(battle.Everyone[0].Where));

        Assert.Equal(0, battle.Commit(new LeanOrder(Hand.Right, 0)).Cost);
        Assert.Null(battle.Everyone[0].Lean);
        Assert.Equal(0, Seen(battle, 0, 1));
        Assert.Equal(0, Seen(battle, 1, 0));
    }

    [Fact]
    public void What_he_sees_leaning_does_not_hang_on_the_way_he_looked_as_he_leaned_out()
    {
        // Out to the right as he looks north, and then he turns his eyes about.
        var battle = Corner();
        battle.Commit(new LeanOrder(Hand.Right));
        LooksAbout(battle);
        Assert.NotNull(battle.Everyone[0].Lean);
        Assert.Contains(battle.View(Side.Player).ContactsOf(0), c => c.Subject == 1 && c.InView);
    }

    [Fact]
    public void It_costs_each_time_he_goes_out_and_nothing_to_stay_to_go_further_or_to_go_back()
    {
        var battle = Corner();
        int Cost(Order order)
        {
            var before = battle.Active!.Ap;
            var plan = battle.Commit(order);
            Assert.True(plan.Allowed, plan.Refusal);
            Assert.Equal(before - plan.Cost, battle.Active!.Ap);
            return plan.Cost;
        }

        Assert.Equal("He is not leaning", battle.Plan(new LeanOrder(Hand.Right, 0)).Refusal);
        Assert.Equal(3, Cost(new LeanOrder(Hand.Right, 0.25)));
        var quarter = battle.Everyone[0].Lean!.Value;
        Assert.Equal("He is there already", battle.Plan(new LeanOrder(Hand.Right, 0.3)).Refusal);
        Assert.Equal(0, Cost(new LeanOrder(Hand.Right, 1)));
        var feet = Body.Eye(battle.Field.Stand(battle.Everyone[0].Hex), Stance.Standing);
        Assert.Equal(4, feet.DistanceTo(battle.Everyone[0].Lean!.Value) / feet.DistanceTo(quarter), 2);
        Assert.Equal(0, Cost(new LeanOrder(Hand.Right, 0)));
        Assert.Equal(3, Cost(new LeanOrder(Hand.Right)));
        Assert.Equal(3, Cost(new LeanOrder(Hand.Left)));
    }

    [Fact]
    public void Walking_crouching_and_the_end_of_his_turn_take_him_back_first()
    {
        foreach (var order in new Order[] { new StrideOrder(180), new MoveOrder(new Point(0, 3).Hex()), new StanceOrder(Stance.Crouching), new EndTurnOrder(), new OverwatchOrder(180, 60) })
        {
            var battle = Corner();
            battle.Commit(new LeanOrder(Hand.Right));
            Assert.True(battle.Commit(order).Allowed);
            Assert.Null(battle.Everyone[0].Lean);
            var back = battle.Log.OfType<Leaned>().Single(l => l.Eyes is null);
            Assert.All(battle.Log.Where(e => e is Stepped or StanceChanged or TurnEnded), e => Assert.True(e.Index > back.Index));
        }
    }

    [Fact]
    public void Without_a_corner_he_leans_a_little_aside_as_far_as_there_is_room()
    {
        var open = new Battle(Plans.Empty(20), new[] { Rosters.Ours(new(0, 0), 0, initiative: 40), Rosters.Theirs(new(15, 15), 90) }, 1);
        open.Commit(new LeanOrder(Hand.Left));
        Assert.Equal(-0.3, open.Everyone[0].Lean!.Value.X, 3);
        Assert.Equal(0, open.Everyone[0].Lean!.Value.Z, 3);

        // A long wall close by his left shoulder.
        var close = new Battle(Plans.Empty(20, new Wall("w", new(-0.36, -9), new(-0.36, 9), 3, Thickness: 0.1)), new[] { Rosters.Ours(new(0, 0), 0, initiative: 40), Rosters.Theirs(new(15, 15), 90) }, 1);
        close.Commit(new LeanOrder(Hand.Left));
        Assert.InRange(close.Everyone[0].Lean!.Value.X, -0.25, -0.05);
    }

    [Fact]
    public void Leaning_out_he_can_be_noticed_and_be_shot_at_and_he_can_shoot()
    {
        double sure = 0;
        for (var seed = 1; seed <= 10; seed++)
        {
            var battle = Corner(theirs: Alertness.Alert, theyFace: 170);
            var before = battle.ContactsOf(battle.Everyone[1]).Sum(c => c.Certainty);
            battle.Commit(new LeanOrder(Hand.Right));
            LooksAbout(battle);
            sure += battle.ContactsOf(battle.Everyone[1]).Sum(c => c.Certainty) - before;
        }

        Assert.True(sure > 0);
        var him = Corner(facing: 0);
        him.Commit(new LeanOrder(Hand.Right));
        LooksAbout(him);
        var shot = him.Plan(new FireOrder(1, him.Everyone[0].Weapon.Modes[0].Name));
        Assert.True(shot.Allowed, shot.Refusal);
        him.Commit(new FireOrder(1, him.Everyone[0].Weapon.Modes[0].Name));
        Assert.NotNull(him.Everyone[0].Lean);
        Assert.All(him.Log.OfType<ShotFired>().Where(s => s.Shooter == 0), s => Assert.True(s.Leaning));
    }
}
