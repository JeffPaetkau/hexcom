using System;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit;

namespace Hexcom.Rules.Tests;

/// <summary>Why something cannot be done, or is worse than it was, in words and numbers a screen can show.</summary>
public sealed class ReasonTests
{
    private static Hex At(double x, double z) => new Point(x, z).Hex();

    private static Battle With(params Wall[] walls)
    {
        var battle = new Battle(Plans.Empty(60, walls), new[] { Rosters.Ours(new(0, 0), 90) with { Grenades = 2, Smokes = 2 }, Rosters.Theirs(new(-40, 40), 270) }, 1);
        CombatTests.Until(battle, 0);
        return battle;
    }

    [Fact]
    public void Too_far_says_how_many_points_he_is_short_of_and_the_rest_of_the_way_costs_just_that()
    {
        var battle = With();
        var plan = battle.Plan(new MoveOrder(At(28, 0)));
        var far = plan.Far!;
        Assert.Equal((false, far.Cost, far.Short), (plan.Allowed, plan.Cost, plan.Short));
        Assert.Equal(battle.Active!.Ap + far.Short, far.Cost);
        Assert.Equal($"Too far by {far.Short} points", plan.Refusal);
        Assert.Null(far.By);
        Assert.InRange(far.Metres, 27, 31);

        // Walked as far as this turn's points go and then on, he is there for what was said, give or take the rounding.
        var spent = battle.Commit(new MoveOrder(far.Steps.Last(s => s.Tick <= battle.Active!.Ap).Hex)).Cost;
        CombatTests.Until(battle, 0);
        Assert.InRange(spent + battle.Plan(new MoveOrder(At(28, 0))).Cost, far.Cost - 2, far.Cost + 2);
    }

    [Fact]
    public void Behind_a_long_wall_it_says_which_way_round()
    {
        var plan = With(new Wall("fence-1", new(3, -14), new(3, 30), 2.5)).Plan(new MoveOrder(At(6, 0)));
        Assert.Equal($"Too far by {plan.Short} points: the way goes round by the fence", plan.Refusal);
        Assert.Equal("round by the fence", plan.Far!.By);
        Assert.True(plan.Far.Turning!.Value.Point().Z < -12);
    }

    [Fact]
    public void Where_no_way_goes_it_says_so_and_a_locked_door_is_named_as_the_reason()
    {
        Wall[] Box(double from) => new[]
        {
            new Wall("n", new(10, -5), new(20, -5), 3), new Wall("e", new(20, -5), new(20, 5), 3), new Wall("s", new(20, 5), new(10, 5), 3), new Wall("w", new(10, -5), new(10, from), 3), new Wall("v", new(10, 0.8), new(10, 5), 3),
        };

        var shut = With(Box(0.8)).Plan(new MoveOrder(At(15, 0)));
        Assert.Equal("There is no way there", shut.Refusal);
        Assert.Null(shut.Far);

        var site = Plans.Empty(60, Box(-0.8)) with { Doors = new[] { new Door("d", new(10, -0.8), new(10, 0.8), Locked: true) } };
        var battle = new Battle(site, new[] { Rosters.Ours(new(0, 0), 90), Rosters.Theirs(new(-40, 40), 270) }, 1);
        CombatTests.Until(battle, 0);
        Assert.Equal("The only way there is through a locked door", battle.Plan(new MoveOrder(At(15, 0))).Refusal);
    }

    [Theory]
    [InlineData(GrenadeKind.Frag)]
    [InlineData(GrenadeKind.Smoke)]
    public void A_throw_from_where_he_means_to_go_is_judged_as_it_will_be_when_he_is_there(GrenadeKind kind)
    {
        // Too high to throw over: from where he is a wall stops it, from past its end none does.
        var battle = With(new Wall("w", new(3, -30), new(3, 4), 12));
        var (me, view) = (battle.Active!, battle.View(Side.Player));
        Hex there = At(0, 7), aim = At(12, 2);
        Assert.Equal("A wall is in the way", view.ThrowFrom(me, me.Hex, me.Stance, aim, kind).Refusal);
        Assert.Equal("A wall is in the way", view.ThrowFrom(me, At(0, -6), Stance.Standing, aim, kind).Refusal);

        var before = view.ThrowFrom(me, there, Stance.Standing, aim, kind);
        Assert.True(before.Allowed, before.Refusal);
        Assert.True(view.ThrowFrom(me, there, Stance.Crouching, aim, kind).ApAfter < before.ApAfter);
        Assert.True(battle.Commit(new MoveOrder(there)).Allowed);
        var after = battle.Plan(new ThrowOrder(aim, kind));
        Assert.Equal((after.Cost, after.ApAfter, after.BankAfter, after.Throw, after.Warning), (before.Cost, before.ApAfter, before.BankAfter, before.Throw, before.Warning));
        Assert.Equal((after.Blast?.Landings ?? after.Smoke!.Landings).ToList(), (before.Blast?.Landings ?? before.Smoke!.Landings).ToList());
        Assert.Equal(after.Blast?.Victims.ToList(), before.Blast?.Victims.ToList());

        // Where he cannot be this turn, that is the reason.
        var far = view.ThrowFrom(me, At(30, 30), Stance.Standing, aim, kind);
        Assert.StartsWith("Too far by", far.Refusal);
        Assert.NotNull(far.Far);
        Assert.StartsWith("Too far to throw by 5 m", battle.Plan(new ThrowOrder(At(0, 37), kind)).Refusal);
    }

    [Fact]
    public void Every_further_shot_in_a_turn_says_how_much_worse_it_is_for_those_before()
    {
        var battle = Rosters.Duel(14, ourWeapon: Armoury.ServiceRifle);
        CombatTests.Until(battle, 0);
        ShotPlan Snap() => battle.Plan(new FireOrder(1, "Snap")).Shot!;
        var fresh = Snap();
        Assert.Equal((0, 0.0, null), (fresh.Earlier, fresh.WorseBy, fresh.Worse));

        battle.Commit(new ThrowOrder(At(-14, 0)));
        battle.AnswerSuggested();
        var second = Snap();
        Assert.Equal((1, "Second attack this turn: 20 points worse"), (second.Earlier, second.Worse));
        Assert.Equal(fresh.Chance, second.Chance + second.WorseBy, 6);

        battle.Commit(new FireOrder(1, "Snap"));
        battle.AnswerSuggested();
        if (!battle.Everyone[1].InPlay || battle.Active!.Id != 0) return;
        var third = Snap();
        Assert.Equal(2, third.Earlier);
        Assert.StartsWith("Third attack this turn: ", third.Worse);
    }
}
