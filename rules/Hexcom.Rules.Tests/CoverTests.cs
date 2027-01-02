using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

/// <summary>Cover by the side of the hex.</summary>
public class CoverTests
{
    private readonly ITestOutputHelper _out;

    public CoverTests(ITestOutputHelper output) => _out = output;

    private static Site With(Site site, params Prop[] props) => site with { Props = props };

    /// <summary>The direction straight out over a side, in degrees from +X towards +Z.</summary>
    private static (double X, double Z) Out(int side) => (Math.Cos((60 * side + 30) * Math.PI / 180), Math.Sin((60 * side + 30) * Math.PI / 180));

    [Fact]
    public void A_wall_covers_the_side_it_is_on_and_not_the_one_away_from_it()
    {
        for (var side = 0; side < 6; side++)
        {
            var (x, z) = Out(side);
            foreach (var (height, gives) in new[] { (0.4, Cover.None), (1.0, Cover.Half), (1.35, Cover.Half), (1.5, Cover.Full), (3.0, Cover.Full) })
            {
                var wall = new Wall("w", new Point(0.6 * x - 6 * z, 0.6 * z + 6 * x), new Point(0.6 * x + 6 * z, 0.6 * z - 6 * x), height, Thickness: 0.2);
                var cover = new Field(Plans.Empty(20, wall)).CoverOf(Hex.At(0, 0));
                Assert.Equal(gives, cover[side]);
                Assert.Equal(gives, cover.Best);
                Assert.Equal(height > 1.35, cover.Tall(side));
                foreach (var far in new[] { 2, 3, 4 }) Assert.Equal(Cover.None, cover[(side + far) % 6]);
            }
        }
    }

    [Fact]
    public void Whoever_stands_nearest_a_wall_has_cover_from_it_whatever_its_angle()
    {
        for (var turn = 0.0; turn < 180; turn += 11.3)
            for (var shift = 0.0; shift < 1; shift += 0.17)
            {
                var place = Plans.Turned(turn, shift, shift / 2);
                var field = new Field(Plans.Empty(20, new Wall("w", place(-9, 0), place(9, 0), 2.5, Thickness: 0.2)));
                var all = field.Standable().Where(h => Math.Abs(Across(field.Stand(h).Plan)) < 2).ToList();
                for (var along = -6.0; along <= 6; along += 0.5)
                    foreach (var off in new[] { -0.45, 0.45 })
                    {
                        // Of the hexes along this bit of the wall the nearest on this side of it.
                        var at = place(along, off);
                        var mine = all.Where(h => field.Stand(h).Plan is var p && p.DistanceTo(at) < 1.1 && Math.Sign(Across(p)) == Math.Sign(off)).ToList();
                        if (mine.Count == 0) continue;
                        var nearest = mine.MinBy(h => Math.Abs(Across(field.Stand(h).Plan)));
                        var toward = (place(0, -off * 2) is var t && place(0, 0) is var o) ? Math.Atan2(t.Z - o.Z, t.X - o.X) * 180 / Math.PI : 0;
                        var side = (int)Math.Floor(((toward % 360 + 360) % 360) / 60);
                        Assert.True(field.CoverOf(nearest)[side] == Cover.Full, $"wall turned {turn:0.0}, shifted {shift:0.00}: {nearest} has {field.CoverOf(nearest)}, not on side {side}");
                    }

                double Across(Point p)
                {
                    Point a = place(0, 0), b = place(1, 0);
                    return (b.X - a.X) * (p.Z - a.Z) - (b.Z - a.Z) * (p.X - a.X);
                }
            }
    }

    [Fact]
    public void A_window_is_half_cover_for_its_sill_and_stays_so_when_the_glass_is_gone()
    {
        var field = new Field(Plans.Empty(20,
            new Wall("sill", new Point(0.7, -4), new Point(0.7, 4), 0.95, Thickness: 0.2), new Wall("pane", new Point(0.7, -4), new Point(0.7, 4), 1.3, Matter.Glass, 0.05, Foot: 0.95)));
        Assert.Equal(Cover.Half, field.CoverOf(Hex.At(0, 0)).Best);
        field.SetOpening("pane", true);
        Assert.Equal(Cover.Half, field.CoverOf(Hex.At(0, 0)).Best);
    }

    [Fact]
    public void A_door_is_no_cover_even_shut_and_the_wall_beside_it_counts_by_its_share_and_a_mesh_or_energy_fence_never()
    {
        // A wall along one side with a doorway in it, and hexes all along it.
        var site = Plans.Empty(20, new Wall("l", new Point(0.7, -8), new Point(0.7, -0.7), 3, Thickness: 0.2), new Wall("r", new Point(0.7, 0.7), new Point(0.7, 8), 3, Thickness: 0.2)) with
        {
            Doors = new[] { new Door("d", new Point(0.7, -0.7), new Point(0.7, 0.7)) },
        };
        var field = new Field(site);
        foreach (var open in new[] { false, true })
        {
            field.SetOpening("d", open);
            Assert.Equal(Cover.None, field.CoverAgainst(Hex.At(0, 0), new Point(15, 0), out _));
            Assert.True(field.CoverOf(Hex.At(0, 0)).BeforeDoor);
            Assert.Equal(Cover.Full, field.CoverAgainst(Hex.At(0, 2), new Point(15, 2), out _));
            Assert.False(field.CoverOf(Hex.At(0, 3)).BeforeDoor);
        }

        // Half before the door, half before the wall beside it.
        var half = new Field(Plans.Empty(20, new Wall("r", new Point(0.7, 0), new Point(0.7, 8), 3, Thickness: 0.2)) with { Doors = new[] { new Door("d", new Point(0.7, -1.4), new Point(0.7, 0)) } });
        Assert.Equal(Cover.Half, half.CoverAgainst(Hex.At(0, 0), new Point(15, 0), out _));
        Assert.True(half.CoverOf(Hex.At(0, 0)).BeforeDoor);

        foreach (var matter in new[] { Matter.Mesh, Matter.Field })
            Assert.False(new Field(Plans.Empty(20, new Wall("f", new Point(0.7, -4), new Point(0.7, 4), 2.8, matter, 0.1))).CoverOf(Hex.At(0, 0)).Any);
    }

    [Fact]
    public void A_crate_in_the_next_hex_covers_that_side_whichever_way_it_is_turned()
    {
        for (var side = 0; side < 6; side++)
            for (var turn = 0; turn < 90; turn += 15)
            {
                var (x, z) = Out(side);
                var field = new Field(With(Plans.Empty(20), new Prop("c", "crate", new Point(1.05 * x, 1.05 * z), 0.9, 0.9, 1.1, turn)));
                var cover = field.CoverOf(Hex.At(0, 0));
                Assert.Equal(Cover.Half, cover[side]);
                Assert.Equal(Cover.None, cover[(side + 2) % 6]);
                Assert.Equal(Cover.None, cover[(side + 3) % 6]);
            }
    }

    /// <summary>
    /// The corner of a high box out over each side in turn: how much of that side it takes up, and the box goes on over the next. This is a transformer box Jeff stood beside, which
    /// gave a full shield on the side it only reached into.
    /// </summary>
    [Theory]
    [InlineData(-0.5, Cover.Full)]
    [InlineData(-0.2, Cover.ThreeQuarters)]
    [InlineData(0, Cover.Half)]
    [InlineData(0.2, Cover.Quarter)]
    [InlineData(0.34, Cover.None)]
    public void At_the_corner_of_a_box_a_side_gives_as_much_as_the_box_takes_up_of_it(double from, Cover gives)
    {
        for (var side = 0; side < 6; side++)
            foreach (var mirror in new[] { 1, -1 })
            {
                // A box as deep as it is broad, its near face square to the side and its corner so far from the middle of it.
                var ((x, z), half) = (Out(side), 0.9);
                double along = mirror * (from + half), away = 0.65 + half;
                var box = new Prop("t", "transformer", new Point(away * x - along * z, away * z + along * x), 2 * half, 2 * half, 1.9, 60 * side + 30);
                var field = new Field(With(Plans.Empty(40), box));
                var cover = field.CoverOf(Hex.At(0, 0));
                Assert.True(cover[side] == gives, $"side {side}, corner at {from}, {mirror}: {cover}");
                Assert.Equal(gives, field.CoverAgainst(Hex.At(0, 0), new Point(15 * x, 15 * z), out _));
                foreach (var other in new[] { 3, mirror > 0 ? 4 : 2, mirror > 0 ? 5 : 1 }) if (from >= 0) Assert.Equal(Cover.None, cover[(side + other) % 6]);

                // The same of a low one is half as much.
                var low = new Field(With(Plans.Empty(40), box with { Height = 1.1 })).CoverOf(Hex.At(0, 0));
                Assert.InRange((int)low[side], (int)gives / 2, ((int)gives + 1) / 2);
            }
    }

    /// <summary>All over the outpost, and a shooter who walks round him.</summary>
    [Fact]
    public void Against_somebody_straight_over_a_side_he_has_what_its_shield_shows_and_a_degree_makes_no_more_than_a_quarter()
    {
        var field = new Field(Rosters.Station);
        int asked = 0, leaps = 0;
        foreach (var he in field.Standable().Where((_, i) => i % 7 == 0))
        {
            var (feet, cover) = (field.Stand(he).Plan, field.CoverOf(he));
            Cover At(double degrees, double far) => field.CoverAgainst(he, new Point(feet.X + far * Math.Cos(degrees * Math.PI / 180), feet.Z + far * Math.Sin(degrees * Math.PI / 180)), out _);
            for (var side = 0; side < 6; side++) Assert.Equal(cover[side], At(60 * side + 30, 15));
            if (!cover.Any) continue;
            var before = At(-1, 15);
            for (var degrees = 0; degrees < 360; degrees++)
            {
                var now = At(degrees, 15);
                asked++;
                if (Math.Abs((int)now - (int)before) > 1 && leaps++ < 25) _out.WriteLine($"{feet.X:0.00} {feet.Z:0.00} at {degrees}: {before} {now}, {cover}");
                before = now;
            }
        }

        _out.WriteLine($"{asked} degrees, {leaps} times more than a quarter");
        Assert.True(leaps < asked * 0.002, $"{leaps} of {asked}");
    }

    private static Field Behind(double height, double half = 5) => new(Plans.Empty(40, new Wall("w", new Point(-half, 0.65), new Point(half, 0.65), height, Thickness: 0.2)));

    [Fact]
    public void Only_the_side_towards_the_shooter_counts()
    {
        var field = Behind(1.1);
        var he = Hex.At(0, 0);
        Assert.Equal(Cover.Half, field.CoverAgainst(he, new Point(0, 20), out var side));
        Assert.Equal(1, side);
        foreach (var degrees in new[] { 30, 45, 60, 90, 120, 135, 150 })
            Assert.Equal(Cover.Half, field.CoverAgainst(he, Away(degrees), out _));
        foreach (var degrees in new[] { 0, 5, 175, 180, 220, 270, 330, 355 })
        {
            Assert.Equal(Cover.None, field.CoverAgainst(he, Away(degrees), out side));
            Assert.Equal(-1, side);
        }

        static Point Away(double degrees) => new(15 * Math.Cos(degrees * Math.PI / 180), 15 * Math.Sin(degrees * Math.PI / 180));
    }

    [Fact]
    public void Between_two_sides_it_is_what_hides_him_that_very_way()
    {
        // A high wall on one side, a low one on the next, and a shooter who goes round from the one to the other.
        var (x, z) = Out(0);
        var (u, v) = Out(1);
        Wall On(string id, double ox, double oz, double height) => new(id, new Point(0.7 * ox - 0.4 * oz, 0.7 * oz + 0.4 * ox), new Point(0.7 * ox + 0.4 * oz, 0.7 * oz - 0.4 * ox), height, Thickness: 0.1);
        var field = new Field(Plans.Empty(40, On("high", x, z, 2), On("low", u, v, 1)));
        Cover Away(double degrees) => field.CoverAgainst(Hex.At(0, 0), new Point(15 * Math.Cos(degrees * Math.PI / 180), 15 * Math.Sin(degrees * Math.PI / 180)), out _);
        Assert.Equal(Cover.Full, Away(30));
        Assert.Equal(Cover.Half, Away(90));
        Assert.Equal(Cover.ThreeQuarters, Away(60));
        for (var degrees = 30; degrees < 90; degrees++) Assert.InRange((int)Away(degrees) - (int)Away(degrees + 1), 0, 1);
    }

    [Fact]
    public void Whoever_has_come_round_to_his_side_of_the_wall_finds_no_cover_however_near_he_is()
    {
        var field = Behind(1.1);
        Assert.Equal(Cover.Half, field.CoverAgainst(Hex.At(0, 0), new Point(0, 1.1), out _));
        foreach (var near in Enumerable.Range(0, 6).Select(Hex.At(0, 0).Neighbour).Where(field.CanStand).Where(n => field.Stand(n).Z < 0.6))
            Assert.Equal(Cover.None, field.CoverAgainst(Hex.At(0, 0), field.Stand(near).Plan, out _));
    }

    [Fact]
    public void Two_behind_the_same_round_tank_who_could_touch_each_other_are_not_covered_by_it()
    {
        var tank = new Prop("t", "tank-round", new Point(0, 0), 2.6, 2.6, 2.8) { Round = true };
        var field = new Field(With(Plans.Empty(20), tank));
        var beside = field.Standable().Where(h => field.Stand(h).Plan.DistanceTo(new Point(0, 0)) < 2).ToList();
        var near = 0;
        foreach (var he in beside)
        {
            Assert.Equal(Cover.Full, field.CoverOf(he).Best);
            foreach (var other in beside.Where(o => o != he && field.Stand(o).Plan.DistanceTo(field.Stand(he).Plan) < 2.5))
            {
                near++;
                Point a = field.Stand(he).Plan, b = field.Stand(other).Plan;
                if (new Point((a.X + b.X) / 2, (a.Z + b.Z) / 2).DistanceTo(new Point(0, 0)) > 1.1) Assert.Equal(Cover.None, field.CoverAgainst(he, b, out _));
            }

            // From the far side of it he is.
            Assert.Equal(Cover.Full, field.CoverAgainst(he, new Point(-6 * field.Stand(he).X, -6 * field.Stand(he).Z), out _));
        }

        Assert.True(near > 10);
    }

    /// <summary>
    /// The whole site against a reckoning made another way: how much of a man's own breadth what is close to him hides from somebody twelve metres off, over the
    /// middle of each side. The two may be a quarter apart and hardly ever more; HEXCOM_COVER_MAP names a folder for a map to look at.
    /// </summary>
    [Fact]
    public void All_over_the_outpost_the_sides_are_what_the_eye_would_say()
    {
        var site = Rosters.Station;
        var field = new Field(site);
        int sides = 0, beside = 0, same = 0, wrong = 0, hexes = 0;
        var kinds = new Dictionary<string, int>();
        var bad = new HashSet<Hex>();
        foreach (var hex in field.Standable())
        {
            var cover = field.CoverOf(hex);
            var close = Close(field, site, hex);
            var any = false;
            for (var side = 0; side < 6; side++)
            {
                var truth = Truth(field, close, hex, side);
                sides++;
                if (truth == Cover.None && cover[side] == Cover.None) continue;
                beside++;
                any = true;
                if (truth == cover[side]) same++;
                if (Math.Abs((int)truth - (int)cover[side]) <= 1) continue;
                wrong++;
                bad.Add(hex);
                var key = $"{truth} taken for {cover[side]}";
                kinds[key] = kinds.GetValueOrDefault(key) + 1;
            }

            if (any) hexes++;
        }

        _out.WriteLine($"{hexes} hexes have something beside them, {beside} sides of {sides}, {same} the same; clearly wrong {wrong} sides in {bad.Count} hexes: {string.Join(", ", kinds.Select(k => $"{k.Key} {k.Value}"))}");
        foreach (var h in bad.Take(25)) _out.WriteLine($"  {h.Point().X:0.0} {h.Point().Z:0.0}: {field.CoverOf(h)} not {string.Concat(Enumerable.Range(0, 6).Select(s => (int)Truth(field, Close(field, site, h), h, s)))}");
        if (Environment.GetEnvironmentVariable("HEXCOM_COVER_MAP") is { Length: > 0 } folder) File.WriteAllText(Path.Combine(folder, "cover.svg"), Map(field, site, bad));
        Assert.True(same > beside * 0.8, $"{same} of {beside}");
        Assert.True(wrong < beside * 0.03, $"{wrong} of {beside}");
    }

    /// <summary>Against shooters from everywhere: whoever is said to have cover has something of him hidden, and whoever is said to have none is in plain view, but for what stands further off.</summary>
    [Fact]
    public void What_the_sides_say_against_a_shooter_is_what_he_would_see()
    {
        var field = new Field(Rosters.Station);
        var hexes = field.Standable().Where(h => field.CoverOf(h).Any).ToList();
        var all = field.Standable().ToList();
        var dice = new Random(4);
        var found = new Dictionary<(Cover, int), int>();
        for (var k = 0; k < 60000; k++)
        {
            Hex he = hexes[dice.Next(hexes.Count)], from = all[dice.Next(all.Count)];
            if (field.Stand(he).DistanceTo(field.Stand(from)) is < 2 or > 30) continue;
            var look = field.LookAt(from, Stance.Standing, he, Stance.Standing, eyeLeans: true);
            if (look.Eyes <= 0) continue;
            var key = (field.CoverAgainst(he, field.Stand(from).Plan, out _), look.Eyes >= 0.95 ? 2 : look.Eyes >= 0.5 ? 1 : 0);
            found[key] = found.GetValueOrDefault(key) + 1;
        }

        foreach (var cover in Enum.GetValues<Cover>())
        {
            var of = Enumerable.Range(0, 3).Select(i => found.GetValueOrDefault((cover, i))).ToArray();
            _out.WriteLine($"{cover}: {of.Sum()} lines, less than half of him seen {of[0]}, more {of[1]}, all {of[2]}");
            if (cover == Cover.None) Assert.True(of[0] < 0.1 * of.Sum());
            else if (cover >= Cover.Half) Assert.True(of[2] < 0.15 * of.Sum());
        }
    }

    /// <summary>Who puts his head out keeps what he leans past, and it never makes him easier to hit than what hides him that way already.</summary>
    [Fact]
    public void Who_leans_out_has_the_best_his_hex_gives()
    {
        var field = new Field(Rosters.Station);
        var hexes = field.Standable().Where(h => field.CoverOf(h).Any).ToList();
        var all = field.Standable().ToList();
        var dice = new Random(4);
        var found = new int[5];
        for (var k = 0; k < 60000; k++)
        {
            Hex he = hexes[dice.Next(hexes.Count)], from = all[dice.Next(all.Count)];
            if (field.Stand(he).DistanceTo(field.Stand(from)) is < 3 or > 30) continue;
            var look = field.LookAt(from, Stance.Standing, he, Stance.Standing, eyeLeans: true, bodyLeans: true);
            if (!look.AtLeaning) continue;
            var cover = Battle.CoverOf(field, from, he, look, Battle.OffGuard.No, out var side);
            found[(int)cover]++;
            Assert.True(cover >= field.CoverAgainst(he, field.Stand(from).Plan, out _) && cover >= field.CoverOf(he).Best && (side >= 0 || look.Eyes <= 0.02 * look.Rounds));
        }

        _out.WriteLine($"leaning with none, 1/4, 1/2, 3/4, full: {string.Join(", ", found)}");
        Assert.True(found[3] + found[4] > 0.75 * found.Sum());
    }

    /// <summary>What is near him, as boxes of height, and how much of him it hides from that side: in small steps along lines straight out.</summary>
    private static Cover Truth(Field field, Site site, Hex hex, int side)
    {
        var feet = field.Stand(hex);
        if (site.Walls.Count + site.Doors.Count + site.Props.Count == 0) return Cover.None;
        var (x, z) = Out(side);
        double hidden = 0, n = 0;
        for (var off = -0.33; off < 0.34; off += 0.06)
        {
            double top = 0;
            for (var t = 0.0; t <= 1.85; t += 0.05) top = Math.Max(top, TopAt(field, site, hex, feet, new Point(feet.X + t * x - off * z, feet.Z + t * z + off * x)));
            n++;
            hidden += top > 1.35 ? 1 : top >= 0.6 ? 0.5 : 0;
        }

        return (Cover)(int)Math.Round(4 * hidden / n, MidpointRounding.AwayFromZero);
    }

    /// <summary>The site with only what stands so near to him that it can be his cover.</summary>
    private static Site Close(Field field, Site site, Hex hex)
    {
        const double near = 1.25;
        var at = field.Stand(hex).Plan;
        bool By(Prop q)
        {
            if (q.Round) return q.Centre.DistanceTo(at) - q.Width / 2 <= near;
            double a = q.TurnDegrees * Math.PI / 180, dx = at.X - q.Centre.X, dz = at.Z - q.Centre.Z;
            return Math.Sqrt(Math.Pow(Math.Max(0, Math.Abs(dx * Math.Cos(a) + dz * Math.Sin(a)) - q.Width / 2), 2) + Math.Pow(Math.Max(0, Math.Abs(dz * Math.Cos(a) - dx * Math.Sin(a)) - q.Depth / 2), 2)) <= near;
        }

        return site with
        {
            Walls = site.Walls.Where(w => Plan.DistanceTo(w.A, w.B, at) - w.Thickness / 2 <= near).ToList(), Doors = site.Doors.Where(d => Plan.DistanceTo(d.A, d.B, at) <= near + 0.05).ToList(),
            Props = site.Props.Where(By).ToList(),
        };
    }

    private static double TopAt(Field field, Site site, Hex hex, Spot feet, Point p)
    {
        var top = 0.0;
        foreach (var w in site.Walls) if (w.Matter is Matter.Solid or Matter.Light && field.GroundAt(p.X, p.Z) + w.Foot - feet.Y < 0.6 && In(w.A, w.B, w.Thickness, p)) top = Math.Max(top, field.GroundAt(p.X, p.Z) + w.Top - feet.Y);
        foreach (var q in site.Props)
        {
            if (q.Matter is not (Matter.Solid or Matter.Light) || q.Centre.DistanceTo(p) > 6) continue;
            var a = q.TurnDegrees * Math.PI / 180;
            double dx = p.X - q.Centre.X, dz = p.Z - q.Centre.Z;
            if (q.Round && dx * dx + dz * dz > q.Width * q.Width / 4) continue;
            if (Math.Abs(dx * Math.Cos(a) + dz * Math.Sin(a)) > q.Width / 2 || Math.Abs(dz * Math.Cos(a) - dx * Math.Sin(a)) > q.Depth / 2) continue;
            // A thing on a deck stands as high as whoever stands on it beside it; from below it is out of reach.
            var deck = q.Centre.Hex() is var on && field.OnDeck(on) || field.OnDeck(hex) && field.GroundAt(p.X, p.Z) + q.Height < feet.Y;
            top = Math.Max(top, deck ? field.OnDeck(hex) ? q.Height : 0 : field.GroundAt(q.Centre.X, q.Centre.Z) + q.Height - feet.Y);
        }

        return top;
    }

    private static bool In(Point a, Point b, double thick, Point p)
    {
        double length = a.DistanceTo(b), ux = (b.X - a.X) / length, uz = (b.Z - a.Z) / length, along = (p.X - a.X) * ux + (p.Z - a.Z) * uz;
        return along >= 0 && along <= length && Math.Abs((p.Z - a.Z) * ux - (p.X - a.X) * uz) <= thick / 2;
    }

    private static string Map(Field field, Site site, HashSet<Hex> bad)
    {
        static Point At((double X, double Z) c) => new(c.X, c.Z);
        static string N(double v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        var svg = new StringBuilder("<svg xmlns='http://www.w3.org/2000/svg' viewBox='-55 -46 114 92' width='2850' height='2300'><rect x='-55' y='-46' width='114' height='92' fill='#1c2024'/>");
        string Box(Point c, double w, double d, double turn, string fill) => $"<rect x='{N(-w / 2)}' y='{N(-d / 2)}' width='{N(w)}' height='{N(d)}' fill='{fill}' transform='translate({N(c.X)} {N(c.Z)}) rotate({N(turn)})'/>";
        string Line(Point a, Point b, double thick, string fill) => $"<line x1='{N(a.X)}' y1='{N(a.Z)}' x2='{N(b.X)}' y2='{N(b.Z)}' stroke='{fill}' stroke-width='{N(Math.Max(0.1, thick))}'/>";
        foreach (var hex in field.Standable())
        {
            svg.Append($"<polygon points='{string.Join(" ", Enumerable.Range(0, 6).Select(i => hex.Corner(i)).Select(c => $"{N(c.X)},{N(c.Z)}"))}' fill='{(bad.Contains(hex) ? "#703050" : "#2a3036")}' stroke='#3a4148' stroke-width='0.03'/>");
            var cover = field.CoverOf(hex);
            var m = hex.Point();
            for (var i = 0; i < 6; i++)
            {
                if (cover[i] == Cover.None) continue;
                Point a = At(hex.Corner(i)), b = At(hex.Corner((i + 1) % 6));
                Point In(Point p) => new(m.X + (p.X - m.X) * 0.84, m.Z + (p.Z - m.Z) * 0.84);
                svg.Append(Line(In(a), In(b), 0.11, new[] { "", "#704018", "#c08030", "#a0c0d0", "#58b0ff" }[(int)cover[i]]));
            }
        }

        foreach (var w in site.Walls) svg.Append(Line(w.A, w.B, w.Thickness, w.Matter switch { Matter.Glass => "#80ffff", Matter.Mesh => "#888888", Matter.Field => "#ff60ff", _ => w.Height <= 1.35 ? "#a08050" : "#d8d8d8" }));
        foreach (var d in site.Doors) svg.Append(Line(d.A, d.B, 0.12, d.Open ? "#305030" : "#60c060"));
        foreach (var q in site.Props) svg.Append(Box(q.Centre, q.Width, q.Depth, q.TurnDegrees, q.Height <= 1.35 ? "#a0805099" : "#b0b0b099"));
        return svg.Append("</svg>").ToString();
    }
}
