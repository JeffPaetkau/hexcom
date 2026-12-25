using System;
using System.Diagnostics;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

public class OutpostFieldTests
{
    private readonly ITestOutputHelper _out;

    public OutpostFieldTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void Everywhere_that_matters_can_be_walked_to_from_the_start()
    {
        var site = Rosters.Station;
        var clock = Stopwatch.StartNew();
        var field = new Field(site);
        _out.WriteLine($"laid out in {clock.Elapsed.TotalMilliseconds:F0} ms, {field.Standable().Count()} hexes");

        var start = field.Nearest(site.Places.First(p => p.Kind == PlaceKind.Start).At)!.Value;
        clock.Restart();
        var ways = field.Walk(start);
        _out.WriteLine($"explored in {clock.Elapsed.TotalMilliseconds:F0} ms");
        var lost = site.Places.Where(p => field.Nearest(p.At) is not { } h || double.IsInfinity(ways.PriceOf(h))).Select(p => p.Id).ToList();
        foreach (var p in site.Places) _out.WriteLine($"{p.Id}: {ways.PriceOf(field.Nearest(p.At)!.Value):F0}, {field.Stand(field.Nearest(p.At)!.Value).Plan.DistanceTo(p.At):F2} m off");
        Assert.Empty(lost);
    }

    [Fact]
    public void Every_door_can_be_used_and_the_rear_wall_can_be_vaulted()
    {
        var site = Rosters.Station;
        var field = new Field(site);
        var used = field.Standable().SelectMany(h => field.Doors(h)).ToHashSet();
        Assert.Empty(site.Doors.Select(d => d.Id).Except(used));

        var behind = field.Nearest(new Point(0, -35))!.Value;
        var inside = field.Nearest(new Point(0, -28.5))!.Value;
        Assert.Contains(field.Walk(behind, 100).PathTo(inside, 0), s => s.Kind == StepKind.Vault);
    }

    [Fact]
    public void A_look_across_the_outpost_is_quick()
    {
        var field = new Field(Rosters.Station);
        var hexes = field.Standable().ToList();
        var rng = new Random(1);
        var clock = Stopwatch.StartNew();
        const int looks = 50000;
        for (var i = 0; i < looks; i++) field.LookAt(hexes[rng.Next(hexes.Count)], Stance.Standing, hexes[rng.Next(hexes.Count)], Stance.Crouching);
        _out.WriteLine($"{clock.Elapsed.TotalMilliseconds * 1000 / looks:F2} us a look");
        Assert.True(clock.ElapsedMilliseconds < 3000);
    }
}
