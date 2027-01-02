using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

/// <summary>Two free hexes side by side with a long way between them, and nothing to show why, look like a fault to the player.</summary>
public class DetourTests
{
    private readonly ITestOutputHelper _out;

    public DetourTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Between_two_free_hexes_side_by_side_with_a_long_way_round_there_is_always_a_wall_or_a_fence()
    {
        var field = new Field(Rosters.Station);
        var (pairs, bare) = (0, new List<string>());
        foreach (var hex in field.Standable())
        {
            Ways? ways = null;
            foreach (var step in Hex.Directions.Take(3))
            {
                var next = new Hex(hex.Q + step.Q, hex.R + step.R);
                if (!field.CanStand(next) || field.OnDeck(hex) != field.OnDeck(next) || field.StepsFrom(hex).Any(s => s.To == next)) continue;
                var (a, b) = (field.Stand(hex), field.Stand(next));
                ways ??= field.Explore(hex, 80, new Walker(1, 0, true), Array.Empty<Hex>());
                if (ways.PriceOf(next) <= 3 * field.Prices.Metre * a.DistanceTo(b)) continue;
                pairs++;
                if (field.Between(a, b, 0).All(x => x.Kind == BoxKind.Prop)) bare.Add($"{hex} {next}: {string.Join(", ", field.Between(a, b, 0).Select(x => x.Id))}");
            }
        }

        _out.WriteLine($"{pairs} pairs");
        Assert.InRange(pairs, 100, 2000);
        Assert.Empty(bare);
    }

    [Theory]
    [InlineData(14.45, -15.5, 15.22, -16.5)]
    [InlineData(-14.72, 0.5, -13.69, 1.0)]
    public void To_the_other_side_of_a_wall_the_way_is_told_by_the_door_and_not_by_what_stands_further_on(double x, double z, double toX, double toZ)
    {
        var battle = new Battle(Rosters.Station, new[] { Rosters.Ours(new(x, z)), Rosters.Theirs(new(-45, 45)) }, 1);
        CombatTests.Until(battle, 0);
        battle.Active!.Ap = 10;
        var plan = battle.Plan(new MoveOrder(battle.Field.Nearest(new Point(toX, toZ))!.Value));
        _out.WriteLine(plan.Refusal);
        Assert.Contains("door", plan.Far!.By);
    }
}
