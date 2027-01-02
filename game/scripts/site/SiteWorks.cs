using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.SiteParts;

/// <summary>What stands in the open and is not a building: the fences, the gate, the rear and blast walls, the tower, lamp posts, pad lights.</summary>
internal sealed class SiteWorks
{
    private readonly Site _site;
    private readonly Paints _paints;
    private readonly Kit _k;
    /// <summary>What is thinner than a pixel from up there, apart from the rest so that it casts no shadow: a hatching of hairlines over the yard helps nobody.</summary>
    private readonly Kit _cables = new();
    private readonly Node3D _into;

    private readonly List<Vector3> _fv = new(), _fn = new();
    private readonly List<Vector2> _fu = new();
    private readonly List<Vector3> _wv = new(), _wn = new();
    private readonly List<Vector2> _wu = new();

    public DoorView? Gate { get; private set; }

    public SiteWorks(Site site, Paints paints, Kit kit, Node3D into) => (_site, _paints, _k, _into) = (site, paints, kit, into);

    private Vector3 On(Point p, float lift = 0) => new((float)p.X, (float)_site.Ground.Height(p.X, p.Z) + lift, (float)p.Z);

    public void Build()
    {
        foreach (var wall in _site.Walls.Where(w => w.Building is null && w.Foot == 0))
        {
            Vector3 a = On(wall.A), b = On(wall.B);
            switch (wall.Matter)
            {
                case Matter.Mesh: CableFence(a, b, (float)wall.Height); break;
                case Matter.Field: FieldFence(a, b, (float)wall.Height); break;
                default:
                    if (wall.Id.StartsWith("blast")) Blast(a, b, (float)wall.Height, (float)wall.Thickness);
                    else Low(a, b, (float)wall.Height, (float)wall.Thickness);
                    break;
            }
        }
        foreach (var door in _site.Doors.Where(d => d.Building is null)) GateAt(door);
        foreach (var deck in _site.Decks) Tower(deck, _site.Climbs.FirstOrDefault());
        foreach (var lamp in _site.Lamps.Where(l => l.Id.StartsWith("mast"))) Mast(lamp);
        PadLights();
        Signs();

        if (_cables.Node("fence_cables", _paints.Outside, _paints.Decals, SiteView.OutdoorLayer, false) is { } cables) _into.AddChild(cables);
        Sheet("fence_field", _fv, _fn, _fu, _paints.Field, GeometryInstance3D.ShadowCastingSetting.Off);
        Sheet("fence_wire", _wv, _wn, _wu, _paints.Wire, GeometryInstance3D.ShadowCastingSetting.Off);
    }

    /// <summary>Along the line from a to b: x runs along it, z out of it to the right hand of somebody walking it backwards.</summary>
    private static Transform3D Line(Vector3 a, Vector3 b)
    {
        var x = (b - a).Normalized();
        var z = x.Cross(Vector3.Up).Normalized();
        return new Transform3D(new Basis(x, z.Cross(x), z), a);
    }

    private void Sheet(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, Material material, GeometryInstance3D.ShadowCastingSetting shadow)
    {
        if (v.Count == 0) return;
        _into.AddChild(Net(name, v, n, uv, material, shadow));
    }

    private static MeshInstance3D Net(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, Material material, GeometryInstance3D.ShadowCastingSetting shadow = GeometryInstance3D.ShadowCastingSetting.Off)
    {
        var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = v.ToArray();
        a[(int)Mesh.ArrayType.Normal] = n.ToArray();
        a[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        return new MeshInstance3D { Name = name, Mesh = mesh, MaterialOverride = material, CastShadow = shadow, Layers = SiteView.OutdoorLayer };
    }

    private static void Panel(List<Vector3> v, List<Vector3> n, List<Vector2> uv, Vector3 a, Vector3 b, float y0, float y1, Vector2 u0, Vector2 u1)
    {
        var z = (b - a).Cross(Vector3.Up).Normalized();
        Vector3 p = a + Vector3.Up * y1, q = b + Vector3.Up * y1, r = b + Vector3.Up * y0, s = a + Vector3.Up * y0;
        v.AddRange(new[] { p, q, r, p, r, s });
        for (var i = 0; i < 6; i++) n.Add(z);
        Vector2 tp = new(u0.X, u0.Y), tq = new(u1.X, u0.Y), tr = new(u1.X, u1.Y), ts = new(u0.X, u1.Y);
        uv.AddRange(new[] { tp, tq, tr, tp, tr, ts });
    }

    /// <summary>
    /// The fence that has no power in it: chain link on galvanised posts, a bottom rail, three strands of barbed wire leaning out over the top. It still stands
    /// when the generators stop and the other kind does not.
    /// </summary>
    private void CableFence(Vector3 a, Vector3 b, float h)
    {
        var length = a.DistanceTo(b);
        var n = Mathf.Max(1, Mathf.RoundToInt(length / 2.9f));
        var rng = new Random((int)(a.X * 13 + a.Z * 7));
        var line = Line(a, b);
        _k.Push(line);
        _cables.Push(line);
        var tops = new Vector3[n + 1];
        for (var i = 0; i <= n; i++)
        {
            // No two posts stand quite straight after a few winters.
            float x = length * i / n, lean = 0.05f * ((float)rng.NextDouble() - 0.5f), along = 0.04f * ((float)rng.NextDouble() - 0.5f);
            tops[i] = new Vector3(x + along, h, lean);
            _k.Drum(new Vector3(x, -0.12f, 0), 0.17f, 0.15f, Paints.Concrete.Darker(0.95f), 10, 0.02f);
            _k.Bar(new Vector3(x, 0, 0), tops[i], i == 0 || i == n ? 0.042f : 0.030f, Paints.Galvanised, 8);
            _k.Bar(tops[i], tops[i] + new Vector3(0, 0.30f, -0.24f), 0.016f, Paints.Galvanised, 5);
            if (i == 0 || i == n) { var s = i == 0 ? 1 : -1; _k.Bar(new Vector3(x, h * 0.72f, 0), new Vector3(x + s * 1.3f, 0.02f, 0.02f), 0.022f, Paints.Galvanised, 6); }
        }
        for (var i = 0; i < n; i++)
        {
            _k.Bar(tops[i], tops[i + 1], 0.024f, Paints.Galvanised, 6, false);
            Panel(_wv, _wn, _wu, line * (tops[i] with { Y = 0 } * new Vector3(1, 0, 0)), line * (tops[i + 1] * new Vector3(1, 0, 0)), 0.04f, h, new Vector2(length * i / n, 0), new Vector2(length * (i + 1f) / n, h - 0.04f));
            // The strands sag between their arms.
            for (var s = 1; s <= 3; s++)
            {
                Vector3 p = tops[i] + new Vector3(0, 0.10f, -0.08f) * s, q = tops[i + 1] + new Vector3(0, 0.10f, -0.08f) * s;
                _cables.Pipe(new[] { p, p.Lerp(q, 0.5f) + Vector3.Down * (0.03f + 0.03f * (float)rng.NextDouble()), q }, 0.006f, Paints.Galvanised, 1f, 3);
            }
        }
        for (var i = 2; i < n; i += 5)
        {
            var x = length * (i + 0.5f) / n;
            _k.Push(new Transform3D(new Basis(Vector3.Back, 0.05f * ((float)rng.NextDouble() - 0.5f)), new Vector3(x, 1.5f, 0)));
            foreach (var s in new[] { -1f, 1f }) _k.Decal(Marks.Notice, new Vector3(0, 0, s * 0.03f), Vector3.Back * s, Vector3.Up, 0.42f, 0.42f, null, 0, 0.004f);
            _k.Box(new Vector3(0, 0, 0), new Vector3(0.40f, 0.40f, 0.012f), Paints.Bone, 0);
            _k.Pop();
        }
        _cables.Pop();
        _k.Pop();
    }

    /// <summary>
    /// The live fence: steel posts with white insulators down them and bare wires strained between, no light on it at all but the lamp that says it is on. While it is,
    /// the air along it shivers.
    /// </summary>
    private void FieldFence(Vector3 a, Vector3 b, float h)
    {
        var length = a.DistanceTo(b);
        var n = Mathf.Max(1, Mathf.RoundToInt(length / 3.8f));
        const int wires = 11;
        var steel = Paints.Slate.Darker(0.95f);
        _k.Push(Line(a, b));
        _cables.Push(Line(a, b));
        for (var i = 0; i <= n; i++)
        {
            var x = length * i / n;
            _k.Block(new Vector3(x, -0.1f, 0), new Vector3(0.50f, 0.26f, 0.50f), Paints.Concrete, 0.02f);
            _k.Box(new Vector3(x, h / 2 + 0.1f, 0.05f), new Vector3(0.13f, h + 0.1f, 0.012f), steel, 0.003f);
            _k.Box(new Vector3(x, h / 2 + 0.1f, 0), new Vector3(0.012f, h + 0.1f, 0.10f), steel, 0.003f);
            _k.Box(new Vector3(x, h / 2 + 0.1f, -0.05f), new Vector3(0.13f, h + 0.1f, 0.012f), steel, 0.003f);
            _k.Box(new Vector3(x, 0.17f, 0), new Vector3(0.26f, 0.02f, 0.26f), steel, 0.003f);
            for (var w = 0; w < wires; w++) _k.Bar(new Vector3(x, Wire(w), -0.06f), new Vector3(x, Wire(w), -0.17f), 0.026f, Paints.Bone.Darker(1.15f), 7);
            _k.Bar(new Vector3(x, h * 0.62f, 0.05f), new Vector3(x, 0.0f, 0.85f), 0.024f, steel, 6);
            if (i % 2 == 0) continue;
            _k.Box(new Vector3(x, 1.35f, 0.13f), new Vector3(0.20f, 0.28f, 0.13f), Paints.Slate, 0.01f);
            _k.Box(new Vector3(x, 1.44f, 0.20f), new Vector3(0.03f, 0.03f, 0.012f), Paints.RedLight with { Glow = 1.8f }, 0);
            _k.Decal(Marks.Volts, new Vector3(x, 1.33f, 0.197f), Vector3.Back, Vector3.Up, 0.14f, 0.14f);
        }
        for (var i = 0; i < n; i++)
            for (var w = 0; w < wires; w++)
                _cables.Bar(new Vector3(length * i / n, Wire(w), -0.175f), new Vector3(length * (i + 1f) / n, Wire(w), -0.175f), 0.007f, Paints.Galvanised, 4, false);
        for (var i = 0; i < n; i += 2)
        {
            var x = length * (i + 0.5f) / n;
            foreach (var s in new[] { -1f, 1f }) _k.Decal(Marks.Volts, new Vector3(x, 1.25f, -0.175f + s * 0.012f), Vector3.Back * s, Vector3.Up, 0.26f, 0.26f, null, 0, 0.003f);
            _k.Box(new Vector3(x, 1.25f, -0.175f), new Vector3(0.24f, 0.24f, 0.010f), Paints.Ochre, 0);
        }
        _cables.Pop();
        _k.Pop();
        for (var i = 0; i < n; i++) Panel(_fv, _fn, _fu, a.Lerp(b, (float)i / n), a.Lerp(b, (i + 1f) / n), 0.12f, h, new Vector2(length * i / n, 0), new Vector2(length * (i + 1f) / n, 1));
        float Wire(int w) => 0.22f + (h - 0.25f) * w / (wires - 1);
    }

    /// <summary>The rear wall: cast lengths slotted between posts, each weathered on its own, none quite level with the next.</summary>
    private void Low(Vector3 a, Vector3 b, float h, float thick)
    {
        var length = a.DistanceTo(b);
        var n = Mathf.Max(1, Mathf.RoundToInt(length / 2.6f));
        var rng = new Random((int)(a.X * 17 + a.Z * 5));
        _k.Push(Line(a, b));
        for (var i = 0; i < n; i++)
        {
            float x = length * (i + 0.5f) / n, off = 0.03f * ((float)rng.NextDouble() - 0.5f), wide = length / n - 0.16f, g = 0.90f + 0.16f * (float)rng.NextDouble();
            var f = Paints.Concrete.Darker(g);
            const int boards = 3;
            for (var q = 0; q < boards; q++) _k.Block(new Vector3(x, h * q / boards - (q == 0 ? 0.2f : 0), off + 0.012f * ((float)rng.NextDouble() - 0.5f)), new Vector3(wide, h / boards - 0.008f + (q == 0 ? 0.2f : 0), thick * 0.72f), f.Darker(0.96f + 0.08f * (float)rng.NextDouble()), 0.008f);
            foreach (var s in new[] { -1f, 1f }) if (rng.NextDouble() < 0.8) _k.Decal(Marks.Runs, new Vector3(x, h * 0.52f, off + s * (thick * 0.36f + 0.008f)), Vector3.Back * s, Vector3.Up, wide * 0.98f, h * 0.94f, new Color(1, 1, 1, 0.45f + 0.5f * (float)rng.NextDouble()));
        }
        for (var i = 0; i <= n; i++) _k.Block(new Vector3(length * i / n, -0.2f, 0), new Vector3(0.20f, h + 0.25f + 0.03f * (i % 2), thick), Paints.Concrete.Darker(0.88f + 0.06f * (i % 3)), 0.015f);
        _k.Pop();
    }

    /// <summary>A blast wall: cast sections on splayed feet, stood side by side by a crane and never lined up since.</summary>
    private void Blast(Vector3 a, Vector3 b, float h, float thick)
    {
        var length = a.DistanceTo(b);
        var n = Mathf.Max(1, Mathf.RoundToInt(length / 1.5f));
        var t = thick / 2;
        var rng = new Random((int)(a.X * 3 + a.Z * 19));
        _k.Push(Line(a, b));
        for (var i = 0; i < n; i++)
        {
            var x = length * (i + 0.5f) / n;
            _k.Push(new Transform3D(new Basis(Vector3.Up, 0.035f * ((float)rng.NextDouble() - 0.5f)) * new Basis(Vector3.Back, Vector3.Up, Vector3.Left), new Vector3(x, 0, 0.05f * ((float)rng.NextDouble() - 0.5f))));
            _k.Prism(new Vector2[] { new(t + 0.26f, -0.1f), new(t + 0.26f, 0.13f), new(t, 0.38f), new(t - 0.05f, h - 0.02f), new(t - 0.08f, h), new(-t + 0.08f, h), new(-t + 0.05f, h - 0.02f), new(-t, 0.38f), new(-t - 0.26f, 0.13f), new(-t - 0.26f, -0.1f) }, length / n - 0.025f, Paints.Concrete.Darker(0.88f + 0.18f * (float)rng.NextDouble()), 0.018f);
            _k.Pop();
            foreach (var s in new[] { -1f, 1f }) _k.Decal(Marks.Runs, new Vector3(x, h * 0.60f, s * (t - 0.01f)), new Vector3(0, 0.03f, s), Vector3.Up, length / n * 0.96f, h * 0.72f, new Color(1, 1, 1, 0.5f + 0.5f * (float)rng.NextDouble()), 0, 0.03f);
            foreach (var o in new[] { -0.3f, 0.3f }) _k.Pipe(new[] { new Vector3(x + o - 0.05f, h - 0.02f, 0), new Vector3(x + o - 0.04f, h + 0.05f, 0), new Vector3(x + o + 0.04f, h + 0.05f, 0), new Vector3(x + o + 0.05f, h - 0.02f, 0) }, 0.009f, Paints.Iron, 0.03f, 5);
        }
        _k.Pop();
    }

    /// <summary>The gate: two steel posts in a cast footing, and a leaf of chain link that rolls aside behind the fence.</summary>
    private void GateAt(Door door)
    {
        Vector3 a = On(door.A), b = On(door.B);
        var w = a.DistanceTo(b);
        var line = Line(a, b);
        _k.Push(line);
        foreach (var x in new[] { -0.22f, w + 0.22f })
        {
            _k.Block(new Vector3(x, -0.05f, 0.1f), new Vector3(0.70f, 0.18f, 0.95f), Paints.Concrete, 0.02f);
            _k.Box(new Vector3(x, 1.45f, 0), new Vector3(0.18f, 2.9f, 0.18f), Paints.Slate, 0.01f);
            _k.Box(new Vector3(x, 1.45f, 1.0f), new Vector3(0.10f, 2.9f, 0.10f), Paints.Slate, 0.008f);
            _k.Box(new Vector3(x, 2.85f, 0.5f), new Vector3(0.08f, 0.08f, 1.0f), Paints.Slate, 0.006f);
            _k.Drum(new Vector3(x, 2.90f, 0), 0.05f, 0.12f, Paints.Ochre, 10, 0.01f);
            for (var i = 0; i < 4; i++) _k.Box(new Vector3(x, 0.35f + 0.36f * i, -0.092f), new Vector3(0.18f, 0.18f, 0.004f), i % 2 == 0 ? Paints.Ochre : Paints.Black, 0);
        }
        var outer = line.Basis.Z.Z > 0 ? 1f : -1f;
        _k.Box(new Vector3(w + 0.22f, 1.9f, outer * 0.14f), new Vector3(0.62f, 0.62f, 0.015f), Paints.Bone, 0.002f);
        _k.Decal(Marks.Notice, new Vector3(w + 0.22f, 1.9f, outer * 0.149f), Vector3.Back * outer, Vector3.Up, 0.6f, 0.6f, null, 0, 0.003f);
        _k.Push(new Vector3(-0.05f, 2.95f, 0), outer > 0 ? 180 : 0);
        Parts.Eye(_k, Vector3.Zero, 0.10f);
        _k.Pop();
        _k.Box(new Vector3(w * 1.55f, 0.55f, 0.95f), new Vector3(0.42f, 0.85f, 0.34f), Paints.Sage, 0.015f);
        // The rail it runs on.
        _k.Box(new Vector3(0, 0.015f, 0.62f), new Vector3(w * 2 + 1.2f, 0.03f, 0.05f), Paints.Iron, 0.004f);
        _k.Pop();

        var leaf = new Kit();
        leaf.Push(line);
        leaf.Push(new Vector3(0, 0, 0.62f));
        foreach (var y in new[] { 0.16f, 1.30f, 2.45f }) leaf.Box(new Vector3(w / 2, y, 0), new Vector3(w + 0.3f, y < 1 ? 0.12f : 0.06f, 0.06f), Paints.Galvanised, 0.006f);
        const int bays = 4;
        for (var i = 0; i <= bays; i++) leaf.Box(new Vector3(-0.12f + (w + 0.24f) * i / bays, 1.30f, 0), new Vector3(0.06f, 2.35f, 0.06f), Paints.Galvanised, 0.006f);
        for (var i = 0; i < bays; i++) leaf.Bar(new Vector3(-0.10f + (w + 0.24f) * i / bays, 0.2f, 0), new Vector3(-0.14f + (w + 0.24f) * (i + 1f) / bays, 2.42f, 0), 0.012f, Paints.Galvanised, 5);
        foreach (var x in new[] { 0.3f, w - 0.3f }) { leaf.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), new Vector3(x, 0.09f, -0.03f))); leaf.Drum(Vector3.Zero, 0.07f, 0.06f, Paints.DarkSteel, 12, 0.01f); leaf.Pop(); }
        foreach (var s in new[] { -1f, 1f }) leaf.Decal(Marks.Notice, new Vector3(w * 0.36f, 1.65f, s * 0.035f), Vector3.Back * s, Vector3.Up, 0.5f, 0.5f);
        leaf.Pop();
        leaf.Pop();
        var node = leaf.Node("gate", _paints.Outside, _paints.Decals, SiteView.OutdoorLayer)!;
        List<Vector3> v = new(), nn = new();
        List<Vector2> uv = new();
        Panel(v, nn, uv, line * new Vector3(-0.12f, 0, 0.62f), line * new Vector3(w + 0.12f, 0, 0.62f), 0.2f, 2.43f, Vector2.Zero, new Vector2(w + 0.24f, 2.23f));
        node.AddChild(Net("gate_wire", v, nn, uv, _paints.Wire));
        var still = new Node3D { Name = "gate_still" };
        _into.AddChild(node);
        _into.AddChild(still);
        Gate = new DoorView { Left = node, Right = still, Slide = line.Basis.X * (w + 0.5f), Open = door.Open ? 1 : 0, OpenTo = door.Open ? 1 : 0, Speed = 0.6f };
        Gate.Settle();
    }

    /// <summary>A watch tower out of angle iron: four legs, cross-braced, a plate deck and a parapet of old sheet with sandbags behind it.</summary>
    private void Tower(Deck deck, Climb? climb)
    {
        var at = On(deck.Centre);
        float w = (float)deck.Width, d = (float)deck.Depth, h = (float)deck.Height;
        _k.Floor = at.Y;
        _k.Push(at, (float)deck.TurnDegrees);
        const float spread = 0.34f;
        var iron = Paints.Slate with { Tint = new Color(0.365f, 0.355f, 0.335f) };
        Vector3 Leg(int i, float y)
        {
            float x = i is 0 or 3 ? -1 : 1, z = i < 2 ? -1 : 1, s = Mathf.Lerp(spread, 0, y / h);
            return new Vector3(x * (w / 2 - 0.10f + s), y, z * (d / 2 - 0.10f + s));
        }
        for (var i = 0; i < 4; i++)
        {
            _k.Block(Leg(i, 0) - Vector3.Up * 0.05f, new Vector3(0.62f, 0.26f, 0.62f), Paints.Concrete, 0.02f);
            Beam(Leg(i, 0.15f), Leg(i, h - 0.1f), 0.13f);
            // Two stages of bracing, thin enough to look through.
            foreach (var (lo, hi) in new[] { (0.35f, h * 0.52f), (h * 0.52f, h - 0.2f) })
            {
                _k.Bar(Leg(i, lo), Leg((i + 1) % 4, hi), 0.022f, iron, 5, false);
                _k.Bar(Leg((i + 1) % 4, lo), Leg(i, hi), 0.022f, iron, 5, false);
            }
            Beam(Leg(i, h * 0.52f), Leg((i + 1) % 4, h * 0.52f), 0.07f);
        }
        void Beam(Vector3 a, Vector3 b, float thick)
        {
            var up = (b - a).Normalized();
            var x = (Mathf.Abs(up.Y) > 0.7f ? Vector3.Back : Vector3.Up).Cross(up).Normalized();
            _k.Push(new Transform3D(new Basis(x, up, x.Cross(up)), (a + b) / 2));
            _k.Box(Vector3.Zero, new Vector3(thick, a.DistanceTo(b), thick), iron, 0.006f);
            _k.Pop();
        }
        // The deck: joists, planks with gaps between them, a kick rail; and the parapet.
        foreach (var x in new[] { -w / 2 + 0.05f, 0, w / 2 - 0.05f }) _k.Box(new Vector3(x, h - 0.15f, 0), new Vector3(0.08f, 0.16f, d + 0.1f), iron, 0.005f);
        var planks = Mathf.RoundToInt(d / 0.19f);
        for (var i = 0; i < planks; i++) _k.Box(new Vector3(0, h - 0.035f, -d / 2 + d * (i + 0.5f) / planks), new Vector3(w + 0.08f, 0.05f, d / planks - 0.014f), new Finish(Stuff.Dark, new Color(0.415f, 0.368f, 0.305f), 0.95f).Darker(0.86f + 0.22f * ((i * 5) % 7) / 6f), 0.004f);
        var sheet = new Finish(Stuff.Steel, new Color(0.515f, 0.505f, 0.480f), 0.72f, 0.06f);
        // Folded and galvanised after: its edges do not rust through.
        var trim = new Finish(Stuff.Dark, new Color(0.345f, 0.340f, 0.325f), 0.62f, 0.10f);
        var hessian = new Finish(Stuff.Cloth, new Color(0.492f, 0.442f, 0.366f), 0.97f);
        var rng = new Random(77);
        for (var side = 0; side < 4; side++)
        {
            float run = side % 2 == 0 ? w : d, off = (side % 2 == 0 ? d : w) / 2;
            _k.Push(Vector3.Zero, side * 90);
            // Side two is towards the ladder, and has a gap in the middle.
            foreach (var (c, l) in side == 2 ? new[] { (-run / 2 + (run / 2 - 0.5f) / 2, run / 2 - 0.5f), (run / 2 - (run / 2 - 0.5f) / 2, run / 2 - 0.5f) } : new[] { (0f, run) })
            {
                // Roofing iron bolted to the frame: its raw edge above goes into a folded channel, and below behind a board, as anybody does who has to lean on it.
                _k.Corrugated(new Vector3(c - l / 2, h + 0.03f, off + 0.045f), new Vector3(l, 0, 0), new Vector3(0, 0.93f, 0), Vector3.Back, sheet, rng);
                _k.Box(new Vector3(c, h + 0.965f, off + 0.045f), new Vector3(l + 0.05f, 0.075f, 0.050f), trim, 0.012f);
                _k.Box(new Vector3(c, h + 1.012f, off + 0.045f), new Vector3(l + 0.05f, 0.024f, 0.085f), trim.Darker(1.08f), 0.010f);
                _k.Box(new Vector3(c, h + 0.055f, off + 0.072f), new Vector3(l + 0.04f, 0.15f, 0.022f), new Finish(Stuff.Dark, new Color(0.395f, 0.355f, 0.300f), 0.95f), 0.006f);
                _k.Box(new Vector3(c, h + 0.50f, off + 0.018f), new Vector3(l, 0.045f, 0.030f), trim.Darker(0.85f), 0.006f);
                foreach (var x in new[] { c - l / 2, c + l / 2 }) _k.Box(new Vector3(x, h + 0.45f, off + 0.006f), new Vector3(0.05f, 1.1f, 0.05f), trim.Darker(0.85f), 0.008f);
                for (var x = c - l / 2 + 0.21f; x < c + l / 2; x += 0.34f) foreach (var y in new[] { 0.50f, 0.90f })
                {
                    _k.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), new Vector3(x, h + y, off + 0.054f)));
                    _k.Lathe(new Vector2[] { new(0.017f, 0), new(0.015f, 0.003f), new(0.008f, 0.004f), new(0.007f, 0.009f), new(0, 0.010f) }, Paints.Iron, 8);
                    _k.Pop();
                }
                _k.Decal(Marks.RustRuns, new Vector3(c, h + 0.55f, off + 0.058f), Vector3.Back, Vector3.Up, l * 0.9f, 0.8f, new Color(1, 1, 1, 0.8f), 0, 0.006f);
                // Two courses of sandbags along the inside of it. At a corner one side's run through below and the other's above; by the gap they end in a whole one.
                bool low = Mathf.Abs(c - l / 2 + run / 2) < 0.01f, high = Mathf.Abs(c + l / 2 - run / 2) < 0.01f;
                Parts.Sacks(_k, c - l / 2 + 0.02f, c + l / 2 - 0.02f, h - 0.008f, off - 0.175f, 2, hessian, rng, low ? 0.31f : 0, high ? 0.31f : 0);
            }
            _k.Pop();
        }
        // Lamps on two corner posts and the beacon on a third; no roof, so the man up there is seen.
        for (var i = 0; i < 3; i++)
        {
            var p = Leg(i, h);
            _k.Bar(new Vector3(p.X, h, p.Z), new Vector3(p.X, h + 2.2f, p.Z), 0.024f, Paints.Galvanised, 7);
            if (i == 0) { _k.Drum(new Vector3(p.X, h + 2.2f, p.Z), 0.05f, 0.13f, Paints.RedBlink, 10, 0.01f); continue; }
            _k.Scan("flood", new Vector3(p.X, h + 2.18f, p.Z), new Vector3(0.36f, 0.24f, 0.34f), i == 1 ? -60 : 40);
        }
        _k.Scan("crate-old", new Vector3(w / 2 - 0.55f, h, d / 2 - 0.62f), null, 4);
        _k.Scan("ammo", new Vector3(-w / 2 + 0.5f, h, d / 2 - 0.55f), null, 20);
        // The ladder.
        for (var s = -1; s <= 1; s += 2) _k.Bar(new Vector3(s * 0.24f, 0, -d / 2 - 0.40f), new Vector3(s * 0.24f, h + 1.0f, -d / 2 - 0.16f), 0.022f, Paints.Galvanised, 6);
        for (var y = 0.3f; y < h + 0.1f; y += 0.28f) _k.Bar(new Vector3(-0.24f, y, -d / 2 - 0.40f + 0.24f * y / h), new Vector3(0.24f, y, -d / 2 - 0.40f + 0.24f * y / h), 0.013f, Paints.Galvanised, 5, false);
        _k.Pop();
        _k.Floor = 0;
    }

    /// <summary>A lamp post: a drawn steel pole with two floods on a crossarm, a cable tied up it and a switch box at the height of a hand.</summary>
    private void Mast(Lamp lamp)
    {
        var at = On(lamp.At);
        var h = (float)lamp.Height;
        _k.Floor = at.Y;
        _k.Push(at, lamp.Id.Length * 37);
        _k.Block(new Vector3(0, -0.05f, 0), new Vector3(0.50f, 0.24f, 0.50f), Paints.Concrete, 0.02f);
        _k.Lathe(new Vector2[] { new(0.16f, 0.18f), new(0.16f, 0.20f), new(0.075f, 0.20f), new(0.070f, h * 0.5f), new(0.055f, h * 0.505f), new(0.045f, h), new(0, h) }, Paints.Galvanised, 12);
        _k.Box(new Vector3(0, h - 0.12f, 0), new Vector3(1.0f, 0.05f, 0.05f), Paints.Galvanised, 0.006f);
        foreach (var s in new[] { -1f, 1f }) _k.Scan("flood", new Transform3D(new Basis(Vector3.Up, s * 0.35f) * new Basis(Vector3.Right, 0.35f), new Vector3(s * 0.40f, h - 0.16f, 0.02f)), new Vector3(0.40f, 0.26f, 0.40f));
        _k.Scan("power-box", new Vector3(0, 1.0f, 0.14f), new Vector3(0.30f, 0.42f, 0.20f), 0);
        _k.Pipe(new[] { new Vector3(0.03f, 1.4f, 0.08f), new Vector3(0.03f, h * 0.5f, 0.075f), new Vector3(0.02f, h - 0.15f, 0.055f) }, 0.010f, Paints.Rubber, 0.1f, 5);
        _k.Pop();
        _k.Floor = 0;
    }

    private void PadLights()
    {
        for (var i = 0; i < 16; i++)
        {
            // Two to a side of the octagon, a hand's breadth inside its edge.
            var side = Mathf.Tau * (i / 2) / 8f;
            var along = (i % 2 == 0 ? -1 : 1) * 2.5f;
            Vector2 n = new(Mathf.Cos(side), Mathf.Sin(side)), t = new(-n.Y, n.X), q = n * ((float)OutpostGround.PadRadius - 0.25f) + t * along;
            var p = Plan.ToWorld(OutpostGround.Pad, OutpostGround.PadTurn, q.X, q.Y);
            if (_site.Props.Any(o => o.Centre.DistanceTo(p) < Math.Max(o.Width, o.Depth) * 0.55)) continue;
            _k.Drum(On(p, -0.01f), 0.10f, 0.05f, Paints.DarkSteel, 12, 0.012f);
            _k.Drum(On(p, 0.035f), 0.045f, 0.035f, Paints.WhiteLight with { Glow = 0.9f }, 10, 0.01f);
        }
    }

    /// <summary>Paint on the ground, cable run out and never tidied, posts along the road, and small things put down by whoever works here.</summary>
    private void Signs()
    {
        void Mark(Rect2 cell, double x, double z, float up, float w, float h, float a = 0.8f)
        {
            var dir = new Vector3(Mathf.Sin(Mathf.DegToRad(up)), 0, -Mathf.Cos(Mathf.DegToRad(up)));
            _k.Decal(cell, On(new Point(x, z)), Vector3.Up, dir, w, h, Colors.White with { A = a }, 0, 0.02f);
        }

        void Cable(params (double X, double Z)[] way)
        {
            var points = new List<Vector3>();
            for (var i = 0; i + 1 < way.Length; i++)
            {
                double dx = way[i + 1].X - way[i].X, dz = way[i + 1].Z - way[i].Z, l = Math.Sqrt(dx * dx + dz * dz);
                var steps = Math.Max(2, (int)(l / 0.6));
                for (var k = i == 0 ? 0 : 1; k <= steps; k++)
                {
                    double t = (double)k / steps, lazy = (0.16 * Math.Sin(t * Math.PI * 2 + i * 1.7) + 0.05 * Math.Sin(t * 19 + i)) * Math.Min(1, l / 4);
                    points.Add(On(new Point(way[i].X + dx * t - dz / l * lazy, way[i].Z + dz * t + dx / l * lazy), 0.018f));
                }
            }
            _k.Pipe(points, 0.018f, Paints.Rubber, 0.05f, 5);
        }
        Cable((-19.0, -9.9), (-16.8, -9.0), (-15.3, -11.9));
        Cable((-19.2, -10.2), (-16.4, -7.2), (-12.6, -6.6), (-8.6, -9.0));
        Cable((3.9, 9.0), (6.4, 9.9), (9.4, 9.0));
        Cable((33.2, -13.4), (31.0, -13.6), (28.8, -15.5));
        Cable((36.4, 7.9), (34.2, 6.2), (31.6, 4.2));
        Cable((-20.4, -14.6), (-19.4, -11.6), (-15.4, -12.4));

        // Who stands where in the yard, painted once in white and mostly gone.
        void Line(double x0, double z0, double x1, double z1)
        {
            double dx = x1 - x0, dz = z1 - z0, l = Math.Sqrt(dx * dx + dz * dz);
            // The mark lies along its own width.
            Mark(Marks.White, (x0 + x1) / 2, (z0 + z1) / 2, (float)(Math.Atan2(dx, -dz) * 180 / Math.PI) - 90, (float)l, 0.11f, 0.55f);
        }
        foreach (var side in new[] { -0.9, 0.9 }) Line(-12.4, 0.75 + side, -7.8, -0.75 + side);
        Line(3.0, 24.9, 7.6, 24.5);

        // Leant against walls and tucked in beside what is already cover, so that nobody takes them for more of it.
        void Put(string id, double x, double z, float turn, Vector3? size = null) => _k.Scan(id, On(new Point(x, z)), size, turn);
        void Lying(string id, double x, double z, float turn) => _k.Scan(id, new Transform3D(new Basis(Vector3.Up, turn) * new Basis(Vector3.Right, -1.571f), On(new Point(x, z), 0.09f)));
        Lying("tyre", -21.6, 13.9, 0.4f);
        Lying("tyre", -21.4, 14.4, 1.7f);
        Lying("tyre", 21.9, 16.6, 0.2f);
        Put("jerrycan", 20.6, 15.9, 30);
        Put("jerrycan", 20.9, 15.6, 60);
        Put("propane", 22.3, 3.4, 0);
        Put("propane", 22.7, 3.3, 40);
        Put("branches", -30.8, 21.8, 40);
        Put("branches", 27.2, 25.0, 130);

        foreach (var i in new[] { 0.52, 0.60, 0.68, 0.76 })
        {
            var line = OutpostGround.RoadLine;
            var k = (int)(line.Count * i);
            if (k + 1 >= line.Count) continue;
            var d = new Vector3((float)(line[k + 1].X - line[k].X), 0, (float)(line[k + 1].Z - line[k].Z)).Normalized();
            foreach (var s in new[] { -1f, 1f })
            {
                var q = new Point(line[k].X - d.Z * s * 3.4, line[k].Z + d.X * s * 3.4);
                _k.Push(new Transform3D(new Basis(new Vector3(d.Z, 0, -d.X), 0.07f * s * (k % 3 - 1)), On(q, -0.05f)));
                _k.Bar(Vector3.Zero, Vector3.Up * 0.95f, 0.035f, Paints.Bone, 8);
                _k.Bar(Vector3.Up * 0.74f, Vector3.Up * 0.84f, 0.037f, Paints.Red, 8, false);
                _k.Pop();
            }
        }
    }
}
