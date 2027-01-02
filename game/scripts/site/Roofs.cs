using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.SiteParts;

/// <summary>The tops of the buildings, which from a tactical camera are most of what is seen of them: felt and old sheet, a low upstand, and whatever plant would not fit indoors.</summary>
internal sealed class Roofs
{
    private readonly Kit _k;
    private readonly Building _b;
    private readonly float _y;
    private readonly Random _rng;

    private readonly Site _site;

    public Roofs(Kit kit, Building building, Site site)
    {
        (_k, _b, _site) = (kit, building, site);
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

    /// <summary>
    /// What a roof is from below. It shuts the crack over the tops of the walls, and it goes when the roof goes: panels in a grid, a joint a finger wide between
    /// them, and where the plan has a lamp a long flat one let into it.
    /// </summary>
    private void Ceiling(Kit k, List<(float U0, float V0, float U1, float V1)> cells, Point origin, float turn)
    {
        var walls = _site.Walls.Where(w => w.Building == _b.Id).ToList();
        float top = (float)walls.Max(w => w.Top), half = (float)walls.Max(w => w.Thickness) / 2, low = Mathf.Min(top - 0.004f, _y - (_b.Id == "barracks" ? 0.15f : 0.10f)), deep = _y - 0.02f - low;
        var panel = new Finish(Stuff.Dark, new Color(0.520f, 0.515f, 0.495f), 0.85f);
        foreach (var (u0, v0, u1, v1) in cells)
        {
            var size = new Vector3(u1 - u0 + 2 * half - 0.02f, deep, v1 - v0 + 2 * half - 0.02f);
            var middle = new Vector3((u0 + u1) / 2, low + deep / 2, (v0 + v1) / 2);
            k.Box(middle, size, panel.Darker(0.40f), 0);
            // And the same from outside, under the edge of the roof.
            _k.Box(middle + Vector3.Up * 0.003f, size + new Vector3(0.03f, 0, 0.03f), Paints.Concrete.Darker(0.80f), 0);
            int across = Mathf.Max(1, Mathf.RoundToInt((u1 - u0) / 1.5f)), down = Mathf.Max(1, Mathf.RoundToInt((v1 - v0) / 1.0f));
            for (var i = 0; i < across; i++)
            for (var j = 0; j < down; j++)
                k.Box(new Vector3(Mathf.Lerp(u0, u1, (i + 0.5f) / across), low - 0.004f, Mathf.Lerp(v0, v1, (j + 0.5f) / down)), new Vector3((u1 - u0) / across - 0.014f, 0.010f, (v1 - v0) / down - 0.014f), panel.Darker(0.96f + 0.06f * (float)_rng.NextDouble()), 0);
        }
        foreach (var lamp in _site.Lamps.Where(l => l.Id.StartsWith("in-") && Plan.Inside(_b.Outline, l.At)))
        {
            var (u, v) = Plan.ToLocal(origin, turn, lamp.At);
            var at = new Vector3((float)u, low - 0.030f, (float)v);
            k.Box(at, new Vector3(1.50f, 0.05f, 0.34f), panel.Darker(0.72f), 0.012f);
            k.Box(at - Vector3.Up * 0.022f, new Vector3(1.40f, 0.012f, 0.24f), Paints.LampFinish(lamp.Colour) with { Glow = 1.6f }, 0);
        }
    }

    /// <param name="rooms">What is seen of it from inside.</param>
    public void Build(Kit rooms)
    {
        var (origin, turn, cells) = Cells(_b);
        rooms.Push(new Vector3((float)origin.X, 0, (float)origin.Z), turn);
        _k.Push(new Vector3((float)origin.X, 0, (float)origin.Z), turn);
        Ceiling(rooms, cells, origin, turn);
        rooms.Pop();
        switch (_b.Id)
        {
            case "main": Felt(cells, new Color(0.330f, 0.325f, 0.315f), 0.10f, 0.26f); Command(); break;
            case "barracks": Vault(cells[0]); break;
            case "shed": Felt(cells, new Color(0.365f, 0.355f, 0.340f), 0.14f, 0.12f); Shed(); break;
            default: Felt(cells, new Color(0.430f, 0.430f, 0.420f), 0.28f, 0.06f); Gatehouse(); break;
        }
        _k.Pop();
    }

    /// <summary>
    /// Torched-on felt in metre strips, lapped and patched, inside a low upstand with a folded metal cap. Water lies in the hollows of it and leaves its edge
    /// behind when it dries; the joints are the only straight lines, and they wander.
    /// </summary>
    private void Felt(List<(float U0, float V0, float U1, float V1)> cells, Color tint, float over, float upstand)
    {
        foreach (var (u0, v0, u1, v1) in cells)
        {
            // Where there is more than one field, one has been laid anew, in the pale stuff they use now: seen from above, one brown sheet of twenty metres is a lid.
            var felt = new Finish(Stuff.Asphalt, cells.Count > 1 && cells.IndexOf((u0, v0, u1, v1)) == cells.Count - 1 ? tint.Lerp(new Color(0.62f, 0.615f, 0.59f), 0.62f) : tint, 0.92f);
            _k.Box(new Vector3((u0 + u1) / 2, _y - 0.03f, (v0 + v1) / 2), new Vector3(u1 - u0, 0.10f, v1 - v0), felt.Darker(0.9f), 0);
            var strips = Mathf.Max(1, Mathf.RoundToInt((v1 - v0) / 1.0f));
            for (var j = 0; j < strips; j++)
            {
                float a = Mathf.Lerp(v0, v1, (float)j / strips), b = Mathf.Lerp(v0, v1, (j + 1f) / strips), cut = Mathf.Lerp(u0, u1, 0.2f + 0.6f * (float)_rng.NextDouble());
                foreach (var (s, e) in new[] { (u0, cut), (cut, u1) })
                {
                    float w0 = 0.03f * ((float)_rng.NextDouble() - 0.5f), w1 = 0.03f * ((float)_rng.NextDouble() - 0.5f), y = _y + 0.024f + 0.006f * (j % 2), y2 = y + 0.006f;
                    var f = felt.Darker(0.92f + 0.16f * (float)_rng.NextDouble());
                    // Each strip lies tilted by its own thickness, so that the lap draws a line of shadow and no more.
                    _k.Quad(new Vector3(s, y, a + w0), new Vector3(e, y, a + w1), new Vector3(e, y2 + 0.012f, b + w1 + 0.05f), new Vector3(s, y2 + 0.012f, b + w0 + 0.05f), Vector3.Up, f);
                    _k.Quad(new Vector3(s, y2 + 0.013f, b + w0 + 0.02f), new Vector3(e, y2 + 0.013f, b + w1 + 0.02f), new Vector3(e, y2 + 0.013f, b + w1 + 0.055f), new Vector3(s, y2 + 0.013f, b + w0 + 0.055f), Vector3.Up, f.Darker(0.55f));
                }
            }
            // Patches, dried ponds, moss-dark corners.
            var area = (u1 - u0) * (v1 - v0);
            for (var i = 0; i < area / 24; i++)
            {
                float w = 0.6f + 1.1f * (float)_rng.NextDouble(), d = 0.5f + 0.7f * (float)_rng.NextDouble();
                if (u1 - u0 < w + 0.8f || v1 - v0 < d + 0.8f) continue;
                _k.Push(new Vector3(Mathf.Lerp(u0 + 0.8f, u1 - 0.8f, (float)_rng.NextDouble()), _y + 0.05f + 0.001f * i, Mathf.Lerp(v0 + 0.7f, v1 - 0.7f, (float)_rng.NextDouble())), 8 * ((float)_rng.NextDouble() - 0.5f));
                _k.Block(Vector3.Zero, new Vector3(w, 0.008f, d), felt.Darker(0.70f + 0.2f * (float)_rng.NextDouble()), 0.003f);
                _k.Pop();
            }
            for (var i = 0; i < area / 9; i++)
            {
                float size = 1.4f + 2.6f * (float)_rng.NextDouble();
                if (u1 - u0 < size || v1 - v0 < size) continue;
                var q = Mathf.Tau * (float)_rng.NextDouble();
                _k.Decal(i % 3 == 0 ? Marks.Oil : Marks.Scorch, new Vector3(Mathf.Lerp(u0 + size / 2, u1 - size / 2, (float)_rng.NextDouble()), _y + 0.052f, Mathf.Lerp(v0 + size / 2, v1 - size / 2, (float)_rng.NextDouble())), Vector3.Up, new Vector3(Mathf.Cos(q), 0, Mathf.Sin(q)), size, size, new Color(1, 1, 1, 0.22f + 0.2f * (float)_rng.NextDouble()), 0, 0.012f + 0.002f * (i % 5));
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
            float s = -over * at, e = a.DistanceTo(b) + over * bt;
            _k.Push(new Transform3D(new Basis(d.Cross(Vector3.Up), Vector3.Up, -d), a + d * (s + e) / 2));
            var side = n.Dot(d.Cross(Vector3.Up));
            Vector2 P(float x, float y) => new(x * side, y);
            _k.Prism(new[] { P(over - 0.02f, _y - 0.12f), P(over - 0.02f, _y + upstand), P(-0.16f, _y + upstand), P(-0.18f, _y + 0.02f) }, e - s, Paints.Concrete.Darker(0.92f), 0.008f);
            // The cap comes in lengths, lapped at the joints.
            var lengths = Mathf.Max(1, Mathf.RoundToInt((e - s) / 2.4f));
            for (var c = 0; c < lengths; c++)
            {
                _k.Push(new Transform3D(Basis.Identity, new Vector3(0, 0.004f * (c % 2), -(e - s) / 2 + (e - s) * (c + 0.5f) / lengths)));
                _k.Prism(new[] { P(over + 0.012f, _y + upstand - 0.09f), P(over + 0.012f, _y + upstand + 0.016f), P(-0.19f, _y + upstand + 0.006f), P(-0.19f, _y + upstand - 0.04f) }, (e - s) / lengths + 0.02f, Paints.Galvanised.Darker(0.92f + 0.10f * (float)_rng.NextDouble()), 0.003f);
                _k.Pop();
            }
            _k.Pop();
        }
    }

    private void Command()
    {
        var y = _y + 0.05f;
        // Over the core room, the thing worth finding, the one great shape of the place: what is down there runs hot, and its heat goes up this.
        Parts.Stack(_k, new Vector3(0, y, -3.45f), 1.55f, 2.7f);
        // Ducting along the corridor, standing on blocks.
        Duct(new[] { new Vector3(-9.2f, y + 0.36f, -0.3f), new Vector3(1.6f, y + 0.36f, -0.3f) }, 0.52f);
        for (var i = 0; i < 6; i++) _k.Block(new Vector3(-8.8f + i * 2.0f, y, -0.3f), new Vector3(0.14f, 0.16f, 0.6f), Paints.Concrete, 0.006f);
        Duct(new[] { new Vector3(-6.9f, y + 0.36f, -3.6f), new Vector3(-4.6f, y + 0.36f, -3.6f), new Vector3(-4.6f, y + 0.36f, -0.5f) }, 0.42f);
        _k.Block(new Vector3(-9.45f, y, -0.3f), new Vector3(0.9f, 0.78f, 0.9f), Paints.Galvanised, 0.012f);
        _k.Box(new Vector3(-9.45f, y + 0.785f, -0.3f), new Vector3(0.74f, 0.02f, 0.74f), Paints.Grille.Darker(0.7f), 0);

        foreach (var x in new[] { -9.1f, -7.8f }) Parts.Chimney(_k, new Vector3(x, y, -4.0f), 0.96f, 2.55f);
        Plant(new Vector3(8.1f, y, -3.7f), 1.7f, 0.7f, 0.95f);
        foreach (var z in new[] { -3.25f, -3.12f, -2.99f }) _k.Pipe(new[] { new Vector3(7.2f, y + 0.12f, z), new Vector3(5.2f - z * 0.4f - 1.2f, y + 0.12f, z), new Vector3(5.2f - z * 0.4f - 1.2f, y + 0.12f, 0.2f + z * 0.2f), new Vector3(1.7f, y + 0.12f, 0.2f + z * 0.2f) }, 0.028f, z == -3.12f ? Paints.Iron : Paints.Rubber, 0.12f, 6);
        Hatch(new Vector3(9.0f, y, -0.8f));
        foreach (var (x, z) in new[] { (-6.4f, 3.4f), (-3.1f, 4.5f), (1.4f, 3.9f), (3.4f, -4.4f), (-10.0f, 2.8f) }) Vent(new Vector3(x, y, z));
        // A small dome at the corner over the porch, and two flat faces turned to the south.
        _k.Push(new Vector3(3.1f, y, 4.9f), -20);
        Parts.Dome(_k, Vector3.Zero, 0.52f, 0.16f);
        _k.Pop();
        Parts.Panel(_k, new Vector3(0.6f, y, 4.7f), 1.5f, 1.15f, 0);
        Parts.Panel(_k, new Vector3(-1.4f, y, 4.7f), 1.5f, 1.15f, 0);
        _k.Pipe(new[] { new Vector3(3.0f, y + 0.02f, 4.6f), new Vector3(2.4f, y + 0.02f, 2.2f), new Vector3(2.9f, y + 0.02f, 0.6f), new Vector3(1.8f, y + 0.02f, -0.1f) }, 0.018f, Paints.Rubber, 0.3f, 5);
        // What the place runs on by day: two rows of it, with one leaf dead and taken out.
        Leaves(new Vector3(-5.2f, y, 1.35f), 8, 1.08f, 1.15f, 5);
        Leaves(new Vector3(-7.3f, y, 2.75f), 4, 1.08f, 1.15f, -1);
        Leaves(new Vector3(6.9f, y, -1.75f), 3, 1.08f, 1.15f, -1);
        // Things carried up and not carried down again.
        _k.Scan("tyre", new Transform3D(new Basis(Vector3.Right, -1.571f), new Vector3(-7.8f, y + 0.09f, 4.7f)));
        _k.Push(new Vector3(-10.1f, y, 4.6f), 12);
        for (var i = 0; i < 4; i++) _k.Block(new Vector3(0.03f * (i % 2), 0.05f * i, 0), new Vector3(1.3f, 0.045f, 0.22f), new Finish(Stuff.Cast, new Color(0.42f, 0.405f, 0.375f), 0.95f), 0.004f);
        _k.Pop();
        // Lamps under the edge of the porch.
        for (var i = 0; i < 3; i++) _k.Box(new Vector3(5.2f + i * 2.0f, _y - 0.13f, 1.05f), new Vector3(0.6f, 0.05f, 0.10f), Paints.WarmLight with { Glow = 1.2f }, 0.006f);
    }

    /// <summary>
    /// The barracks have a curved roof of corrugated sheet, the ribs running over it from eave to eave: old zinc gone dull, a few lengths replaced, three of
    /// clear sheet let in for daylight. Nobody takes one building for another.
    /// </summary>
    private void Vault((float U0, float V0, float U1, float V1) c)
    {
        float w = c.V1 - c.V0 + 0.5f, l = c.U1 - c.U0 + 0.5f, y = _y - 0.06f;
        const float rise = 1.05f;
        const int round = 14;
        (Vector2 At, Vector2 Out) Arc(float t, float grow)
        {
            var a = Mathf.Pi * (0.02f + 0.96f * t);
            var n = new Vector2(Mathf.Cos(a) / (w / 2), Mathf.Sin(a) / rise).Normalized();
            return (new Vector2(Mathf.Cos(a) * w / 2, y + 0.12f + Mathf.Sin(a) * rise) + n * grow, n);
        }
        // The ends, boarded with the same sheet as the walls, set in under the roof.
        var gable = new List<Vector2> { new(w / 2 - 0.25f, y - 0.06f) };
        for (var i = 0; i <= round; i++) { var q = Arc((float)i / round, -0.06f).At; gable.Add(new Vector2(Mathf.Clamp(q.X, -w / 2 + 0.25f, w / 2 - 0.25f), q.Y)); }
        gable.Add(new Vector2(-w / 2 + 0.25f, y - 0.06f));
        _k.Push(new Transform3D(new Basis(Vector3.Forward, Vector3.Up, Vector3.Right), Vector3.Zero));
        _k.Prism(gable, l - 0.62f, new Finish(Stuff.Paint, new Color(0.425f, 0.435f, 0.390f), 0.7f), 0.004f);
        _k.Pop();
        foreach (var s in new[] { -1f, 1f })
        {
            _k.Box(new Vector3(s * (l / 2 - 0.30f), y + 0.62f, 0), new Vector3(0.04f, 0.55f, 0.9f), Paints.Galvanised, 0.006f);
            _k.Box(new Vector3(s * (l / 2 - 0.285f), y + 0.62f, 0), new Vector3(0.03f, 0.46f, 0.8f), Paints.Grille.Darker(0.75f), 0);
        }
        var zinc = new Finish(Stuff.Iron, new Color(0.470f, 0.468f, 0.455f), 0.72f, 0.15f);
        var sheets = Mathf.RoundToInt(l / 0.95f);
        const int ribs = 7, per = 4;
        for (var i = 0; i < sheets; i++)
        {
            float x0 = -l / 2 + l * i / sheets, wide = l / sheets + 0.02f, lift = 0.004f * (i % 2) + 0.006f * (float)_rng.NextDouble();
            var pick = _rng.NextDouble();
            var clear = i % 5 == 2;
            // Each length in three pieces from eave to eave.
            for (var part = 0; part < 3; part++)
            {
                var f = pick < 0.12 && part != 1 ? zinc with { Tint = new Color(0.60f, 0.60f, 0.59f) } : pick > 0.90 && part == 2 ? zinc with { Stuff = Stuff.Rust, Tint = new Color(0.43f, 0.38f, 0.35f), Metal = 0 } : zinc.Darker(0.90f + 0.16f * (float)_rng.NextDouble());
                // Film glued over the side that has the sun, as wide as the sheets are.
                if (part == 0 && i >= sheets * 0.28f && i < sheets * 0.80f && i != (int)(sheets * 0.55f)) f = Solar.Darker(0.9f + 0.25f * (float)_rng.NextDouble()) with { Rough = 0.16f };
                if (clear && part == 1) f = new Finish(Stuff.Dark, new Color(0.530f, 0.535f, 0.480f), 0.35f);
                float t0 = part / 3f - (part > 0 ? 0.006f : 0), t1 = (part + 1) / 3f + (part < 2 ? 0.006f : 0);
                const int m = 6;
                var p = new Vector3[ribs * per + 1, m + 1];
                for (var a = 0; a <= ribs * per; a++)
                for (var b = 0; b <= m; b++)
                {
                    var (at, _) = Arc(Mathf.Lerp(t0, t1, (float)b / m), 0.03f + lift + (part == 1 ? 0.008f : 0) + 0.016f * Mathf.Sin(Mathf.Tau * a / per));
                    p[a, b] = new Vector3(x0 + wide * a / (ribs * per), at.Y, at.X);
                }
                _k.Net(p, f, new Vector3(x0 + wide / 2, y - 3f, 0));
            }
        }
        // A rolled ridge vent or two, stains below them, a stove pipe, gutters.
        var top = y + 0.12f + rise;
        foreach (var x in new[] { -l * 0.27f, l * 0.10f, l * 0.36f })
        {
            _k.Lathe(new Vector2[] { new(0.20f, -0.10f), new(0.20f, 0.22f), new(0.34f, 0.22f), new(0.34f, 0.30f), new(0.14f, 0.42f), new(0, 0.44f) }, Paints.Galvanised, 16, new Vector3(x, top, 0.1f));
            foreach (var s in new[] { -1f, 1f }) { var (at, n) = Arc(0.5f - s * 0.14f, 0.055f); _k.Decal(Marks.RustRuns, new Vector3(x, at.Y, at.X), new Vector3(0, n.Y, n.X), new Vector3(0, n.X * s, -n.Y * s), 0.7f, 1.5f, new Color(1, 1, 1, 0.8f), 0, 0.012f); }
        }
        _k.Pipe(new[] { new Vector3(-l * 0.40f, top - 0.5f, -w * 0.22f), new Vector3(-l * 0.40f, top + 0.75f, -w * 0.22f) }, 0.07f, Paints.Iron, 0.1f, 10);
        _k.Lathe(new Vector2[] { new(0.15f, 0), new(0.02f, 0.12f), new(0, 0.12f) }, Paints.Iron, 12, new Vector3(-l * 0.40f, top + 0.82f, -w * 0.22f));
        foreach (var s in new[] { -1f, 1f })
        {
            _k.Push(new Vector3(0, 0, s * (w / 2 + 0.06f)));
            _k.Prism(new Vector2[] { new(-l / 2, y + 0.02f), new(l / 2, y - 0.02f), new(l / 2, y + 0.07f), new(-l / 2, y + 0.11f) }, 0.12f, Paints.Galvanised.Darker(0.9f), 0.004f);
            _k.Pop();
        }
    }

    private void Shed()
    {
        var y = _y + 0.05f;
        // The radar that keeps the sky here, next to the mast that tells of it.
        Parts.Dome(_k, new Vector3(1.35f, y, -0.35f), 1.42f, 0.75f);
        // Two exhausts through the roof with rain caps, and what they have done to the felt.
        foreach (var x in new[] { -2.3f, -1.4f })
        {
            _k.Lathe(new Vector2[] { new(0.26f, 0), new(0.17f, 0.10f), new(0.13f, 0.10f), new(0.13f, 1.15f) }, Paints.Iron, 14, new Vector3(x, y, -1.2f));
            _k.Lathe(new Vector2[] { new(0.23f, 1.24f), new(0.06f, 1.36f), new(0, 1.37f) }, Paints.Iron, 14, new Vector3(x, y, -1.2f));
            _k.Decal(Marks.Scorch, new Vector3(x + 0.2f, y, -0.8f), Vector3.Up, Vector3.Right, 1.6f, 1.7f, new Color(1, 1, 1, 0.8f), 0, 0.028f);
        }
        Parts.Chimney(_k, new Vector3(-0.55f, y, 1.35f), 0.74f, 1.9f);
        Hatch(new Vector3(-2.2f, y, 1.0f));
        // Where the feeders cross to the mast.
        _k.Block(new Vector3(2.75f, y, 1.45f), new Vector3(0.6f, 0.5f, 0.8f), Paints.Galvanised, 0.01f);
        for (var i = 0; i < 4; i++) _k.Pipe(new[] { new Vector3(2.5f, y + 0.3f, 1.25f + 0.12f * i), new Vector3(1.5f, y + 0.03f, 1.25f + 0.10f * i), new Vector3(1.2f - 0.1f * i, y + 0.03f, 0.75f) }, 0.018f, Paints.Rubber, 0.15f, 5);
    }

    private void Gatehouse()
    {
        var y = _y + 0.05f;
        Plant(new Vector3(-0.8f, y, -0.7f), 0.85f, 0.38f, 0.72f);
        _k.Drum(new Vector3(1.5f, y, -1.0f), 0.07f, 0.10f, Paints.Black, 12, 0.008f);
        _k.Drum(new Vector3(1.5f, y + 0.10f, -1.0f), 0.055f, 0.12f, Paints.RedBlink with { Glow = 3f }, 12, 0.02f);
        Parts.Dome(_k, new Vector3(1.15f, y, 0.75f), 0.38f, 0.14f);
        Vent(new Vector3(0.4f, y, 0.7f));
    }

    private static readonly Finish Solar = new(Stuff.Dark, new Color(0.105f, 0.125f, 0.165f), 0.13f);

    /// <summary>A row of solar leaves on low feet, leaning to the south: black glass in a pale frame, ruled by its cells, with a little of the yard lying along the foot of it.</summary>
    /// <param name="gone">The one that is missing, whose rails are left.</param>
    private void Leaves(Vector3 middle, int many, float wide, float deep, int gone)
    {
        const float lean = 0.24f;
        var frame = Paints.Galvanised;
        _k.Push(middle);
        foreach (var z in new[] { -0.36f, 0.36f }) _k.Box(new Vector3(0, 0.07f + (0.36f - z) * 0.24f, z), new Vector3(many * wide, 0.05f, 0.05f), frame.Darker(0.85f), 0);
        for (var i = 0; i <= many; i += 2) foreach (var z in new[] { -0.40f, 0.40f }) _k.Block(new Vector3((i - many / 2f) * wide, 0, z), new Vector3(0.30f, 0.07f, 0.22f), Paints.Concrete.Darker(0.9f), 0.006f);
        for (var i = 0; i < many; i++)
        {
            if (i == gone) continue;
            _k.Push(new Transform3D(new Basis(Vector3.Right, lean), new Vector3((i - (many - 1) / 2f) * wide, 0.20f, 0)));
            float w = wide - 0.035f;
            _k.Box(Vector3.Zero, new Vector3(w, 0.035f, deep), frame, 0);
            var glass = Solar.Darker(0.88f + 0.28f * (float)_rng.NextDouble());
            _k.Box(Vector3.Up * 0.018f, new Vector3(w - 0.05f, 0.008f, deep - 0.05f), glass, 0);
            for (var c = 1; c < 6; c++) _k.Box(new Vector3(0, 0.0235f, (c / 6f - 0.5f) * (deep - 0.05f)), new Vector3(w - 0.05f, 0.002f, 0.007f), glass with { Tint = new Color(0.34f, 0.35f, 0.36f) }, 0);
            _k.Box(new Vector3(0, 0.0235f, 0), new Vector3(0.010f, 0.002f, deep - 0.05f), glass with { Tint = new Color(0.34f, 0.35f, 0.36f) }, 0);
            _k.Decal(Marks.Runs, new Vector3(0, 0.024f, deep * 0.22f), Vector3.Up, Vector3.Forward, w * 0.95f, deep * 0.5f, new Color(1, 1, 1, 0.55f), 0, 0.006f);
            _k.Pop();
        }
        _k.Pop();
    }

    private void Vent(Vector3 at)
    {
        _k.Lathe(new Vector2[] { new(0.19f, 0), new(0.10f, 0.06f), new(0.075f, 0.06f), new(0.075f, 0.42f), new(0.14f, 0.42f), new(0.14f, 0.47f), new(0.05f, 0.54f), new(0, 0.55f) }, Paints.Galvanised, 12, at);
        _k.Decal(Marks.Runs, at + new Vector3(0.1f, 0, 0.3f), Vector3.Up, Vector3.Forward, 0.7f, 0.9f, new Color(1, 1, 1, 0.6f), 0, 0.026f);
    }

    private void Plant(Vector3 at, float w, float d, float h) => Parts.Cooler(_k, at, w, d, h);

    private void Duct(Vector3[] path, float wide)
    {
        var zinc = Paints.Galvanised with { Tint = new Color(0.545f, 0.545f, 0.535f) };
        for (var i = 0; i + 1 < path.Length; i++)
        {
            Vector3 a = path[i], b = path[i + 1], d = (b - a).Normalized();
            var size = new Vector3(Mathf.Abs(d.X) * a.DistanceTo(b) + wide, wide * 0.8f, Mathf.Abs(d.Z) * a.DistanceTo(b) + wide);
            _k.Box((a + b) / 2, size - new Vector3(0, i * 0.004f, 0), zinc, 0.006f);
            var n = Mathf.Max(1, (int)(a.DistanceTo(b) / 1.2f));
            for (var k = 1; k <= n; k++) _k.Box(a.Lerp(b, (float)k / (n + 1)), new Vector3(d.X != 0 ? 0.035f : wide + 0.05f, wide * 0.84f, d.Z != 0 ? 0.035f : wide + 0.05f), zinc.Darker(0.88f), 0.003f);
        }
    }

    private void Hatch(Vector3 at)
    {
        _k.Block(at, new Vector3(1.0f, 0.22f, 1.0f), Paints.Galvanised.Darker(0.9f), 0.008f);
        _k.Block(at + Vector3.Up * 0.22f, new Vector3(1.06f, 0.05f, 1.06f), new Finish(Stuff.Paint, new Color(0.45f, 0.44f, 0.41f), 0.65f), 0.012f);
        _k.Pipe(new[] { at + new Vector3(-0.12f, 0.26f, 0.42f), at + new Vector3(-0.12f, 0.32f, 0.42f), at + new Vector3(0.12f, 0.32f, 0.42f), at + new Vector3(0.12f, 0.26f, 0.42f) }, 0.010f, Paints.Steel, 0.03f, 5);
    }
}
