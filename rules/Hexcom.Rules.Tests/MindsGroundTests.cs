using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Minds;
using Hexcom.Rules.Sites;
using Xunit.Abstractions;
using Threat = Hexcom.Rules.Minds.Threat;

namespace Hexcom.Rules.Tests;

/// <summary>The parts of the minds that need no battle: the lay of the land and the sums.</summary>
public class MindsGroundTests
{
    private readonly ITestOutputHelper _out;

    public MindsGroundTests(ITestOutputHelper output) => _out = output;

    private static readonly Wall Long = new("long", new Point(-10, 0), new Point(10, 0), 3);

    private static Threat Rifleman(Lay lay, double x, double z, bool shootable = true)
        => new(1, lay.Near(new Point(x, z))!.Value, 0, Stance.Standing, 1, true, shootable, 100, null);

    [Fact]
    public void Walking_distances_go_round_walls()
    {
        var lay = new Lay(new Field(MindsPlay.Meadow(new[] { Long })));
        var walk = lay.Walk(new Point(0, 4).Hex(), new Point(0, -4).Hex())!.Value;
        Assert.InRange(walk, 20, 26);
    }

    [Fact]
    public void A_way_that_fears_somebody_goes_behind_the_wall_rather_than_across_his_front()
    {
        var lay = new Lay(new Field(MindsPlay.Meadow(new[] { Long })));
        var fighter = new Fighter(lay, MindModel.Normal);
        var threat = Rifleman(lay, 0, -20);
        Hex from = new Point(-14, 1).Hex(), to = new Point(14, 1).Hex();
        double Seen(IReadOnlyList<Hex> way) => way.Sum(h => fighter.Danger(h, Stance.Standing, threat));

        var plain = lay.Route(from, to, _ => 0);
        var careful = lay.Route(from, to, h => 2 * fighter.Danger(h, Stance.Standing, threat));

        Assert.Equal(to, careful[^1]);
        Assert.True(Seen(careful) <= Seen(plain));
        Assert.Contains(careful, h => Math.Abs(h.Point().X) < 5 && h.Point().Z > 0);
    }

    [Fact]
    public void Cover_is_only_danger_spared_from_the_side_he_is_on()
    {
        var barrier = new Prop("b", "barrier", new Point(0, 0), 3, 0.6, 1.0);
        var lay = new Lay(new Field(MindsPlay.Meadow(props: new[] { barrier })));
        var fighter = new Fighter(lay, MindModel.Normal);
        var threat = Rifleman(lay, 0, -20);
        Hex behind = new Point(0, 1).Hex(), before = new Point(0, -1).Hex();

        Assert.True(lay.HasCover(behind));
        Assert.True(fighter.Danger(behind, Stance.Crouching, threat) < 0.5 * fighter.Danger(before, Stance.Crouching, threat));
        Assert.True(fighter.Danger(behind, Stance.Crouching, threat) < fighter.Danger(behind, Stance.Standing, threat));
    }

    [Fact]
    public void An_old_vague_marker_counts_for_less_than_somebody_in_view()
    {
        Contact Of(int old, double blur, bool view) => new(0, 1, 80, Rung.Alerted, new Hex(0, 0), blur, Stance.Standing, null, LearnedBy.Sight, old, view, MindReading.Nothing);
        var seen = Threat.From(Of(0, 0, true)).Credence;
        var last = Threat.From(Of(1, 0, false)).Credence;
        var stale = Threat.From(Of(4, 6, false)).Credence;
        Assert.True(seen > last && last > stale && stale > 0);
        Assert.False(Threat.From(Of(1, 0, false)).Shootable);
    }

    [Fact]
    public void Places_at_the_outpost_have_names_a_guard_would_use()
    {
        var marks = new Landmarks(new Field(Outpost.Build()));
        Assert.Equal("in the command block", marks.Of(new Point(4, -14).Hex()));
        Assert.Contains("fence", marks.Of(new Point(-29, -12).Hex()));
        foreach (var p in Outpost.Build().Places) _out.WriteLine($"{p.Id}: {marks.Of(p.At.Hex())}");
    }

    [Fact]
    public void The_whole_map_is_flooded_quickly()
    {
        var site = Outpost.Build();
        var lay = new Lay(new Field(site));
        var watch = Stopwatch.StartNew();
        lay.Flood(new Point(4, -14).Hex());
        _out.WriteLine($"{watch.Elapsed.TotalMilliseconds:0} ms the first");
        watch.Restart();
        foreach (var p in site.Places) if (lay.Near(p.At) is { } h) lay.Flood(h);
        _out.WriteLine($"{watch.Elapsed.TotalMilliseconds / site.Places.Count:0.0} ms a flood");
        watch.Restart();
        for (var i = 0; i < 20; i++) lay.Route(lay.Near(new Point(-44, 32))!.Value, lay.Near(new Point(45 - i, -2))!.Value, h => lay.HasCover(h) ? 0 : 2);
        _out.WriteLine($"{watch.Elapsed.TotalMilliseconds / 20:0.0} ms a route, floods included");
    }
}
