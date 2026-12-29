using System;
using System.Diagnostics;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

public class FieldTests
{
    /// <summary>One of ours at the north end of open ground or of a passage, a friend in the middle of the way and perhaps somebody fallen.</summary>
    private static Battle Way(params Wall[] walls)
        => new(Plans.Empty(20, walls), new[] { Rosters.Ours(new(0, -4), 180, initiative: 40), Rosters.Ours(new(0, 0), 0, name: "Friend"), Rosters.Theirs(new(18, 18), 90) }, 1);

    private static readonly Wall[] Passage = { new("w", new(-0.75, -6), new(-0.75, 6), 3), new("e", new(0.5, -6), new(0.5, 6), 3) };

    [Fact]
    public void A_field_that_has_seen_its_panes_break_knows_the_same_steps_as_one_that_never_knew_them_whole()
    {
        var site = Outpost.Build();
        Field old = new(site), fresh = new(site);
        var panes = site.Walls.Where(w => w.Matter == Matter.Glass).Select(w => w.Id).ToList();
        Assert.NotEmpty(panes);
        foreach (var hex in old.Standable()) old.StepsFrom(hex);
        foreach (var pane in panes)
        {
            old.SetOpening(pane, true);
            fresh.SetOpening(pane, true);
        }

        Assert.All(old.Standable(), hex => Assert.Equal(fresh.StepsFrom(hex), old.StepsFrom(hex)));
    }

    [Fact]
    public void Where_there_is_room_the_way_goes_round_a_friend_and_nobody_is_brushed()
    {
        var battle = Way();
        var plan = battle.Commit(new MoveOrder(battle.Field.Nearest(new(0, 4))!.Value));
        var friend = battle.Field.Stand(battle.Everyone[1].Hex).Plan;
        var steps = plan.Move!.Steps;
        Assert.All(steps, s => Assert.Null(s.Squeezes));
        for (var i = 1; i < steps.Count; i++) Assert.True(Plan.DistanceTo(steps[i - 1].Spot.Plan, steps[i].Spot.Plan, friend) >= 0.55);
        Assert.InRange(plan.Cost, 53, 65);
    }

    [Fact]
    public void In_a_passage_he_squeezes_past_for_a_price_and_says_whom_and_on_which_side()
    {
        var battle = Way(Passage);
        var to = battle.Field.Nearest(new(0, 4))!.Value;
        var free = battle.Field.Explore(battle.Everyone[0].Hex, 200, new Walker(battle.Rules.Moving.Walk, 1, false), Array.Empty<Hex>()).CostOf(to);
        var plan = battle.Commit(new MoveOrder(to));
        Assert.True(plan.Allowed, plan.Refusal);
        Assert.InRange(plan.Cost - free, 4, 5);

        var by = plan.Move!.Steps.Where(s => s.Squeezes is not null).ToList();
        Assert.NotEmpty(by);
        Assert.All(by, s => Assert.Equal((1, Hand.Right), (s.Squeezes, s.Room)));
        Assert.Equal(by.Select(s => (s.Hex, s.Squeezes, s.Room)), battle.Log.OfType<Stepped>().Where(s => s.Squeezes is not null).Select(s => (s.To, s.Squeezes, s.Room)));
        Assert.False(battle.Plan(new MoveOrder(battle.Everyone[1].Hex)).Allowed);
    }

    [Fact]
    public void Nobody_ends_his_walk_on_one_who_has_fallen_and_where_there_is_no_way_round_he_steps_over_him()
    {
        foreach (var passage in new[] { true, false })
        {
            var battle = Way(passage ? Passage : Array.Empty<Wall>());
            battle.Everyone[1].HitPoints = 0;
            Assert.Equal("Somebody lies there", battle.Plan(new MoveOrder(battle.Everyone[1].Hex)).Refusal);
            battle.Commit(new MoveOrder(battle.Field.Nearest(new(0, 4))!.Value));
            Assert.Equal(passage ? new int?[] { 1 } : Array.Empty<int?>(), battle.Log.OfType<Stepped>().Where(s => s.Over is not null).Select(s => s.Over));
        }
    }

    private readonly ITestOutputHelper _out;

    public FieldTests(ITestOutputHelper output) => _out = output;

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.2)]
    public void A_narrow_corridor_can_be_walked_whatever_its_angle_and_wherever_the_grid_falls(double width)
    {
        var failures = 0;
        var tried = 0;
        var rng = new Random(1);
        for (var angle = 0.0; angle < 180; angle += StressTests.On ? 3 : 7)
        for (var k = 0; k < 3; k++)
        {
            var at = Plans.Turned(angle, rng.NextDouble(), rng.NextDouble());
            var w = width / 2 + 0.15;

            // Two long walls and a box closing one end, so that the only way out of the box is the corridor.
            var field = new Field(Plans.Empty(18,
                new Wall("n", at(-8, -w), at(8, -w), 3), new Wall("s", at(-8, w), at(8, w), 3),
                new Wall("a", at(-8, -w), at(-8, -4), 3), new Wall("b", at(-8, w), at(-8, 4), 3),
                new Wall("c", at(-8, -4), at(-14, -4), 3), new Wall("d", at(-8, 4), at(-14, 4), 3),
                new Wall("e", at(-14, -4), at(-14, 4), 3)));
            var start = field.Nearest(at(-11, 0))!.Value;
            var end = field.Nearest(at(11, 0))!.Value;

            tried++;
            if (double.IsInfinity(field.Walk(start).PriceOf(end))) failures++;
        }

        _out.WriteLine($"{failures} of {tried} blocked at {width} m");
        Assert.Equal(0, failures);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.2)]
    public void A_doorway_can_be_walked_through_whatever_its_angle_and_wherever_the_grid_falls(double width)
    {
        var failures = 0;
        var detours = 0.0;
        var rng = new Random(2);
        for (var angle = 0.0; angle < 180; angle += StressTests.On ? 3 : 7)
        for (var k = 0; k < 3; k++)
        {
            var at = Plans.Turned(angle, rng.NextDouble(), rng.NextDouble());
            var h = width / 2;
            var site = Plans.Empty(12,
                new Wall("l", at(0, -20), at(0, -h), 3), new Wall("r", at(0, h), at(0, 20), 3)) with
            {
                Doors = new[] { new Door("door", at(0, -h), at(0, h)) },
            };
            var field = new Field(site);
            var price = field.Walk(field.Nearest(at(-5, 0))!.Value).PriceOf(field.Nearest(at(5, 0))!.Value);
            if (double.IsInfinity(price)) failures++;
            else detours = Math.Max(detours, price);
        }

        _out.WriteLine($"{failures} blocked at {width} m; dearest {detours:F1} for ten metres and a door");
        Assert.Equal(0, failures);
        Assert.True(detours < 80);
    }

    [Fact]
    public void A_wall_cannot_be_walked_through_at_any_angle()
    {
        var rng = new Random(3);
        for (var angle = 0.0; angle < 180; angle += 5)
        {
            var at = Plans.Turned(angle, rng.NextDouble(), rng.NextDouble());
            var field = new Field(Plans.Empty(10, new Wall("w", at(0, -30), at(0, 30), 3, Thickness: 0.1)));
            var ways = field.Walk(field.Nearest(at(-3, 0))!.Value);
            Assert.True(double.IsInfinity(ways.PriceOf(field.Nearest(at(3, 0))!.Value)), $"leaked at {angle}");
        }
    }

    [Fact]
    public void A_low_wall_is_vaulted_at_a_price_and_a_mesh_fence_is_not()
    {
        var low = new Field(Plans.Empty(10, new Wall("w", new Point(0, -30), new Point(0, 30), 1.0)));
        var ways = low.Walk(new Hex(-3, 0));
        Assert.InRange(ways.PriceOf(new Hex(3, 0)), 6 * 5 * 0.85 + 10, 6 * 5 + 20);
        Assert.Contains(ways.PathTo(new Hex(3, 0), 0), s => s.Kind == StepKind.Vault);

        var fence = new Field(Plans.Empty(10, new Wall("w", new Point(0, -30), new Point(0, 30), 2.4, Matter.Mesh)));
        Assert.True(double.IsInfinity(fence.Walk(new Hex(-3, 0)).PriceOf(new Hex(3, 0))));
    }

    [Fact]
    public void Reach_in_the_open_is_nearly_round()
    {
        var field = new Field(Plans.Empty(30));
        var ways = field.Walk(new Hex(0, 0), 100);
        double nearest = 99, farthest = 0;
        for (var a = 0; a < 360; a += 5)
        {
            var (x, z) = Bearing.Vector(a);
            var edge = 0.0;
            for (var d = 1.0; d < 25; d += 0.25)
                if (ways.PriceOf(Hex.At(x * d, z * d)) <= 100) edge = d;
            nearest = Math.Min(nearest, edge);
            farthest = Math.Max(farthest, edge);
        }

        _out.WriteLine($"{nearest} to {farthest} m");
        Assert.InRange(farthest, 19.5, 21);
        Assert.True(nearest > 18.5);
    }

    [Fact]
    public void A_long_way_costs_its_length_and_not_the_sum_of_rounded_steps()
    {
        var field = new Field(Plans.Empty(40));
        var path = field.Walk(new Hex(0, 0)).PathTo(new Hex(12, 12), 0);
        Assert.Equal((int)Math.Round(12 * Math.Sqrt(3) * 5), path[^1].Tick);
    }

    [Fact]
    public void A_deck_is_reached_by_its_ladder_and_no_other_way()
    {
        var site = Plans.Empty(12) with
        {
            Decks = new[] { new Deck("tower", new Point(0, 0), 4, 4, 4) },
            Climbs = new[] { new Climb("ladder", new Point(2.6, 0), new Point(1.5, 0)) },
        };
        var field = new Field(site);
        var up = field.Nearest(new Point(0, 0), onDeck: true)!.Value;
        var way = field.Walk(field.Nearest(new Point(8, 0))!.Value).PathTo(up, 0);
        Assert.Single(way, s => s.Kind == StepKind.Ladder);
        Assert.Equal(4, field.Stand(up).Y, 3);

        var none = new Field(site with { Climbs = Array.Empty<Climb>() });
        Assert.True(double.IsInfinity(none.Walk(none.Nearest(new Point(8, 0))!.Value).PriceOf(up)));
    }

    [Fact]
    public void Nobody_stands_inside_a_wall_or_a_crate()
    {
        var site = Plans.Empty(10, new Wall("w", new Point(-8, 1.3), new Point(7, -4), 3)) with
        {
            Props = new[] { new Prop("c", "crate", new Point(3, 5), 2, 1.5, 1.2, 25) },
        };
        var field = new Field(site);
        foreach (var hex in field.Standable())
        {
            var p = field.Stand(hex).Plan;
            var t = Math.Clamp(((p.X + 8) * 15 + (p.Z - 1.3) * -5.3) / (15 * 15 + 5.3 * 5.3), 0, 1);
            Assert.True(p.DistanceTo(new Point(-8 + 15 * t, 1.3 - 5.3 * t)) > 0.29, $"in the wall at {p}, {t}");
            Assert.True(p.DistanceTo(new Point(3, 5)) > 0.9, $"in the crate at {p}");
        }
    }

    [Fact]
    public void A_breast_high_wall_hides_a_crouching_man_and_half_hides_a_standing_one()
    {
        var field = new Field(Plans.Empty(25, new Wall("w", new Point(0.7, -5), new Point(0.7, 5), 1.05)));
        Hex far = field.Nearest(new Point(16, 0))!.Value, near = new(0, 0);
        var standing = field.Exposure(far, Stance.Standing, near, Stance.Standing);
        var crouching = field.Exposure(far, Stance.Standing, near, Stance.Crouching);
        Assert.InRange(standing, 0.5, 0.8);
        Assert.True(crouching <= 0.2);

        // And he can peer over it himself.
        Assert.True(field.Exposure(near, Stance.Crouching, far, Stance.Standing) > 0.5);
    }

    [Fact]
    public void A_shut_door_hides_and_an_open_one_does_not()
    {
        var site = Plans.Empty(12, new Wall("l", new Point(0, -11), new Point(0, -0.6), 3), new Wall("r", new Point(0, 0.6), new Point(0, 11), 3)) with
        {
            Doors = new[] { new Door("d", new Point(0, -0.6), new Point(0, 0.6)) },
        };
        var field = new Field(site);
        Hex a = field.Nearest(new Point(-4, 0))!.Value, b = field.Nearest(new Point(4, 0))!.Value;
        Assert.Equal(0, field.Exposure(a, Stance.Standing, b, Stance.Standing));
        field.SetOpening("d", true);
        Assert.True(field.Exposure(a, Stance.Standing, b, Stance.Standing) > 0.9);
    }

    [Theory]
    [InlineData(Matter.Solid, 0, 0, 0)]
    [InlineData(Matter.Light, 0, 0.5, 0)]
    [InlineData(Matter.Glass, 1, 1, 1)]
    [InlineData(Matter.Mesh, 1, 1, 1)]
    [InlineData(Matter.Field, 1, 0, 0)]
    public void What_a_wall_is_made_of_decides_what_it_stops(Matter matter, double eyes, double rounds, double beams)
    {
        var field = new Field(Plans.Empty(12, new Wall("w", new Point(0, -11), new Point(0, 11), 3, matter)));
        var look = field.LookAt(new Hex(-5, 0), Stance.Standing, new Hex(5, 0), Stance.Standing);
        Assert.Equal(eyes, look.Eyes, 3);
        Assert.Equal(rounds, look.Rounds, 3);
        Assert.Equal(beams, look.Beams, 3);
        Assert.Equal(matter == Matter.Glass, look.Glass);
    }

    [Fact]
    public void A_ridge_hides_what_is_behind_it_and_a_tower_sees_over_a_wall()
    {
        var site = Plans.Empty(25) with { Ground = new Flat((x, _) => 3 * Math.Exp(-x * x / 8)) };
        var ridge = new Field(site);
        Assert.Equal(0, ridge.Exposure(Hex.At(-15, 0), Stance.Standing, Hex.At(15, 0), Stance.Standing));

        var tower = new Field(Plans.Empty(25, new Wall("w", new Point(5, -20), new Point(5, 20), 2.5)) with
        {
            Decks = new[] { new Deck("t", new Point(-3, 0), 4, 4, 6) },
        });
        Assert.Equal(1, tower.Exposure(Hex.At(-2, 0), Stance.Standing, Hex.At(18, 0), Stance.Standing), 2);
        Assert.Equal(0, tower.Exposure(Hex.At(1, 0), Stance.Standing, Hex.At(18, 0), Stance.Standing), 2);
    }

    [Fact]
    public void Working_out_sight_and_reach_is_quick()
    {
        var rng = new Random(5);
        var walls = Enumerable.Range(0, 150).Select(i =>
        {
            var p = new Point(rng.NextDouble() * 110 - 55, rng.NextDouble() * 110 - 55);
            var a = rng.NextDouble() * Math.PI;
            return new Wall($"w{i}", p, new Point(p.X + 6 * Math.Cos(a), p.Z + 6 * Math.Sin(a)), i % 3 == 0 ? 1 : 3);
        }).ToArray();
        var clock = Stopwatch.StartNew();
        var field = new Field(Plans.Empty(60, walls));
        var hexes = field.Standable().ToList();
        _out.WriteLine($"laying out {hexes.Count} hexes: {clock.Elapsed.TotalMilliseconds:F0} ms");

        const int looks = 50000;
        clock.Restart();
        for (var i = 0; i < looks; i++) field.LookAt(hexes[rng.Next(hexes.Count)], Stance.Standing, hexes[rng.Next(hexes.Count)], Stance.Standing);
        var each = clock.Elapsed.TotalMilliseconds * 1000 / looks;
        _out.WriteLine($"a look: {each:F2} us");

        clock.Restart();
        var from = field.Nearest(new Point(0, 0))!.Value;
        field.Walk(from, 100);
        _out.WriteLine($"a first turn's reach: {clock.Elapsed.TotalMilliseconds:F1} ms");
        clock.Restart();
        for (var i = 0; i < 20; i++) field.Walk(from, 100);
        _out.WriteLine($"again: {clock.Elapsed.TotalMilliseconds / 20:F2} ms");
        clock.Restart();
        field.Walk(from);
        _out.WriteLine($"the whole map: {clock.Elapsed.TotalMilliseconds:F1} ms");
        Assert.True(each < 60);
    }
}
