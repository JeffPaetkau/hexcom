using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Tests;

/// <summary>One of ours walked by hand: to any spot, at any angle, a piece at a time.</summary>
public class ByHandTests
{
    private static Battle Alone(params Wall[] walls)
        => new(Plans.Empty(30, walls), new[] { Rosters.Ours(new(0, 0), 0, initiative: 40), Rosters.Theirs(new(28, 28), 90) }, 1);

    private static Spot Feet(Battle battle, int who = 0) => battle.Field.Stand(battle.Everyone[who].Where);

    /// <summary>Walk so far in pieces of a length. What it cost.</summary>
    private static int Walk(Battle battle, double bearing, double metres, double piece, Gait gait = Gait.Walk)
    {
        var points = battle.Active!.Ap;
        for (var i = 0; i < Math.Round(metres / piece); i++)
        {
            var plan = battle.Commit(new StrideOrder(bearing, piece, gait));
            Assert.True(plan.Allowed, plan.Refusal);
        }

        return points - battle.Active.Ap;
    }

    [Fact]
    public void At_any_angle_he_pays_for_the_metres_he_goes_however_many_orders_it_takes()
    {
        foreach (var gait in new[] { Gait.Walk, Gait.Run })
        foreach (var bearing in new[] { 0.0, 17, 30, 95, 201.5 })
        {
            var costs = new[] { 1, 0.5, 0.25, 0.1 }.Select(piece =>
            {
                var battle = Alone();
                var from = Feet(battle).Plan;
                var cost = Walk(battle, bearing, 9, piece, gait);
                Assert.InRange(from.DistanceTo(Feet(battle).Plan), 8.99, 9.01);
                Assert.InRange(Bearing.Apart(Bearing.Of(from, Feet(battle).Plan)!.Value, bearing), 0, 0.1);
                return cost;
            }).ToList();
            Assert.All(costs, c => Assert.InRange(c, 9 * 5 * battleRate(gait) - 1, 9 * 5 * battleRate(gait) + 1));
        }

        static double battleRate(Gait gait) => RuleBook.Default.Moving.At(gait);
    }

    [Fact]
    public void Order_after_order_is_one_walk_which_a_halt_or_anything_else_ends()
    {
        var battle = Alone();
        Assert.Equal("He is not walking", battle.Plan(new HaltOrder()).Refusal);
        Walk(battle, 40, 2, 0.25);
        Assert.Empty(battle.Log.OfType<MoveEnded>());
        var steps = battle.Log.OfType<Stepped>().ToList();
        Assert.Equal(8, steps.Count);
        Assert.All(steps, s => Assert.True(s.Free));
        for (var i = 1; i < steps.Count; i++) Assert.Equal(steps[i - 1].ToSpot, steps[i].FromSpot);

        var points = battle.Active!.Ap;
        Assert.True(battle.Commit(new HaltOrder()).Allowed);
        Assert.Equal(points, battle.Active.Ap);
        Assert.Single(battle.Log.OfType<MoveEnded>());
        Walk(battle, 40, 0.5, 0.25);
        battle.Commit(new TurnOrder(100));
        Assert.Equal(2, battle.Log.OfType<MoveEnded>().Count());
    }

    [Fact]
    public void Along_a_wall_he_slides_and_pays_for_what_he_slides()
    {
        // A wall across his way, met at forty degrees off square.
        var battle = Alone(new Wall("w", new(-20, -2), new(20, -2), 3));
        var from = Feet(battle);
        var cost = Walk(battle, 40, 6, 0.25);
        var to = Feet(battle);
        Assert.InRange(to.Z, -1.65, -1.5);
        Assert.InRange(to.X - from.X, 3.5, 5);
        Assert.InRange(cost, 5 * 1.3 * 4, 5 * 1.3 * 5.2);
        Assert.Equal("Something is in the way", battle.Plan(new StrideOrder(0)).Refusal);
    }
}
