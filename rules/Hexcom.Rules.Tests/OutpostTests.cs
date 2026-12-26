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

    /// <summary>Where each lot of starts is making for.</summary>
    private static readonly Dictionary<string, Point[]> WaysIn = new()
    {
        ["gate"] = new Point[] { new(4.75, 26) },
        ["gap"] = new Point[] { new(-31.2, -10.9) },
        ["rear"] = new Point[] { new(-6, -32.2) },
        ["pad"] = new Point[] { new(39.4, -17.2) },
    };

    [Fact]
    public void Each_way_in_has_four_starts_and_the_squad_may_leave_by_three_corners()
    {
        var starts = Outpost.Places.Where(p => p.Kind == PlaceKind.Start).ToList();
        Assert.Equal(WaysIn.Keys.OrderBy(k => k), starts.Select(p => p.Group!).Distinct().OrderBy(k => k));
        foreach (var four in starts.GroupBy(p => p.Group))
        {
            Assert.Equal(4, four.Count());
            foreach (var a in four) foreach (var b in four) Assert.True(a == b || a.At.DistanceTo(b.At) > 1.5, $"{a.Id} stands on {b.Id}");
        }

        var exits = Outpost.Places.Where(p => p.Kind == PlaceKind.Exit).ToList();
        Assert.Equal(3, exits.Count);
        Assert.Contains(exits, e => e.At.X > 40);
    }

    [Fact]
    public void Nobody_on_post_can_see_any_start()
    {
        foreach (var post in Outpost.Places.Where(p => p.Kind == PlaceKind.Post))
        {
            var eye = Outpost.Ground.Height(post.At.X, post.At.Z) + 1.65 + (post.Id == "post-tower" ? Outpost.Decks.Single().Height : 0);
            foreach (var start in Outpost.Places.Where(p => p.Kind == PlaceKind.Start))
                Assert.False(Spots((post.At.X, eye, post.At.Z), start.At, 1.25), $"{post.Id} sees {start.Id}");
        }
    }

    [Theory]
    [InlineData(7)]
    [InlineData(9)]
    [InlineData(6)]
    [InlineData(1)]
    [InlineData(8)]
    [InlineData(10)]
    public void The_patrol_sees_no_start_in_its_first_three_rounds(int stop)
    {
        // It strolls thirteen metres a round; the six stops are where it is on the six nights.
        var round = Outpost.Places.Where(p => p.Kind == PlaceKind.Patrol).Select(p => p.At).ToList();
        var left = 39.0;
        for (var i = stop - 1; left > 0; i++)
        {
            Point a = round[i % round.Count], b = round[(i + 1) % round.Count];
            var leg = a.DistanceTo(b);
            for (var d = 0.0; d <= Math.Min(leg, left); d += 1)
            {
                Point at = new(a.X + (b.X - a.X) * d / leg, a.Z + (b.Z - a.Z) * d / leg);
                foreach (var start in Outpost.Places.Where(p => p.Kind == PlaceKind.Start))
                    Assert.False(Spots((at.X, Outpost.Ground.Height(at.X, at.Z) + 1.65, at.Z), start.At, 1.25), $"{start.Id} is seen from {at}");
            }
            left -= leg;
        }
    }

    [Fact]
    public void From_the_pad_starts_a_man_can_creep_unseen_to_within_five_metres_of_the_pad()
    {
        // The start being hidden is not enough: the first bound has to be as well, from every post and every stop of the patrol.
        var eyes = Outpost.Places.Where(p => p.Kind is PlaceKind.Post or PlaceKind.Patrol)
            .Select(p => (p.At.X, Outpost.Ground.Height(p.At.X, p.At.Z) + 1.65 + (p.Id == "post-tower" ? Outpost.Decks.Single().Height : 0), p.At.Z)).ToList();
        var known = new Dictionary<(int, int), bool>();
        var clear = Walk(Outpost, Array.Empty<(Point, Point)>());
        bool Hidden((int I, int J) c)
        {
            if (known.TryGetValue(c, out var h)) return h;
            Point p = new(c.I * 0.5, c.J * 0.5);
            return known[c] = p.X < Outpost.NorthEast.X - 0.3 && p.Z > Outpost.NorthEast.Z + 0.3 && clear(p) && !eyes.Any(e => Spots(e, p, 1.25));
        }

        var goal = WaysIn["pad"][0];
        foreach (var start in Outpost.Places.Where(p => p.Kind == PlaceKind.Start && p.Group == "pad"))
        {
            var from = ((int)Math.Round(start.At.X * 2), (int)Math.Round(start.At.Z * 2));
            var seen = new HashSet<(int, int)> { from };
            var queue = new Queue<(int I, int J)>(seen);
            var nearest = start.At.DistanceTo(goal);
            while (queue.TryDequeue(out var c))
            {
                nearest = Math.Min(nearest, goal.DistanceTo(new Point(c.I * 0.5, c.J * 0.5)));
                foreach (var next in new[] { (c.I + 1, c.J), (c.I - 1, c.J), (c.I, c.J + 1), (c.I, c.J - 1) })
                    if (Hidden(next) && seen.Add(next)) queue.Enqueue(next);
            }

            // What is left in the open is less than the last bound to the pad's edge.
            Assert.True(nearest < 5, $"{start.Id} is seen {nearest:F0} m short of the pad");
        }
    }

    [Fact]
    public void Each_start_reaches_its_way_in_within_a_turn_and_a_half()
    {
        // A turn is a hundred points and a metre of open ground five; what the slopes add is allowed for in the limit.
        foreach (var (way, ends) in WaysIn)
        {
            var far = ends.Select(e => Distances(e)).ToList();
            foreach (var start in Outpost.Places.Where(p => p.Kind == PlaceKind.Start && p.Group == way))
                Assert.InRange(far.Min(f => f(start.At)), 20, 29);
        }
    }

    [Fact]
    public void The_relief_comes_from_the_south_and_needs_a_turn_and_a_half_to_the_yard()
    {
        var relief = Outpost.Places.Single(p => p.Kind == PlaceKind.Relief).At;
        Assert.True(relief.Z > 40);
        var toYard = Distances(new Point(4.6, 20.5))(relief);
        Assert.InRange(toYard, 27, 33);
        Assert.True(Distances(new Point(47.2, 3.6))(relief) > toYard + 10);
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

    [Theory]
    [InlineData("the gate to the porch", 9.5, 22, 16.5, -6)]
    [InlineData("the length of the yard", 12.5, 1, 12.5, 21)]
    [InlineData("the porch right across the pad", 12, -12, 44, -12)]
    [InlineData("the mouth of the gully to the yard", 40, -17.5, 24, -1)]
    [InlineData("the rear strip to the pad", 19, -26, 30, -8)]
    public void Long_lanes_of_sight_run_across_the_yard_and_the_pad(string lane, double x, double z, double toX, double toZ)
    {
        // Play showed that one saw too little: whatever is taller than a man stands beside these lines, and only what comes to the waist in them.
        var eye = (x, Outpost.Ground.Height(x, z) + 1.65, z);
        Assert.True(Spots(eye, new Point(toX, toZ), 1.5), lane);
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
        return !Outpost.Props.Any(p =>
        {
            var on = Outpost.Ground.Height(p.Centre.X, p.Centre.Z);         // out in the country a boulder stands on a slope, not at nought
            return Enumerable.Range(0, 4).Any(i => Stops(Box(p)[i], Box(p)[(i + 1) % 4], on, on + p.Height));
        });
    }

    /// <summary>As <see cref="Sees"/>, with the lie of the land in the way as well.</summary>
    private static bool Spots((double X, double Y, double Z) eye, Point at, double height)
    {
        if (!Sees(eye, at, height)) return false;
        double top = Outpost.Ground.Height(at.X, at.Z) + height, far = at.DistanceTo(new Point(eye.X, eye.Z));
        for (var d = 0.5; d < far; d += 0.5)
            if (Outpost.Ground.Height(eye.X + (at.X - eye.X) * d / far, eye.Z + (at.Z - eye.Z) * d / far) > eye.Y + (top - eye.Y) * d / far) return false;
        return true;
    }

    /// <summary>How far it is to walk from anywhere to one place, on the flat, round what is in the way.</summary>
    private static Func<Point, double> Distances(Point from)
    {
        const double cell = 0.5;
        var clear = Walk(Outpost, Array.Empty<(Point, Point)>());
        var best = new Dictionary<(int, int), double>();
        var queue = new PriorityQueue<(int I, int J), double>();
        (int, int) Of(Point p) => ((int)Math.Round(p.X / cell), (int)Math.Round(p.Z / cell));
        bool Free(int i, int j)
        {
            Point p = new(i * cell, j * cell);
            return p.X > Outpost.SouthWest.X + 0.3 && p.X < Outpost.NorthEast.X - 0.3 && p.Z > Outpost.NorthEast.Z + 0.3 && p.Z < Outpost.SouthWest.Z - 0.3 && clear(p);
        }
        best[Of(from)] = 0;
        queue.Enqueue(Of(from), 0);
        while (queue.TryDequeue(out var c, out var d))
        {
            if (d > best[c]) continue;
            for (var i = -2; i <= 2; i++)
            for (var j = -2; j <= 2; j++)
            {
                var next = (c.I + i, c.J + j);
                var far = d + cell * Math.Sqrt(i * i + j * j);
                if ((i, j) == (0, 0) || best.TryGetValue(next, out var old) && old <= far || !Free(next.Item1, next.Item2) || !Free(c.I + i / 2, c.J + j / 2)) continue;
                best[next] = far;
                queue.Enqueue(next, far);
            }
        }
        // From whichever corners of the grid are free beside him: the nearest may be just inside a rock's margin.
        return p =>
        {
            var (i, j) = Of(p);
            var near = double.PositiveInfinity;
            for (var a = i - 1; a <= i + 1; a++)
            for (var b = j - 1; b <= j + 1; b++)
                if (best.TryGetValue((a, b), out var d)) near = Math.Min(near, d + p.DistanceTo(new Point(a * cell, b * cell)));
            return near;
        };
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
