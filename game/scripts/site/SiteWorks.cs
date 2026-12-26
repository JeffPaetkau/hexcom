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
    /// <summary>The fence's cables, apart from the rest so that they cast no shadow: a hatching of hairlines over the yard helps nobody.</summary>
    private readonly Kit _cables = new();
    private readonly Node3D _into;

    private readonly List<Vector3> _fv = new(), _fn = new();
    private readonly List<Vector2> _fu = new();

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
        var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = v.ToArray();
        a[(int)Mesh.ArrayType.Normal] = n.ToArray();
        a[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        _into.AddChild(new MeshInstance3D { Name = name, Mesh = mesh, MaterialOverride = material, CastShadow = shadow, Layers = SiteView.OutdoorLayer });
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
    /// The fence that has no power in it: canted blades with cables strained between them. Drawn as cables, and with no light at all, because it
    /// still stands when the generators stop and the other kind does not.
    /// </summary>
    private void CableFence(Vector3 a, Vector3 b, float h)
    {
        var length = a.DistanceTo(b);
        var n = Mathf.Max(1, Mathf.RoundToInt(length / 2.8f));
        const int cables = 8;
        // How far out of upright the blade is at a height: straight to the shoulder, then leaning outward.
        static float Lean(float t) => t < 0.72f ? 0 : -(t - 0.72f) * 1.25f;
        _k.Push(Line(a, b));
        for (var i = 0; i <= n; i++)
        {
            _k.Push(new Transform3D(new Basis(Vector3.Back, Vector3.Up, Vector3.Left), new Vector3(length * i / n, 0, 0)));
            _k.Prism(new Vector2[] { new(0.30f, -0.2f), new(0.30f, 0.10f), new(0.11f, 0.62f), new(0.07f, h * 0.72f), new(-0.05f - 0.35f * h / 2.4f, h + 0.22f), new(-0.13f - 0.35f * h / 2.4f, h + 0.18f), new(-0.08f, h * 0.70f), new(-0.10f, 0.62f), new(-0.20f, 0.10f), new(-0.20f, -0.2f) }, 0.13f, Paints.Bone.Darker(0.9f), 0.025f);
            _k.Prism(new Vector2[] { new(0.34f, -0.2f), new(0.34f, 0.12f), new(0.15f, 0.55f), new(-0.13f, 0.55f), new(-0.24f, 0.12f), new(-0.24f, -0.2f) }, 0.24f, Paints.Slate.Darker(0.75f), 0.03f);
            _k.Pop();
        }
        _k.Box(new Vector3(length / 2, 0.03f, 0), new Vector3(length, 0.16f, 0.16f), Paints.Slate.Darker(0.75f), 0.03f);
        _cables.Push(Line(a, b));
        for (var i = 0; i < cables; i++)
        {
            float t = (i + 0.7f) / cables, y = 0.12f + t * (h - 0.02f);
            _cables.Bar(new Vector3(0, y, Lean(t) * h * 0.42f), new Vector3(length, y, Lean(t) * h * 0.42f), 0.016f, Paints.Steel with { Metal = 0.3f, Tint = new Color(0.60f, 0.62f, 0.64f) }, 4, false);
        }
        _cables.Pop();
        // A plate on every fourth bay.
        for (var i = 1; i < n; i += 4)
        {
            var x = length * (i + 0.5f) / n;
            _k.Box(new Vector3(x, 1.45f, 0), new Vector3(0.46f, 0.46f, 0.03f), Paints.Slate, 0.01f);
            foreach (var s in new[] { -1f, 1f }) _k.Decal(Marks.Stop, new Vector3(x, 1.45f, s * 0.016f), Vector3.Back * s, Vector3.Up, 0.42f, 0.42f, null, 0, 0.004f);
        }
        _k.Pop();
    }

    private void FieldFence(Vector3 a, Vector3 b, float h)
    {
        var length = a.DistanceTo(b);
        var n = Mathf.Max(1, Mathf.RoundToInt(length / 4.6f));
        _k.Push(Line(a, b));
        for (var i = 0; i <= n; i++)
        {
            var x = length * i / n;
            _k.Taper(new Vector3(x, -0.05f, 0), new Vector2(0.62f, 0.72f), new Vector2(0.42f, 0.50f), 0.55f, Paints.DarkConcrete, 0.05f);
            _k.Taper(new Vector3(x, 0.45f, 0), new Vector2(0.32f, 0.40f), new Vector2(0.22f, 0.28f), h - 0.35f, Paints.Bone, 0.04f);
            _k.Block(new Vector3(x, h + 0.02f, 0), new Vector3(0.34f, 0.16f, 0.40f), Paints.DarkSteel, 0.05f, true);
            _k.Box(new Vector3(x, h * 0.55f, 0), new Vector3(0.40f, 0.42f, 0.46f), Paints.Orange, 0.05f);
            foreach (var s in new[] { -1f, 1f }) _k.Box(new Vector3(x, h * 0.56f, s * 0.155f), new Vector3(0.05f, h * 0.72f, 0.12f), Paints.CyanStrip, 0);
        }
        _k.Box(new Vector3(length / 2, 0.10f, 0), new Vector3(length, 0.16f, 0.20f), Paints.DarkSteel, 0.03f);
        _k.Box(new Vector3(length / 2, 0.19f, 0), new Vector3(length, 0.025f, 0.06f), Paints.CyanStrip, 0);
        _k.Pop();
        for (var i = 0; i < n; i++) Panel(_fv, _fn, _fu, a.Lerp(b, (float)i / n), a.Lerp(b, (i + 1f) / n), 0.19f, h - 0.02f, new Vector2(length * i / n, 0), new Vector2(length * (i + 1f) / n, 1));
    }

    /// <summary>The rear wall: cast lengths with a sloped coping between stub piers.</summary>
    private void Low(Vector3 a, Vector3 b, float h, float thick)
    {
        var length = a.DistanceTo(b);
        var n = Mathf.Max(1, Mathf.RoundToInt(length / 3.4f));
        var t = thick / 2;
        _k.Push(Line(a, b));
        for (var i = 0; i < n; i++)
        {
            _k.Push(new Transform3D(new Basis(Vector3.Back, Vector3.Up, Vector3.Left), new Vector3(length * (i + 0.5f) / n, 0, 0)));
            _k.Prism(new Vector2[] { new(t + 0.10f, -0.2f), new(t + 0.10f, 0.22f), new(t, 0.30f), new(t, h - 0.20f), new(t + 0.05f, h - 0.16f), new(t + 0.05f, h - 0.05f), new(t * 0.4f, h), new(-t * 0.4f, h), new(-t - 0.05f, h - 0.05f), new(-t - 0.05f, h - 0.16f), new(-t, h - 0.20f), new(-t, 0.30f), new(-t - 0.10f, 0.22f), new(-t - 0.10f, -0.2f) },
                length / n - 0.05f, Paints.Concrete.Darker(0.9f + 0.1f * (i % 3) / 2f), 0.03f);
            _k.Pop();
            foreach (var s in new[] { -1f, 1f }) _k.Decal(Marks.Runs, new Vector3(length * (i + 0.5f) / n, h * 0.45f, s * (t + 0.003f)), Vector3.Back * s, Vector3.Up, length / n * 0.9f, h * 0.9f);
        }
        for (var i = 0; i <= n; i++) _k.Block(new Vector3(length * i / n, -0.2f, 0), new Vector3(0.34f, h + 0.26f, thick + 0.18f), Paints.DarkConcrete, 0.05f);
        _k.Pop();
    }

    /// <summary>A blast wall: steel deflectors leaning away from the pad on concrete feet, striped along the top.</summary>
    private void Blast(Vector3 a, Vector3 b, float h, float thick)
    {
        var length = a.DistanceTo(b);
        var n = Mathf.Max(1, Mathf.RoundToInt(length / 2.4f));
        var t = thick / 2;
        _k.Push(Line(a, b));
        for (var i = 0; i < n; i++)
        {
            var x = length * (i + 0.5f) / n;
            _k.Push(new Transform3D(new Basis(Vector3.Back, Vector3.Up, Vector3.Left), new Vector3(x, 0, 0)));
            _k.Prism(new Vector2[] { new(t + 0.20f, -0.1f), new(t + 0.20f, 0.20f), new(t, 0.34f), new(t - 0.10f, h - 0.10f), new(t - 0.16f, h), new(-t + 0.02f, h), new(-t - 0.04f, h - 0.08f), new(-t, 0.34f), new(-t - 0.20f, 0.20f), new(-t - 0.20f, -0.1f) }, length / n - 0.06f, Paints.Slate, 0.04f, Paints.Slate);
            _k.Pop();
            foreach (var s in new[] { -1f, 1f }) _k.Decal(Marks.Hazard, new Vector3(x, h - 0.20f, s * (t - 0.055f + (s < 0 ? 0.04f : 0.03f))), Vector3.Back * s, Vector3.Up, length / n - 0.16f, 0.17f);
        }
        for (var i = 0; i <= n; i++) _k.Block(new Vector3(length * i / n, -0.1f, 0), new Vector3(0.20f, h + 0.13f, thick + 0.10f), Paints.DarkSteel, 0.04f);
        foreach (var x in new[] { 0f, length }) _k.Block(new Vector3(x, h, 0), new Vector3(0.12f, 0.12f, 0.12f), Paints.RedBlink with { Glow = 4 }, 0.02f);
        _k.Pop();
    }

    /// <summary>The gate: two pylons and a gantry over the road, and a leaf that rolls aside behind the mesh.</summary>
    private void GateAt(Door door)
    {
        Vector3 a = On(door.A), b = On(door.B);
        var w = a.DistanceTo(b);
        var line = Line(a, b);
        _k.Push(line);
        foreach (var x in new[] { -0.45f, w + 0.45f })
        {
            _k.Taper(new Vector3(x, -0.05f, 0), new Vector2(1.0f, 1.25f), new Vector2(0.86f, 1.05f), 0.75f, Paints.DarkConcrete, 0.07f);
            _k.Taper(new Vector3(x, 0.68f, 0), new Vector2(0.70f, 0.86f), new Vector2(0.56f, 0.66f), 3.6f, Paints.Bone, 0.06f);
            _k.Box(new Vector3(x, 3.1f, 0), new Vector3(0.78f, 0.5f, 0.92f), Paints.Orange, 0.06f);
            foreach (var s in new[] { -1f, 1f })
            {
                _k.Box(new Vector3(x, 1.9f, s * 0.41f), new Vector3(0.10f, 1.5f, 0.08f), Paints.CyanStrip, 0);
                _k.Decal(Marks.Stripe(0.7f, 0.5f), new Vector3(x, 0.42f, s * 0.60f), new Vector3(0, 0.13f, s), Vector3.Up, 0.82f, 0.46f);
            }
        }
        // The gantry: one hollow beam with its corners cut, the station's name on the side people arrive from.
        _k.Push(new Transform3D(new Basis(Vector3.Back, Vector3.Up, Vector3.Left), new Vector3(w / 2, 0, 0)));
        _k.Prism(new Vector2[] { new(0.36f, 4.30f), new(0.36f, 4.66f), new(0.20f, 4.86f), new(-0.20f, 4.86f), new(-0.36f, 4.66f), new(-0.36f, 4.30f), new(-0.22f, 4.12f), new(0.22f, 4.12f) }, w + 1.9f, Paints.Slate, 0.05f);
        _k.Prism(new Vector2[] { new(0.40f, 4.18f), new(0.40f, 4.74f), new(0.24f, 4.90f), new(-0.24f, 4.90f), new(-0.40f, 4.74f), new(-0.40f, 4.18f) }, w * 0.62f, Paints.Bone, 0.05f);
        _k.Pop();
        var outer = line.Basis.Z.Z > 0 ? 1f : -1f;
        _k.Decal(Marks.Kestrel, new Vector3(w / 2, 4.46f, outer * 0.402f), Vector3.Back * outer, Vector3.Up, 2.2f, 0.55f, new Color(0.15f, 0.16f, 0.18f));
        _k.Box(new Vector3(w / 2, 4.88f, 0), new Vector3(w * 0.5f, 0.05f, 0.05f), Paints.CyanStrip with { Glow = 2f }, 0);
        foreach (var x in new[] { w * 0.2f, w * 0.8f }) _k.Box(new Vector3(x, 4.06f, 0), new Vector3(0.7f, 0.07f, 0.24f), Paints.WarmLight, 0.01f);
        // The rail it runs on.
        _k.Box(new Vector3(0, 0.03f, 0.62f), new Vector3(w * 2 + 1.2f, 0.06f, 0.10f), Paints.Steel, 0.01f);
        _k.Pop();

        var leaf = new Kit();
        leaf.Push(line);
        leaf.Push(new Vector3(0, 0, 0.62f));
        foreach (var y in new[] { 0.14f, 1.35f, 2.5f }) leaf.Box(new Vector3(w / 2, y, 0), new Vector3(w + 0.3f, 0.14f, 0.12f), Paints.DarkSteel, 0.025f);
        for (var i = 0; i <= 6; i++) leaf.Box(new Vector3(-0.08f + (w + 0.16f) * i / 6, 1.32f, 0), new Vector3(0.12f, 2.4f, 0.11f), Paints.DarkSteel, 0.02f);
        for (var i = 0; i < 6; i++)
        {
            var x = -0.08f + (w + 0.16f) * (i + 0.5f) / 6;
            leaf.Box(new Vector3(x, 0.75f, 0), new Vector3((w + 0.16f) / 6 - 0.16f, 1.0f, 0.05f), Paints.Slate, 0.02f);
            leaf.Box(new Vector3(x, 1.93f, 0), new Vector3((w + 0.16f) / 6 - 0.16f, 0.94f, 0.03f), Paints.Grille, 0);
        }
        foreach (var s in new[] { -1f, 1f }) leaf.Decal(Marks.Hazard, new Vector3(w / 2, 1.35f, s * 0.064f), Vector3.Back * s, Vector3.Up, w, 0.13f);
        leaf.Pop();
        leaf.Pop();
        var node = leaf.Node("gate", _paints.Outside, _paints.Decals, SiteView.OutdoorLayer)!;
        var still = new Node3D { Name = "gate_still" };
        _into.AddChild(node);
        _into.AddChild(still);
        Gate = new DoorView { Left = node, Right = still, Slide = line.Basis.X * (w + 0.5f), Open = door.Open ? 1 : 0, OpenTo = door.Open ? 1 : 0, Speed = 0.6f };
        Gate.Settle();
    }

    private void Tower(Deck deck, Climb? climb)
    {
        var at = On(deck.Centre);
        float w = (float)deck.Width, d = (float)deck.Depth, h = (float)deck.Height;
        _k.Floor = at.Y;
        _k.Push(at, (float)deck.TurnDegrees);
        const float spread = 0.42f;
        Vector3 Leg(int i, float y)
        {
            float x = i is 0 or 3 ? -1 : 1, z = i < 2 ? -1 : 1, s = Mathf.Lerp(spread, 0, y / h);
            return new Vector3(x * (w / 2 - 0.22f + s), y, z * (d / 2 - 0.22f + s));
        }
        // Four blades and a ring between them, no lattice: what stands under the tower is easier to see for it.
        for (var i = 0; i < 4; i++)
        {
            Vector3 foot = Leg(i, 0), knee = Leg(i, h * 0.56f), head = Leg(i, h - 0.1f);
            knee += (knee with { Y = 0 }).Normalized() * -0.16f;
            foreach (var (a, b, near, far) in new[] { (foot, knee, 0.46f, 0.26f), (knee, head, 0.26f, 0.42f) })
            {
                var up = (b - a).Normalized();
                var x = Vector3.Back.Cross(up).Normalized();
                _k.Push(new Transform3D(new Basis(x, up, x.Cross(up)), a));
                _k.Taper(Vector3.Zero, new Vector2(near, near), new Vector2(far, far), a.DistanceTo(b), Paints.Bone.Darker(0.9f), 0.03f);
                _k.Pop();
            }
            _k.Taper(foot - Vector3.Up * 0.05f, new Vector2(0.80f, 0.80f), new Vector2(0.52f, 0.52f), 0.40f, Paints.Slate, 0.09f);
            _k.Box(knee, new Vector3(0.40f, 0.34f, 0.40f), Paints.Slate, 0.10f);
            Vector3 next = Leg((i + 1) % 4, h * 0.56f);
            next += (next with { Y = 0 }).Normalized() * -0.16f;
            _k.Bar(knee, next, 0.07f, Paints.Slate, 6, false);
        }
        // The deck: a deep edge beam, plate, stripes, plates of armour leaning out a little above it.
        _k.Box(new Vector3(0, h - 0.20f, 0), new Vector3(w + 0.34f, 0.30f, d + 0.34f), Paints.DarkSteel, 0.06f);
        _k.Box(new Vector3(0, h - 0.025f, 0), new Vector3(w + 0.16f, 0.06f, d + 0.16f), Paints.Tread, 0.015f);
        for (var side = 0; side < 4; side++)
        {
            float run = side % 2 == 0 ? w : d, off = (side % 2 == 0 ? d : w) / 2;
            _k.Push(Vector3.Zero, side * 90);
            // Side two is towards the ladder, and has a gap in the middle.
            var ladder = side == 2;
            foreach (var (c, l) in ladder ? new[] { (-run / 2 + (run / 2 - 0.5f) / 2, run / 2 - 0.5f), (run / 2 - (run / 2 - 0.5f) / 2, run / 2 - 0.5f) } : new[] { (0f, run) })
            {
                var panels = Mathf.Max(1, Mathf.RoundToInt(l / 1.15f));
                for (var i = 0; i < panels; i++)
                {
                    var x = c - l / 2 + l * (i + 0.5f) / panels;
                    _k.Push(new Transform3D(new Basis(Vector3.Right, 0.10f), new Vector3(x, h + 0.02f, off + 0.03f)));
                    _k.Block(new Vector3(0, 0.03f, 0), new Vector3(l / panels - 0.04f, 0.92f, 0.09f), Paints.Bone, 0.03f, true);
                    _k.Block(new Vector3(0, 0.95f, 0), new Vector3(l / panels - 0.01f, 0.10f, 0.15f), Paints.Orange, 0.03f, true);
                    _k.Pop();
                }
            }
            _k.Decal(Marks.Hazard, new Vector3(0, h - 0.20f, off + 0.173f), Vector3.Back, Vector3.Up, run * 0.98f, 0.17f);
            if (side == 0) _k.Decal(Marks.Number(5), new Vector3(0, h + 0.52f, off + 0.135f), new Vector3(0, -0.1f, 1), Vector3.Up, 0.7f, 0.7f, new Color(0.17f, 0.17f, 0.19f), 0, 0.008f);
            _k.Pop();
        }
        // Lamps on two corner posts and the beacon on a third; no roof, so the man up there is seen.
        for (var i = 0; i < 3; i++)
        {
            var p = Leg(i, h);
            _k.Bar(new Vector3(p.X, h, p.Z), new Vector3(p.X, h + 2.3f, p.Z), 0.04f, Paints.Steel, 8);
            if (i == 0)
            {
                _k.Drum(new Vector3(p.X, h + 2.3f, p.Z), 0.11f, 0.24f, Paints.RedBlink, 12);
                continue;
            }
            _k.Box(new Vector3(p.X, h + 2.35f, p.Z), new Vector3(0.7f, 0.26f, 0.22f), Paints.DarkSteel, 0.04f);
            foreach (var z in new[] { -1f, 1f }) _k.Box(new Vector3(p.X, h + 2.34f, p.Z + z * 0.115f), new Vector3(0.58f, 0.17f, 0.02f), Paints.WarmLight, 0);
        }
        _k.Block(new Vector3(w / 2 - 0.45f, h, d / 2 - 0.45f), new Vector3(0.5f, 0.45f, 0.5f), Paints.Olive, 0.04f);
        // The ladder, with hoops.
        for (var s = -1; s <= 1; s += 2) _k.Bar(new Vector3(s * 0.26f, 0, -d / 2 - 0.36f), new Vector3(s * 0.26f, h + 1.05f, -d / 2 - 0.22f), 0.03f, Paints.Amber, 6);
        for (var y = 0.3f; y < h + 0.1f; y += 0.3f) _k.Bar(new Vector3(-0.26f, y, -d / 2 - 0.36f + 0.14f * y / h), new Vector3(0.26f, y, -d / 2 - 0.36f + 0.14f * y / h), 0.018f, Paints.Steel, 5, false);
        _k.Pop();
        _k.Floor = 0;
    }

    private void Mast(Lamp lamp)
    {
        var at = On(lamp.At);
        var h = (float)lamp.Height;
        var head = Paints.LampFinish(lamp.Colour);
        _k.Floor = at.Y;
        _k.Push(at, lamp.Id.Length * 37);
        _k.Taper(new Vector3(0, -0.05f, 0), new Vector2(0.62f, 0.62f), new Vector2(0.44f, 0.44f), 0.42f, Paints.DarkConcrete, 0.05f);
        // A blade of a post and a ring of light on it.
        _k.Prism(new Vector2[] { new(-0.15f, 0.3f), new(0.15f, 0.3f), new(0.06f, h), new(-0.06f, h) }, 0.12f, Paints.Slate, 0.03f);
        _k.Box(new Vector3(0, 1.45f, 0.07f), new Vector3(0.05f, 1.1f, 0.03f), head with { Glow = 1.4f }, 0);
        _k.Lathe(new Vector2[] { new(0.50f, -0.10f), new(0.50f, 0.02f), new(0.56f, 0.06f), new(0.70f, 0.06f), new(0.76f, 0.0f), new(0.76f, -0.08f) }, Paints.Slate.Darker(0.7f), 12, new Vector3(0, h, 0));
        // The light faces down, and the head is dark above: a pale ring seen from overhead would be taken for the mark round whoever is acting.
        _k.Lathe(new Vector2[] { new(0.50f, -0.10f), new(0.52f, -0.115f), new(0.74f, -0.115f), new(0.765f, -0.08f) }, head, 20, new Vector3(0, h, 0));
        for (var i = 0; i < 3; i++)
        {
            _k.Push(new Vector3(0, h - 0.02f, 0), i * 120);
            _k.Box(new Vector3(0, 0, 0.27f), new Vector3(0.05f, 0.06f, 0.52f), Paints.DarkSteel, 0.01f);
            _k.Box(new Vector3(0, 0.07f, 0.63f), new Vector3(0.16f, 0.05f, 0.24f), head with { Glow = 0.9f }, 0.01f);
            _k.Pop();
        }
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
            Vector2 n = new(Mathf.Cos(side), Mathf.Sin(side)), t = new(-n.Y, n.X), q = n * ((float)OutpostGround.PadRadius - 0.15f) + t * along;
            var p = Plan.ToWorld(OutpostGround.Pad, OutpostGround.PadTurn, q.X, q.Y);
            if (_site.Props.Any(o => o.Centre.DistanceTo(p) < Math.Max(o.Width, o.Depth) * 0.55)) continue;
            _k.Drum(On(p, -0.01f), 0.15f, 0.07f, Paints.DarkSteel, 12, 0.02f);
            _k.Drum(On(p, 0.05f), 0.085f, 0.06f, Paints.CyanStrip with { Glow = 5f }, 12, 0.015f);
        }
    }

    /// <summary>Paint on the ground and marker posts along the road: small things that say people work here.</summary>
    private void Signs()
    {
        void Mark(Rect2 cell, double x, double z, float up, float w, float h, float a = 0.8f, Color? tint = null)
        {
            var dir = new Vector3(Mathf.Sin(Mathf.DegToRad(up)), 0, -Mathf.Cos(Mathf.DegToRad(up)));
            _k.Decal(cell, On(new Point(x, z)), Vector3.Up, dir, w, h, (tint ?? Colors.White) with { A = a }, 0, 0.02f);
        }
        var pad = OutpostGround.Pad;
        var p = Plan.ToWorld(pad, OutpostGround.PadTurn, 4.2, 7.4);
        Mark(Marks.Pad2, p.X, p.Z, (float)OutpostGround.PadTurn, 3.4f, 1.7f);
        Mark(Marks.Arrow, 4.7, 27.4, -4, 1.7f, 1.7f, 0.75f);
        Mark(Marks.Stripe(6.0f, 0.5f), 4.9, 24.4, 86.5f + 90, 6.0f, 0.42f, 0.7f);
        Mark(Marks.Oil, 13.0, 9.6, 30, 2.6f, 2.2f, 0.7f);
        Mark(Marks.Oil, -7.0, 11.0, 80, 2.0f, 1.8f, 0.6f);
        Mark(Marks.Cracks, 2.0, -4.6, 40, 3.2f, 3.2f, 0.7f);
        Mark(Marks.Cracks, 38.2, 1.9, 10, 3.6f, 3.6f, 0.6f);
        Mark(Marks.Scorch, 33.0, -2.2, 0, 4.0f, 3.6f, 0.55f);
        Mark(Marks.Oil, 6.0, 15.0, 10, 2.2f, 2.8f, 0.45f);
        Mark(Marks.Oil, 27.0, -10.5, 60, 2.4f, 2.0f, 0.5f);

        Mark(Marks.Oil, 11.4, 11.6, 120, 1.6f, 1.6f, 0.6f);
        Mark(Marks.Oil, -11.6, 14.6, 200, 1.4f, 1.2f, 0.6f);
        Mark(Marks.Oil, 33.6, -12.6, 15, 1.8f, 1.6f, 0.6f);
        Mark(Marks.Oil, -22.6, -11.8, 70, 1.8f, 1.4f, 0.65f);
        Mark(Marks.Oil, 19.0, -22.0, 40, 1.5f, 1.5f, 0.6f);
        Mark(Marks.Scorch, 40.6, -9.0, 80, 3.2f, 2.8f, 0.4f);
        Mark(Marks.Cracks, 10.8, -1.6, 75, 2.6f, 2.6f, 0.6f);
        Mark(Marks.Cracks, 4.0, 23.0, 20, 2.8f, 2.8f, 0.6f);

        // Cables run out over the ground and never tidied away, thin enough to step on.
        void Cable(Finish f, params (double X, double Z)[] way)
        {
            var points = new List<Vector3>();
            for (var i = 0; i + 1 < way.Length; i++)
            {
                double dx = way[i + 1].X - way[i].X, dz = way[i + 1].Z - way[i].Z, l = Math.Sqrt(dx * dx + dz * dz);
                var steps = Math.Max(2, (int)(l / 0.8));
                for (var k = i == 0 ? 0 : 1; k <= steps; k++)
                {
                    double t = (double)k / steps, lazy = 0.16 * Math.Sin(t * Math.PI * 2 + i * 1.7) * Math.Min(1, l / 4);
                    points.Add(On(new Point(way[i].X + dx * t - dz / l * lazy, way[i].Z + dz * t + dx / l * lazy), 0.022f));
                }
            }
            _k.Pipe(points, 0.022f, f, 0.05f, 5);
        }
        Cable(Paints.Rubber, (-19.0, -9.9), (-16.8, -9.0), (-15.3, -11.9));
        Cable(Paints.Orange.Darker(0.8f), (-19.2, -10.2), (-16.4, -7.2), (-12.6, -6.6), (-8.6, -9.0));
        Cable(Paints.Rubber, (3.9, 9.0), (6.4, 9.9), (9.4, 9.0));
        Cable(Paints.Orange.Darker(0.8f), (33.2, -13.4), (31.0, -13.6), (28.8, -15.5));
        Cable(Paints.Rubber, (36.4, 7.9), (34.2, 6.2), (31.6, 4.2));

        // Who stands where in the yard: a bay for each vehicle, one for freight, and a walk from the barracks to the command block.
        void Line(double x0, double z0, double x1, double z1)
        {
            double dx = x1 - x0, dz = z1 - z0;
            Mark(Marks.Line, (x0 + x1) / 2, (z0 + z1) / 2, (float)(Math.Atan2(dx, -dz) * 180 / Math.PI), 0.12f, (float)Math.Sqrt(dx * dx + dz * dz), 0.55f);
        }
        void Bay(double x, double z, double width, double depth, double turn)
        {
            // Three sides: it is open where one drives in.
            var c = Plan.Corners(new Point(x, z), width, depth, turn);
            for (var i = 0; i < 3; i++) Line(c[i].X, c[i].Z, c[i + 1].X, c[i + 1].Z);
        }
        Bay(-6.9, 21.3, 5.4, 3.0, 85);
        Bay(18.4, 13.4, 7.2, 3.8, 78);
        Bay(20.5, -2.9, 7.4, 3.8, 81);          // where freight is set down: two crates in it now
        Bay(20.6, 6.8, 7.4, 3.8, 78);
        foreach (var side in new[] { -0.9, 0.9 }) Line(-13.4, 1.0 + side, -3.6, -2.4 + side);

        foreach (var i in new[] { 0.52, 0.60, 0.68, 0.76 })
        {
            var line = OutpostGround.RoadLine;
            var k = (int)(line.Count * i);
            if (k + 1 >= line.Count) continue;
            var d = new Vector3((float)(line[k + 1].X - line[k].X), 0, (float)(line[k + 1].Z - line[k].Z)).Normalized();
            foreach (var s in new[] { -1f, 1f })
            {
                var q = new Point(line[k].X - d.Z * s * 3.5, line[k].Z + d.X * s * 3.5);
                _k.Block(On(q, -0.05f), new Vector3(0.14f, 0.85f, 0.14f), Paints.Bone, 0.03f);
                _k.Block(On(q, 0.62f), new Vector3(0.155f, 0.10f, 0.155f), Paints.WarmStrip with { Glow = 2.5f }, 0.01f, true);
            }
        }
    }
}
