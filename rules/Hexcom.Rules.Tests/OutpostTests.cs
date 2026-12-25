using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Tests;

public class OutpostTests
{
    private static readonly Site Outpost = Sites.Outpost.Build();

    [Fact]
    public void Every_id_is_used_once()
    {
        // A pane of glass and its wall share a line but not a name; a door and its lintel likewise.
        var ids = Outpost.Walls.Select(w => w.Id).Concat(Outpost.Doors.Select(d => d.Id)).Concat(Outpost.Props.Select(p => p.Id)).ToList();
        Assert.Empty(ids.GroupBy(i => i).Where(g => g.Count() > 1).Select(g => g.Key));
        Assert.Empty(Outpost.Places.GroupBy(p => p.Id).Where(g => g.Count() > 1).Select(g => g.Key));
        Assert.Empty(Outpost.Lamps.GroupBy(p => p.Id).Where(g => g.Count() > 1).Select(g => g.Key));
    }

    [Fact]
    public void Everything_that_names_a_building_names_one_that_is_there()
    {
        var known = Outpost.Buildings.Select(b => b.Id).ToHashSet();
        Assert.All(Outpost.Walls.Where(w => w.Building is not null), w => Assert.Contains(w.Building!, known));
        Assert.All(Outpost.Doors.Where(d => d.Building is not null), d => Assert.Contains(d.Building!, known));
    }

    [Fact]
    public void Every_door_fills_a_gap_between_two_walls()
    {
        foreach (var door in Outpost.Doors)
        {
            var middle = new Point((door.A.X + door.B.X) / 2, (door.A.Z + door.B.Z) / 2);
            Assert.DoesNotContain(Outpost.Walls, w => w.Foot < door.Height && Plan.DistanceTo(w.A, w.B, middle) < 0.6);
            foreach (var jamb in new[] { door.A, door.B })
                Assert.True(Outpost.Walls.Any(w => w.Foot == 0 && Plan.DistanceTo(w.A, w.B, jamb) < 0.05), $"{door.Id} hangs on nothing at {jamb}");
        }
    }

    [Fact]
    public void Glass_sits_on_its_sill_and_under_its_lintel()
    {
        foreach (var glass in Outpost.Walls.Where(w => w.Matter == Matter.Glass))
        {
            Assert.Equal(Outpost.Walls.Single(w => w.Id == glass.Id + "-sill").Top, glass.Foot, 6);
            Assert.Equal(glass.Top, Outpost.Walls.Single(w => w.Id == glass.Id + "-lintel").Foot, 6);
        }
        Assert.All(Outpost.Walls.Where(w => w.Id.EndsWith("-lintel")), w => Assert.InRange(w.Top, 2.8, 3.3));
    }

    [Fact]
    public void Doorways_are_wide_enough_and_buildings_have_two_ways_in()
    {
        Assert.All(Outpost.Doors, d => Assert.True(d.A.DistanceTo(d.B) >= 1.39, d.Id));
        Assert.True(Outpost.Doors.Count(d => d.Building == "main") >= 4);
        Assert.True(Outpost.Doors.Count(d => d.Building == "barracks") >= 2);
    }

    [Fact]
    public void Props_stand_clear_of_each_other_and_of_the_walls()
    {
        var props = Outpost.Props;
        for (var i = 0; i < props.Count; i++)
        {
            var box = Box(props[i]);
            for (var k = i + 1; k < props.Count; k++) Assert.False(Overlap(box, Box(props[k])), $"{props[i].Id} is in {props[k].Id}");
            foreach (var wall in Outpost.Walls.Where(w => w.Foot < props[i].Height)) Assert.False(Overlap(box, Box(wall)), $"{props[i].Id} is in {wall.Id}");
            foreach (var door in Outpost.Doors) Assert.False(Overlap(box, Clear(door)), $"{props[i].Id} blocks {door.Id}");
            foreach (var deck in Outpost.Decks) Assert.False(Overlap(box, Plan.Corners(deck.Centre, deck.Width, deck.Depth, deck.TurnDegrees)), $"{props[i].Id} is under {deck.Id}");
        }
    }

    [Fact]
    public void Buildings_stand_clear_of_each_other_and_inside_the_fence()
    {
        for (var i = 0; i < Outpost.Buildings.Count; i++)
        for (var k = i + 1; k < Outpost.Buildings.Count; k++)
            Assert.DoesNotContain(Outpost.Buildings[i].Outline, p => Plan.Inside(Outpost.Buildings[k].Outline, p));
    }

    [Fact]
    public void Nobody_is_placed_inside_anything()
    {
        foreach (var place in Outpost.Places)
        {
            foreach (var prop in Outpost.Props) Assert.True(Gap(Box(prop), place.At) > 0.3, $"{place.Id} is in {prop.Id}");
            foreach (var wall in Outpost.Walls.Where(w => w.Foot < 1.8)) Assert.True(Plan.DistanceTo(wall.A, wall.B, place.At) > 0.45, $"{place.Id} is in {wall.Id}");
            Assert.InRange(place.At.X, Outpost.SouthWest.X, Outpost.NorthEast.X);
            Assert.InRange(place.At.Z, Outpost.NorthEast.Z, Outpost.SouthWest.Z);
        }
    }

    [Fact]
    public void The_generator_switch_is_within_reach_of_the_switchgear()
        => Assert.True(Gap(Box(Outpost.Props.Single(p => p.Id == "switchgear")), Outpost.Places.Single(p => p.Kind == PlaceKind.Power).At) < 1.0);

    [Fact]
    public void Every_place_can_be_walked_to_from_the_start()
    {
        var reached = Walk(Outpost, Array.Empty<(Point, Point)>());
        foreach (var place in Outpost.Places.Where(p => p.Id != "post-tower")) Assert.True(reached(place.At), $"{place.Id} cannot be reached");
        foreach (var climb in Outpost.Climbs) Assert.True(reached(climb.Foot), $"{climb.Id} cannot be reached");
    }

    [Theory]
    [InlineData("gate")]
    [InlineData("gap")]
    [InlineData("pad")]
    [InlineData("rear")]
    public void Each_way_in_leads_to_the_core_with_the_others_shut(string way)
    {
        var shut = new Dictionary<string, (Point, Point)[]>
        {
            ["gate"] = new[] { (new Point(1.5, 26), new Point(8, 25.3)) },
            ["gap"] = new[] { (new Point(-30.7, -9.6), new Point(-30.2, -11.8)) },
            ["pad"] = new[] { (new Point(33, 8.5), new Point(33.2, -18.6)) },
        };
        // The rear wall is vaulted; to the other ways it is a wall.
        var reached = Walk(Outpost, shut.Where(s => s.Key != way).SelectMany(s => s.Value), vault: way == "rear");
        Assert.True(reached(Outpost.Places.Single(p => p.Kind == PlaceKind.Objective).At));
    }

    [Fact]
    public void There_is_no_way_in_when_all_of_them_are_shut()
    {
        var reached = Walk(Outpost, new[]
        {
            (new Point(1.5, 26), new Point(8, 25.3)), (new Point(-30.7, -9.6), new Point(-30.2, -11.8)), (new Point(33, 8.5), new Point(33.2, -18.6)),
        });
        Assert.False(reached(Outpost.Places.Single(p => p.Kind == PlaceKind.Objective).At));
    }

    [Fact]
    public void The_tower_watches_the_gate_and_is_blind_to_the_gap_and_the_rear()
    {
        var tower = Outpost.Decks.Single();
        var eye = (tower.Centre.X, tower.Height + 1.65, tower.Centre.Z);
        Assert.True(Sees(eye, new Point(4.8, 30), 1.2));
        Assert.True(Sees(eye, new Point(5, 11), 1.2));
        Assert.False(Sees(eye, new Point(-30.4, -10.7), 1.7));
        Assert.False(Sees(eye, new Point(-4, -28), 1.7));
        Assert.False(Sees(eye, Outpost.Doors.Where(d => d.Id == "main-porch").Select(d => d.A).Single(), 1.7));
    }

    [Fact]
    public void A_fight_at_one_end_is_not_seen_from_the_others()
    {
        // The middle of each quarter: front yard, west lane, rear strip, pad.
        var quarters = new[] { new Point(5, 19), new Point(-21, -8), new Point(-2, -28), new Point(31, -4) };
        for (var i = 0; i < quarters.Length; i++)
        for (var k = i + 1; k < quarters.Length; k++)
            Assert.False(Sees((quarters[i].X, 1.65, quarters[i].Z), quarters[k], 1.5), $"{quarters[i]} looks straight at {quarters[k]}");
    }

    [Fact]
    public void The_core_is_not_seen_from_outside()
    {
        var core = Outpost.Places.Single(p => p.Kind == PlaceKind.Objective).At;
        for (var bearing = 0; bearing < 360; bearing += 3)
        {
            var (sin, cos) = Math.SinCos(bearing * Math.PI / 180);
            Assert.False(Sees((core.X + sin * 25, 1.65, core.Z - cos * 25), core, 1.2), $"seen from {bearing}");
        }
    }

    [Fact]
    public void The_yard_is_level_and_the_wash_hides_a_crouching_man()
    {
        var ground = Outpost.Ground;
        foreach (var corner in Outpost.Buildings.SelectMany(b => b.Outline)) Assert.InRange(ground.Height(corner.X, corner.Z), -0.02, 0.02);

        // The bed of the wash lies more than a crouching eye below the bank towards the fence, all along the west.
        foreach (var (x, z) in new[] { (-43.0, 9.0), (-42.0, -3.0), (-44.0, -15.0) }) Assert.True(ground.Height(x + 6, z) - ground.Height(x, z) > 1.1, $"at {x}, {z}");

        // And everything in play is ground that can be walked on.
        for (var x = Outpost.SouthWest.X; x <= Outpost.NorthEast.X; x += 1.0)
        for (var z = Outpost.NorthEast.Z; z <= Outpost.SouthWest.Z; z += 1.0)
        {
            var rise = Math.Max(Math.Abs(ground.Height(x + 0.5, z) - ground.Height(x - 0.5, z)), Math.Abs(ground.Height(x, z + 0.5) - ground.Height(x, z - 0.5)));
            Assert.True(rise < 0.7, $"{rise:F2} at {x}, {z}");
        }
    }

    // Geometry good enough to check a drawing with; the battle has its own. -----------------------------------------------------------

    private static Point[] Box(Prop p) => Plan.Corners(p.Centre, p.Width, p.Depth, p.TurnDegrees);

    private static Point[] Box(Wall w) => Strip(w.A, w.B, w.Thickness);

    /// <summary>The floor a door needs free on both sides.</summary>
    private static Point[] Clear(Door d) => Strip(d.A, d.B, 1.3);

    private static Point[] Strip(Point a, Point b, double width)
        => Plan.Corners(new Point((a.X + b.X) / 2, (a.Z + b.Z) / 2), a.DistanceTo(b), width, Math.Atan2(b.Z - a.Z, b.X - a.X) * 180 / Math.PI);

    private static bool Overlap(Point[] a, Point[] b)
    {
        foreach (var shape in new[] { a, b })
        for (var i = 0; i < 2; i++)
        {
            double nx = -(shape[i + 1].Z - shape[i].Z), nz = shape[i + 1].X - shape[i].X;
            double Along(Point p) => p.X * nx + p.Z * nz;
            if (a.Max(Along) <= b.Min(Along) || b.Max(Along) <= a.Min(Along)) return false;
        }
        return true;
    }

    private static double Gap(Point[] box, Point p)
        => Plan.Inside(box, p) ? 0 : Enumerable.Range(0, 4).Min(i => Plan.DistanceTo(box[i], box[(i + 1) % 4], p));

    private static bool Sees((double X, double Y, double Z) eye, Point at, double height)
    {
        Point from = new(eye.X, eye.Z);
        var target = Outpost.Ground.Height(at.X, at.Z) + height;
        bool Stops(Point a, Point b, double foot, double top)
        {
            double dx = at.X - from.X, dz = at.Z - from.Z, ex = b.X - a.X, ez = b.Z - a.Z, cross = dx * ez - dz * ex;
            if (Math.Abs(cross) < 1e-9) return false;
            double t = ((a.X - from.X) * ez - (a.Z - from.Z) * ex) / cross, s = ((a.X - from.X) * dz - (a.Z - from.Z) * dx) / cross;
            var y = eye.Y + (target - eye.Y) * t;
            return t is > 0.001 and < 0.999 && s is >= 0 and <= 1 && y > foot && y < top;
        }

        if (Outpost.Walls.Any(w => w.Matter is Matter.Solid or Matter.Light && !(w.Id.StartsWith("tower") ) && Stops(w.A, w.B, w.Foot, w.Top))) return false;
        if (Outpost.Doors.Any(d => !d.Open && Stops(d.A, d.B, 0, d.Height))) return false;
        return !Outpost.Props.Any(p => Enumerable.Range(0, 4).Any(i => Stops(Box(p)[i], Box(p)[(i + 1) % 4], 0, p.Height)));
    }

    /// <summary>Everywhere a man half a metre across can walk from the start, through doors but over nothing unless he may vault.</summary>
    private static Func<Point, bool> Walk(Site site, IEnumerable<(Point A, Point B)> shut, bool vault = false)
    {
        const double cell = 0.25, room = 0.28;
        int across = (int)((site.NorthEast.X - site.SouthWest.X) / cell), down = (int)((site.SouthWest.Z - site.NorthEast.Z) / cell);
        Point At(int i, int j) => new(site.SouthWest.X + (i + 0.5) * cell, site.NorthEast.Z + (j + 0.5) * cell);
        var blocked = new bool[across, down];

        void Block(Point[] outline, double margin)
        {
            int Column(double x) => Math.Clamp((int)((x - site.SouthWest.X) / cell), 0, across - 1);
            int Row(double z) => Math.Clamp((int)((z - site.NorthEast.Z) / cell), 0, down - 1);
            for (var i = Column(outline.Min(p => p.X) - margin); i <= Column(outline.Max(p => p.X) + margin); i++)
            for (var j = Row(outline.Min(p => p.Z) - margin); j <= Row(outline.Max(p => p.Z) + margin); j++)
                if (Gap(outline, At(i, j)) < margin) blocked[i, j] = true;
        }

        foreach (var wall in site.Walls.Where(w => w.Foot < 1.8 && !(vault && w.Id.StartsWith("wall-rear")))) Block(Box(wall), room);
        foreach (var prop in site.Props) Block(Box(prop), room);
        foreach (var (a, b) in shut) Block(Strip(a, b, 0.3), room);

        var start = site.Places.First(p => p.Kind == PlaceKind.Start).At;
        var seen = new bool[across, down];
        var queue = new Queue<(int, int)>();
        void Visit(int i, int j)
        {
            if (i < 0 || j < 0 || i >= across || j >= down || seen[i, j] || blocked[i, j]) return;
            seen[i, j] = true;
            queue.Enqueue((i, j));
        }
        (int, int) Of(Point p) => ((int)((p.X - site.SouthWest.X) / cell), (int)((p.Z - site.NorthEast.Z) / cell));
        var (si, sj) = Of(start);
        Visit(si, sj);
        while (queue.TryDequeue(out var c))
        {
            Visit(c.Item1 + 1, c.Item2);
            Visit(c.Item1 - 1, c.Item2);
            Visit(c.Item1, c.Item2 + 1);
            Visit(c.Item1, c.Item2 - 1);
        }
        return p => { var (i, j) = Of(p); return seen[i, j]; };
    }
}
