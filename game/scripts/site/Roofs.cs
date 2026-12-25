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
        // The name, big enough to read from the far side of the yard, and the badge.
        _k.Decal(Marks.Kestrel, new Vector3(-5.2f, y, 4.1f), Vector3.Up, Vector3.Forward, 8.4f, 2.1f, new Color(1, 1, 1, 0.9f));
        _k.Decal(Marks.Badge, new Vector3(1.6f, y, 3.7f), Vector3.Up, Vector3.Forward, 2.7f, 2.7f, new Color(1f, 0.72f, 0.5f, 0.9f));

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
        // The mast cluster at the corner over the porch, a beacon on the tallest.
        foreach (var (x, z, h) in new[] { (3.1f, 5.2f, 3.6f), (3.45f, 4.6f, 2.3f), (2.6f, 5.35f, 1.7f) })
        {
            _k.Drum(new Vector3(x, y, z), 0.12f, 0.24f, Paints.DarkSteel, 10);
            _k.Bar(new Vector3(x, y, z), new Vector3(x, y + h, z), 0.032f, Paints.Steel, 6);
            for (var i = 0; i < 3; i++) _k.Bar(new Vector3(x - 0.28f + i * 0.06f, y + h * (0.55f + 0.14f * i), z), new Vector3(x + 0.28f - i * 0.06f, y + h * (0.55f + 0.14f * i), z), 0.014f, Paints.Steel, 5);
        }
        _k.Drum(new Vector3(3.1f, y + 3.6f, 5.2f), 0.07f, 0.16f, Paints.RedBlink, 10);
        // Lamps under the edge of the porch.
        for (var i = 0; i < 3; i++) _k.Box(new Vector3(5.2f + i * 2.0f, _y - 0.14f, 1.05f), new Vector3(0.9f, 0.05f, 0.12f), Paints.CyanLight with { Glow = 2.2f }, 0);
        _k.Decal(Marks.Oil, new Vector3(-9f, y + 0.002f, 1.6f), Vector3.Up, Vector3.Right, 2.2f, 2.0f, new Color(1, 1, 1, 0.5f));
    }

    /// <summary>The barracks have a ribbed, half-round roof, so nobody takes one building for another.</summary>
    private void Vault((float U0, float V0, float U1, float V1) c)
    {
        float w = c.V1 - c.V0 + 0.5f, l = c.U1 - c.U0 + 0.3f, y = _y - 0.06f;
        Vector2[] Arc(float grow, float lift)
        {
            var points = new List<Vector2> { new(w / 2 + grow, y - 0.05f + lift) };
            for (var i = 0; i <= 8; i++)
            {
                var a = Mathf.Pi * i / 8;
                points.Add(new Vector2(Mathf.Cos(a) * (w / 2 + grow) * 0.985f, y + 0.18f + lift + Mathf.Sin(a) * (0.95f + grow)));
            }
            points.Add(new Vector2(-w / 2 - grow, y - 0.05f + lift));
            return points.ToArray();
        }
        _k.Push(new Transform3D(new Basis(Vector3.Forward, Vector3.Up, Vector3.Right), Vector3.Zero));
        _k.Prism(Arc(0, 0), l, Paints.Sage, 0.05f);
        for (var i = 0; i < 7; i++)
        {
            _k.Push(new Transform3D(Basis.Identity, new Vector3(0, 0, -l / 2 + 0.12f + (l - 0.24f) * i / 6)));
            _k.Prism(Arc(0.07f, 0.0f), i is 0 or 6 ? 0.26f : 0.16f, i is 0 or 6 ? Paints.Bone : Paints.Slate, 0.03f);
            _k.Pop();
        }
        _k.Pop();

        var top = y + 0.18f + 0.95f;
        // A ridge box with louvres, two turning vents and the lettering on the slope that faces the yard.
        _k.Block(new Vector3(0, top - 0.10f, 0), new Vector3(8.2f, 0.30f, 0.9f), Paints.Slate, 0.05f);
        for (var i = 0; i < 4; i++) _k.Block(new Vector3(-3 + i * 2f, top + 0.19f, 0), new Vector3(1.3f, 0.06f, 0.6f), Paints.Grille, 0);
        foreach (var x in new[] { -5.2f, 5.2f })
        {
            _k.Drum(new Vector3(x, top - 0.12f, 0), 0.30f, 0.34f, Paints.DarkSteel, 14);
            _k.Lathe(new Vector2[] { new(0.38f, 0.24f), new(0.42f, 0.30f), new(0.34f, 0.46f), new(0, 0.52f) }, Paints.Steel, 14, new Vector3(x, top - 0.12f, 0));
        }
        foreach (var side in new[] { -1f, 1f })
        {
            var a = Mathf.Pi * 0.31f;
            var n = new Vector3(0, Mathf.Sin(a) * 1.9f, side * Mathf.Cos(a)).Normalized();
            // A flat plate for the letters, since the roof is round.
            var at = new Vector3(0, y + 0.18f + Mathf.Sin(a) * 0.95f + 0.05f, side * Mathf.Cos(a) * w / 2);
            var up = new Vector3(0, n.Z * side, -n.Y * side).Normalized();
            _k.Decal(Marks.Barracks, at, n, up, 6.0f, 1.5f, new Color(1, 1, 1, 0.92f), 0, 0.05f);
        }
    }

    private void Shed()
    {
        var y = _y + 0.06f;
        Plant(new Vector3(1.6f, y, -0.8f), 2.2f, 1.7f, 0.8f, Paints.Sand, 2);
        // Three exhausts with rain caps, hot at the lip.
        for (var i = 0; i < 3; i++)
        {
            var at = new Vector3(-2.4f + i * 0.75f, y, -1.2f);
            _k.Drum(at, 0.24f, 0.22f, Paints.DarkSteel, 12);
            _k.Drum(at, 0.16f, 1.25f, Paints.Rust, 12);
            _k.Drum(at + Vector3.Up * 1.18f, 0.20f, 0.12f, Paints.Black, 12);
        }
        _k.Decal(Marks.K07, new Vector3(-0.9f, y, 1.15f), Vector3.Up, Vector3.Forward, 2.8f, 1.4f, new Color(1, 1, 1, 0.9f));
        _k.Pipe(new[] { new Vector3(-2.4f, y + 0.12f, -0.8f), new Vector3(-2.4f, y + 0.12f, 0.5f), new Vector3(-3.0f, y + 0.12f, 0.5f), new Vector3(-3.0f, y + 0.12f, 2.0f) }, 0.08f, Paints.Steel);
        // The mast: a lattice with drums on it, the tallest thing on the site.
        const float h = 7.5f;
        var foot = new Vector3(2.6f, y, 1.5f);
        for (var i = 0; i < 4; i++)
        {
            float x = i is 0 or 3 ? -1 : 1, z = i < 2 ? -1 : 1;
            _k.Bar(foot + new Vector3(x * 0.42f, 0, z * 0.42f), foot + new Vector3(x * 0.16f, h, z * 0.16f), 0.035f, Paints.Steel, 6);
        }
        for (var s = 0; s < 8; s++)
        {
            float r0 = Mathf.Lerp(0.42f, 0.16f, s / 8f), r1 = Mathf.Lerp(0.42f, 0.16f, (s + 1) / 8f), y0 = h * s / 8, y1 = h * (s + 1) / 8;
            for (var i = 0; i < 4; i++)
            {
                (float X, float Z)[] c = { (-1, -1), (1, -1), (1, 1), (-1, 1) };
                var (ax, az) = c[i];
                var (bx, bz) = c[(i + 1) % 4];
                _k.Bar(foot + new Vector3(ax * r0, y0, az * r0), foot + new Vector3(bx * r1, y1, bz * r1), 0.016f, Paints.Steel, 4, false);
            }
        }
        foreach (var (up, a, r) in new[] { (4.6f, 0.4f, 0.34f), (5.7f, 2.9f, 0.28f), (6.4f, 4.6f, 0.24f) })
        {
            var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            _k.Bar(foot + Vector3.Up * up + d * 0.2f, foot + Vector3.Up * up + d * 0.62f, r, Paints.Bone, 14);
        }
        _k.Drum(foot + Vector3.Up * h, 0.09f, 0.2f, Paints.RedBlink, 10);
    }

    private void Gatehouse()
    {
        var y = _y + 0.06f;
        _k.Decal(Marks.Gate, new Vector3(0.2f, y, 0.75f), Vector3.Up, Vector3.Forward, 2.6f, 1.3f, new Color(1, 1, 1, 0.92f));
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
