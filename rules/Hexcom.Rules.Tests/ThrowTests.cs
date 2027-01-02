using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit;

namespace Hexcom.Rules.Tests;

/// <summary>Grenades and smoke past a corner, over what is close by and under a roof: where they leave the hand and how high they go.</summary>
public sealed class ThrowTests
{
    /// <summary>A wall to the east of him, whose end is half a metre south of where he stands at the origin.</summary>
    private static Wall Corner(double height) => new("w", new(0.9, -30), new(0.9, 0.5), height);

    private static Hex At(double x, double z) => new Point(x, z).Hex();

    /// <summary>One of ours at a place, facing west and away from everything unless told otherwise, and a guard far off who takes no part.</summary>
    private static Battle Thrower(Site site, double x = 0, double z = 0, double face = 270, Stance stance = Stance.Standing, Alertness awake = Alertness.Alert, int seed = 1)
    {
        var battle = new Battle(site, new[]
        {
            Rosters.Ours(new(x, z), face, alertness: awake) with { Grenades = 2, Smokes = 2, Stance = stance }, Rosters.Theirs(new(-35, 35), 270, alertness: Alertness.Relaxed),
        }, seed);
        CombatTests.Until(battle, 0);
        return battle;
    }

    /// <summary>Where something thrown goes, from the hand to the ground.</summary>
    private static IEnumerable<Spot> Way(ThrowPlan arc, Spot to)
        => Enumerable.Range(0, 101).Select(i => i / 100.0).Select(t => arc.From.Towards(to, t) is var on ? on with { Y = on.Y + 4 * arc.Peak * t * (1 - t) } : default);

    [Theory]
    [InlineData(GrenadeKind.Frag, Stance.Standing)]
    [InlineData(GrenadeKind.Frag, Stance.Crouching)]
    [InlineData(GrenadeKind.Smoke, Stance.Standing)]
    [InlineData(GrenadeKind.Smoke, Stance.Crouching)]
    public void Beside_a_corner_he_leans_out_and_throws_past_it_whichever_way_he_faced(GrenadeKind kind, Stance stance)
    {
        for (var seed = 1; seed <= 25; seed++)
        {
            var battle = Thrower(Plans.Empty(40, Corner(9)), stance: stance, seed: seed);
            var plan = battle.Plan(new ThrowOrder(At(12, -4), kind));
            Assert.True(plan.Allowed, plan.Refusal);
            var arc = plan.Throw!;
            Assert.True(arc.Leans && arc.From.Z > 0.5 && arc.From.Plan.DistanceTo(new Point(0.9, 0.5)) < 0.5);
            var landings = plan.Blast?.Landings ?? plan.Smoke!.Landings;
            Assert.True(landings.Where(l => !l.FallsShort).Sum(l => l.Chance) > 0.95);

            battle.Commit(plan.Order);
            var thrown = battle.Log.OfType<GrenadeThrown>().Single();
            Assert.Equal((arc.From, arc.Peak, true, kind), (thrown.From, thrown.Peak, thrown.Leaning, thrown.Kind));
            Assert.Contains(landings, l => battle.Field.Stand(l.At) == thrown.To);
            Assert.True(thrown.To.X > 5);
        }
    }

    [Fact]
    public void From_his_own_feet_if_that_goes_and_higher_over_what_is_close_before_he_leans()
    {
        var open = Thrower(Plans.Empty(40)).Plan(new ThrowOrder(At(12, -4))).Throw!;
        Assert.Equal((new Spot(0, Body.EyeHeight(Stance.Standing), 0), 3.0, false), (open.From, open.Peak, open.Leans));

        var over = Thrower(Plans.Empty(40, Corner(3))).Plan(new ThrowOrder(At(12, -4))).Throw!;
        Assert.True(over is { Leans: false, Peak: > 3 });
        Assert.All(Way(over, new Spot(12, 0, -4)).Where(s => s.X is > 0.75 and < 1.05), s => Assert.True(s.Y > 2.9));
    }

    [Fact]
    public void Away_from_the_corner_and_behind_a_wall_without_an_end_it_is_refused_and_says_why()
    {
        Assert.Equal("A wall is in the way", Thrower(Plans.Empty(40, Corner(9)), x: -4, z: -4).Plan(new ThrowOrder(At(9, -8))).Refusal);
        var shut = Thrower(Plans.Empty(40, new Wall("w", new(0.9, -30), new(0.9, 30), 9))).Plan(new ThrowOrder(At(12, -4)));
        Assert.Equal("A wall is in the way", shut.Refusal);
        Assert.Null(shut.Throw);
        Assert.Equal("The energy fence stops it", Thrower(Plans.Empty(40, new Wall("w", new(0.9, -30), new(0.9, 30), 9, Matter.Field))).Plan(new ThrowOrder(At(12, -4))).Refusal);
    }

    [Fact]
    public void Under_a_roof_it_stays_under_it_and_none_goes_in_or_out_through_one()
    {
        // A hall with a passage off it, and a way out at its west end only.
        const double roof = 3;
        var outline = new Point[] { new(-3, -10), new(16, -10), new(16, 4), new(-3, 4) };
        var walls = new[]
        {
            new Wall("n", new(-3, -10), new(16, -10), roof), new Wall("e", new(16, -10), new(16, 4), roof), new Wall("s", new(16, 4), new(-3, 4), roof), new Wall("in", new(0.9, -10), new(0.9, 0.5), roof),
        };
        var site = Plans.Empty(40, walls) with { Buildings = new[] { new Building("b", "Hall", outline, roof) } };
        var plan = Thrower(site).Plan(new ThrowOrder(At(11, -4)));
        Assert.True(plan.Allowed, plan.Refusal);
        Assert.True(plan.Throw is { Leans: true, Peak: < 3 });
        Assert.All(Way(plan.Throw!, new Spot(11, 0, -4)), s => Assert.True(s.Y < roof));

        // The roof stops what goes high and the wall what goes flat: it is the wall he has before him.
        Assert.Equal("A wall is in the way", Thrower(site).Plan(new ThrowOrder(At(6, 12))).Refusal);
        Assert.False(Thrower(site, x: 6, z: 12).Plan(new ThrowOrder(At(6, 0))).Allowed);
        Assert.False(Thrower(site, x: -9, z: -8).Plan(new ThrowOrder(At(9, -8))).Allowed);
    }

    [Fact]
    public void He_can_be_told_how_high_to_throw_of_the_ways_that_go_and_it_flies_so()
    {
        var at = At(12, -4);
        Assert.Equal(new[] { 0.4, 1, 2, 3, 5, 7 }, Thrower(Plans.Empty(40)).View(Side.Player).ThrowPeaks(at));
        var over = Thrower(Plans.Empty(40, Corner(3))).View(Side.Player).ThrowPeaks(at);
        Assert.True(over.Count > 0 && over.All(p => p > 3));

        foreach (var peak in new[] { 0.4, 7 })
        {
            var battle = Thrower(Plans.Empty(40));
            var plan = battle.Plan(new ThrowOrder(at) { Peak = peak });
            Assert.Equal(peak, plan.Throw!.Peak);
            battle.Commit(plan.Order);
            Assert.Equal(peak, battle.Log.OfType<GrenadeThrown>().Single().Peak);
        }
    }

    [Fact]
    public void How_high_he_throws_draws_no_other_dice()
    {
        for (var seed = 1; seed <= 25; seed++)
        {
            Spot Lands(double? peak)
            {
                var battle = Thrower(Plans.Empty(40), seed: seed);
                battle.Commit(new ThrowOrder(At(12, -4)) { Peak = peak });
                return battle.Log.OfType<GrenadeThrown>().Single().To;
            }
            Assert.Equal(Lands(null), Lands(3));
            Assert.Equal(Lands(null), Lands(7));
        }
    }

    [Fact]
    public void A_throw_that_is_stopped_says_where_and_one_that_goes_does_not()
    {
        var shut = Thrower(Plans.Empty(40, new Wall("w", new(4, -30), new(4, 30), 9))).Plan(new ThrowOrder(At(12, -4)));
        Assert.Equal("A wall is in the way", shut.Refusal);
        Assert.InRange(shut.Stopped!.At.X, 3.6, 4.1);
        Assert.InRange(shut.Stopped.At.Y, 1, 9);
        Assert.Empty(Thrower(Plans.Empty(40, new Wall("w", new(4, -30), new(4, 30), 9))).View(Side.Player).ThrowPeaks(At(12, -4)));
        Assert.Null(Thrower(Plans.Empty(40)).Plan(new ThrowOrder(At(12, -4))).Stopped);
    }

    [Fact]
    public void Half_a_man_past_the_end_of_a_wall_can_be_thrown_at()
    {
        // The middle of where he stands is just behind it, seen from here.
        var battle = Thrower(Plans.Empty(40, new Wall("w", new(12, -20), new(12, -0.35), 9)), face: 90);
        var plan = battle.Plan(new ThrowOrder(At(13, -0.2)));
        Assert.True(plan.Allowed, plan.Refusal);
        Assert.False(plan.Throw!.Leans);
    }

    [Fact]
    public void Over_the_station_he_can_throw_at_nearly_everything_he_could_look_at_round_a_corner()
    {
        var site = Rosters.Station;
        var field = new Field(site);
        var places = field.Standable().ToList();
        int round = 0, thrown = 0, plain = 0, own = 0;
        foreach (var a in places.Where(h => field.LeansFrom(h, Stance.Standing).Count > 0).Where((_, i) => i % 9 == 0))
        {
            var from = field.Stand(a);
            var battle = new Battle(site, new[] { Rosters.Ours(from.Plan, 0), Rosters.Theirs(field.Stand(places[0]).Plan, 0) }, 1);
            if (battle.Everyone[0].Hex != a) continue;
            foreach (var b in places.Where((_, i) => i % 17 == 0).Where(b => field.Stand(b).Plan.DistanceTo(from.Plan) is > 6 and < 20))
            {
                var before = field.LookAt(a, Stance.Standing, b, Stance.Standing);
                var leaning = field.LookAt(a, Stance.Standing, b, Stance.Standing, eyeLeans: true);
                var arc = battle.ThrowAt(battle.Field, a, Stance.Standing, b);
                if (before is { Beams: > 0.95f, Glass: false }) (plain, own) = (plain + 1, own + (arc is { Leans: false } ? 1 : 0));
                if (before.Eyes > 0.02f || leaning is not { Beams: > 0.02f, Glass: false }) continue;
                round++;
                if (arc is not null) thrown++;
            }
        }

        Assert.True(round > 100, $"{round}");
        Assert.True(thrown > 0.95 * round, $"{thrown} of {round}");
        Assert.True(own > 0.99 * plain, $"{own} of {plain}");
    }
}
