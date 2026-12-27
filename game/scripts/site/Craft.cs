using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// Freight, barriers and vehicles. Whatever there is a scan of is that scan; the rest is drawn to the sizes real ones have, in thin sheet and dull paint.
/// </summary>
/// <remarks>Each still fills the box the rules give it, because that box is what stops a shot.</remarks>
internal static partial class Parts
{
    private static readonly Finish Chassis = new(Stuff.Dark, new Color(0.155f, 0.150f, 0.145f), 0.85f, 0.1f);
    private static readonly Finish DarkGlass = new(Stuff.Dark, new Color(0.10f, 0.115f, 0.12f), 0.08f, 0.3f);
    /// <summary>Curved perspex out of doors: what is seen of it is the sky.</summary>
    private static readonly Finish Canopy = new(Stuff.Dark, new Color(0.33f, 0.335f, 0.335f), 0.07f, 0.70f);
    private static readonly Finish Timber = new(Stuff.Cast, new Color(0.47f, 0.40f, 0.31f), 0.9f);
    private static readonly Finish Burnt = new(Stuff.Rust, new Color(0.40f, 0.33f, 0.29f), 0.95f);

    /// <summary>Shipping colours, all of them after ten years of weather.</summary>
    private static readonly Color[] Freight = { new(0.365f, 0.390f, 0.410f), new(0.385f, 0.290f, 0.250f), new(0.375f, 0.378f, 0.320f), new(0.520f, 0.510f, 0.480f), new(0.330f, 0.358f, 0.345f) };

    // Ways of shaping --------------------------------------------------------------------------------------------------------------------

    /// <summary>A section in (across, up) drawn out along x about a point.</summary>
    private static void Along(Kit k, Vector2[] section, float x, float length, Finish f, float bevel = 0.04f)
    {
        k.Push(new Transform3D(new Basis(Vector3.Back, Vector3.Up, Vector3.Left), P(x, 0, 0)));
        k.Prism(section, length, f, bevel);
        k.Pop();
    }

    /// <summary>A net thrown over a load and left there: it sags between what holds it up, falls in folds and lies a little way out on the ground.</summary>
    private static void Tarp(Kit k, float w, float d, float h, Finish f, int seed, float slack = 0.06f)
    {
        const int top = 14, side = 4;
        var noise = new Hexcom.Rules.Noise(seed);
        var n = top + 2 * side + 1;
        var p = new Vector3[n, n];
        (float At, float Drop) Of(int i, float size)
        {
            if (i < side) return (-size / 2, (float)(side - i) / side);
            if (i > side + top) return (size / 2, (float)(i - side - top) / side);
            return (-size / 2 + size * (i - side) / top, 0);
        }
        for (var i = 0; i < n; i++)
        for (var j = 0; j < n; j++)
        {
            var (x, dx) = Of(i, w - 0.12f);
            var (z, dz) = Of(j, d - 0.12f);
            var drop = Mathf.Max(dx, dz);
            var fold = (float)noise.Fbm((x + z) * 2.3 + 5, (x - z) * 2.3, 2);
            var y = h * (1 - drop) - (drop > 0 ? 0 : slack * (0.6f + (float)noise.Fbm(x * 1.7, z * 1.7, 2)));
            var out1 = drop * (0.05f + 0.05f * fold) + (drop > 0.9f ? 0.05f : 0);
            p[i, j] = new Vector3(x + Mathf.Sign(x) * (dx > 0 ? out1 : 0), Mathf.Max(0.015f, y + 0.012f * fold), z + Mathf.Sign(z) * (dz > 0 ? out1 : 0));
        }
        k.Net(p, f, P(0, h * 0.4f, 0));
        // Two ropes over it.
        foreach (var x in new[] { -w * 0.24f, w * 0.26f }) k.Pipe(new[] { P(x, 0.05f, -d / 2 - 0.02f), P(x, h * 0.96f, -d / 2 + 0.06f), P(x + 0.03f, h - slack * 0.4f, 0), P(x, h * 0.96f, d / 2 - 0.06f), P(x, 0.05f, d / 2 + 0.02f) }, 0.010f, Paints.Rubber, 0.1f, 5);
    }

    private static void Wheel(Kit k, Vector3 at, float r, float wide, Finish hub, bool tyre = true)
    {
        k.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), at - P(0, 0, wide / 2)));
        if (tyre)
        {
            k.Lathe(new Vector2[] { new(r * 0.55f, 0.02f), new(r * 0.90f, 0), new(r, 0.05f), new(r, wide - 0.05f), new(r * 0.90f, wide), new(r * 0.55f, wide - 0.02f) }, Paints.Rubber, 18);
            // Lugs, a dozen and a half to the round.
            for (var i = 0; i < 18; i++) { k.Push(Vector3.Zero, i * 20); k.Box(P(r, wide / 2, 0), P(0.035f, wide - 0.05f, 0.05f), Paints.Rubber, 0); k.Pop(); }
        }
        k.Lathe(new Vector2[] { new(r * 0.56f, 0.02f), new(r * 0.50f, 0.06f), new(r * 0.24f, 0.09f), new(r * 0.22f, 0.02f), new(0, 0.02f) }.Reverse().ToArray(), hub, 14);
        k.Lathe(new Vector2[] { new(r * 0.56f, wide - 0.02f), new(r * 0.50f, wide - 0.06f), new(r * 0.24f, wide - 0.09f), new(r * 0.22f, wide - 0.02f), new(0, wide - 0.02f) }, hub, 14);
        k.Pop();
    }

    // Freight ----------------------------------------------------------------------------------------------------------------------------

    private static void Pallet(Kit k, float w, float d)
    {
        foreach (var z in new[] { -d / 2 + 0.06f, 0, d / 2 - 0.06f }) k.Box(P(0, 0.05f, z), P(w, 0.09f, 0.09f), Timber.Darker(0.8f), 0.004f);
        var n = Mathf.RoundToInt(w / 0.17f);
        for (var i = 0; i < n; i++) k.Box(P(-w / 2 + w * (i + 0.5f) / n, 0.107f, 0), P(w / n - 0.045f, 0.022f, d), Timber.Darker(0.85f + 0.25f * ((i * 7) % 5) / 5f), 0.003f);
    }

    /// <summary>What stands about on pallets: boxes of stores, stacked, or something under a cover.</summary>
    private static void Crate(Kit k, float w, float d, float h, Random rng)
    {
        Pallet(k, w - 0.04f, d - 0.04f);
        var pick = rng.NextDouble();
        if (pick < 0.36)
        {
            Tarp(k, w, d, h, rng.NextDouble() < 0.5 ? Paints.Canvas : Paints.Canvas with { Tint = new Color(0.33f, 0.35f, 0.29f) }, rng.Next(999));
            return;
        }
        var old = pick < 0.60;
        var (id, l, t, y) = old ? ("crate-old", 0.80f, 0.52f, 0.29f) : ("crate-wood", 1.24f, 0.52f, 0.46f);
        // Along whichever side they fit better.
        var turned = Mathf.Abs(d / l - Mathf.Max(1, Mathf.Round(d / l))) + 0.01f < Mathf.Abs(w / l - Mathf.Max(1, Mathf.Round(w / l)));
        if (turned) { k.Push(Vector3.Zero, 90); (w, d) = (d, w); }
        int nx = Mathf.Max(1, Mathf.RoundToInt(w / l)), nz = Mathf.Max(1, Mathf.RoundToInt(d / t)), ny = Mathf.Max(1, Mathf.RoundToInt((h - 0.12f) / y));
        for (var c = 0; c < ny; c++)
        for (var a = 0; a < nx; a++)
        for (var b = 0; b < nz; b++)
        {
            var size = P(w / nx * 0.97f, (h - 0.12f) / ny, d / nz * 0.96f);
            var at = P(-w / 2 + w * (a + 0.5f) / nx + J(0.015f), 0.12f + size.Y * c, -d / 2 + d * (b + 0.5f) / nz + J(0.015f));
            var g = 0.44f + 0.12f * (float)rng.NextDouble();
            k.Scan(id, at, size, (rng.NextDouble() < 0.5 ? 180 : 0) + J(1.6f), new Color(g, g, g));
        }
        if (turned) k.Pop();
        float J(float by) => by * 2 * ((float)rng.NextDouble() - 0.5f);
    }

    /// <summary>A half-height steel box of the kind tools are sent out in, as big as a small shed.</summary>
    private static void TallCrate(Kit k, float w, float d, float h, Random rng) => Container(k, w, d, h, rng, rng.Next(5));

    /// <summary>A freight container: corner posts, rails, ribbed sides and roof, and doors with their locking bars at one end.</summary>
    private static void Container(Kit k, float w, float d, float h, Random rng, int which)
    {
        var tint = Freight[(rng.Next(5) + which) % 5];
        var paint = new Finish(Stuff.Paint, tint, 0.68f, 0.08f);
        var frame = paint.Darker(0.90f);
        float a = w / 2, b = d / 2;
        const float post = 0.11f, foot = 0.14f, rail = 0.09f;
        foreach (var x in new[] { -1f, 1f })
        foreach (var z in new[] { -1f, 1f })
        {
            k.Block(P(x * (a - post / 2), 0, z * (b - post / 2)), P(post, h, post), frame, 0.012f);
            foreach (var y in new[] { 0.06f, h - 0.055f }) k.Box(P(x * (a - 0.09f), y, z * (b - 0.08f)), P(0.18f, 0.12f, 0.165f), frame.Darker(0.7f), 0.012f);
        }
        foreach (var z in new[] { -1f, 1f })
        {
            k.Box(P(0, foot / 2 + 0.02f, z * (b - 0.05f)), P(w - 0.2f, foot, 0.09f), frame, 0.01f);
            k.Box(P(0, h - 0.05f, z * (b - 0.04f)), P(w - 0.2f, rail, 0.07f), frame, 0.01f);
            k.Ribbed(P(-a + post, foot, z * (b - 0.012f)), P(w - 2 * post, 0, 0), P(0, h - foot - rail, 0), P(0, 0, z), paint);
        }
        foreach (var x in new[] { -1f, 1f })
        {
            k.Box(P(x * (a - 0.05f), foot / 2 + 0.02f, 0), P(0.09f, foot, d - 0.2f), frame, 0.01f);
            k.Box(P(x * (a - 0.05f), h - 0.06f, 0), P(0.09f, 0.11f, d - 0.2f), frame, 0.01f);
        }
        // Blank end, and the doors.
        k.Ribbed(P(-a + 0.014f, foot, -b + post), P(0, 0, d - 2 * post), P(0, h - foot - 0.1f, 0), Vector3.Left, paint);
        foreach (var s in new[] { -1f, 1f })
        {
            var half = b - post;
            k.Box(P(a - 0.055f, (h + foot) / 2 - 0.04f, s * half / 2), P(0.05f, h - foot - 0.13f, half - 0.02f), paint, 0.012f);
            foreach (var z in new[] { 0.28f, 0.74f }) k.Bar(P(a - 0.005f, foot - 0.03f, s * half * z), P(a - 0.005f, h - 0.10f, s * half * z), 0.017f, Paints.Galvanised, 7);
            foreach (var y in new[] { 0.32f, 0.5f, 0.72f }) k.Box(P(a - 0.02f, h * y, s * half * 0.51f), P(0.03f, 0.05f, half * 0.86f), frame, 0.006f);
            k.Box(P(a + 0.005f, h * 0.44f, s * half * 0.50f), P(0.02f, 0.035f, half * 0.42f), Paints.Galvanised, 0.004f);
        }
        // The roof, that most is seen of: shallow ribs across it, dished a little by whoever walked there.
        var bays = Mathf.RoundToInt((w - 2 * post) / 0.31f);
        k.Ribbed(P(-a + post, h - 0.022f, b - 0.07f), P(w - 2 * post, 0, 0), P(0, 0, -d + 0.14f), Vector3.Up, paint.Darker(1.03f), (w - 2 * post) / bays, 0.020f);
        if (w < 4) return;
        var white = new Color(1, 1, 1, 0.8f);
        var n = rng.Next(4);
        foreach (var s in new[] { -1f, 1f })
        {
            k.Decal(Marks.Code(n), P(s * (a - 1.05f), h - 0.42f, s * (b - 0.010f)), P(0, 0, s), Vector3.Up, 1.3f, 0.325f, white, 0, 0.004f);
            k.Decal(Marks.RustRuns, P(J(a - 1.2f), h * 0.62f, s * (b - 0.010f)), P(0, 0, s), Vector3.Up, 1.7f, h * 0.7f, new Color(1, 1, 1, 0.55f), 0, 0.005f);
            k.Decal(Marks.Runs, P(J(a - 1.2f), h * 0.58f, s * (b - 0.010f)), P(0, 0, s), Vector3.Up, 2.4f, h * 0.76f, new Color(1, 1, 1, 0.5f), 0, 0.005f);
        }
        k.Decal(Marks.Code(n), P(a, h - 0.36f, b * 0.5f), Vector3.Right, Vector3.Up, 0.95f, 0.24f, white, 0, 0.002f);
        k.Decal(Marks.Weights(n), P(a, h * 0.60f, b * 0.5f), Vector3.Right, Vector3.Up, 0.9f, 0.225f, white, 0, 0.012f);
        k.Decal(Marks.Code(n), P(-a + 1.0f, h, 0.2f), Vector3.Up, Vector3.Left, 1.3f, 0.325f, white with { A = 0.6f }, 0, 0.004f);
        float J(float by) => by * 2 * ((float)rng.NextDouble() - 0.5f);
    }

    /// <summary>Two cast lengths of road barrier end to end, not quite in line.</summary>
    private static void Barrier(Kit k, Prop p, float w, float d, float h, Random rng)
    {
        // Brought from wherever there were some: striped ones, plain ones, long ones cast on the spot, one that a lorry has been into. Each barrier has its own number,
        // so that no two of the dozen are the same.
        string[] known = { "chicane-a", "chicane-b", "yard-barrier-a", "yard-barrier-b", "yard-barrier-c", "yard-barrier-d", "yard-barrier-e", "door-barrier-a", "door-barrier-b", "lane-barrier", "pad-barrier", "tower-barrier" };
        var which = Math.Max(0, Array.IndexOf(known, p.Id));
        float Any() => (float)rng.NextDouble() - 0.5f;
        void Scanned(string id, float x, float turn, float grey) => k.Scan(id, P(x, 0, 0.05f * Any()), P(w / 2 - 0.02f, h, d), turn, new Color(grey, grey, grey * 0.985f));
        void Cast(float x0, float x1, float turn, float tone, int broken = 0)
        {
            k.Push(P((x0 + x1) / 2, 0, 0.04f * Any()), turn);
            Jersey(k, x1 - x0, d, h, Paints.Concrete.Darker(tone * 0.84f), rng.Next(900), broken);
            k.Pop();
        }
        switch (which)
        {
            case 0: Scanned("barrier", -w / 4, 1.5f, 0.42f); Scanned("barrier", w / 4, 184.5f, 0.36f); break;
            case 1: Cast(-w / 2, w / 2, 0.8f, 0.98f); break;
            case 2: Scanned("barrier-tall", -w / 4, -3.5f, 0.44f); Cast(0.02f, w / 2, 2.0f, 0.86f); break;
            case 3: Cast(-w / 2, -0.04f, -1.5f, 0.90f, 1); Cast(0.04f, w / 2, 3.5f, 1.02f, -1); break;
            case 4: Scanned("barrier", -w / 4, 183, 0.45f); Scanned("barrier-tall", w / 4, 2.5f, 0.37f); break;
            case 5: Cast(-w / 2, -0.42f, 4, 0.84f); Cast(-0.40f, 0.40f, -3, 1.04f); Cast(0.42f, w / 2, 2, 0.93f); break;
            case 6: Cast(-w / 2, w / 2, -1.0f, 0.82f, 1); break;
            case 7: Scanned("barrier-tall", -w / 4, 181, 0.40f); Scanned("barrier-tall", w / 4, -4, 0.46f); break;
            case 8: Scanned("barrier", -w / 4, -2, 0.34f); Cast(0.03f, w / 2, 1.0f, 1.03f); break;
            case 9: Cast(-w / 2, 0.20f, -2, 1.0f); Cast(0.23f, w / 2, 5, 0.88f, -1); break;
            case 10: Cast(-w / 2, w / 2, 1.4f, 1.05f, -1); break;
            default: Cast(-w / 2, -0.30f, 3, 0.95f); Scanned("barrier-tall", w / 4 - 0.02f, 178, 0.42f); break;
        }
        // Struck by bumpers at one height, and streaked below whatever the rain finds on top.
        foreach (var s in new[] { -1f, 1f })
        {
            if (rng.NextDouble() < 0.7) k.Decal(Marks.Scorch, P(w * 0.7f * Any(), 0.52f, s * 0.165f), P(0, 0.12f, s), Vector3.Up, 0.7f + 0.5f * Any(), 0.34f, new Color(1, 1, 1, 0.5f), 0, 0.03f);
            k.Decal(Marks.Runs, P(w * 0.4f * Any(), 0.62f, s * 0.15f), P(0, 0.12f, s), Vector3.Up, 1.3f, 0.7f, new Color(1, 1, 1, 0.55f), 0, 0.034f);
        }
    }

    /// <summary>A traffic barrier cast in a mould: broad foot, waist, blunt top, its edges knocked about. Broken at one end (minus one or one) the bars stick out.</summary>
    private static void Jersey(Kit k, float w, float d, float h, Finish f, int seed, int broken)
    {
        var noise = new Hexcom.Rules.Noise(seed);
        (float Z, float Y, float Edge)[] side = { (0.50f, 0, 0.3f), (0.50f, 0.045f, 0.35f), (0.49f, 0.085f, 0.45f), (0.40f, 0.19f, 0.2f), (0.29f, 0.325f, 0.5f), (0.245f, 0.50f, 0.1f), (0.21f, 0.72f, 0.1f), (0.180f, 0.945f, 1), (0.150f, 0.985f, 1.4f), (0.07f, 1.0f, 0.4f) };
        var round = side.Concat(side.Reverse().Select(q => (Z: -q.Z, q.Y, q.Edge))).ToArray();
        var n = Mathf.Max(6, Mathf.CeilToInt(w / 0.075f));
        var p = new Vector3[n + 1, round.Length];
        for (var i = 0; i <= n; i++)
        for (var j = 0; j < round.Length; j++)
        {
            var (z, y, edge) = round[j];
            var x = -w / 2 + w * i / n;
            // Knocks: rare, and deep where they are; everywhere else a mould leaves a surface nearly true.
            var chip = edge * 0.075f * Mathf.Max(0, (float)noise.Fbm(x * 3.1 + 9, j * 0.31 + z * 2, 3) - 0.14f) * 2.6f + 0.004f * (float)noise.Sample(x * 7, j);
            var at = P(x, y * h - chip * (y > 0.6f ? 1 : 0.1f), z * d - Mathf.Sign(z) * chip);
            if (broken != 0)
            {
                var from = (w / 2 - broken * x) - 0.05f;
                var gone = Mathf.Max(0, 0.24f - from) * (0.45f + 0.9f * (float)noise.Fbm(j * 0.4, 5, 2) + 0.55f) * Mathf.Clamp(y * 1.6f, 0, 1);
                at.X -= broken * gone * 0.9f * Mathf.Clamp(1 - from / 0.3f, 0, 1);
                at.Y -= gone * 0.5f;
            }
            p[i, j] = at;
        }
        k.Net(p, f, P(0, h * 0.3f, 0));
        foreach (var i in new[] { 0, n })
        {
            var cap = new Vector3[2, round.Length];
            for (var j = 0; j < round.Length; j++) (cap[0, j], cap[1, j]) = (p[i, j], P(p[i, j].X * 0.995f, p[i, j].Y * 0.96f, 0));
            k.Net(cap, f.Darker(0.92f), P(0, h * 0.3f, 0));
        }
        if (broken != 0) foreach (var (y, z) in new[] { (0.62f, 0.07f), (0.80f, -0.05f), (0.40f, -0.10f) }) k.Pipe(new[] { P(broken * (w / 2 - 0.36f), y, z), P(broken * (w / 2 - 0.10f), y, z), P(broken * (w / 2 + 0.03f), y - 0.06f + z, z * 1.6f) }, 0.007f, Paints.Iron, 0.05f, 5);
        else foreach (var x in new[] { -w / 2 + 0.32f, w / 2 - 0.32f }) k.Pipe(new[] { P(x - 0.05f, h - 0.02f, 0), P(x - 0.04f, h + 0.05f, 0), P(x + 0.04f, h + 0.05f, 0), P(x + 0.05f, h - 0.02f, 0) }, 0.008f, Paints.Iron, 0.03f, 5);
    }

    private static void ConcreteBlock(Kit k, float w, float d, float h) => k.Scan("barrier-tall", Vector3.Zero, P(w, h, d), 0, new Color(0.42f, 0.42f, 0.41f));

    /// <summary>Oil drums standing close together on nothing, two of them older than the rest.</summary>
    private static void Flasks(Kit k, float w, float d, float h)
    {
        var r = Mathf.Min(0.60f, d * 0.60f);
        (float X, float Z)[] at = { (-w / 2 + r / 2, -d / 2 + r / 2), (0.02f, -d / 2 + r / 2 + 0.02f), (w / 2 - r / 2, -d / 2 + r / 2 + 0.03f), (-w * 0.17f, d / 2 - r / 2), (w * 0.19f, d / 2 - r / 2 - 0.01f) };
        for (var i = 0; i < at.Length; i++) k.Scan(i % 3 == 1 ? "barrel-a" : "barrel-b", P(at[i].X, 0, at[i].Z), P(r, h * (i % 2 == 0 ? 0.97f : 0.94f), r), i * 71, i % 3 == 1 ? new Color(0.42f, 0.42f, 0.42f) : new Color(0.5f, 0.5f, 0.5f));
    }

    /// <summary>A reel of armoured cable, half of it gone.</summary>
    private static void Coil(Kit k, float w, float d, float h)
    {
        var r = h / 2;
        k.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), P(0, r, -d / 2)));
        foreach (var y in new[] { 0f, d - 0.07f })
        {
            k.Lathe(new Vector2[] { new(0.06f, 0), new(r, 0), new(r, 0.07f), new(0.06f, 0.07f) }, Timber, 26, P(0, y, 0));
            for (var i = 0; i < 6; i++) { k.Push(P(0, y + (y > 0 ? 0.072f : -0.002f), 0), i * 60); k.Box(P(r * 0.5f, 0, 0), P(r * 0.8f, 0.012f, 0.10f), Timber.Darker(0.8f), 0.002f); k.Pop(); }
        }
        var turns = Mathf.RoundToInt((d - 0.16f) / 0.075f);
        for (var i = 0; i < turns; i++) k.Lathe(new Vector2[] { new(r * 0.70f, 0), new(r * 0.75f, 0.018f), new(r * 0.75f, 0.052f), new(r * 0.70f, 0.07f) }, Paints.Rubber, 20, P(0, 0.08f + i * (d - 0.16f) / turns, 0));
        k.Pop();
        k.Pipe(new[] { P(r * 0.6f, 0.4f, 0.1f), P(r + 0.1f, 0.03f, 0.12f), P(r + 0.5f, 0.03f, 0.3f), P(r + 0.8f, 0.03f, 0.1f) }, 0.03f, Paints.Rubber, 0.2f, 6);
    }

    // Plant ------------------------------------------------------------------------------------------------------------------------------

    /// <summary>A diesel generator in its weather housing: louvres, doors down the sides, a radiator at one end, an exhaust with a flap.</summary>
    private static void Generator(Kit k, float w, float d, float h)
    {
        var paint = new Finish(Stuff.Paint, new Color(0.555f, 0.535f, 0.470f), 0.65f, 0.05f);
        k.Block(Vector3.Zero, P(w - 0.06f, 0.20f, d), Chassis, 0.015f);
        k.Block(P(0, 0.20f, 0), P(w - 0.12f, h - 0.36f, d - 0.10f), paint, 0.02f);
        // The roof laps over all round, and slopes off to either side.
        k.Push(P(0, 0, 0));
        k.Prism(new Vector2[] { new(-w / 2 + 0.02f, h - 0.17f), new(-w / 2 + 0.02f, h - 0.12f), new(-w * 0.2f, h - 0.03f), new(w * 0.2f, h - 0.03f), new(w / 2 - 0.02f, h - 0.12f), new(w / 2 - 0.02f, h - 0.17f) }, d - 0.02f, paint.Darker(0.95f), 0.012f);
        k.Pop();
        foreach (var s in new[] { -1f, 1f })
        {
            var x = s * (w / 2 - 0.058f);
            var doors = Mathf.Max(2, Mathf.RoundToInt(d / 0.75f));
            for (var i = 0; i < doors; i++)
            {
                float z = -d / 2 + 0.08f + (d - 0.16f) * (i + 0.5f) / doors, wide = (d - 0.16f) / doors - 0.03f;
                k.Box(P(x, h * 0.50f, z), P(0.022f, h - 0.62f, wide), paint.Darker(0.98f), 0.005f);
                k.Box(P(x + s * 0.012f, h * (i % 2 == 0 ? 0.58f : 0.36f), z), P(0.012f, h * 0.24f, wide * 0.74f), Paints.Grille.Darker(0.9f), 0);
                k.Box(P(x + s * 0.018f, h * 0.46f, z + wide * 0.40f), P(0.02f, 0.10f, 0.03f), Chassis, 0.004f);
            }
            k.Decal(Marks.Runs, P(x + s * 0.02f, h * 0.55f, 0), P(s, 0, 0), Vector3.Up, d * 0.8f, h * 0.6f, new Color(1, 1, 1, 0.6f));
            k.Decal(Marks.Volts, P(x + s * 0.012f, h * 0.62f, d * 0.40f), P(s, 0, 0), Vector3.Up, 0.17f, 0.17f, null, 0, 0.004f);
            k.Box(P(0, h * 0.52f, s * (d / 2 - 0.045f)), P(w - 0.42f, h * 0.55f, 0.02f), Paints.Grille.Darker(0.75f), 0);
        }
        k.Bar(P(w * 0.22f, h - 0.1f, -d * 0.30f), P(w * 0.22f, h + 0.34f, -d * 0.30f), 0.055f, Paints.Iron, 10);
        k.Drum(P(w * 0.22f, h + 0.34f, -d * 0.30f), 0.075f, 0.02f, Paints.Iron, 10, 0.004f);
        foreach (var x in new[] { -w * 0.3f, w * 0.3f }) k.Pipe(new[] { P(x, h - 0.06f, d * 0.2f), P(x, h + 0.03f, d * 0.2f), P(x, h + 0.03f, d * 0.2f + 0.16f), P(x, h - 0.06f, d * 0.2f + 0.16f) }, 0.012f, Chassis, 0.04f, 5);
        k.Decal(Marks.Scorch, P(w * 0.22f, h - 0.02f, -d * 0.26f), Vector3.Up, Vector3.Forward, 0.8f, 0.9f, new Color(1, 1, 1, 0.7f), 0, 0.012f);
        k.Pipe(new[] { P(-w / 2 + 0.02f, 0.4f, d * 0.3f), P(-w / 2 - 0.10f, 0.08f, d * 0.34f), P(-w / 2 - 0.12f, 0.03f, d * 0.6f) }, 0.028f, Paints.Rubber, 0.12f, 6);
    }

    /// <summary>What the mast stands on: a cast base, its feet bolted down, and the cabinet its feeders come out of.</summary>
    private static void RelayFoot(Kit k, float w, float d, float h)
    {
        k.Block(Vector3.Zero, P(w, 0.55f, d), Paints.Concrete, 0.03f);
        k.Block(P(0, 0.55f, 0), P(w * 0.72f, h - 0.55f, d * 0.62f), new Finish(Stuff.Paint, new Color(0.47f, 0.48f, 0.46f), 0.6f), 0.02f);
        foreach (var s in new[] { -1f, 1f })
        {
            k.Box(P(0, 0.55f + (h - 0.55f) * 0.48f, s * d * 0.315f), P(w * 0.60f, (h - 0.55f) * 0.80f, 0.02f), new Finish(Stuff.Paint, new Color(0.44f, 0.45f, 0.43f), 0.6f), 0.006f);
            k.Box(P(0, h - 0.34f, s * d * 0.33f), P(w * 0.38f, 0.22f, 0.015f), Paints.Grille, 0);
            k.Decal(Marks.Volts, P(w * 0.1f, 1.35f, s * d * 0.326f), P(0, 0, s), Vector3.Up, 0.24f, 0.24f);
        }
        k.Decal(Marks.Runs, P(0, 0.30f, d / 2), Vector3.Back, Vector3.Up, w * 0.9f, 0.5f);
    }

    // Machines ---------------------------------------------------------------------------------------------------------------------------

    /// <summary>A light truck: bonnet, cab with a canvas top, an open bed with whatever was thrown into it.</summary>
    private static void Skiff(Kit k, float w, float d, float h) => Truck(k, w, d, h, new Finish(Stuff.Paint, new Color(0.415f, 0.405f, 0.315f), 0.72f), false);

    private static void Truck(Kit k, float w, float d, float h, Finish paint, bool burnt)
    {
        float a = w / 2, b = d / 2, r = 0.40f, sill = 0.56f;
        var under = burnt ? Burnt.Darker(0.55f) : Chassis;
        float front = a - 0.80f, rear = -a + 0.86f;
        foreach (var x in new[] { front, rear })
        foreach (var s in new[] { -1f, 1f }) if (!burnt || x > 0 || s > 0) Wheel(k, P(x, burnt ? r * 0.62f : r, s * (b - 0.16f)), r, 0.27f, burnt ? Burnt.Darker(0.7f) : paint.Darker(0.7f), !burnt);
        k.Box(P(0, sill - 0.08f, 0), P(w - 0.35f, 0.16f, d * 0.5f), under, 0.01f);
        // Body sides with the wheels cut out of them, seen from the side.
        var body = new Vector2[]
        {
            new(-a + 0.05f, sill), new(rear - 0.50f, sill), new(rear - 0.42f, sill + 0.30f), new(rear + 0.42f, sill + 0.30f), new(rear + 0.50f, sill - 0.10f), new(front - 0.52f, sill - 0.10f),
            new(front - 0.42f, sill + 0.32f), new(front + 0.40f, sill + 0.32f), new(front + 0.52f, sill - 0.02f), new(a - 0.08f, sill), new(a - 0.06f, sill + 0.36f), new(a - 0.25f, sill + 0.50f), new(0.42f, sill + 0.56f), new(-a + 0.05f, sill + 0.52f),
        };
        k.Prism(body, d - 0.10f, paint, 0.035f);
        // Mudguards stand out, a bumper, grille, lamps.
        foreach (var x in new[] { front, rear }) foreach (var s in new[] { -1f, 1f }) k.Box(P(x, sill + 0.36f, s * (b - 0.12f)), P(1.06f, 0.05f, 0.24f), paint.Darker(0.95f), 0.02f);
        k.Box(P(a - 0.04f, sill - 0.02f, 0), P(0.12f, 0.17f, d - 0.16f), under, 0.02f);
        k.Box(P(-a + 0.04f, sill - 0.02f, 0), P(0.09f, 0.14f, d - 0.24f), under, 0.02f);
        k.Box(P(a - 0.055f, sill + 0.22f, 0), P(0.03f, 0.22f, 0.86f), Paints.Grille.Darker(0.6f), 0);
        if (!burnt) foreach (var s in new[] { -1f, 1f }) k.Box(P(a - 0.055f, sill + 0.20f, s * 0.66f), P(0.03f, 0.17f, 0.17f), new Finish(Stuff.Steel, new Color(0.62f, 0.62f, 0.60f), 0.2f, 0.4f), 0.02f);
        // Bonnet and its louvres, windscreen, seats, top.
        k.Box(P(front - 0.10f, sill + 0.565f, 0), P(1.18f, 0.04f, d - 0.56f), paint.Darker(1.03f), 0.015f);
        foreach (var s in new[] { -1f, 1f }) k.Box(P(front - 0.2f, sill + 0.59f, s * 0.36f), P(0.42f, 0.012f, 0.16f), Paints.Grille.Darker(0.8f), 0);
        var glass = burnt ? under : DarkGlass;
        k.Push(new Transform3D(new Basis(Vector3.Back, 0.28f), P(0.42f, sill + 0.54f, 0)));
        if (!burnt) k.Box(P(0, (h - sill - 0.6f) / 2 + 0.02f, 0), P(0.02f, h - sill - 0.72f, d - 0.36f), glass, 0);
        foreach (var z in new[] { -b + 0.13f, 0, b - 0.13f }) k.Box(P(0, (h - sill - 0.56f) / 2, z), P(0.05f, h - sill - 0.54f, z == 0 ? 0.03f : 0.05f), paint, 0.006f);
        k.Box(P(0, h - sill - 0.58f, 0), P(0.06f, 0.06f, d - 0.24f), paint, 0.01f);
        k.Pop();
        foreach (var s in new[] { -1f, 1f })
        {
            k.Box(P(-0.02f, sill + 0.55f, s * b * 0.42f), P(0.46f, 0.10f, 0.46f), under, 0.03f);
            k.Box(P(-0.28f, sill + 0.76f, s * b * 0.42f), P(0.12f, 0.46f, 0.44f), under, 0.03f);
        }
        if (burnt) return;
        // The canvas over the cab, stretched on two hoops and let in at the sides.
        var hood = Paints.Canvas with { Tint = new Color(0.335f, 0.330f, 0.265f) };
        var p = new Vector3[9, 13];
        for (var i = 0; i < 9; i++)
        for (var j = 0; j < 13; j++)
        {
            float x = Mathf.Lerp(0.26f, -0.62f, i / 8f), t = (j - 6) / 6f, up = Mathf.Abs(t) < 0.6f ? 0 : (Mathf.Abs(t) - 0.6f) / 0.4f;
            p[i, j] = P(x, h - 0.02f - 0.035f * Mathf.Sin(i / 8f * Mathf.Pi) - up * up * 0.34f - 0.01f * Mathf.Abs(t), Mathf.Sign(t) * Mathf.Min(Mathf.Abs(t) / 0.72f, 1) * (b - 0.14f) + 0.02f * up * Mathf.Sin(i * 1.7f));
        }
        k.Net(p, hood, P(-0.2f, 0.8f, 0));
        k.Box(P(-0.63f, (h + sill) / 2 + 0.22f, 0), P(0.03f, h - sill - 0.52f, d - 0.30f), hood, 0.01f);
        // In the bed.
        k.Box(P(-a + 0.78f, sill + 0.53f, 0), P(1.42f, 0.03f, d - 0.34f), under, 0);
        foreach (var s in new[] { -1f, 1f }) k.Box(P(-a + 0.76f, sill + 0.68f, s * (b - 0.10f)), P(1.44f, 0.30f, 0.05f), paint, 0.01f);
        k.Box(P(-a + 0.07f, sill + 0.68f, 0), P(0.05f, 0.30f, d - 0.24f), paint, 0.01f);
        k.Scan("crate-wood", P(-a + 0.45f, sill + 0.54f, -0.02f), P(1.30f, 0.44f, 0.54f), 88, new Color(0.48f, 0.48f, 0.48f));
        k.Scan("crate-old", P(-a + 1.10f, sill + 0.54f, 0.36f), null, 86);
        k.Scan("jerrycan", P(-a + 1.10f, sill + 0.54f, -0.28f), null, 12);
        k.Scan("jerrycan", P(-a + 1.08f, sill + 0.54f, -0.50f), null, 4);
        k.Scan("tyre", new Transform3D(new Basis(Vector3.Right, -1.45f), P(-a + 0.95f, sill + 0.98f, 0.02f)), P(0.74f, 0.74f, 0.2f));
        k.Bar(P(0.30f, sill + 0.5f, b - 0.06f), P(0.24f, h + 0.75f, b - 0.04f), 0.008f, Chassis, 4);
    }

    /// <summary>An eight-wheeled armoured carrier: sloped plate, stowage along its sides, a small remote mount on top.</summary>
    private static void Walker(Kit k, float w, float d, float h)
    {
        float a = w / 2, b = d / 2, roof = h - 0.42f;
        var paint = new Finish(Stuff.Paint, new Color(0.355f, 0.345f, 0.285f), 0.78f);
        const float r = 0.52f;
        for (var i = 0; i < 4; i++) foreach (var s in new[] { -1f, 1f }) Wheel(k, P(-a + 0.95f + i * (w - 1.75f) / 3, r, s * (b - 0.20f)), r, 0.36f, paint.Darker(0.62f));
        // Boat-shaped hull: below the sponsons it is narrow, above them it leans in.
        k.Prism(new Vector2[] { new(-a + 0.10f, 0.95f), new(-a + 0.45f, 0.42f), new(a - 1.0f, 0.42f), new(a - 0.12f, 0.98f), new(a - 0.4f, 1.15f), new(-a + 0.1f, 1.15f) }, d - 0.86f, Chassis, 0.05f);
        k.Prism(new Vector2[] { new(-a, 1.08f), new(-a + 0.16f, roof), new(1.35f, roof), new(a - 0.55f, 1.34f), new(a, 1.10f), new(a - 0.22f, 0.98f), new(-a + 0.04f, 0.98f) }, d - 0.12f, paint, 0.30f);
        // Applique plates on the flanks, bolted a hand off the hull, and the gaps between them.
        foreach (var s in new[] { -1f, 1f })
        {
            for (var i = 0; i < 4; i++) k.Box(P(-a + 0.95f + i * 1.16f, 1.24f, s * (b - 0.045f)), P(1.12f, 0.46f, 0.05f), paint.Darker(0.94f + 0.03f * (i % 3)), 0.008f);
            k.Box(P(0.1f, 1.02f, s * (b - 0.10f)), P(w - 0.9f, 0.06f, 0.20f), paint.Darker(0.85f), 0.01f);
            // Stowage: bins, a rolled cover, a spade.
            k.Box(P(-a + 0.9f, 1.62f, s * (b - 0.26f)), P(1.3f, 0.26f, 0.30f), paint.Darker(0.92f), 0.015f);
            k.Bar(P(-0.6f, 1.60f, s * (b - 0.24f)), P(0.7f, 1.61f, s * (b - 0.23f)), 0.12f, Paints.Canvas, 10);
            for (var i = 0; i < 3; i++) k.Box(P(-0.35f + i * 0.4f, 1.60f, s * (b - 0.24f)), P(0.03f, 0.26f, 0.26f), Paints.Rubber, 0.01f);
            k.Box(P(a - 0.33f, 1.20f, s * (b - 0.42f)), P(0.05f, 0.13f, 0.20f), Chassis, 0.01f);
            k.Box(P(-a + 0.02f, 1.36f, s * (b - 0.45f)), P(0.05f, 0.10f, 0.20f), Chassis, 0.01f);
        }
        k.Scan("jerrycan", P(-a - 0.02f, 1.02f, 0.62f), null, 90, new Color(0.45f, 0.45f, 0.42f));
        // Rear ramp, hatches, vision blocks, grille of the engine deck.
        k.Push(new Transform3D(new Basis(Vector3.Back, -0.20f), P(-a + 0.055f, 1.45f, 0)));
        k.Box(Vector3.Zero, P(0.04f, 0.72f, 1.15f), paint.Darker(0.93f), 0.01f);
        k.Pop();
        foreach (var (x, z, q) in new[] { (1.0f, -0.52f, 0.34f), (0.1f, -0.56f, 0.32f), (-1.7f, 0.42f, 0.42f), (-1.7f, -0.48f, 0.42f) })
        {
            k.Drum(P(x, roof - 0.01f, z), q, 0.05f, paint.Darker(0.96f), 16, 0.012f);
            k.Box(P(x - q, roof + 0.05f, z), P(0.10f, 0.05f, 0.22f), Chassis, 0.008f);
        }
        for (var i = 0; i < 4; i++) k.Box(P(1.0f + 0.30f * Mathf.Cos(i * 0.8f - 1.2f), roof + 0.05f, -0.52f + 0.30f * Mathf.Sin(i * 0.8f - 1.2f)), P(0.07f, 0.08f, 0.13f), DarkGlass, 0.01f);
        k.Box(P(1.05f, roof + 0.012f, 0.55f), P(0.75f, 0.03f, 0.80f), Paints.Grille.Darker(0.7f), 0);
        k.Pipe(new[] { P(0.55f, roof - 0.12f, b - 0.40f), P(0.25f, roof + 0.02f, b - 0.34f), P(-0.5f, roof + 0.02f, b - 0.34f) }, 0.065f, Paints.Iron, 0.15f, 8);
        k.Box(P(0.05f, roof + 0.06f, b - 0.34f), P(0.7f, 0.04f, 0.20f), Paints.Iron, 0.01f);
        // The mount: a ring, a cradle, a gun with its ammunition box and a sight.
        k.Drum(P(-0.62f, roof, 0.02f), 0.40f, 0.07f, paint.Darker(0.88f), 20, 0.015f);
        k.Box(P(-0.62f, roof + 0.20f, 0.02f), P(0.34f, 0.26f, 0.30f), paint.Darker(0.9f), 0.02f);
        k.Box(P(-0.50f, roof + 0.24f, 0.30f), P(0.42f, 0.24f, 0.20f), paint.Darker(0.95f), 0.015f);
        k.Box(P(-0.50f, roof + 0.28f, -0.22f), P(0.26f, 0.20f, 0.16f), Chassis, 0.015f);
        k.Bar(P(-0.55f, roof + 0.27f, 0.05f), P(0.72f, roof + 0.30f, 0.05f), 0.028f, Chassis, 8);
        k.Bar(P(0.05f, roof + 0.285f, 0.05f), P(0.5f, roof + 0.295f, 0.05f), 0.042f, Chassis, 8);
        foreach (var (x, z) in new[] { (-2.5f, -0.9f), (-2.4f, 0.95f) }) k.Bar(P(x, roof, z), P(x - 0.25f, roof + 1.3f, z), 0.007f, Chassis, 4);
        k.Pipe(new[] { P(a - 0.55f, 1.32f, -0.7f), P(a - 1.1f, roof + 0.03f, -0.2f), P(1.0f, roof + 0.03f, 0.02f), P(0.2f, roof + 0.03f, -0.1f) }, 0.018f, Paints.Galvanised, 0.2f, 5);
        // Deck plates bolted on at one time and another, the dirt that lies between them, and what the crew has tied down on top.
        var bolted = new Random(31);
        foreach (var (x, z, l, wide) in new[] { (-2.15f, 0f, 0.9f, 0.8f), (-1.15f, -0.72f, 0.7f, 0.5f), (0.55f, 0.02f, 0.5f, 0.55f), (-0.1f, 0.62f, 0.8f, 0.36f), (-2.2f, -0.86f, 0.8f, 0.34f), (-1.05f, 0.80f, 0.6f, 0.40f) })
            k.Box(P(x, roof + 0.006f, z), P(l, 0.022f, wide), paint.Darker(0.82f + 0.24f * (float)bolted.NextDouble()), 0.005f);
        foreach (var (x, z, size) in new[] { (-1.9f, 0.1f, 1.7f), (-0.3f, -0.4f, 1.5f), (0.8f, 0.4f, 1.6f) })
        {
            k.Decal(Marks.Scorch, P(x, roof, z), Vector3.Up, P(z, 0, -1), size, size, new Color(1, 1, 1, 0.55f), 0, 0.022f);
            k.Decal(Marks.Runs, P(x, roof, -z), Vector3.Up, Vector3.Right, size, size, new Color(1, 1, 1, 0.55f), 0, 0.025f);
        }
        k.Push(P(-2.45f, roof + 0.02f, 0.62f), 86);
        k.Bar(P(-0.42f, 0.14f, 0), P(0.42f, 0.13f, 0.02f), 0.14f, Paints.Canvas.Darker(0.85f), 12);
        k.Pop();
        k.Scan("crate-old", P(-2.35f, roof + 0.01f, -0.25f), null, 84, new Color(0.42f, 0.42f, 0.42f));
        k.Scan("ammo", P(-1.35f, roof + 0.01f, 0.72f), null, 8);
        k.Scan("tyre", new Transform3D(new Basis(Vector3.Right, -1.57f), P(-1.45f, roof + 0.02f, 0.02f)), P(0.86f, 0.86f, 0.24f));
        foreach (var s in new[] { -1f, 1f }) k.Decal(Marks.Oil, P(a - 0.95f, 1.52f, s * 0.5f), P(0.42f, 0.9f, 0), Vector3.Right, 1.1f, 0.9f, new Color(1, 1, 1, 0.35f), 0, 0.03f);
        k.Decal(Marks.Number(3), P(-a + 0.95f + 1.16f, 1.25f, b - 0.02f), Vector3.Back, Vector3.Up, 0.34f, 0.34f, new Color(1, 1, 1, 0.75f), 0, 0.004f);
        k.Decal(Marks.Runs, P(-0.6f, 1.24f, b - 0.02f), Vector3.Back, Vector3.Up, 3.2f, 0.6f, new Color(1, 1, 1, 0.8f), 0, 0.004f);
    }

    /// <summary>A lorry that was hit by the road and burnt out: rust all over, no tyres, no glass, the hoops of its cover standing bare.</summary>
    private static void Downed(Kit k, float w, float d, float h)
    {
        float a = w / 2, b = d / 2;
        k.Push(new Transform3D(Basis.FromEuler(new Vector3(0.05f, 0, 0.035f)), P(0, -0.06f, 0)));
        // Chassis, bonnet and cab at the front, a flat bed behind.
        foreach (var s in new[] { -1f, 1f }) k.Box(P(0, 0.52f, s * 0.42f), P(w - 0.3f, 0.20f, 0.10f), Burnt.Darker(0.55f), 0.01f);
        foreach (var (x, s) in new[] { (a - 0.85f, -1f), (a - 0.85f, 1f), (-a + 1.0f, -1f), (-a + 1.0f, 1f), (-a + 2.0f, 1f) }) Wheel(k, P(x, 0.32f, s * (b - 0.20f)), 0.48f, 0.26f, Burnt.Darker(0.6f), false);
        k.Prism(new Vector2[] { new(a - 1.35f, 0.62f), new(a - 1.35f, 1.30f), new(a - 0.10f, 1.18f), new(a, 1.05f), new(a - 0.02f, 0.62f) }, d - 0.75f, Burnt, 0.05f);
        foreach (var s in new[] { -1f, 1f }) k.Box(P(a - 0.80f, 0.92f, s * (b - 0.22f)), P(1.15f, 0.05f, 0.40f), Burnt.Darker(0.85f), 0.015f);
        k.Box(P(a - 0.02f, 0.86f, 0), P(0.03f, 0.40f, 0.9f), Paints.Grille.Darker(0.45f), 0);
        float cab = a - 2.35f;
        k.Box(P(cab + 0.5f, 0.98f, 0), P(1.02f, 0.62f, d - 0.24f), Burnt.Darker(0.9f), 0.03f);
        foreach (var x in new[] { cab + 0.03f, cab + 0.97f }) foreach (var s in new[] { -1f, 1f }) k.Box(P(x, 1.65f, s * (b - 0.17f)), P(0.07f, 0.80f, 0.07f), Burnt, 0.01f);
        k.Box(P(cab + 0.50f, h - 0.04f, 0.02f), P(1.10f, 0.05f, d - 0.26f), Burnt.Darker(1.1f), 0.02f);
        k.Box(P(cab + 0.02f, 1.62f, 0), P(0.04f, 0.76f, d - 0.34f), Burnt.Darker(0.7f), 0.01f);
        k.Box(P(cab + 0.35f, 1.35f, 0), P(0.12f, 0.35f, d - 0.6f), Burnt.Darker(0.4f), 0.02f);
        // The bed: a floor gone through in places, side boards down to their irons, and the load it was carrying, scorched solid.
        float mid = (-a + cab) / 2, len = cab + a - 0.08f;
        k.Box(P(mid, 0.86f, 0), P(len, 0.08f, d - 0.10f), Burnt.Darker(0.6f), 0.01f);
        foreach (var s in new[] { -1f, 1f }) k.Box(P(mid - 0.2f * s, 1.12f, s * (b - 0.06f)), P(len * (s > 0 ? 0.94f : 0.55f), 0.42f, 0.03f), Paints.Iron.Darker(0.7f), 0.008f);
        for (var i = 0; i < 4; i++)
        {
            float x = -a + 0.10f + i * len / 3.2f, z = b - 0.07f, lean = i == 1 ? 0.22f : 0;
            var hoop = new List<Vector3> { P(x, 0.9f, z), P(x + lean * 0.6f, h - 0.42f, z), P(x + lean, h - 0.08f, z - 0.34f), P(x + lean, h - 0.05f, -z + 0.34f), P(x + lean * 0.6f, h - 0.42f, -z), P(x, 0.9f, -z) };
            if (i == 2) hoop.RemoveRange(3, 3);
            k.Pipe(hoop, 0.024f, Burnt.Darker(0.8f), 0.16f, 6);
        }
        k.Scan("crate-wood", P(-a + 0.75f, 0.90f, -0.45f), P(1.3f, 0.5f, 0.6f), 8, new Color(0.13f, 0.12f, 0.11f));
        k.Scan("crate-wood", P(-a + 0.85f, 0.90f, 0.35f), P(1.3f, 0.52f, 0.7f), -4, new Color(0.11f, 0.10f, 0.10f));
        k.Scan("crate-wood", P(-a + 0.80f, 1.40f, -0.1f), P(1.3f, 0.46f, 0.6f), 27, new Color(0.14f, 0.12f, 0.11f));
        k.Scan("barrel-b", P(-a + 2.15f, 0.90f, -0.5f), null, 0, new Color(0.18f, 0.14f, 0.12f));
        k.Scan("barrel-b", new Transform3D(new Basis(Vector3.Right, 1.57f), P(-a + 2.2f, 1.22f, -0.1f)), null, new Color(0.16f, 0.13f, 0.12f));
        k.Pop();
        // A door off it, and what is left of a tyre.
        k.Push(new Transform3D(Basis.FromEuler(new Vector3(0.06f, 0.5f, 0.05f)), P(cab + 0.4f, 0.06f, b + 0.7f)));
        k.Box(Vector3.Zero, P(0.95f, 0.05f, 0.9f), Burnt, 0.01f);
        k.Pop();
        k.Scan("tyre", new Transform3D(new Basis(Vector3.Right, -1.57f), P(-a - 0.5f, 0.02f, -b - 0.1f)), P(0.9f, 0.9f, 0.24f), new Color(0.28f, 0.27f, 0.27f));
    }

    /// <summary>A yard forklift with a pallet of boxes up on its forks.</summary>
    private static void Stevedore(Kit k, float w, float d, float h)
    {
        float a = w / 2, b = d / 2;
        var paint = new Finish(Stuff.Paint, new Color(0.560f, 0.450f, 0.235f), 0.68f);
        foreach (var s in new[] { -1f, 1f }) { Wheel(k, P(0.22f, 0.32f, s * (b - 0.16f)), 0.32f, 0.26f, paint.Darker(0.8f)); Wheel(k, P(-a + 0.42f, 0.26f, s * (b - 0.18f)), 0.26f, 0.20f, paint.Darker(0.8f)); }
        // Counterweight, body, seat, cage, mast.
        k.Prism(new Vector2[] { new(-a, 0.30f), new(-a, 0.78f), new(-a + 0.10f, 1.0f), new(-a + 0.55f, 1.02f), new(-a + 0.55f, 0.30f) }, d - 0.26f, paint, 0.08f);
        k.Box(P(-0.18f, 0.58f, 0), P(1.15f, 0.50f, d - 0.50f), paint.Darker(0.95f), 0.03f);
        k.Box(P(-a + 0.32f, 1.03f, 0), P(0.42f, 0.02f, d * 0.4f), Paints.Grille.Darker(0.7f), 0);
        k.Box(P(-0.52f, 1.10f, 0), P(0.46f, 0.12f, 0.46f), Chassis, 0.03f);
        k.Box(P(-0.74f, 1.34f, 0), P(0.10f, 0.46f, 0.44f), Chassis, 0.03f);
        k.Box(P(0.16f, 0.98f, 0), P(0.12f, 0.36f, d * 0.5f), Chassis, 0.02f);
        k.Bar(P(0.08f, 1.1f, 0), P(-0.14f, 1.30f, 0), 0.02f, Chassis, 6);
        foreach (var s in new[] { -1f, 1f })
        {
            k.Pipe(new[] { P(0.26f, 0.80f, s * (b - 0.30f)), P(0.10f, h - 0.03f, s * (b - 0.30f)), P(-a + 0.42f, h - 0.03f, s * (b - 0.30f)), P(-a + 0.32f, 1.0f, s * (b - 0.30f)) }, 0.028f, Chassis, 0.10f, 6);
            k.Box(P(0.44f, h / 2 + 0.06f, s * 0.28f), P(0.09f, h - 0.14f, 0.07f), Chassis, 0.008f);
            k.Box(P(0.86f, 0.115f, s * 0.24f), P(0.86f, 0.035f, 0.11f), Chassis, 0.006f);
        }
        for (var i = 0; i < 5; i++) k.Box(P(0.05f - i * 0.19f, h - 0.03f, 0), P(0.03f, 0.025f, d - 0.62f), Chassis, 0.004f);
        k.Box(P(0.50f, 0.48f, 0), P(0.04f, 0.06f, 0.84f), Chassis, 0.008f);
        k.Box(P(0.44f, h - 0.02f, 0), P(0.09f, 0.05f, 0.62f), Chassis, 0.008f);
        k.Push(P(0.92f, 0.13f, 0));
        k.Push(Vector3.Zero, 90);
        Pallet(k, 1.1f, 0.72f);
        k.Pop();
        k.Scan("crate-wood", P(-0.16f, 0.12f, 0), P(1.14f, 0.42f, 0.36f), 90);
        k.Scan("crate-wood", P(0.20f, 0.12f, 0.01f), P(1.14f, 0.42f, 0.36f), 91);
        k.Pop();
        k.Decal(Marks.Runs, P(-a + 0.28f, 0.7f, b - 0.13f), Vector3.Back, Vector3.Up, 0.5f, 0.5f);
    }

    /// <summary>
    /// A cargo lifter on its wheels, nose along +x: a blunt pressed-skin body, two pairs of ducted fans folded in against it, a ramp at the tail. The one thing on
    /// the site that nobody could go and photograph today, so everything about it has to be what an aircraft fitter would expect to find.
    /// </summary>
    private static void Shuttle(Kit k, float w, float d, float h)
    {
        float a = w / 2, b = d / 2;
        // Light alloy: it chalks and streaks, and never rusts.
        var skin = new Finish(Stuff.Dark, new Color(0.435f, 0.440f, 0.428f), 0.50f, 0.25f);
        var dull = skin.Darker(0.86f);
        const float half = 1.12f;
        float mid = 1.62f, top = h - 0.42f - mid;
        var hull = new (float X, float Y, float Half, float Up, float Down, float Square)[]
        {
            (a, 1.30f, 0.05f, 0.05f, 0.05f, 2.2f), (a - 0.10f, 1.32f, 0.34f, 0.26f, 0.26f, 2.2f), (a - 0.45f, 1.38f, 0.66f, 0.52f, 0.46f, 2.3f), (a - 1.0f, 1.46f, 0.90f, 0.80f, 0.66f, 2.5f), (a - 1.7f, 1.56f, 1.04f, 1.16f, 0.84f, 2.8f),
            (a - 2.4f, mid, half, top, 0.94f, 3.2f), (a - 4.4f, mid, half, top + 0.02f, 0.96f, 3.4f), (-a + 4.2f, mid, half, top, 0.94f, 3.4f), (-a + 2.8f, mid + 0.10f, 1.06f, top - 0.10f, 0.78f, 3.0f), (-a + 1.3f, mid + 0.36f, 0.86f, top - 0.40f, 0.52f, 2.6f), (-a + 0.35f, mid + 0.58f, 0.52f, 0.46f, 0.36f, 2.4f), (-a + 0.1f, mid + 0.62f, 0.20f, 0.22f, 0.20f, 2.2f),
        };
        // A point on its skin: how far along, how far round (nought at the +z side, a quarter turn on top), and how far off it.
        Vector3 Skin(float x, float round, float off)
        {
            var i = 0;
            while (i + 2 < hull.Length && hull[i + 1].X > x) i++;
            var (p, q) = (hull[i], hull[i + 1]);
            float t = Mathf.Clamp((x - p.X) / (q.X - p.X), 0, 1), c = Mathf.Cos(round), s = Mathf.Sin(round), n = 2 / Mathf.Lerp(p.Square, q.Square, t), up = s > 0 ? Mathf.Lerp(p.Up, q.Up, t) : Mathf.Lerp(p.Down, q.Down, t);
            return P(x, Mathf.Lerp(p.Y, q.Y, t) + Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), n) * (up + off), Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), n) * (Mathf.Lerp(p.Half, q.Half, t) + off));
        }
        // A piece let into the skin or laid on it, between two stations and two angles in degrees.
        void Piece(float x0, float x1, float r0, float r1, float off, Finish f, float slant = 0, int fine = 8)
        {
            var p = new Vector3[fine + 1, fine + 1];
            for (var i = 0; i <= fine; i++) for (var j = 0; j <= fine; j++) p[i, j] = Skin(Mathf.Lerp(x0, x1, i / (float)fine) - slant * Mathf.Abs(Mathf.Lerp(r0, r1, j / (float)fine) - 90) / 90, Mathf.DegToRad(Mathf.Lerp(r0, r1, j / (float)fine)), off);
            k.Net(p, f, P((x0 + x1) / 2, mid, 0));
        }
        // The hull, open on one side where the door has been slid back: this is what lies between the plates, so it is dark.
        const float doorAft = 1.42f, doorFore = 2.42f, doorLow = 214f, doorHigh = 161f;
        var gap = skin.Darker(0.60f);
        void Hull(float x0, float x1, float r0, float r1)
        {
            var at = hull.Select(q => q.X).Where(x => x < x0 - 0.01f && x > x1 + 0.01f).Prepend(x0).Append(x1).ToArray();
            var round = Mathf.CeilToInt((r1 - r0) / 9f);
            var p = new Vector3[at.Length, round + 1];
            for (var i = 0; i < at.Length; i++) for (var j = 0; j <= round; j++) p[i, j] = Skin(at[i], Mathf.DegToRad(Mathf.Lerp(r0, r1, j / (float)round)), 0);
            k.Net(p, gap, P((x0 + x1) / 2, mid, 0));
        }
        Hull(a, doorFore, 0, 360);
        Hull(doorFore, doorAft, doorLow - 360, doorHigh);
        Hull(doorAft, -a + 0.1f, 0, 360);
        // Plates, each its own shade because each has been off and painted again, with the dark of the joints between.
        var plater = new Random(5);
        float[] rounds = { -38, -10, 16, 42, 68, 90, 112, 138, 161, 188, 214 };
        for (var x = a - 1.95f; x > -a + 1.2f;)
        {
            var l = 0.52f + 0.34f * (float)plater.NextDouble();
            for (var j = 0; j + 1 < rounds.Length; j++)
            {
                if (rounds[j] >= doorHigh && x > doorAft && x - l < doorFore) continue;
                Piece(x - 0.008f, x - l + 0.008f, rounds[j] + 0.4f, rounds[j + 1] - 0.4f, 0.009f, skin.Darker(0.93f + 0.11f * (float)plater.NextDouble() - (plater.NextDouble() < 0.12 ? 0.12f : 0)), 0, 3);
            }
            x -= l;
        }
        // The hold: a deck, quilted walls, seats of webbing let down along the far side, and somebody's load still strapped in.
        k.Box(P(1.75f, 0.86f, 0), P(2.5f, 0.05f, 1.9f), Paints.Tread.Darker(0.7f), 0);
        k.Box(P(1.75f, 1.75f, 0.99f), P(2.5f, 1.8f, 0.04f), Paints.Canvas.Darker(0.55f), 0);
        k.Box(P(1.75f, 2.72f, 0), P(2.5f, 0.04f, 1.7f), Paints.Canvas.Darker(0.45f), 0);
        foreach (var x in new[] { 0.52f, 2.98f }) k.Box(P(x, 1.75f, 0), P(0.04f, 1.9f, 1.95f), Paints.Slate.Darker(0.6f), 0);
        for (var i = 0; i < 4; i++)
        {
            k.Box(P(0.85f + 0.55f * i, 1.28f, 0.72f), P(0.46f, 0.04f, 0.44f), new Finish(Stuff.Cloth, new Color(0.40f, 0.21f, 0.16f), 0.95f), 0.012f);
            k.Box(P(0.85f + 0.55f * i, 1.66f, 0.94f), P(0.44f, 0.62f, 0.03f), new Finish(Stuff.Cloth, new Color(0.37f, 0.19f, 0.15f), 0.95f), 0.012f);
            foreach (var z in new[] { 0.5f }) k.Bar(P(0.64f + 0.55f * i, 0.88f, z), P(0.64f + 0.55f * i, 1.28f, z), 0.014f, Paints.Galvanised, 6);
        }
        k.Scan("crate-tote", P(1.15f, 0.89f, -0.15f), null, 12, new Color(0.36f, 0.38f, 0.33f));
        k.Scan("ammo", P(2.1f, 0.89f, -0.35f), null, 70);
        k.Bar(P(doorFore - 0.05f, 2.20f, -1.02f), P(doorFore - 0.05f, 1.25f, -1.02f), 0.016f, Paints.Ochre, 6);
        // A frame round the opening, a sill worn to metal, a step hung below it, and the door on its rail aft.
        foreach (var x in new[] { doorAft, doorFore }) { var post = new List<Vector3>(); for (var i = 0; i <= 8; i++) post.Add(Skin(x, Mathf.DegToRad(Mathf.Lerp(doorHigh, doorLow, i / 8f)), 0.004f)); k.Pipe(post, 0.028f, skin.Darker(0.7f), 0.03f, 6); }
        k.Bar(Skin(doorAft, Mathf.DegToRad(doorLow), 0.004f), Skin(doorFore, Mathf.DegToRad(doorLow), 0.004f), 0.03f, Paints.Steel, 6);
        k.Bar(Skin(doorFore, Mathf.DegToRad(doorHigh), 0.03f), Skin(doorAft - 1.15f, Mathf.DegToRad(doorHigh), 0.03f), 0.022f, Chassis, 6);
        Piece(doorAft - 0.06f, doorAft - 1.08f, doorHigh + 1, doorLow - 1, 0.055f, skin.Darker(1.04f));
        Piece(doorAft - 0.32f, doorAft - 0.80f, 166, 180, 0.062f, Canopy);
        k.Box(P((doorAft + doorFore) / 2, 0.52f, -1.12f), P(0.62f, 0.03f, 0.20f), Paints.Tread, 0.006f);
        foreach (var x in new[] { -0.28f, 0.28f }) k.Bar(P((doorAft + doorFore) / 2 + x, 0.52f, -1.12f), P((doorAft + doorFore) / 2 + x, 0.92f, -0.98f), 0.012f, Chassis, 5);
        // The nose is another material, as it is on anything with a radar behind it, and has been painted by somebody else.
        k.Loft(new[] { (a + 0.006f, 1.30f, 0.055f, 0.055f, 0.055f, 2.2f), (a - 0.10f, 1.32f, 0.35f, 0.27f, 0.27f, 2.2f), (a - 0.46f, 1.38f, 0.672f, 0.532f, 0.472f, 2.3f) }, skin.Darker(0.62f), 32);
        // Panel lines: frames round it, a stringer along each flank.
        foreach (var x in new[] { a - 2.45f, a - 3.6f, a - 4.9f, -a + 4.4f, -a + 3.1f })
        {
            var hoop = new List<Vector3>();
            for (var j = -3; j <= 19; j++) { float q = Mathf.Pi * j / 16f, c = Mathf.Cos(q), s = Mathf.Sin(q); hoop.Add(P(x, mid + Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 2 / 3.35f) * (s > 0 ? top + 0.002f : 0.94f), Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2 / 3.35f) * (half + 0.002f))); }
            k.Pipe(hoop, 0.009f, skin.Darker(0.55f), 0.02f, 4);
        }
        // The windscreen lies in the skin: a dark surround, five panes in it, and a pair low down to see the ground by.
        Piece(a - 0.86f, a - 1.82f, 36, 144, 0.006f, skin.Darker(0.45f), 0.35f);
        foreach (var (r0, r1) in new[] { (39f, 57f), (59.5f, 78f), (80.5f, 99.5f), (102f, 120.5f), (123f, 141f) }) Piece(a - 0.93f, a - 1.72f, r0, r1, 0.014f, Canopy, 0.35f);
        foreach (var (r0, r1) in new[] { (-24f, 6f), (174f, 204f) }) { Piece(a - 0.72f, a - 1.32f, r0, r1, 0.006f, skin.Darker(0.45f)); Piece(a - 0.77f, a - 1.27f, r0 + 3, r1 - 3, 0.014f, Canopy); }
        // Doublers, hatches and access doors, each in its own shade because each has been off and painted again; a dark walkway along the crown.
        var fitter = new Random(12);
        for (var i = 0; i < 14; i++)
        {
            float x = Mathf.Lerp(-a + 1.5f, a - 2.3f, (float)fitter.NextDouble()), round = 180 * (float)fitter.NextDouble(), l = 0.18f + 0.5f * (float)fitter.NextDouble(), wide = 5 + 13 * (float)fitter.NextDouble();
            Piece(x, x - l, round, round + wide, 0.013f + 0.0004f * i, skin.Darker(0.80f + 0.26f * (float)fitter.NextDouble()));
        }
        foreach (var r in new[] { 58f, 118f }) Piece(a - 2.5f, -a + 2.6f, r, r + 4.5f, 0.019f, Chassis.Darker(1.5f));
        foreach (var r in new[] { 14f, 41f, 139f, 166f }) Piece(a - 1.9f, -a + 1.4f, r, r + 0.7f, 0.020f, skin.Darker(0.55f));
        // Wing box across the back of it, and a fan at each corner: a duct, a hub, blades standing still.
        foreach (var x in new[] { 1.35f, -2.35f })
        {
            k.Box(P(x, h - 0.44f, 0), P(1.15f, 0.22f, d - 2.35f), dull, 0.07f);
            // Two spars run out to each fan, faired, with the pipes in the open between them.
            foreach (var s in new[] { -1f, 1f }) foreach (var o in new[] { -0.42f, 0.42f }) k.Bar(P(x + o, h - 0.45f, s * (b - 1.3f)), P(x + o * 0.75f, h - 0.52f, s * (b - 1.05f)), 0.075f, dull, 10);
            // An engine rides on each, between the fans: an intake behind a screen, a cowl that comes off in halves, a scorched pipe out of the back of it.
            {
                k.Push(P(x, h - 0.30f, 0));
                k.Loft(new[] { (0.72f, 0f, 0.17f, 0.15f, 0.12f, 2.6f), (0.55f, 0f, 0.21f, 0.20f, 0.14f, 2.6f), (-0.25f, 0f, 0.21f, 0.20f, 0.14f, 2.6f), (-0.62f, 0f, 0.13f, 0.13f, 0.11f, 2.2f) }, skin.Darker(0.90f), 18);
                k.Box(P(0.722f, 0.01f, 0), P(0.012f, 0.22f, 0.27f), Paints.Grille.Darker(0.5f), 0);
                k.Bar(P(-0.55f, 0, 0), P(-0.88f, 0.03f, 0), 0.10f, new Finish(Stuff.Dark, new Color(0.24f, 0.215f, 0.20f), 0.7f, 0.3f), 14);
                foreach (var o in new[] { 0.42f, 0.02f, -0.24f }) k.Box(P(o, 0.03f, 0), P(0.014f, 0.35f, 0.432f), skin.Darker(0.55f), 0.004f);
                k.Decal(Marks.Scorch, P(-1.15f, -0.10f, 0), Vector3.Up, Vector3.Right, 0.5f, 1.0f, new Color(1, 1, 1, 0.8f), 0, 0.045f);
                k.Pop();
            }
            foreach (var o in new[] { -0.12f, 0.02f, 0.14f }) k.Pipe(new[] { P(x + o, h - 0.36f, -0.62f), P(x + o, h - 0.31f, -0.36f), P(x + o, h - 0.31f, 0.36f), P(x + o, h - 0.36f, 0.62f) }, 0.014f, o < 0 ? Paints.Rubber : Paints.Galvanised, 0.08f, 5);
            foreach (var s in new[] { -1f, 1f })
            {
                k.Push(P(x, h - 0.78f, s * (b - 0.65f)));
                const float r = 0.66f;
                k.Lathe(new Vector2[] { new(r - 0.10f, 0.02f), new(r - 0.05f, 0), new(r, 0.05f), new(r + 0.01f, 0.34f), new(r - 0.03f, 0.56f), new(r - 0.08f, 0.60f), new(r - 0.12f, 0.54f), new(r - 0.12f, 0.06f) }, dull.Darker(0.80f), 26);
                k.Lathe(new Vector2[] { new(r + 0.004f, 0.42f), new(r - 0.022f, 0.565f), new(r - 0.078f, 0.608f), new(r - 0.124f, 0.55f) }, Paints.Steel.Darker(1.05f), 26);
                k.Lathe(new Vector2[] { new(r + 0.004f, 0.10f), new(r + 0.012f, 0.13f), new(r + 0.013f, 0.16f), new(r + 0.006f, 0.19f) }, skin.Darker(0.5f), 26);
                k.Lathe(new Vector2[] { new(r - 0.12f, 0.05f), new(0, 0.05f) }, Paints.Grille.Darker(0.35f), 20);
                for (var i = 0; i < 7; i++) { k.Push(new Transform3D(new Basis(Vector3.Up, i * Mathf.Tau / 7) * new Basis(Vector3.Right, 0.5f), P(0, 0.34f, 0))); k.Box(P(0.31f, 0, 0), P(0.47f, 0.014f, 0.15f), new Finish(Stuff.Dark, new Color(0.30f, 0.30f, 0.29f), 0.45f), 0); k.Pop(); }
                k.Lathe(new Vector2[] { new(0.12f, 0.12f), new(0.12f, 0.40f), new(0.08f, 0.47f), new(0, 0.49f) }, dull, 12);
                for (var i = 0; i < 3; i++) { k.Push(P(0, 0.17f, 0), i * 60); k.Box(Vector3.Zero, P(1.06f, 0.05f, 0.03f), Chassis, 0); k.Pop(); }
                k.Pop();
            }
        }
        // Tail: two fins leaning out, a plane between them.
        foreach (var s in new[] { -1f, 1f })
        {
            k.Push(new Transform3D(Basis.FromEuler(new Vector3(s * 0.42f, 0, 0)), P(-a + 0.95f, h - 0.85f, s * 0.46f)));
            k.Prism(new Vector2[] { new(-0.55f, 0), new(-0.80f, 1.10f), new(-0.32f, 1.12f), new(0.60f, 0) }, 0.09f, skin, 0.03f);
            k.Box(P(-0.66f, 0.55f, 0), P(0.02f, 0.9f, 0.094f), skin.Darker(0.5f), 0);
            k.Pop();
            // Doors, vents, footsteps, the number and what it says about fans.
            if (s > 0) { k.Box(P(1.9f, 1.62f, half + 0.012f), P(0.95f, 1.35f, 0.02f), skin.Darker(0.94f), 0.01f); k.Box(P(1.9f, 1.98f, half + 0.022f), P(0.34f, 0.28f, 0.015f), Canopy, 0.005f); }
            k.Box(P(-1.0f, 1.45f, s * (half + 0.006f)), P(0.7f, 0.34f, 0.02f), Paints.Grille, 0);
            foreach (var x in s > 0 ? new[] { 0.55f, -0.1f, -2.3f } : new[] { -0.1f, -2.3f }) k.Box(P(x, 1.98f, s * (half + 0.012f)), P(0.30f, 0.24f, 0.015f), Canopy, 0.005f);
            k.Decal(Marks.Tail, P(-2.9f, 1.86f, s * (half - 0.03f)), P(0, 0, s), Vector3.Up, 1.3f, 0.325f, new Color(0.45f, 0.45f, 0.45f, 0.9f), 0, 0.02f);
            k.Decal(Marks.KeepClear, P(1.35f, h - 0.55f, s * (b + 0.022f)), P(0, 0, s), Vector3.Up, 0.7f, 0.175f, null, 0, 0.004f);
            k.Decal(Marks.Runs, P(-0.6f, 1.55f, s * (half + 0.003f)), P(0, 0, s), Vector3.Up, 2.6f, 1.3f, new Color(1, 1, 1, 0.55f), 0, 0.012f);
            k.Decal(Marks.Scorch, P(-1.6f, h - 0.30f, s * 0.4f), Vector3.Up, Vector3.Right, 1.0f, 1.8f, new Color(1, 1, 1, 0.45f), 0, 0.03f);
        }
        foreach (var x in new[] { 3.0f, 0.6f, -3.6f }) k.Decal(Marks.Runs, P(x, mid + top - 0.02f, 0), Vector3.Up, Vector3.Forward, 2.2f, 1.7f, new Color(1, 1, 1, 0.75f), 0, 0.05f);
        k.Decal(Marks.Oil, P(-0.5f, mid + top, -0.3f), Vector3.Up, Vector3.Forward, 1.5f, 1.2f, new Color(1, 1, 1, 0.45f), 0, 0.055f);
        k.Box(P(0.2f, mid + top + 0.008f, -0.62f), P(3.4f, 0.012f, 0.36f), Chassis.Darker(1.5f), 0);
        k.Decal(Marks.NoStep, P(0.4f, mid + top + 0.02f, 0.45f), Vector3.Up, Vector3.Forward, 0.8f, 0.2f, new Color(0.35f, 0.35f, 0.35f), 0, 0.012f);
        k.Box(P(-0.5f, mid + top + 0.02f, 0), P(1.1f, 0.05f, 0.7f), dull, 0.012f);
        k.Box(P(-1.0f, mid + top + 0.05f, 0.1f), P(0.10f, 0.30f, 0.02f), Chassis, 0.005f);
        k.Bar(P(2.4f, mid + top - 0.05f, 0.2f), P(2.2f, mid + top + 0.55f, 0.2f), 0.008f, Chassis, 4);
        // Undercarriage: a pair under the nose, two each side aft, with their doors hanging.
        foreach (var z in new[] { -0.14f, 0.14f }) Wheel(k, P(a - 2.2f, 0.25f, z), 0.25f, 0.16f, Paints.Galvanised);
        k.Bar(P(a - 2.2f, 0.25f, 0), P(a - 2.35f, 0.95f, 0), 0.05f, Paints.Galvanised, 8);
        foreach (var s in new[] { -1f, 1f })
        {
            foreach (var x in new[] { -1.7f, -2.35f }) Wheel(k, P(x, 0.31f, s * 0.92f), 0.31f, 0.24f, Paints.Galvanised);
            k.Bar(P(-2.02f, 0.31f, s * 0.80f), P(-2.0f, 1.0f, s * 0.75f), 0.07f, Paints.Galvanised, 8);
            k.Box(P(-2.02f, 0.72f, s * 1.10f), P(1.5f, 0.52f, 0.03f), dull, 0.01f);
        }
        // The ramp, down on the pad, and its rams.
        k.Push(new Transform3D(new Basis(Vector3.Back, 0.33f), P(-a + 1.55f, 0.44f, 0)));
        k.Box(Vector3.Zero, P(2.5f, 0.07f, 1.5f), Paints.Tread.Darker(0.75f), 0.012f);
        k.Pop();
        k.Box(P(-a + 2.65f, 1.28f, 0), P(0.06f, 1.0f, 1.55f), Chassis.Darker(0.5f), 0);
        foreach (var s in new[] { -1f, 1f }) k.Bar(P(-a + 1.5f, 0.5f, s * 0.70f), P(-a + 2.3f, 1.6f, s * 0.74f), 0.03f, Paints.Galvanised, 6);
    }
}
