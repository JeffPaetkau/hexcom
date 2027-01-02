using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.SiteParts;

/// <summary>A stretch of building that is cut down as one: a wall's length, a corner post, a roof. Its doors and panes go with it.</summary>
internal sealed class Section
{
    public required string Building { get; init; }
    public bool Roof { get; init; }

    /// <summary>The ways it faces outwards, and a point on it. None for a partition.</summary>
    public List<Vector3> Outwards { get; } = new();
    public Vector3 On { get; init; }

    /// <summary>For a corner: the walls that meet in it, which it goes down with.</summary>
    public List<Section> Follows { get; } = new();
    public Kit Outside { get; } = new();
    public Kit Inside { get; } = new();
    public List<GeometryInstance3D> Parts { get; } = new();

    /// <summary>The leaves of its doors, which are never cut lower than <see cref="SiteView.CutLeaf"/>.</summary>
    public List<GeometryInstance3D> Leaves { get; } = new();

    public float Cut = SiteBuildings.Whole, CutTo = SiteBuildings.Whole;
    public float Fade, FadeTo;
}

/// <summary>A door's leaves and how far they have slid.</summary>
internal sealed class DoorView
{
    public required Node3D Left { get; init; }
    public required Node3D Right { get; init; }
    public required Vector3 Slide { get; init; }
    public float Open, OpenTo, Speed = 2f;

    /// <summary>It stands, or is to stand, a hand's breadth open: nobody gets through, and for whatever asks it is a shut door.</summary>
    public bool Cracked;

    /// <summary>Half the gap between the leaves then, metres, as the rules have it.</summary>
    private const float HalfGap = 0.06f;

    /// <summary>How far open that is: they do not slide evenly.</summary>
    public float Crack
    {
        get
        {
            float share = HalfGap / Slide.Length(), low = 0, high = 1;
            for (var i = 0; i < 16; i++)
                if ((low + high) / 2 is var at && at * at * (3 - 2 * at) < share) low = at; else high = at;
            return high;
        }
    }
    public List<GeometryInstance3D> Leaves { get; } = new();

    /// <summary>The bar across it, if the squad takes it to be locked.</summary>
    public GeometryInstance3D? Bar { get; init; }

    public void Settle()
    {
        var t = Open * Open * (3 - 2 * Open);
        if (Open > 0 && Bar is not null) Bar.Visible = false;
        Left.Position = -Slide * t;
        Right.Position = Slide * t;
    }
}

/// <summary>
/// Buildings from their walls: whatever line of walls the site gives is clad in what that building is made of (cast panels, profiled sheet, blockwork), and
/// every hole in it gets a frame. Roofs are dressed by hand, since a tactics camera sees little else of a shut building.
/// </summary>
internal sealed class SiteBuildings
{
    public const float Whole = 100f;

    private readonly Site _site;
    private readonly Paints _paints;
    private readonly Node3D _into;

    public List<Section> Sections { get; } = new();
    public Dictionary<string, DoorView> Doors { get; } = new();
    public Dictionary<string, MeshInstance3D> Panes { get; } = new();

    /// <summary>Where the boards hang, so that nothing is hung over them.</summary>
    public List<Vector3> Boards { get; } = new();

    /// <summary>The kits things standing indoors go into, by building.</summary>
    public Dictionary<string, Kit> Rooms { get; } = new();

    public SiteBuildings(Site site, Paints paints, Node3D into) => (_site, _paints, _into) = (site, paints, into);

    private enum Clothing { Cast, Sheet, Block, Cabin }

    /// <summary>What a building is put up from, and what somebody painted its rooms with, once.</summary>
    private readonly record struct Style(Clothing Of, Finish Wall, Finish Trim, Finish Leaf, Finish Room, Finish Dado);

    private static Style Of(string building) => building switch
    {
        "main" => new(Clothing.Cast, new(Stuff.SlabWall, new Color(0.545f, 0.535f, 0.510f), 0.92f), Paints.Galvanised, new(Stuff.Dark, new Color(0.405f, 0.440f, 0.455f), 0.66f),
            new(Stuff.Dark, new Color(0.560f, 0.555f, 0.530f), 0.80f), new(Stuff.Dark, new Color(0.375f, 0.385f, 0.375f), 0.76f)),
        "barracks" => new(Clothing.Sheet, new(Stuff.Paint, new Color(0.440f, 0.450f, 0.405f), 0.7f, 0.05f), Paints.Galvanised, new(Stuff.Paint, new Color(0.400f, 0.330f, 0.255f), 0.65f),
            new(Stuff.Dark, new Color(0.580f, 0.560f, 0.515f), 0.80f), new(Stuff.Dark, new Color(0.415f, 0.400f, 0.360f), 0.76f)),
        "shed" => new(Clothing.Block, new(Stuff.Blockwork, new Color(0.530f, 0.515f, 0.480f), 0.92f), Paints.Galvanised, new(Stuff.Paint, new Color(0.360f, 0.375f, 0.335f), 0.6f),
            new(Stuff.Blockwork, new Color(0.575f, 0.570f, 0.540f), 0.85f), new(Stuff.Blockwork, new Color(0.440f, 0.450f, 0.430f), 0.7f)),
        _ => new(Clothing.Cabin, new(Stuff.Paint, new Color(0.590f, 0.580f, 0.540f), 0.65f, 0.05f), Paints.Slate, new(Stuff.Dark, new Color(0.345f, 0.385f, 0.375f), 0.66f),
            new(Stuff.Dark, new Color(0.590f, 0.585f, 0.555f), 0.80f), new(Stuff.Dark, new Color(0.420f, 0.425f, 0.410f), 0.76f)),
    };

    /// <summary>What a building's wall shows to one side, and whether that is sheet metal: for what flies off it.</summary>
    public static (Color Paint, bool Sheet) Skin(string building, bool inside, float up)
    {
        var style = Of(building);
        return ((inside ? up < 1.12f ? style.Dado : style.Room : style.Wall).Tint, !inside && style.Of is (Clothing.Sheet or Clothing.Cabin));
    }

    public static Color Leaf(string building) => Of(building).Leaf.Tint;

    /// <summary>The section each wall is part of, for what else is hung on it.</summary>
    public Dictionary<string, Section> Walls { get; } = new();

    /// <param name="furnish">Hangs its own things on the walls before they are done.</param>
    public void Build(Action furnish)
    {
        foreach (var building in _site.Buildings)
        {
            Rooms[building.Id] = new Kit();
            Floor(building);
            foreach (var line in _site.Walls.Where(w => w.Building == building.Id).GroupBy(LineOf)) Line(building, line.ToList());
            Corners(building);
            var roof = new Section { Building = building.Id, Roof = true, On = Middle(building) };
            Sections.Add(roof);
            new Roofs(roof.Outside, building, _site).Build(roof.Inside);
        }

        furnish();
        foreach (var section in Sections)
        {
            var name = $"{section.Building}_{Sections.IndexOf(section)}";
            if (section.Outside.Node(name + "_out", section.Roof ? _paints.RoofOutside : _paints.WallOutside, _paints.Decals, SiteView.OutdoorLayer) is { } outside) Keep(section, outside);
            if (section.Inside.Node(name + "_in", section.Roof ? _paints.RoofInside : _paints.WallInside, _paints.DecalsInside, SiteView.IndoorLayer, section.Outside.Empty) is { } inside) Keep(section, inside);
        }
    }

    private void Keep(Section section, GeometryInstance3D part, bool leaf = false)
    {
        _into.AddChild(part);
        (leaf ? section.Leaves : section.Parts).Add(part);
        if (leaf) part.SetInstanceShaderParameter("leaf", 1f);
        if (part is not MeshInstance3D { CastShadow: GeometryInstance3D.ShadowCastingSetting.On } seen) return;
        // To look in, a roof is lifted and walls are cut down; the sun knows nothing of that. What throws the shadow is a twin that is never cut,
        // so by day a room is lit through its windows whether or not anybody is looking.
        seen.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        _into.AddChild(new MeshInstance3D { Name = seen.Name + "_shade", Mesh = seen.Mesh, Layers = seen.Layers, CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly });
    }

    private static Vector3 V(Point p, float y = 0) => new((float)p.X, y, (float)p.Z);

    private static Vector3 Middle(Building b) => new((float)b.Outline.Average(p => p.X), 0, (float)b.Outline.Average(p => p.Z));

    private static (int, int) LineOf(Wall w)
    {
        var a = Math.Atan2(w.B.Z - w.A.Z, w.B.X - w.A.X);
        if (a < -0.001) a += Math.PI;
        if (a > Math.PI - 0.02) a -= Math.PI;
        return ((int)Math.Round(a * 100), (int)Math.Round((-Math.Sin(a) * w.A.X + Math.Cos(a) * w.A.Z) * 8));
    }

    /// <summary>
    /// A board with papers on it, at eye height on the wall nearest each table, desk and couch. Part of the wall, so that it goes down with it
    /// when the wall is cut to look in.
    /// </summary>
    private void Pins(Kit kit, Building building, List<Wall> walls)
    {
        static bool Whole(Wall q) => q.Foot == 0 && q.Height > 2.5 && q.A.DistanceTo(q.B) > 1.9;
        foreach (var prop in _site.Props.Where(p => p.Look is "table" or "desk" or "couch" && Plan.Inside(building.Outline, p.Centre)))
        {
            var wall = _site.Walls.Where(q => q.Building == building.Id && Whole(q)).OrderBy(q => Plan.DistanceTo(q.A, q.B, prop.Centre)).First();
            if (!walls.Contains(wall) || Plan.DistanceTo(wall.A, wall.B, prop.Centre) > 3) continue;
            double dx = wall.B.X - wall.A.X, dz = wall.B.Z - wall.A.Z, l = Math.Sqrt(dx * dx + dz * dz);
            var t = Math.Clamp(((prop.Centre.X - wall.A.X) * dx + (prop.Centre.Z - wall.A.Z) * dz) / (l * l), 0.9 / l, 1 - 0.9 / l);
            var n = new Vector3((float)(-dz / l), 0, (float)(dx / l));
            var on = new Vector3((float)(wall.A.X + dx * t), 1.55f, (float)(wall.A.Z + dz * t));
            if (n.Dot(V(prop.Centre) - on) < 0) n = -n;
            Boards.Add(on);
            var rng = new Random(prop.Id.Aggregate(7, (h, ch) => h * 31 + ch) & 0xffff);
            kit.Push(new Transform3D(new Basis(Vector3.Up.Cross(n), Vector3.Up, n), on + n * ((float)wall.Thickness / 2 + 0.025f)));
            kit.Hung = 1.1f;
            // A dull dark slab that shows what the day needs, and paper stuck over it all the same.
            kit.Box(Vector3.Zero, new Vector3(1.3f, 0.8f, 0.035f), Casing.Darker(0.62f), 0.012f);
            kit.Box(new Vector3(0, 0, 0.0165f), new Vector3(1.22f, 0.72f, 0.006f), Paints.Black.Darker(0.8f), 0);
            kit.Decal(Marks.Screen(rng.Next(4)), new Vector3(0.24f, 0.02f, 0.020f), Vector3.Back, Vector3.Up, 0.66f, 0.60f, null, 0.35f, 0.002f);
            kit.Hung = null;
            for (var i = 0; i < 3; i++)
            {
                kit.Decal(Marks.Paper(rng.Next(3)), new Vector3(-0.5f + 0.17f * i, (float)(rng.NextDouble() - 0.5) * 0.4f, 0.021f), Vector3.Back, new Vector3((float)rng.NextDouble() * 0.2f - 0.1f, 1, 0), 0.16f, 0.22f, null, 0, 0.003f + 0.001f * i);
            }
            kit.Pop();
        }
    }

    // Walls --------------------------------------------------------------------------------------------------------------------------

    private void Line(Building building, List<Wall> walls)
    {
        var style = Of(building.Id);
        var first = walls[0];
        var along = (V(first.B) - V(first.A)).Normalized();
        var normal = new Vector3(along.Z, 0, -along.X);
        var mid = walls.Aggregate(Vector3.Zero, (s, w) => s + V(w.A) + V(w.B)) / (walls.Count * 2);
        bool In(Vector3 p) => Plan.Inside(building.Outline, new Point(p.X, p.Z));
        bool a = In(mid + normal * 0.4f), b = In(mid - normal * 0.4f);
        var outer = a != b;
        if (outer && a) normal = -normal;
        along = Vector3.Up.Cross(normal);

        var section = new Section { Building = building.Id, On = mid };
        if (outer) section.Outwards.Add(normal);
        Sections.Add(section);
        Pins(section.Inside, building, walls);

        var origin = V(first.A);
        var frame = new Transform3D(new Basis(along, Vector3.Up, normal), origin);
        section.Outside.Push(frame);
        section.Inside.Push(frame);

        var rng = new Random((int)(mid.X * 31 + mid.Z * 17));
        foreach (var wall in walls)
        {
            Walls[wall.Id] = section;
            // Under a window the wall stands to the sill when the rest is cut lower: that is how high one has to climb, or may crouch behind.
            section.Outside.Hung = section.Inside.Hung = wall.Id.EndsWith("-sill") ? Kit.Stays : wall.Foot > 0.3 ? (float)wall.Foot : null;
            float x0 = (V(wall.A) - origin).Dot(along), x1 = (V(wall.B) - origin).Dot(along);
            if (x0 > x1) (x0, x1) = (x1, x0);
            float foot = (float)wall.Foot, top = (float)wall.Top, half = (float)wall.Thickness / 2;
            if (wall.Matter == Matter.Glass)
            {
                Window(section, style, wall, x0, x1, foot, top, outer);
                continue;
            }
            if (outer)
            {
                Shell(section.Outside, x0, x1, foot, top, half, 1, style.Of is Clothing.Sheet or Clothing.Cabin ? Paints.DarkSteel : style.Wall);
                Clad(section.Outside, style, x0, x1, foot, top, half, rng);
            }
            // A line of partitions may run on into the open, as at a porch: each length answers for its own two sides.
            var centre = (V(wall.A) + V(wall.B)) / 2;
            foreach (var side in outer ? new[] { -1 } : new[] { 1, -1 })
            {
                if (outer || In(centre + normal * side * 0.4f))
                {
                    Shell(section.Inside, x0, x1, foot, top, half, side, style.Of == Clothing.Block ? style.Room : new Finish(Stuff.Dark, new Color(0.265f, 0.268f, 0.262f), 0.8f));
                    Line(section.Inside, style, x0, x1, foot, top, half, side, Angles(building, wall, origin, along, normal, x0, x1, side));
                    continue;
                }
                if (side < 0) section.Outside.Push(Vector3.Zero, 180);
                var (from, to) = side > 0 ? (x0, x1) : (-x1, -x0);
                Shell(section.Outside, from, to, foot, top, half, 1, style.Wall);
                Clad(section.Outside, style, from, to, foot, top, half, rng);
                if (side < 0) section.Outside.Pop();
            }
        }
        section.Outside.Hung = section.Inside.Hung = null;
        foreach (var door in _site.Doors.Where(d => d.Building == building.Id))
        {
            Vector3 p = V(door.A) - origin, q = V(door.B) - origin;
            if (Mathf.Abs(p.Dot(normal)) > 0.05f || Mathf.Abs(q.Dot(normal)) > 0.05f) continue;
            Door(section, style, door, Mathf.Min(p.Dot(along), q.Dot(along)), Mathf.Max(p.Dot(along), q.Dot(along)), outer, frame, (float)first.Thickness / 2);
        }
        // An opening with a lintel and no door is an arch: it still wants a frame.
        foreach (var arch in walls.Where(w => w.Id.Contains("-arch-")))
        {
            float x0 = (V(arch.A) - origin).Dot(along), x1 = (V(arch.B) - origin).Dot(along);
            Frame(section.Inside, section.Inside, Mathf.Min(x0, x1), Mathf.Max(x0, x1), (float)arch.Foot, (float)arch.Thickness / 2, false);
            Standing(section.Inside, Mathf.Min(x0, x1), Mathf.Max(x0, x1), (float)arch.Foot, (float)arch.Thickness / 2, Casing with { Tint = new Color(0.560f, 0.555f, 0.530f) }, false);
        }
        section.Outside.Pop();
        section.Inside.Pop();
    }

    /// <summary>Every angle that another wall makes with this side of this one: where along it, and which way it is dark from there and how far.</summary>
    private List<(float At, int Way, float Wide)> Angles(Building building, Wall wall, Vector3 origin, Vector3 along, Vector3 normal, float x0, float x1, int side)
    {
        var half = (float)wall.Thickness / 2;
        var found = new List<(float, int, float)>();
        var done = new HashSet<(int, int)>();
        foreach (var other in _site.Walls.Where(w => w.Building == building.Id && w.Foot == 0))
        foreach (var (near, far) in new[] { (V(other.A), V(other.B)), (V(other.B), V(other.A)) })
        {
            var on = near - origin;
            var away = far - near;
            if (Mathf.Abs(away.Normalized().Dot(along)) > 0.5f || Mathf.Abs(on.Dot(normal)) > half + 0.22f || Mathf.Sign(away.Dot(normal)) != side) continue;
            float t = on.Dot(along), skin = (float)other.Thickness / 2 + 0.014f;
            foreach (var way in new[] { -1, 1 })
            {
                float a = t + way * skin, wide = Mathf.Min(0.62f, way > 0 ? x1 - a : a - x0);
                if (a < x0 - 0.05f || a > x1 + 0.05f || wide < 0.12f || !done.Add((Mathf.RoundToInt(a * 20), way))) continue;
                found.Add((a, way, wide));
            }
        }
        return found;
    }

    /// <summary>One half of a wall's thickness, closed all round, so that cutting it shows a solid edge.</summary>
    private static void Shell(Kit kit, float x0, float x1, float foot, float top, float half, int side, Finish f)
        => kit.Box(new Vector3((x0 + x1) / 2, (foot + top) / 2 + 0.005f, side * half / 2), new Vector3(x1 - x0, top - foot - 0.01f, half), f, 0);

    private static void Slab(Kit kit, float x0, float x1, float y0, float y1, float foot, float top, float z, float thick, Finish f, float bevel = 0.018f)
    {
        y0 = Mathf.Max(y0, foot);
        y1 = Mathf.Min(y1, top);
        if (y1 - y0 < 0.05f || x1 - x0 < 0.05f) return;
        kit.Box(new Vector3((x0 + x1) / 2, (y0 + y1) / 2, z + thick / 2 * Mathf.Sign(z)), new Vector3(x1 - x0, y1 - y0, thick), f, bevel);
    }

    /// <summary>The outside of a wall, in whatever this building is made of, with what the weather and the electrician have put on it since.</summary>
    private static void Clad(Kit kit, Style style, float x0, float x1, float foot, float top, float half, Random rng)
    {
        float length = x1 - x0, middle = (x0 + x1) / 2;
        var clear = foot == 0 && top > 2.8f;
        switch (style.Of)
        {
            case Clothing.Cast:
            {
                // Storey-high panels, each poured on another day, with a joint a thumb wide between.
                var count = Mathf.Max(1, Mathf.RoundToInt(length / 2.9f));
                for (var i = 0; i < count; i++)
                    Slab(kit, x0 + length * i / count + 0.009f, x0 + length * (i + 1) / count - 0.009f, 0.02f, top, foot, top, half, 0.045f + 0.008f * (float)rng.NextDouble(), style.Wall.Darker(0.92f + 0.14f * (float)rng.NextDouble()), 0.010f);
                break;
            }
            case Clothing.Sheet:
            {
                Slab(kit, x0, x1, 0.0f, 0.36f, foot, top, half, 0.06f, Paints.Concrete.Darker(0.85f), 0.01f);
                var low = Mathf.Max(foot, 0.32f);
                if (top - low < 0.05f) break;
                // Sheets a metre wide, and here and there one that was put in later.
                var count = Mathf.Max(1, Mathf.RoundToInt(length / 1.05f));
                for (var i = 0; i < count; i++)
                {
                    var f = rng.NextDouble() < 0.10 ? Paints.Galvanised with { Tint = new Color(0.55f, 0.55f, 0.54f) } : style.Wall.Darker(0.94f + 0.10f * (float)rng.NextDouble());
                    kit.Ribbed(new Vector3(x0 + length * i / count, low, half + 0.055f), new Vector3(length / count, 0, 0), new Vector3(0, top - low, 0), Vector3.Back, f, 0.21f, 0.030f);
                }
                if (clear) Slab(kit, x0, x1, top - 0.10f, top, foot, top, half, 0.07f, style.Trim, 0.006f);
                break;
            }
            case Clothing.Block:
                Slab(kit, x0, x1, 0f, 0.20f, foot, top, half, 0.035f, Paints.Concrete.Darker(0.82f), 0.01f);
                Slab(kit, x0, x1, 0.20f, top, foot, top, half, 0.020f, style.Wall, 0.006f);
                if (clear) Slab(kit, x0, x1, top - 0.26f, top, foot, top, half, 0.035f, Paints.Concrete, 0.012f);
                break;
            default:
            {
                Slab(kit, x0, x1, 0f, 0.16f, foot, top, half, 0.05f, Paints.DarkSteel, 0.01f);
                var count = Mathf.Max(1, Mathf.RoundToInt(length / 1.2f));
                for (var i = 0; i < count; i++) Slab(kit, x0 + length * i / count + 0.004f, x0 + length * (i + 1) / count - 0.004f, 0.16f, top, foot, top, half, 0.030f, style.Wall.Darker(0.95f + 0.08f * (float)rng.NextDouble()), 0.006f);
                break;
            }
        }
        var z = half + (style.Of == Clothing.Block ? 0.030f : 0.066f);
        // Rain, from the eaves down and from under every sill; and what the yard has splashed back up.
        if (top - foot > 0.5f)
        {
            var runs = Mathf.Max(1, Mathf.RoundToInt(length / 2.2f));
            for (var i = 0; i < runs; i++)
            {
                if (rng.NextDouble() < 0.18) continue;
                var tall = Mathf.Min(top - foot, 1.2f + 1.6f * (float)rng.NextDouble());
                var rust = rng.NextDouble() < 0.22;
                kit.Decal(rust ? Marks.RustRuns : Marks.Runs, new Vector3(x0 + length * (i + 0.5f) / runs, top - tall / 2 - 0.02f, z), Vector3.Back, Vector3.Up, length / runs * 0.98f, tall, new Color(1, 1, 1, rust ? 0.45f : 0.55f + 0.35f * (float)rng.NextDouble()), 0, 0.004f);
            }
        }
        if (!clear || length < 1.3f) return;
        kit.Hung = 1;
        // One stretch in three has something fixed to it, all of it either flat to the wall or above a head.
        var pick = rng.NextDouble();
        if (pick < 0.24)
        {
            var x = middle + 0.3f * ((float)rng.NextDouble() - 0.5f);
            foreach (var s in new[] { -0.3f, 0.3f }) kit.Box(new Vector3(x + s, 2.18f, half + 0.22f), new Vector3(0.04f, 0.04f, 0.40f), Paints.Galvanised, 0.004f);
            var shell = Moulding.Darker(0.96f + 0.06f * (float)rng.NextDouble());
            kit.Box(new Vector3(x, 2.50f, half + 0.26f), new Vector3(0.86f, 0.62f, 0.32f), shell, 0.09f);
            kit.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), new Vector3(x - 0.10f, 2.50f, half + 0.418f)));
            Parts.FanFace(kit, 0.22f, shell.Darker(0.80f), 1);
            kit.Pop();
            kit.Pipe(new[] { new Vector3(x + 0.36f, 2.36f, half + 0.12f), new Vector3(x + 0.50f, 2.30f, z + 0.02f), new Vector3(x + 0.50f, 0.25f, z + 0.02f) }, 0.018f, Paints.Bone.Darker(0.85f), 0.08f, 6);
            kit.Decal(Marks.RustRuns, new Vector3(x, 1.65f, z), Vector3.Back, Vector3.Up, 0.7f, 1.1f, new Color(1, 1, 1, 0.75f), 0, 0.006f);
        }
        else if (pick < 0.50)
        {
            var x = middle;
            kit.Scan("power-box", new Vector3(x, 1.15f, z + 0.06f), new Vector3(0.36f, 0.50f, 0.15f), 0);
            kit.Pipe(new[] { new Vector3(x + 0.06f, 1.62f, z + 0.03f), new Vector3(x + 0.06f, 2.55f, z + 0.03f), new Vector3(x1 - 0.1f, 2.55f, z + 0.03f) }, 0.014f, Paints.Galvanised, 0.06f, 6);
            kit.Decal(Marks.Volts, new Vector3(x + 0.36f, 1.55f, z), Vector3.Back, Vector3.Up, 0.17f, 0.17f, null, 0, 0.008f);
        }
        else if (pick < 0.66)
        {
            kit.Box(new Vector3(middle, 2.25f, z + 0.01f), new Vector3(0.62f, 0.46f, 0.03f), Paints.Galvanised, 0.006f);
            kit.Box(new Vector3(middle, 2.25f, z + 0.028f), new Vector3(0.54f, 0.38f, 0.01f), Paints.Grille.Darker(0.8f), 0);
        }
        kit.Hung = null;
        // A drain down from the gutter at one end.
        if (rng.NextDouble() < 0.4)
        {
            var x = x0 + 0.22f;
            kit.Pipe(new[] { new Vector3(x, top - 0.02f, z + 0.05f), new Vector3(x, 0.24f, z + 0.05f), new Vector3(x, 0.10f, z + 0.16f) }, 0.042f, Paints.Galvanised.Darker(0.9f), 0.07f, 8);
            foreach (var y in new[] { 0.8f, 2.2f }) kit.Box(new Vector3(x, y, z + 0.03f), new Vector3(0.13f, 0.04f, 0.09f), Paints.Galvanised, 0.004f);
        }
    }

    /// <summary>The inside of a wall: whatever it is built of, painted, darker to the height of a chair back; a kicked skirting, a cable tray up high, scuffs.</summary>
    private static void Line(Kit kit, Style style, float x0, float x1, float foot, float top, float half, int side, List<(float At, int Way, float Wide)> angles)
    {
        var z = half * side;
        Slab(kit, x0, x1, 0.02f, 0.13f, foot, top, z, 0.016f, Paints.Black.Darker(1.3f), 0.004f);
        if (style.Of == Clothing.Block) Slab(kit, x0, x1, 0.13f, 1.12f, foot, top, z, 0.004f, style.Dado, 0);
        else
        {
            // Lined in two tones with matt panels as wide as a man can carry, a finger's joint between them: what is behind shows dark in it.
            var count = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 1.25f));
            for (var i = 0; i < count; i++)
            {
                float a = Mathf.Lerp(x0, x1, (float)i / count) + 0.005f, b = Mathf.Lerp(x0, x1, (i + 1f) / count) - 0.005f, tone = 0.97f + 0.05f * ((i * 5 + (int)(x1 * 3)) & 3) / 3f;
                Slab(kit, a, b, 0.135f, 1.105f, foot, top, z, 0.014f, style.Dado.Darker(tone), 0);
                Slab(kit, a, b, 1.120f, 2.655f, foot, top, z, 0.011f, style.Room.Darker(tone), 0);
                Slab(kit, a, b, 2.705f, top, foot, top, z, 0.011f, style.Room.Darker(tone * 0.94f), 0);
            }
        }
        // Dark in the angles, painted on in a few steps over the panels and a hair before them.
        const int steps = 4;
        float Light(float x) => angles.Aggregate(1f, (l, q) => { var u = (x - q.At) * q.Way / 0.62f; return u is >= 0 and < 1 ? l * (1 - 0.55f * (1 - u) * (1 - u)) : l; });
        var tiers = style.Of == Clothing.Block ? new[] { (0.13f, 1.12f, 0.005f, style.Dado), (1.12f, top, 0.001f, style.Room) } : new[] { (0.135f, 1.105f, 0.015f, style.Dado), (1.120f, 2.655f, 0.012f, style.Room), (2.705f, top, 0.012f, style.Room.Darker(0.94f)) };
        foreach (var (at, way, wide) in angles)
            for (var i = 0; i < steps; i++)
            {
                float a = at + way * wide * i / steps, b = at + way * wide * (i + 1) / steps;
                foreach (var (y0, y1, off, f) in tiers)
                {
                    float lo = Mathf.Max(y0, foot), hi = Mathf.Min(y1, top - 0.005f), front = z + side * off;
                    if (hi - lo < 0.05f) continue;
                    kit.Shaded(new Vector3(a, lo, front), new Vector3(b, lo, front), new Vector3(b, hi, front), new Vector3(a, hi, front), new Vector3(0, 0, side), f, Light(a + way * 0.0001f), Light(b - way * 0.0001f));
                }
            }
        var was = kit.Hung;
        kit.Hung = 2.6f;
        Slab(kit, x0, x1, 2.66f, 2.70f, foot, top, z, 0.10f, Paints.Galvanised.Darker(0.85f), 0.004f);
        kit.Hung = was;
        if (foot is > 0 and < 2) return;
        kit.Hung = 2.6f;
        // The cables lie in it all along the wall, over the doors as well.
        for (var i = 0; i < 3; i++) kit.Bar(new Vector3(x0, 2.715f + 0.01f * i, z + side * (0.02f + 0.025f * i)), new Vector3(x1, 2.715f + 0.01f * i, z + side * (0.02f + 0.025f * i)), 0.011f, i == 1 ? Paints.Blanket : Paints.Rubber, 5, false);
        kit.Hung = was;
        if (x1 - x0 < 0.7f || foot > 0) return;
        kit.Hung = 2.6f;
        var rng = new Random((int)(x0 * 91 + half * 700 + side * 13 + x1 * 7));
        var n = new Vector3(0, 0, side);
        // The one that was pulled in later was never clipped up: it hangs from tie to tie, and where it goes down to something it is taped.
        if (x1 - x0 > 1.5f && rng.NextDouble() < 0.7)
        {
            // Its ends come up out of the tray, clear of the corners.
            float c0 = x0 + 0.38f, c1 = x1 - 0.38f;
            var spans = Mathf.Max(1, Mathf.RoundToInt((c1 - c0) / 1.7f));
            var loose = new List<Vector3> { new(c0 - 0.16f, 2.722f, z + side * 0.06f) };
            for (var s = 0; s < spans; s++)
            {
                float a = Mathf.Lerp(c0, c1, (float)s / spans), b = Mathf.Lerp(c0, c1, (s + 1f) / spans), sag = 0.07f + 0.17f * (float)rng.NextDouble();
                for (var i = 0; i < 6; i++) { var q = i / 6f; loose.Add(new Vector3(Mathf.Lerp(a, b, q), 2.675f - sag * 4 * q * (1 - q), z + side * (0.112f - 0.02f * 4 * q * (1 - q)))); }
                kit.Box(new Vector3(a, 2.675f, z + side * 0.105f), new Vector3(0.014f, 0.06f, 0.028f), Paints.Bone.Darker(0.75f), 0.003f);
            }
            loose.Add(new Vector3(c1, 2.675f, z + side * 0.112f));
            loose.Add(new Vector3(c1 + 0.16f, 2.722f, z + side * 0.06f));
            kit.Box(new Vector3(c1, 2.675f, z + side * 0.105f), new Vector3(0.014f, 0.06f, 0.028f), Paints.Bone.Darker(0.75f), 0.003f);
            kit.Pipe(loose, 0.010f, Paints.Rubber.Darker(1.3f), 0.05f, 5);
        }
        // Under the tray, where it has sweated.
        for (var i = 0; i < 1 + (int)((x1 - x0) / 2.2f); i++) kit.Decal(rng.NextDouble() < 0.3 ? Marks.RustRuns : Marks.Runs, new Vector3(Mathf.Lerp(x0 + 0.27f, x1 - 0.27f, (float)rng.NextDouble()), 2.16f, z), n, Vector3.Up, 0.22f + 0.30f * (float)rng.NextDouble(), 0.98f, new Color(1, 1, 1, 0.55f + 0.3f * (float)rng.NextDouble()), 0, 0.0165f);
        kit.Hung = null;
        // Clear of the ends, or it hangs in the air across the doorway there.
        if (rng.NextDouble() < 0.4 && x1 - x0 > 1.05f) kit.Decal(Marks.Cracks, new Vector3(Mathf.Lerp(x0 + 0.51f, x1 - 0.51f, (float)rng.NextDouble()), 1.9f, z), n, Vector3.Up, 1.0f, 1.3f, new Color(1, 1, 1, 0.5f), 0, 0.004f);
        if (rng.NextDouble() < 0.5)
        {
            var x = Mathf.Lerp(x0 + 0.2f, x1 - 0.2f, (float)rng.NextDouble());
            kit.Box(new Vector3(x, 0.38f, z + side * 0.015f), new Vector3(0.15f, 0.09f, 0.03f), Paints.Bone.Darker(0.82f), 0.005f);
            kit.Blot(new Vector3(x + 0.02f, 0.37f, z), n, Vector3.Up, 0.42f, 0.36f, new Color(0.24f, 0.22f, 0.19f, 0.6f), 0.0165f);
        }
    }

    /// <summary>Round every door and way through: the same stuff as what is left standing when the wall is cut down, so that whole it is one frame and not two.</summary>
    private static readonly Finish Casing = new(Stuff.Dark, new Color(0.500f, 0.500f, 0.485f), 0.68f, 0.03f);

    private static void Frame(Kit front, Kit back, float x0, float x1, float high, float half, bool outer)
    {
        for (var side = -1; side <= 1; side += 2)
        {
            var kit = side > 0 ? front : back;
            var reach = half + (outer && side > 0 ? 0.09f : 0.025f);
            foreach (var x in new[] { x0 - 0.03f, x1 + 0.03f })
                kit.Box(new Vector3(x, high / 2 + 0.02f, side * reach / 2), new Vector3(0.09f, high + 0.04f, reach), Casing, 0.012f);
            kit.Hung = high;
            kit.Box(new Vector3((x0 + x1) / 2, high + 0.045f, side * reach / 2), new Vector3(x1 - x0 + 0.15f, 0.10f, reach), Casing, 0.012f);
            kit.Hung = null;
        }
    }

    /// <summary>
    /// What is left of an opening when its wall is cut down to look in: two slim posts and a head at their full height, and on the floor, across the thickness
    /// of the wall, a sill that feet have worn light. A door's is of steel, with the slot its leaves run in; a plain way through has a painted casing and bare
    /// concrete. All of it is thinner than the wall and lies inside it while that is whole.
    /// </summary>
    private static void Standing(Kit kit, float x0, float x1, float high, float half, Finish f, bool door)
    {
        float middle = (x0 + x1) / 2, wide = x1 - x0, thick = door ? 0.085f : 0.11f;
        var was = kit.Hung;
        kit.Hung = Kit.Stays;
        foreach (var x in new[] { x0 - 0.028f, x1 + 0.028f }) kit.Box(new Vector3(x, high / 2 + 0.02f, 0), new Vector3(0.062f, high + 0.04f, thick), f, 0.005f);
        kit.Box(new Vector3(middle, high + 0.045f, 0), new Vector3(wide + 0.118f, door ? 0.085f : 0.062f, thick), f, 0.005f);
        kit.Hung = was;
        var deep = 2 * half + 0.05f;
        kit.Box(new Vector3(middle, 0.036f, 0), new Vector3(wide - 0.02f, 0.024f, deep), door ? Paints.Galvanised with { Tint = new Color(0.62f, 0.615f, 0.60f), Metal = 0.25f } : Paints.Concrete.Darker(1.16f), 0.004f);
        if (door) kit.Box(new Vector3(middle, 0.0475f, 0), new Vector3(wide - 0.02f, 0.002f, 0.035f), Paints.Black, 0);
        kit.Decal(Marks.Runs, new Vector3(middle, 0.050f, 0), Vector3.Up, Vector3.Right, deep, wide * 0.9f, new Color(1, 1, 1, 0.35f), 0, 0.002f);
    }

    private void Door(Section section, Style style, Door door, float x0, float x1, bool outer, Transform3D frame, float half)
    {
        Kit front = outer ? section.Outside : section.Inside, back = section.Inside;
        float high = (float)door.Height, middle = (x0 + x1) / 2, wide = x1 - x0;
        // One at the back of a porch hangs in a line of partitions, and yet it is a way in.
        var outline = _site.Buildings.First(b => b.Id == door.Building).Outline;
        var outside = new[] { -1f, 1f }.Any(s => { var p = frame * new Vector3(middle, 0, s * 0.5f); return !Plan.Inside(outline, new Point(p.X, p.Z)); });
        Frame(front, back, x0, x1, high, half, outer);
        Standing(back, x0, x1, high, half, Casing with { Tint = new Color(0.560f, 0.560f, 0.545f) }, true);
        if (outer)
        {
            // A deep collar round it, moulded in one, with the black of the seal inside: whatever blows here stays out.
            foreach (var x in new[] { x0 - 0.13f, x1 + 0.13f }) front.Box(new Vector3(x, high / 2 + 0.08f, half + 0.055f), new Vector3(0.23f, high + 0.16f, 0.21f), Moulding, 0.05f);
            foreach (var x in new[] { x0 + 0.004f, x1 - 0.004f }) front.Box(new Vector3(x, high / 2, half + 0.03f), new Vector3(0.03f, high, 0.17f), Paints.Rubber, 0.006f);
            front.Hung = high;
            front.Box(new Vector3(middle, high + 0.13f, half + 0.055f), new Vector3(wide + 0.49f, 0.23f, 0.21f), Moulding, 0.05f);
            front.Hung = null;
            // A worn step, a hood, a lamp let into the collar, and an eye over the keypad.
            front.Block(new Vector3(middle, 0, half + 0.45f), new Vector3(wide + 0.5f, 0.05f, 0.95f), Paints.Concrete.Darker(0.86f), 0.012f);
            front.Decal(Marks.Oil, new Vector3(middle, 0.052f, half + 0.6f), Vector3.Up, Vector3.Forward, wide + 0.4f, 0.9f, new Color(1, 1, 1, 0.55f), 0, 0.004f);
            front.Hung = high;
            front.Push(new Transform3D(new Basis(Vector3.Right, 0.10f), new Vector3(middle, high + 0.50f, half + 0.42f)));
            front.Box(Vector3.Zero, new Vector3(wide + 0.5f, 0.075f, 0.84f), Moulding.Darker(0.92f), 0.03f);
            front.Pop();
            foreach (var x in new[] { x0 - 0.15f, x1 + 0.15f }) front.Box(new Vector3(x, high + 0.33f, half + 0.24f), new Vector3(0.09f, 0.30f, 0.44f), Moulding.Darker(0.88f), 0.03f);
            front.Box(new Vector3(middle, high + 0.14f, half + 0.16f), new Vector3(0.46f, 0.055f, 0.02f), Paints.WarmLight with { Glow = 1.3f }, 0.006f);
            Parts.Eye(front, new Vector3(x1 + 0.52f, 2.62f, half + 0.06f));
        }
        front.Hung = 1.1f;
        // A keypad beside it.
        var key = x1 + (outer ? 0.38f : 0.24f);
        front.Box(new Vector3(key, 1.25f, half + (outer ? 0.085f : 0.02f)), new Vector3(0.10f, 0.16f, 0.04f), Paints.Black, 0.006f);
        front.Box(new Vector3(key, 1.30f, half + (outer ? 0.107f : 0.042f)), new Vector3(0.05f, 0.02f, 0.004f), Paints.GreenLight with { Glow = 1.0f }, 0);
        front.Hung = null;

        // Two leaves that slide into the wall: moulded, with two broad pads to stiffen them, a slot of dark glass by the edge and a pull let in below it.
        Node3D Leaf(int side)
        {
            var kit = new Kit();
            kit.Push(frame);
            var thick = Mathf.Min(0.07f, half * 1.1f);
            float w = wide / 2, c = middle + side * w / 2;
            var paint = style.Leaf;
            if (outside) return Sealed(kit, side, thick, w, c);
            kit.Box(new Vector3(c, high / 2, 0), new Vector3(w - 0.006f, high - 0.02f, thick), paint, 0.006f);
            for (var face = -1; face <= 1; face += 2)
            {
                var z = face * (thick / 2 + 0.003f);
                var n = Vector3.Back * face;
                kit.Box(new Vector3(c, 0.76f, z), new Vector3(w - 0.12f, 0.90f, 0.020f), paint.Darker(0.95f), 0.009f);
                kit.Box(new Vector3(c + side * w * 0.11f, 1.76f, z), new Vector3(w * 0.66f, 0.92f, 0.020f), paint.Darker(0.95f), 0.009f);
                kit.Box(new Vector3(c, 0.14f, z), new Vector3(w - 0.04f, 0.24f, 0.006f), Paints.Galvanised, 0.002f);
                kit.Box(new Vector3(c - side * w * 0.335f, 1.76f, z), new Vector3(0.115f, 0.80f, 0.014f), Paints.Slate.Darker(0.7f), 0.004f);
                kit.Box(new Vector3(c - side * w * 0.335f, 1.76f, z + face * 0.006f), new Vector3(0.065f, 0.72f, 0.008f), new Finish(Stuff.Dark, new Color(0.10f, 0.115f, 0.115f), 0.12f, 0.2f), 0);
                kit.Box(new Vector3(c - side * w * 0.33f, 1.10f, z + face * 0.008f), new Vector3(0.10f, 0.20f, 0.016f), Paints.Slate.Darker(0.6f), 0.004f);
                kit.Box(new Vector3(c - side * w * 0.36f, 1.10f, z + face * 0.022f), new Vector3(0.022f, 0.20f, 0.024f), Paints.Steel, 0.006f);
                kit.Decal(Marks.Runs, new Vector3(c, high * 0.42f, z), n, Vector3.Down, w * 0.98f, high * 0.8f, new Color(1, 1, 1, 0.7f), 0, 0.010f);
                kit.Blot(new Vector3(c - side * w * 0.20f, 1.12f, z), n, Vector3.Up, w * 0.58f, 0.62f, new Color(0.18f, 0.17f, 0.15f, 0.55f), 0.0115f);
            }
            // The edge that meets the other leaf, with a lip of rubber down it: all that shows of a door slid home.
            kit.Box(new Vector3(c - side * (w / 2 - 0.012f), high / 2, 0), new Vector3(0.022f, high - 0.02f, thick + 0.012f), paint.Darker(0.80f), 0.003f);
            kit.Box(new Vector3(c - side * (w / 2 - 0.001f), high / 2, 0), new Vector3(0.008f, high - 0.02f, thick * 0.45f), Paints.Rubber, 0);
            kit.Pop();
            var node = kit.Node($"door_{door.Id}_{(side < 0 ? "a" : "b")}", _paints.WallOutside, _paints.Decals, SiteView.OutdoorLayer | SiteView.IndoorLayer)!;
            Keep(section, node, leaf: true);
            return node;
        }

        // The doors to the outside are another matter: no glass in them, two broad ribs across, and where they meet a round lock that is half on either leaf and
        // turns before they part. With the collar round them they keep out dust, gas and most people.
        Node3D Sealed(Kit kit, int side, float thick, float w, float c)
        {
            var hull = new Finish(Stuff.Dark, new Color(0.335f, 0.365f, 0.375f), 0.68f, 0.03f);
            kit.Box(new Vector3(c, high / 2, 0), new Vector3(w - 0.004f, high - 0.02f, thick), hull, 0.006f);
            var edge = c - side * w / 2;
            for (var face = -1; face <= 1; face += 2)
            {
                var z = face * (thick / 2 + 0.006f);
                foreach (var (y, tall) in new[] { (0.40f, 0.52f), (high - 0.42f, 0.56f) }) kit.Box(new Vector3(c, y, z), new Vector3(w - 0.10f, tall, 0.034f), hull.Darker(1.10f), 0.016f);
                foreach (var y in new[] { 0.80f, high - 0.84f }) kit.Box(new Vector3(c, y, z), new Vector3(w - 0.02f, 0.11f, 0.050f), hull.Darker(0.80f), 0.020f);
                kit.Box(new Vector3(edge + side * 0.030f, high / 2, z), new Vector3(0.052f, high - 0.03f, 0.030f), hull.Darker(0.62f), 0.008f);
                // Its half of the lock.
                foreach (var (r, deep, f) in new[] { (0.27f, 0.056f, hull.Darker(0.72f)), (0.215f, 0.072f, hull.Darker(0.94f)) })
                {
                    var half = new Vector2[13];
                    for (var i = 0; i <= 12; i++) { var a = Mathf.Pi * i / 12 - Mathf.Pi / 2; half[i] = new(side * (Mathf.Cos(a) * r + 0.003f), Mathf.Sin(a) * r); }
                    kit.Push(new Vector3(edge, high * 0.505f, z));
                    kit.Prism(half, deep, f, 0.008f);
                    kit.Pop();
                }
                // Hands and gloves have been at it for years: dark round about, bright where they take hold.
                kit.Blot(new Vector3(edge, high * 0.49f, z), new Vector3(0, 0, face), Vector3.Up, 1.0f, 0.98f, new Color(0.17f, 0.16f, 0.145f, 0.62f), 0.0285f, side * face > 0 ? 0.5f : 0, side * face > 0 ? 1 : 0.5f);
                kit.Box(new Vector3(edge + side * 0.128f, high * 0.505f, z + face * 0.0455f), new Vector3(0.095f, 0.0615f, 0.0412f), new Finish(Stuff.Dark, new Color(0.385f, 0.39f, 0.385f), 0.36f, 0.45f), 0.013f);
                // And one arm of the bar that turns it.
                kit.Box(new Vector3(edge + side * 0.095f, high * 0.505f, z + face * 0.045f), new Vector3(0.17f, 0.060f, 0.040f), hull.Darker(0.55f), 0.012f);
                kit.Box(new Vector3(c, 0.10f, z), new Vector3(w - 0.03f, 0.16f, 0.012f), Paints.Galvanised.Darker(0.85f), 0.003f);
                kit.Decal(Marks.Runs, new Vector3(c, high * 0.42f, z), Vector3.Back * face, Vector3.Down, w * 0.98f, high * 0.8f, new Color(1, 1, 1, 0.65f), 0, 0.030f);
            }
            kit.Box(new Vector3(edge + side * 0.005f, high / 2, 0), new Vector3(0.010f, high - 0.02f, thick * 0.6f), Paints.Rubber, 0);
            kit.Pop();
            var node = kit.Node($"door_{door.Id}_{(side < 0 ? "a" : "b")}", _paints.WallOutside, _paints.Decals, SiteView.OutdoorLayer | SiteView.IndoorLayer)!;
            Keep(section, node, leaf: true);
            return node;
        }

        // A drop bar in two brackets, on either face since nobody can tell from here which side it was put on, and a padlock through it.
        GeometryInstance3D Bar()
        {
            var kit = new Kit();
            kit.Push(frame);
            var z = Mathf.Min(0.07f, half * 1.1f) / 2 + 0.030f;
            var bar = Paints.Ochre.Darker(0.72f);
            for (var face = -1; face <= 1; face += 2)
            {
                kit.Box(new Vector3(middle, 1.18f, face * z), new Vector3(wide - 0.10f, 0.085f, 0.035f), bar, 0.004f);
                foreach (var x in new[] { -0.36f, 0.36f }) kit.Box(new Vector3(middle + x * wide, 1.18f, face * (z + 0.004f)), new Vector3(0.05f, 0.15f, 0.055f), Paints.DarkSteel, 0.004f);
                kit.Box(new Vector3(middle, 1.10f, face * (z + 0.030f)), new Vector3(0.075f, 0.075f, 0.03f), Paints.Steel, 0.008f);
            }
            kit.Pop();
            var node = kit.Node($"door_{door.Id}_bar", _paints.WallOutside, _paints.Decals, SiteView.OutdoorLayer | SiteView.IndoorLayer)!;
            node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            node.Visible = door.Locked && !door.Open;
            Keep(section, node, leaf: true);
            return node;
        }

        var view = new DoorView { Left = Leaf(-1), Right = Leaf(1), Bar = Bar(), Slide = frame.Basis.X * (wide / 2 - 0.07f), Open = door.Open ? 1 : 0, OpenTo = door.Open ? 1 : 0 };
        view.Leaves.AddRange(new[] { (GeometryInstance3D)view.Left, (GeometryInstance3D)view.Right });
        view.Settle();
        Doors[door.Id] = view;
    }

    /// <summary>What was added to these walls later is all of this: moulded, off-white once.</summary>
    private static readonly Finish Moulding = new(Stuff.Dark, new Color(0.470f, 0.470f, 0.445f), 0.70f, 0.03f);

    private void Window(Section section, Style style, Wall wall, float x0, float x1, float foot, float top, bool outer)
    {
        var frame = section.Outside.Frame;
        float middle = (x0 + x1) / 2, wide = x1 - x0, tall = top - foot;
        var bar = new Finish(Stuff.Dark, new Color(0.335f, 0.340f, 0.338f), 0.62f, 0.05f);
        for (var side = -1; side <= 1; side += 2)
        {
            var kit = side > 0 ? section.Outside : section.Inside;
            const float reach = 0.10f;
            kit.Hung = Kit.Stays;
            kit.Box(new Vector3(middle, foot + 0.025f, side * reach / 2), new Vector3(wide, 0.05f, reach), bar, 0.005f);
            kit.Box(new Vector3(middle, top - 0.025f, side * reach / 2), new Vector3(wide, 0.05f, reach), bar, 0.005f);
            foreach (var x in new[] { x0 + 0.025f, x1 - 0.025f }) kit.Box(new Vector3(x, (foot + top) / 2, side * reach / 2), new Vector3(0.05f, tall, reach), bar, 0.005f);
        }
        section.Outside.Hung = Kit.Stays;
        // The foot of the frame, of one piece with the sides of it, throwing the rain clear.
        section.Outside.Box(new Vector3(middle, foot - 0.05f, 0.18f), new Vector3(wide + 0.34f, 0.12f, 0.22f), Moulding.Darker(0.95f), 0.035f);
        // Bars, about one a metre.
        var lights = Mathf.Max(1, Mathf.RoundToInt(wide / 1.0f));
        for (var i = 1; i < lights; i++) section.Outside.Box(new Vector3(x0 + wide * i / lights, (foot + top) / 2, 0), new Vector3(0.035f, tall, 0.06f), bar, 0.004f);

        section.Outside.Hung = section.Inside.Hung = null;
        if (outer)
        {
            // A shutter, rolled up in its box over the window, its edge showing, and the rails it comes down in. It goes with the wall when that is cut down.
            var z = 0.20f + (style.Of == Clothing.Sheet ? 0.03f : 0);
            section.Outside.Hung = top;
            section.Outside.Box(new Vector3(middle, top + 0.13f, z), new Vector3(wide + 0.36f, 0.30f, 0.28f), Moulding, 0.075f);
            section.Outside.Box(new Vector3(middle, top - 0.03f, z + 0.01f), new Vector3(wide - 0.02f, 0.07f, 0.04f), Paints.Slate.Darker(0.7f), 0.008f);
            section.Outside.Decal(Marks.Runs, new Vector3(middle, top + 0.12f, z + 0.13f), Vector3.Back, Vector3.Up, wide, 0.26f, new Color(1, 1, 1, 0.5f), 0, 0.004f);
            section.Outside.Hung = null;
            foreach (var x in new[] { x0 - 0.080f, x1 + 0.080f }) section.Outside.Box(new Vector3(x, (foot + top) / 2 + 0.02f, z - 0.02f), new Vector3(0.18f, tall + 0.10f, 0.20f), Moulding.Darker(0.95f), 0.035f);
        }

        var warm = _site.Lamps.Where(l => l.Id.StartsWith("in-")).OrderBy(l => V(l.At).DistanceTo(frame * new Vector3(middle, 0, -1.5f))).First().Colour;
        var pane = new MeshInstance3D
        {
            Name = $"glass_{wall.Id}",
            Mesh = Pane(frame, x0, x1, foot, top),
            MaterialOverride = _paints.Glass,
            Layers = SiteView.OutdoorLayer | SiteView.IndoorLayer,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        pane.SetInstanceShaderParameter("glow", Paints.LampColour(warm));
        Keep(section, pane);
        Panes[wall.Id] = pane;
    }

    private static ArrayMesh Pane(Transform3D frame, float x0, float x1, float y0, float y1)
    {
        var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = new[] { frame * new Vector3(x0, y1, 0), frame * new Vector3(x1, y1, 0), frame * new Vector3(x1, y0, 0), frame * new Vector3(x0, y0, 0) };
        a[(int)Mesh.ArrayType.Normal] = Enumerable.Repeat(frame.Basis.Z, 4).ToArray();
        a[(int)Mesh.ArrayType.TexUV] = new Vector2[] { new(0, 0), new(1, 0), new(1, 1), new(0, 1) };
        a[(int)Mesh.ArrayType.Index] = new[] { 0, 1, 2, 0, 2, 3 };
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        return mesh;
    }

    /// <summary>What is left when the pane is gone: a few teeth round the edge of the frame, and the rest of it on the ground on either side.</summary>
    /// <param name="swept">Where somebody has cleared the lower edge, and how far on either side.</param>
    public static ArrayMesh Shards(Mesh pane, int seed, IReadOnlyList<(Vector3 At, float Wide)>? swept = null)
    {
        var corners = (Vector3[])((ArrayMesh)pane).SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex];
        var n = ((Vector3[])((ArrayMesh)pane).SurfaceGetArrays(0)[(int)Mesh.ArrayType.Normal])[0];
        var rng = new Random(seed);
        var v = new List<Vector3>();
        for (var e = 0; e < 4; e++)
        {
            Vector3 a = corners[e], b = corners[(e + 1) % 4], inwards = (corners[(e + 2) % 4] - b).Normalized();
            var steps = Mathf.Max(3, (int)(a.DistanceTo(b) / 0.16f));
            for (var i = 0; i < steps; i++)
            {
                if (rng.NextDouble() < 0.3) continue;
                Vector3 p = a.Lerp(b, (float)i / steps), q = a.Lerp(b, (i + 1f) / steps);
                var tip = p.Lerp(q, (float)rng.NextDouble()) + inwards * (0.05f + 0.22f * (float)Math.Pow(rng.NextDouble(), 2));
                // The lower edge is the one from the third corner to the fourth.
                if (e == 2 && swept is not null && swept.Any(s => ((p + q) / 2 - s.At) with { Y = 0 } is var off && off.Length() < s.Wide)) continue;
                v.AddRange(new[] { p, q, tip });
            }
        }
        var normals = Enumerable.Repeat(n, v.Count).ToList();
        for (var i = 0; i < 110; i++)
        {
            var side = i % 3 == 0 ? -1 : 1;
            var at = corners[3].Lerp(corners[2], 0.06f + 0.88f * (float)rng.NextDouble()) + n * side * (0.20f + 0.75f * (float)Math.Pow(rng.NextDouble(), 1.6));
            at.Y = 0.058f + 0.003f * (i % 4);
            float turn = (float)rng.NextDouble() * Mathf.Tau, size = 0.015f + 0.06f * (float)Math.Pow(rng.NextDouble(), 2.4);
            for (var c = 0; c < 3; c++) v.Add(at + new Vector3(Mathf.Cos(turn + c * 2.1f), 0, Mathf.Sin(turn + c * 2.1f)) * size * (c == 0 ? 1.5f : 0.7f));
            for (var c = 0; c < 3; c++) normals.Add(Vector3.Up);
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = v.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        // Below nought: broken (site_glass).
        arrays[(int)Mesh.ArrayType.TexUV] = Enumerable.Repeat(new Vector2(-1, -1), v.Count).ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    // Corners and floors -----------------------------------------------------------------------------------------------------------------

    private void Corners(Building building)
    {
        var o = building.Outline;
        var top = (float)building.RoofHeight;
        var style = Of(building.Id);
        bool In(Vector3 p) => Plan.Inside(o, new Point(p.X, p.Z));
        for (var i = 0; i < o.Count; i++)
        {
            Vector3 before = V(o[(i + o.Count - 1) % o.Count]), here = V(o[i]), after = V(o[(i + 1) % o.Count]);
            Vector3 d1 = (here - before).Normalized(), d2 = (after - here).Normalized();
            Vector3 n1 = new(d1.Z, 0, -d1.X), n2 = new(d2.Z, 0, -d2.X);
            var section = new Section { Building = building.Id, On = here };
            section.Outwards.Add(n1);
            section.Outwards.Add(n2);
            foreach (var wall in _site.Walls)
                if (wall.Building == building.Id && Walls.TryGetValue(wall.Id, out var side) && !section.Follows.Contains(side) && Math.Min(wall.A.DistanceTo(o[i]), wall.B.DistanceTo(o[i])) < 0.3) section.Follows.Add(side);
            Sections.Add(section);

            // In a corner that turns inwards it is no more than the walls are thick, or it would stand out into the room behind.
            var inwards = In(here + (n1 - n2) * 0.3f);
            var wide = inwards ? 0.30f : style.Of == Clothing.Cast ? 0.42f : 0.36f;
            var kit = section.Outside;
            kit.Push(new Transform3D(new Basis(d1, Vector3.Up, d1.Cross(Vector3.Up)), here));
            // Cast or folded, the corner is the wall going round, not a tower standing at the end of it.
            kit.Box(new Vector3(0, top / 2, 0), new Vector3(wide, top - 0.02f, wide), style.Of == Clothing.Sheet ? style.Trim.Darker(0.92f) : style.Of == Clothing.Block ? Paints.Concrete : style.Wall.Darker(0.97f), 0.015f);
            if (inwards) kit.Box(new Vector3(0, top - 0.02f, 0), new Vector3(0.52f, 0.34f, 0.52f), Paints.Concrete.Darker(0.86f), 0.015f);
            kit.Pop();
            // What of it stands in the room is lined as the room is, and is part of the wall beside it: a piece of its own for every corner is thirty more to draw.
            var room = (section.Follows.Count > 0 ? section.Follows[0] : section).Inside;
            room.Push(new Transform3D(new Basis(d1, Vector3.Up, d1.Cross(Vector3.Up)), here - (n1 + n2) * 0.022f));
            room.Box(new Vector3(0, top / 2 - 0.01f, 0), new Vector3(wide + 0.012f, top - 0.06f, wide + 0.012f), style.Room.Darker(0.70f), 0.006f);
            room.Pop();
        }
    }

    /// <summary>What each building's floor was painted with, once. How it has been worn since is worked out from the plan (<see cref="RoomPlan"/>).</summary>
    public static Color FloorPaint(string building) => building switch
    {
        "main" => new Color(0.400f, 0.392f, 0.365f),
        "barracks" => new Color(0.405f, 0.380f, 0.335f),
        _ => new Color(0.385f, 0.378f, 0.360f),
    };

    /// <summary>What has been spilt on a floor and where it has cracked.</summary>
    private void Floor(Building building)
    {
        var kit = Rooms[building.Id];
        var (origin, turn, cells) = Roofs.Cells(building);
        kit.Push(V(origin), turn);
        var rng = new Random(building.Id.Length * 77);
        foreach (var (u0, v0, u1, v1) in cells)
        {
            var marks = Mathf.Max(1, (int)((u1 - u0) * (v1 - v0) / 8));
            for (var i = 0; i < marks; i++)
            {
                float size = 1.2f + 1.8f * (float)rng.NextDouble(), u = Mathf.Lerp(u0 + size * 0.5f, u1 - size * 0.5f, (float)rng.NextDouble()), v = Mathf.Lerp(v0 + size * 0.5f, v1 - size * 0.5f, (float)rng.NextDouble()), a = Mathf.Tau * (float)rng.NextDouble();
                if (u1 - u0 < size || v1 - v0 < size) continue;
                kit.Decal(i % 3 == 0 ? Marks.Cracks : i % 3 == 1 ? Marks.Oil : Marks.Scorch, new Vector3(u, 0.031f, v), Vector3.Up, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), size, size, new Color(1, 1, 1, i % 3 == 0 ? 0.6f : 0.55f), 0, 0.003f + 0.001f * (i % 3));
            }
        }
        kit.Pop();
    }
}
