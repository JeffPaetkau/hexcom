using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.SiteParts;

/// <summary>The tops of the buildings, which from a tactical camera are most of what is seen of them: plates, parapets, plant and lettering.</summary>
internal sealed class Roofs
{
    private readonly Kit _k;
    private readonly Building _b;
    private readonly float _y;
    private readonly Random _rng;

    public Roofs(Kit kit, Building building, Site site)
    {
        (_k, _b) = (kit, building);
        _y = (float)building.RoofHeight;
        _rng = new Random(building.Id.Length * 131 + building.Id[0]);
    }

    /// <summary>A building's own axes, and its floor cut into rectangles in them.</summary>
    public static (Point Origin, float Turn, List<(float U0, float V0, float U1, float V1)> Cells) Cells(Building b)
    {
        var o = b.Outline;
        var turn = Math.Atan2(o[1].Z - o[0].Z, o[1].X - o[0].X) * 180 / Math.PI;
        var local = o.Select(p => Plan.ToLocal(o[0], turn, p)).ToList();
        double cu = (local.Min(p => p.Along) + local.Max(p => p.Along)) / 2, cv = (local.Min(p => p.Across) + local.Max(p => p.Across)) / 2;
        var origin = Plan.ToWorld(o[0], turn, cu, cv);
        var outline = local.Select(p => new Point(p.Along - cu, p.Across - cv)).ToList();
        var us = outline.Select(p => Math.Round(p.X, 3)).Distinct().OrderBy(v => v).ToList();
        var vs = outline.Select(p => Math.Round(p.Z, 3)).Distinct().OrderBy(v => v).ToList();
        var cells = new List<(float, float, float, float)>();
        for (var j = 0; j + 1 < vs.Count; j++)
        for (var i = 0; i + 1 < us.Count; i++)
            if (Plan.Inside(outline, new Point((us[i] + us[i + 1]) / 2, (vs[j] + vs[j + 1]) / 2)))
                cells.Add(((float)us[i], (float)vs[j], (float)us[i + 1], (float)vs[j + 1]));
        return (origin, (float)turn, cells);
    }

    public void Build()
    {
        var (origin, turn, cells) = Cells(_b);
        _k.Push(new Vector3((float)origin.X, 0, (float)origin.Z), turn);
        switch (_b.Id)
        {
            case "main": Flat(cells, Paints.Slate, Paints.Bone, 2.4f); Command(); break;
            case "barracks": Vault(cells[0]); break;
            case "shed": Flat(cells, Paints.Slate.Darker(0.9f), Paints.Sand, 1.6f); Shed(); break;
            default: Flat(cells, Paints.Slate, Paints.Orange, 1.5f, 0.35f); Gatehouse(); break;
        }
        _k.Pop();
    }

    /// <summary>Plates inside a chamfered parapet that hangs a little over the walls.</summary>
    private void Flat(List<(float U0, float V0, float U1, float V1)> cells, Finish plate, Finish edge, float pitch, float over = 0.16f)
    {
        foreach (var (u0, v0, u1, v1) in cells)
        {
            _k.Box(new Vector3((u0 + u1) / 2, _y - 0.03f, (v0 + v1) / 2), new Vector3(u1 - u0, 0.10f, v1 - v0), Paints.Black, 0);
            int nu = Mathf.Max(1, Mathf.RoundToInt((u1 - u0) / pitch)), nv = Mathf.Max(1, Mathf.RoundToInt((v1 - v0) / pitch));
            for (var i = 0; i < nu; i++)
            for (var j = 0; j < nv; j++)
            {
                float a = Mathf.Lerp(u0, u1, (float)i / nu), b = Mathf.Lerp(u0, u1, (i + 1f) / nu), c = Mathf.Lerp(v0, v1, (float)j / nv), d = Mathf.Lerp(v0, v1, (j + 1f) / nv);
                var f = plate.Darker(0.88f + 0.24f * (float)_rng.NextDouble());
                _k.Block(new Vector3((a + b) / 2, _y, (c + d) / 2), new Vector3(b - a - 0.05f, 0.06f, d - c - 0.05f), f, 0.02f);
            }
        }

        var o = _b.Outline;
        var (origin, turn, _) = Cells(_b);
        var local = o.Select(p => Plan.ToLocal(origin, turn, p)).Select(p => new Vector3((float)p.Along, 0, (float)p.Across)).ToList();
        for (var i = 0; i < local.Count; i++)
        {
            Vector3 p = local[(i + local.Count - 1) % local.Count], a = local[i], b = local[(i + 1) % local.Count], q = local[(i + 2) % local.Count];
            Vector3 d = (b - a).Normalized(), n = new(d.Z, 0, -d.X);
            // Run past an outward corner, stop short of an inward one.
            float at = (a - p).Cross(d).Y > 0 ? -1 : 1, bt = d.Cross(q - b).Y > 0 ? -1 : 1;
            float s = -(over + 0.02f) * at, e = a.DistanceTo(b) + (over + 0.02f) * bt;
            _k.Push(new Transform3D(new Basis(d.Cross(Vector3.Up), Vector3.Up, -d), a + d * (s + e) / 2));
            // Its section: a coping leaning out over the wall.
            var side = n.Dot(d.Cross(Vector3.Up));
            Vector2 P(float x, float y) => new(x * side, y);
            _k.Prism(new[] { P(over - 0.05f, _y - 0.10f), P(over + 0.03f, _y + 0.02f), P(over + 0.03f, _y + 0.17f), P(over - 0.07f, _y + 0.28f), P(-0.16f, _y + 0.28f), P(-0.20f, _y + 0.22f), P(-0.20f, _y + 0.02f) }, e - s, edge, 0.02f);
            _k.Pop();
        }
    }

    private void Command()
    {
        var y = _y + 0.06f;
        // One line of lettering and the badge: enough to know it by, small enough to be paint.
        _k.Decal(Marks.Command, new Vector3(-6.0f, y, 4.3f), Vector3.Up, Vector3.Forward, 6.6f, 1.65f, new Color(1, 1, 1, 0.9f));
        _k.Decal(Marks.Badge, new Vector3(2.2f, y, 4.2f), Vector3.Up, Vector3.Forward, 1.9f, 1.9f, new Color(1f, 0.72f, 0.5f, 0.9f));

        // A lit skylight over the core room, the thing worth finding.
        _k.Block(new Vector3(0, y, -3.5f), new Vector3(3.6f, 0.26f, 2.2f), Paints.DarkSteel, 0.06f);
        for (var i = 0; i < 3; i++) _k.Block(new Vector3(-1.12f + i * 1.12f, y + 0.2f, -3.5f), new Vector3(0.98f, 0.10f, 1.8f), Paints.CyanLight with { Glow = 0.85f }, 0.02f);
        // A raised spine over the corridor with vents along it.
        _k.Taper(new Vector3(-3.6f, y, -0.1f), new Vector2(13.0f, 1.7f), new Vector2(12.6f, 1.1f), 0.42f, Paints.Bone, 0.05f);
        for (var i = 0; i < 6; i++) _k.Block(new Vector3(-9.0f + i * 2.1f, y + 0.42f, -0.1f), new Vector3(1.1f, 0.10f, 0.7f), i == 2 ? Paints.Orange : Paints.Grille, 0.02f);
        _k.Decal(Marks.Stripe(1.7f, 0.42f), new Vector3(2.92f, y + 0.21f, -0.1f), new Vector3(1, 0.42f, 0), Vector3.Up, 1.5f, 0.34f);

        Plant(new Vector3(-8.2f, y, -3.8f), 2.6f, 2.0f, 0.95f, Paints.Sage, 2);
        Plant(new Vector3(8.1f, y, -3.7f), 2.2f, 1.9f, 0.85f, Paints.Bone, 1);
        Duct(new[] { new Vector3(-6.8f, y + 0.3f, -3.6f), new Vector3(-4.6f, y + 0.3f, -3.6f), new Vector3(-4.6f, y + 0.3f, -1.0f) }, 0.44f);
        _k.Pipe(new[] { new Vector3(7.0f, y + 0.14f, -3.2f), new Vector3(5.2f, y + 0.14f, -3.2f), new Vector3(5.2f, y + 0.14f, -0.2f), new Vector3(3.0f, y + 0.14f, -0.2f) }, 0.07f, Paints.Steel);
        _k.Pipe(new[] { new Vector3(7.0f, y + 0.14f, -2.95f), new Vector3(5.45f, y + 0.14f, -2.95f), new Vector3(5.45f, y + 0.14f, 0.1f), new Vector3(3.0f, y + 0.14f, 0.1f) }, 0.07f, Paints.Orange);
        Hatch(new Vector3(9.0f, y, -0.6f));
        // A blade of an aerial at the corner over the porch, a beacon on its tip.
        _k.Push(new Vector3(3.1f, y, 5.2f), -20);
        _k.Block(Vector3.Zero, new Vector3(0.9f, 0.22f, 0.42f), Paints.DarkSteel, 0.06f);
        _k.Prism(new Vector2[] { new(-0.36f, 0.2f), new(0.34f, 0.2f), new(0.06f, 1.5f), new(-0.10f, 3.4f), new(-0.20f, 3.4f), new(-0.22f, 1.5f) }, 0.12f, Paints.Bone, 0.03f);
        _k.Box(new Vector3(-0.17f, 2.1f, 0), new Vector3(0.05f, 2.0f, 0.135f), Paints.CyanStrip with { Glow = 1.8f }, 0);
        _k.Drum(new Vector3(-0.15f, 3.38f, 0), 0.07f, 0.16f, Paints.RedBlink, 10);
        _k.Pop();
        // Lamps under the edge of the porch.
        for (var i = 0; i < 3; i++) _k.Box(new Vector3(5.2f + i * 2.0f, _y - 0.14f, 1.05f), new Vector3(0.9f, 0.05f, 0.12f), Paints.CyanLight with { Glow = 2.2f }, 0);
        _k.Decal(Marks.Oil, new Vector3(-9f, y + 0.002f, 1.6f), Vector3.Up, Vector3.Right, 2.2f, 2.0f, new Color(1, 1, 1, 0.5f));
    }

    /// <summary>
    /// The barracks are a pressure hull: five swelling segments bolted end to end, light leaking from the seams, domed windows along the crown.
    /// Nobody takes one building for another, and nobody takes it for a shed.
    /// </summary>
    private void Vault((float U0, float V0, float U1, float V1) c)
    {
        float w = c.V1 - c.V0 + 0.5f, l = c.U1 - c.U0 + 0.3f, y = _y - 0.06f;
        const float rise = 1.05f;
        Vector2[] Arc(float grow)
        {
            // Six flats, not a curve: shell plate is rolled in facets, and facets catch the low sun.
            var points = new List<Vector2> { new(w / 2 + grow, y - 0.05f) };
            for (var i = 0; i <= 6; i++)
            {
                var a = Mathf.Pi * (0.06f + 0.88f * i / 6);
                points.Add(new Vector2(Mathf.Cos(a) * (w / 2 + grow) * 1.0f, y + 0.20f + Mathf.Sin(a) * (rise + grow)));
            }
            points.Add(new Vector2(-w / 2 - grow, y - 0.05f));
            return points.ToArray();
        }
        _k.Push(new Transform3D(new Basis(Vector3.Forward, Vector3.Up, Vector3.Right), Vector3.Zero));
        _k.Prism(Arc(-0.10f), l, Paints.Slate.Darker(0.62f), 0.02f);
        const int segments = 5;
        // The middle one is longer, to carry the name.
        float Share(int i) => l * (i == segments / 2 ? 1.6f : 1f) / (segments + 0.6f);
        float Start(int i) => -l / 2 + Enumerable.Range(0, i).Sum(Share);
        for (var i = 0; i < segments; i++)
        {
            var each = Share(i);
            var end = i is 0 or segments - 1;
            _k.Push(new Transform3D(Basis.Identity, new Vector3(0, 0, Start(i) + each / 2)));
            _k.Prism(Arc(-0.02f), each - 0.26f, end ? Paints.Slate : Paints.Sage.Darker(0.80f), 0.05f);
            _k.Prism(Arc(0.12f), each - 0.62f, end ? Paints.Bone.Darker(0.95f) : Paints.Sage.Darker(1.10f), 0.13f);
            _k.Pop();
            if (i == 0) continue;
            _k.Push(new Transform3D(Basis.Identity, new Vector3(0, 0, Start(i))));
            _k.Prism(Arc(-0.055f), 0.07f, Paints.WarmStrip with { Glow = 1.9f }, 0);
            _k.Pop();
        }
        _k.Pop();

        var top = y + 0.20f + rise + 0.12f;
        for (var i = 0; i < segments; i++)
        {
            var x = -(Start(i) + Share(i) / 2);
            if (i is 1 or 3)
            {
                // Air plant, saddled over the crown.
                _k.Block(new Vector3(x, top - 0.16f, 0), new Vector3(1.5f, 0.42f, 2.1f), Paints.Slate, 0.10f);
                foreach (var z in new[] { -0.52f, 0.52f }) _k.Lathe(new Vector2[] { new(0.40f, 0), new(0.40f, 0.06f), new(0.30f, 0.06f), new(0.27f, 0.01f), new(0, 0.01f) }, Paints.DarkSteel, 14, new Vector3(x, top + 0.26f, z));
                continue;
            }
            _k.Lathe(new Vector2[] { new(0.62f, -0.10f), new(0.62f, 0.06f), new(0.50f, 0.11f), new(0.46f, 0.07f) }, Paints.DarkSteel, 16, new Vector3(x, top, 0));
            _k.Lathe(new Vector2[] { new(0.47f, 0.06f), new(0.32f, 0.16f), new(0, 0.20f) }, Paints.WarmLight with { Glow = 0.9f }, 16, new Vector3(x, top, 0));
        }
        // The number and name once, on the slope towards the gate, across the middle segment.
        var facet = Arc(0.12f);
        var (p, q) = (facet[2], facet[3]);
        var n = new Vector3(0, Mathf.Abs(p.X - q.X), (q.Y - p.Y) * Mathf.Sign(p.X)).Normalized();
        var middle = (p + q) / 2;
        foreach (var side in new[] { 1f })
        {
            var at = new Vector3(0, middle.Y, Mathf.Abs(middle.X) * side);
            var outward = new Vector3(0, n.Y, Mathf.Abs(n.Z) * side);
            _k.Decal(Marks.Barracks, at, outward, new Vector3(0, outward.Z * side, -outward.Y * side), 2.9f, 1.45f, new Color(1, 1, 1, 0.92f), 0, 0.012f);
        }
    }

    private void Shed()
    {
        var y = _y + 0.06f;
        Plant(new Vector3(1.6f, y, -0.8f), 2.2f, 1.7f, 0.8f, Paints.Sand, 2);
        // Three stores of charge for the relay next door, each with its rings of light.
        for (var i = 0; i < 3; i++)
        {
            var at = new Vector3(-2.45f + i * 0.85f, y, -1.25f);
            _k.Drum(at, 0.36f, 0.16f, Paints.DarkSteel, 12);
            for (var t = 0; t < 3; t++)
            {
                _k.Lathe(new Vector2[] { new(0.24f, 0), new(0.31f, 0.04f), new(0.31f, 0.20f), new(0.24f, 0.24f) }, t == 2 ? Paints.Amber : Paints.Bone, 12, at + Vector3.Up * (0.16f + 0.30f * t));
                if (t < 2) _k.Lathe(new Vector2[] { new(0.245f, 0), new(0.245f, 0.06f) }, Paints.CyanStrip with { Glow = 2.4f }, 12, at + Vector3.Up * (0.40f + 0.30f * t));
            }
            _k.Lathe(new Vector2[] { new(0.24f, 0), new(0.10f, 0.10f), new(0, 0.10f) }, Paints.DarkSteel, 12, at + Vector3.Up * 1.0f);
        }
        _k.Decal(Marks.Generator, new Vector3(-0.65f, y, 1.05f), Vector3.Up, Vector3.Forward, 4.8f, 1.2f, new Color(1, 1, 1, 0.9f));
        _k.Pipe(new[] { new Vector3(-2.4f, y + 0.12f, -0.8f), new Vector3(-2.4f, y + 0.12f, 0.5f), new Vector3(-3.0f, y + 0.12f, 0.5f), new Vector3(-3.0f, y + 0.12f, 2.0f) }, 0.08f, Paints.Steel);
        // Where the conductors cross to the relay.
        _k.Block(new Vector3(2.55f, y, 1.0f), new Vector3(0.9f, 0.55f, 1.3f), Paints.Slate, 0.12f);
        _k.Box(new Vector3(2.55f, y + 0.56f, 1.0f), new Vector3(0.12f, 0.03f, 0.9f), Paints.CyanStrip, 0);
    }

    private void Gatehouse()
    {
        var y = _y + 0.06f;
        _k.Decal(Marks.Gate, new Vector3(0, y, 0.75f), Vector3.Up, Vector3.Forward, 3.7f, 0.925f, new Color(1, 1, 1, 0.92f));
        Plant(new Vector3(-0.9f, y, -0.9f), 1.3f, 0.9f, 0.5f, Paints.Bone, 1);
        _k.Drum(new Vector3(1.5f, y, -1.0f), 0.13f, 0.16f, Paints.Black, 12);
        _k.Drum(new Vector3(1.5f, y + 0.16f, -1.0f), 0.10f, 0.20f, Paints.RedBlink, 12);
    }

    /// <summary>A cooling unit: a chamfered housing on feet, louvred sides, fans in the top.</summary>
    private void Plant(Vector3 at, float w, float d, float h, Finish f, int fans) => Parts.Cooler(_k, at, w, d, h, f, fans);

    private void Duct(Vector3[] path, float wide)
    {
        for (var i = 0; i + 1 < path.Length; i++)
        {
            Vector3 a = path[i], b = path[i + 1], d = (b - a).Normalized();
            var size = new Vector3(Mathf.Abs(d.X) * a.DistanceTo(b) + wide, wide * 0.8f, Mathf.Abs(d.Z) * a.DistanceTo(b) + wide);
            _k.Box((a + b) / 2, size - new Vector3(0, i * 0.004f, 0), Paints.Steel with { Rough = 0.5f }, 0.03f);
            var n = Mathf.Max(1, (int)(a.DistanceTo(b) / 0.9f));
            for (var k = 1; k <= n; k++) _k.Box(a.Lerp(b, (float)k / (n + 1)), new Vector3(d.X != 0 ? 0.06f : wide + 0.06f, wide * 0.86f, d.Z != 0 ? 0.06f : wide + 0.06f), Paints.DarkSteel, 0.012f);
        }
    }

    private void Hatch(Vector3 at)
    {
        _k.Block(at, new Vector3(1.1f, 0.16f, 1.1f), Paints.DarkSteel, 0.03f);
        _k.Block(at + Vector3.Up * 0.16f, new Vector3(0.95f, 0.07f, 0.95f), Paints.Amber, 0.03f);
        _k.Decal(Marks.NoStep, at + Vector3.Up * 0.232f, Vector3.Up, Vector3.Forward, 0.7f, 0.35f);
    }
}
