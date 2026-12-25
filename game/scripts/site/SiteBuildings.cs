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
    public Kit Outside { get; } = new();
    public Kit Inside { get; } = new();
    public List<GeometryInstance3D> Parts { get; } = new();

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
    public List<GeometryInstance3D> Leaves { get; } = new();

    public void Settle()
    {
        var t = Open * Open * (3 - 2 * Open);
        Left.Position = -Slide * t;
        Right.Position = Slide * t;
    }
}

/// <summary>
/// Buildings from their walls: whatever line of walls the site gives is clad in bevelled plate with a plinth, a painted band and a cap, and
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

    /// <summary>The kits things standing indoors go into, by building.</summary>
    public Dictionary<string, Kit> Rooms { get; } = new();

    public SiteBuildings(Site site, Paints paints, Node3D into) => (_site, _paints, _into) = (site, paints, into);

    private readonly record struct Style(Finish Panel, Finish Upper, Finish Band, Finish Room, Finish Dado, Finish Strip);

    private static Style Of(string building) => building switch
    {
        "main" => new(Paints.Bone, Paints.Slate, Paints.Orange, Paints.Bone, Paints.Slate, Paints.CyanStrip),
        "barracks" => new(Paints.Sage, Paints.Slate, Paints.Bone, Paints.Bone.Darker(0.95f), Paints.Teal, Paints.WarmStrip),
        "shed" => new(Paints.Sand, Paints.Slate, Paints.Amber, Paints.Sage, Paints.Slate, Paints.CyanStrip),
        _ => new(Paints.Bone, Paints.Slate, Paints.Orange, Paints.Bone, Paints.Slate, Paints.WarmStrip),
    };

    public void Build()
    {
        foreach (var building in _site.Buildings)
        {
            Rooms[building.Id] = new Kit();
            Floor(building);
            foreach (var line in _site.Walls.Where(w => w.Building == building.Id).GroupBy(LineOf)) Line(building, line.ToList());
            Corners(building);
            var roof = new Section { Building = building.Id, Roof = true, On = Middle(building) };
            Sections.Add(roof);
            new Roofs(roof.Outside, building, _site).Build();
        }

        foreach (var section in Sections)
        {
            var name = $"{section.Building}_{Sections.IndexOf(section)}";
            if (section.Outside.Node(name + "_out", _paints.WallOutside, _paints.Decals, SiteView.OutdoorLayer) is { } outside) Keep(section, outside);
            if (section.Inside.Node(name + "_in", _paints.WallInside, _paints.Decals, SiteView.IndoorLayer) is { } inside) Keep(section, inside);
        }
    }

    private void Keep(Section section, GeometryInstance3D part)
    {
        _into.AddChild(part);
        section.Parts.Add(part);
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
            var rng = new Random(prop.Id.Aggregate(7, (h, ch) => h * 31 + ch) & 0xffff);
            kit.Push(new Transform3D(new Basis(Vector3.Up.Cross(n), Vector3.Up, n), on + n * ((float)wall.Thickness / 2 + 0.065f)));
            kit.Box(Vector3.Zero, new Vector3(1.3f, 0.8f, 0.03f), Paints.Sand.Darker(0.62f), 0.008f);
            for (var i = 0; i < 7; i++)
            {
                var f = i switch { 0 => Paints.Orange, 1 => Paints.Teal, _ => Paints.Bone };
                kit.Box(new Vector3(-0.5f + 0.17f * i, (float)(rng.NextDouble() - 0.5) * 0.4f, 0.02f), new Vector3(0.14f + 0.05f * (float)rng.NextDouble(), 0.20f, 0.006f), f, 0);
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
            float x0 = (V(wall.A) - origin).Dot(along), x1 = (V(wall.B) - origin).Dot(along);
            if (x0 > x1) (x0, x1) = (x1, x0);
            float foot = (float)wall.Foot, top = (float)wall.Top, half = (float)wall.Thickness / 2;
            if (wall.Matter == Matter.Glass)
            {
                Window(section, wall, x0, x1, foot, top, outer);
                continue;
            }
            if (outer)
            {
                Shell(section.Outside, x0, x1, foot, top, half, 1, Paints.DarkSteel);
                Clad(section.Outside, style, x0, x1, foot, top, half, rng);
            }
            else
            {
                Shell(section.Inside, x0, x1, foot, top, half, 1, style.Room);
                Line(section.Inside, style, x0, x1, foot, top, half, 1);
            }
            Shell(section.Inside, x0, x1, foot, top, half, -1, style.Room);
            Line(section.Inside, style, x0, x1, foot, top, half, -1);
        }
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
        }
        section.Outside.Pop();
        section.Inside.Pop();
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

    /// <summary>The outside of a wall: plinth, plates with dark gaps between them, the painted band, a lit strip and a heavy upper course.</summary>
    private static void Clad(Kit kit, Style style, float x0, float x1, float foot, float top, float half, Random rng)
    {
        Slab(kit, x0, x1, 0.01f, 0.34f, foot, top, half, 0.10f, Paints.DarkConcrete, 0.03f);
        var length = x1 - x0;
        var count = Mathf.Max(1, Mathf.RoundToInt(length / 1.75f));
        for (var i = 0; i < count; i++)
        {
            float a = x0 + length * i / count + 0.025f, b = x0 + length * (i + 1) / count - 0.025f;
            var shade = 0.93f + 0.12f * (float)rng.NextDouble();
            var panel = rng.NextDouble() < 0.12 ? style.Upper : style.Panel.Darker(shade);
            Slab(kit, a, b, 0.38f, 1.28f, foot, top, half, 0.055f, panel);
            Slab(kit, a, b, 1.32f, 2.36f, foot, top, half, 0.055f, panel.Darker(0.985f));
            // Something bolted to one plate in four: a louvre, a junction box, a hatch.
            if (foot == 0 && top > 3 && b - a > 0.9f && rng.NextDouble() < 0.34)
            {
                var x = (a + b) / 2;
                if (rng.NextDouble() < 0.55)
                {
                    Slab(kit, x - 0.36f, x + 0.36f, 1.5f, 2.1f, foot, top, half + 0.05f, 0.05f, Paints.DarkSteel);
                    Slab(kit, x - 0.29f, x + 0.29f, 1.57f, 2.03f, foot, top, half + 0.09f, 0.02f, Paints.Grille, 0);
                }
                else
                {
                    kit.Box(new Vector3(x, 1.15f, half + 0.13f), new Vector3(0.34f, 0.5f, 0.16f), Paints.Slate, 0.025f);
                    kit.Pipe(new[] { new Vector3(x, 1.4f, half + 0.12f), new Vector3(x, 2.6f, half + 0.12f) }, 0.025f, Paints.DarkSteel);
                    kit.Decal(rng.NextDouble() < 0.5 ? Marks.Volts : Marks.NoStep, new Vector3(x, 1.2f, half + 0.21f), Vector3.Back, Vector3.Up, 0.24f, 0.12f);
                }
            }
            // Rust and rain below the band.
            if (foot == 0 && rng.NextDouble() < 0.5)
                kit.Decal(Marks.Runs, new Vector3((a + b) / 2, 1.75f, half + 0.057f), Vector3.Back, Vector3.Up, (b - a) * 0.96f, 1.2f, new Color(1, 1, 1, 0.7f));
        }
        Slab(kit, x0, x1, 2.40f, 2.66f, foot, top, half, 0.085f, style.Band, 0.025f);
        Slab(kit, x0, x1, 2.69f, 2.725f, foot, top, half, 0.05f, style.Strip, 0);
        Slab(kit, x0, x1, 2.755f, top, foot, top, half, 0.075f, style.Upper, 0.02f);
        // Ribs on the thirds, from the ground to the eaves where the wall is whole.
        if (foot == 0 && top > 2.8f && length > 1.2f)
            foreach (var x in new[] { x0 + 0.11f, x1 - 0.11f })
                Slab(kit, x - 0.09f, x + 0.09f, 0.01f, top, foot, top, half, 0.13f, Paints.DarkSteel, 0.03f);
    }

    /// <summary>The inside of a wall: a skirting, a painted dado with a rail, pale board above, and a trunking run under the ceiling.</summary>
    private static void Line(Kit kit, Style style, float x0, float x1, float foot, float top, float half, int side)
    {
        var z = half * side;
        Slab(kit, x0, x1, 0.03f, 0.16f, foot, top, z, 0.035f, Paints.Black, 0.01f);
        Slab(kit, x0, x1, 0.18f, 0.98f, foot, top, z, 0.02f, style.Dado, 0.008f);
        Slab(kit, x0, x1, 0.985f, 1.045f, foot, top, z, 0.035f, Paints.Steel, 0.01f);
        Slab(kit, x0, x1, 2.62f, 2.80f, foot, top, z, 0.07f, Paints.Slate, 0.02f);
    }

    private static void Frame(Kit front, Kit back, float x0, float x1, float high, float half, bool outer)
    {
        for (var side = -1; side <= 1; side += 2)
        {
            var kit = side > 0 ? front : back;
            var reach = half + (outer && side > 0 ? 0.17f : 0.07f);
            foreach (var x in new[] { x0 - 0.05f, x1 + 0.05f })
                kit.Box(new Vector3(x, high / 2 + 0.03f, side * reach / 2), new Vector3(0.18f, high + 0.05f, reach), Paints.DarkSteel, 0.025f);
            kit.Box(new Vector3((x0 + x1) / 2, high + 0.10f, side * reach / 2), new Vector3(x1 - x0 + 0.28f, 0.22f, reach), Paints.DarkSteel, 0.03f);
        }
    }

    private void Door(Section section, Style style, Door door, float x0, float x1, bool outer, Transform3D frame, float half)
    {
        Kit front = outer ? section.Outside : section.Inside, back = section.Inside;
        float high = (float)door.Height, middle = (x0 + x1) / 2, wide = x1 - x0;
        Frame(front, back, x0, x1, high, half, outer);

        // A light over it on each side, a sill plate, and stripes down the jambs outside.
        for (var side = -1; side <= 1; side += 2)
        {
            var kit = side > 0 ? front : back;
            var z = side * (half + (outer && side > 0 ? 0.18f : 0.08f));
            kit.Box(new Vector3(middle, high + 0.10f, z), new Vector3(wide * 0.62f, 0.05f, 0.02f), outer ? style.Strip : Paints.CyanStrip, 0);
            if (outer && side > 0)
            {
                foreach (var x in new[] { x0 - 0.05f, x1 + 0.05f }) kit.Decal(new Rect2(Marks.Hazard.Position, new Vector2(Marks.Hazard.Size.X * 0.035f, Marks.Hazard.Size.Y)), new Vector3(x, 0.62f, z - 0.01f), Vector3.Back, Vector3.Up, 0.11f, 0.9f);
                kit.Block(new Vector3(middle, 0.012f, half + 0.42f), new Vector3(wide + 0.3f, 0.05f, 0.85f), Paints.Tread, 0.02f);
                // A hood, so that the lamp has something to hang from.
                kit.Push(new Transform3D(new Basis(Vector3.Back, Vector3.Up, Vector3.Left), new Vector3(middle, 0, half)));
                kit.Prism(new Vector2[] { new(0.05f, high + 0.52f), new(0.05f, high + 0.27f), new(0.62f, high + 0.27f), new(0.72f, high + 0.33f), new(0.66f, high + 0.40f) }, wide + 0.5f, style.Band, 0.02f);
                kit.Pop();
                kit.Box(new Vector3(middle, high + 0.255f, half + 0.40f), new Vector3(wide * 0.6f, 0.03f, 0.10f), Paints.WarmLight, 0);
            }
        }
        // A panel to press, beside it.
        front.Box(new Vector3(x1 + 0.28f, 1.25f, half + (outer ? 0.09f : 0.03f)), new Vector3(0.16f, 0.26f, 0.08f), Paints.Black, 0.015f);
        front.Box(new Vector3(x1 + 0.28f, 1.31f, half + (outer ? 0.135f : 0.075f)), new Vector3(0.10f, 0.08f, 0.01f), Paints.GreenLight, 0);

        // Two leaves that slide into the wall.
        Node3D Leaf(int side)
        {
            var kit = new Kit();
            kit.Push(frame);
            var thick = Mathf.Min(0.12f, half * 1.1f);
            float w = wide / 2, c = middle + side * w / 2;
            var paint = outer ? style.Band : Paints.Slate;
            kit.Box(new Vector3(c, high / 2, 0), new Vector3(w - 0.006f, high - 0.02f, thick), Paints.DarkSteel, 0.012f);
            for (var face = -1; face <= 1; face += 2)
            {
                var z = face * (thick / 2 + 0.012f);
                kit.Box(new Vector3(c, 0.52f, z), new Vector3(w - 0.10f, 0.86f, 0.03f), paint, 0.014f);
                kit.Box(new Vector3(c, 1.72f, z), new Vector3(w - 0.10f, 1.18f, 0.03f), paint, 0.014f);
                kit.Box(new Vector3(c - side * w * 0.36f, 1.06f, z + face * 0.01f), new Vector3(0.06f, 0.18f, 0.03f), Paints.Steel, 0.01f);
                kit.Box(new Vector3(c + side * 0.02f, 1.80f, z + face * 0.012f), new Vector3(w * 0.42f, 0.36f, 0.012f), Paints.CyanStrip with { Glow = 0.9f }, 0);
                if (outer) kit.Decal(Marks.Stripe(w - 0.1f, 0.18f), new Vector3(c, 0.22f, z + face * 0.016f), Vector3.Back * face, Vector3.Up, w - 0.12f, 0.16f);
            }
            kit.Pop();
            var node = kit.Node($"door_{door.Id}_{(side < 0 ? "a" : "b")}", _paints.WallOutside, _paints.Decals, SiteView.OutdoorLayer | SiteView.IndoorLayer)!;
            Keep(section, node);
            return node;
        }

        var view = new DoorView { Left = Leaf(-1), Right = Leaf(1), Slide = frame.Basis.X * (wide / 2 - 0.02f), Open = door.Open ? 1 : 0, OpenTo = door.Open ? 1 : 0 };
        view.Leaves.AddRange(new[] { (GeometryInstance3D)view.Left, (GeometryInstance3D)view.Right });
        view.Settle();
        Doors[door.Id] = view;
    }

    private void Window(Section section, Wall wall, float x0, float x1, float foot, float top, bool outer)
    {
        var frame = section.Outside.Frame;
        float middle = (x0 + x1) / 2, wide = x1 - x0, tall = top - foot;
        for (var side = -1; side <= 1; side += 2)
        {
            var kit = side > 0 ? section.Outside : section.Inside;
            var reach = side > 0 ? 0.26f : 0.20f;
            kit.Box(new Vector3(middle, foot + 0.02f, side * reach / 2), new Vector3(wide + 0.22f, 0.10f, reach), Paints.DarkSteel, 0.02f);
            kit.Box(new Vector3(middle, top - 0.02f, side * reach / 2), new Vector3(wide + 0.22f, 0.10f, reach), Paints.DarkSteel, 0.02f);
            foreach (var x in new[] { x0, x1 }) kit.Box(new Vector3(x, (foot + top) / 2, side * reach / 2), new Vector3(0.11f, tall, reach), Paints.DarkSteel, 0.02f);
        }
        // Mullions, about one a metre.
        var lights = Mathf.Max(1, Mathf.RoundToInt(wide / 1.0f));
        for (var i = 1; i < lights; i++) section.Outside.Box(new Vector3(x0 + wide * i / lights, (foot + top) / 2, 0), new Vector3(0.05f, tall, 0.10f), Paints.DarkSteel, 0.012f);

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

    /// <summary>What is left in a frame when the pane is gone: a few teeth round the edge.</summary>
    public static ArrayMesh Shards(Mesh pane, int seed)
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
                v.AddRange(new[] { p, q, p.Lerp(q, (float)rng.NextDouble()) + inwards * (0.05f + 0.22f * (float)Math.Pow(rng.NextDouble(), 2)) });
            }
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = v.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = Enumerable.Repeat(n, v.Count).ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = Enumerable.Repeat(Vector2.Zero, v.Count).ToArray();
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
        for (var i = 0; i < o.Count; i++)
        {
            Vector3 before = V(o[(i + o.Count - 1) % o.Count]), here = V(o[i]), after = V(o[(i + 1) % o.Count]);
            Vector3 d1 = (here - before).Normalized(), d2 = (after - here).Normalized();
            Vector3 n1 = new(d1.Z, 0, -d1.X), n2 = new(d2.Z, 0, -d2.X);
            var section = new Section { Building = building.Id, On = here };
            section.Outwards.Add(n1);
            section.Outwards.Add(n2);
            Sections.Add(section);

            var hollow = d1.Cross(d2).Y > 0;           // a corner that turns in, as at a porch, needs only a slim post
            var wide = hollow ? 0.40f : 0.56f;
            var kit = section.Outside;
            kit.Push(new Transform3D(new Basis(d1, Vector3.Up, d1.Cross(Vector3.Up)), here));
            kit.Box(new Vector3(0, 0.24f, 0), new Vector3(wide + 0.10f, 0.46f, wide + 0.10f), Paints.DarkConcrete, 0.05f);
            kit.Box(new Vector3(0, top / 2 + 0.2f, 0), new Vector3(wide, top - 0.42f, wide), style.Upper, 0.09f);
            kit.Box(new Vector3(0, 2.53f, 0), new Vector3(wide + 0.05f, 0.28f, wide + 0.05f), style.Band, 0.09f);
            kit.Pop();
        }
    }

    private void Floor(Building building)
    {
        var kit = Rooms[building.Id];
        var (origin, turn, cells) = Roofs.Cells(building);
        kit.Push(V(origin), turn);
        var tile = building.Id == "main" ? Paints.Slate.Darker(1.25f) : Paints.DarkConcrete.Darker(0.95f);
        foreach (var (u0, v0, u1, v1) in cells)
        {
            int nu = Mathf.Max(1, Mathf.RoundToInt((u1 - u0) / 1.5f)), nv = Mathf.Max(1, Mathf.RoundToInt((v1 - v0) / 1.5f));
            for (var i = 0; i < nu; i++)
            for (var j = 0; j < nv; j++)
            {
                float a = Mathf.Lerp(u0, u1, (float)i / nu), b = Mathf.Lerp(u0, u1, (i + 1f) / nu), c = Mathf.Lerp(v0, v1, (float)j / nv), d = Mathf.Lerp(v0, v1, (j + 1f) / nv);
                kit.Quad(new Vector3(a, 0.022f, c), new Vector3(b, 0.022f, c), new Vector3(b, 0.022f, d), new Vector3(a, 0.022f, d), Vector3.Up, Paints.Black);
                kit.Block(new Vector3((a + b) / 2, 0.01f, (c + d) / 2), new Vector3(b - a - 0.025f, 0.022f, d - c - 0.025f), tile.Darker(0.94f + 0.1f * ((i * 7 + j * 3) % 5) / 4f), 0.008f);
            }
        }
        kit.Pop();
    }
}
