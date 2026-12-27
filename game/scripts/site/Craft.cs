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
    private static readonly Finish Board = new(Stuff.Dark, new Color(0.375f, 0.370f, 0.345f), 0.8f);
    private static readonly Finish Burnt = new(Stuff.Dark, new Color(0.285f, 0.205f, 0.160f), 0.95f);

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

    /// <summary>A half-height steel box of the kind tools are sent out in, as big as a small shed.</summary>
    private static void TallCrate(Kit k, float w, float d, float h, Random rng) => Container(k, w, d, h, rng, rng.Next(5));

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
                at.X -= broken * gone * 0.4f * Mathf.Clamp(1 - from / 0.3f, 0, 1);
                at.Y -= gone * 0.5f;
            }
            p[i, j] = at;
        }
        k.Net(p, f, P(0, h * 0.3f, 0), longwise: true);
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

    /// <summary>A reel of armoured cable, half of it gone.</summary>
    private static void Coil(Kit k, float w, float d, float h)
    {
        var r = h / 2;
        k.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), P(0, r, -d / 2)));
        foreach (var y in new[] { 0f, d - 0.07f })
        {
            k.Lathe(new Vector2[] { new(0.06f, 0), new(r, 0), new(r, 0.07f), new(0.06f, 0.07f) }, Board, 26, P(0, y, 0));
            for (var i = 0; i < 6; i++) { k.Push(P(0, y + (y > 0 ? 0.072f : -0.002f), 0), i * 60); k.Box(P(r * 0.5f, 0, 0), P(r * 0.8f, 0.012f, 0.10f), Board.Darker(0.8f), 0.002f); k.Pop(); }
        }
        var turns = Mathf.RoundToInt((d - 0.16f) / 0.075f);
        for (var i = 0; i < turns; i++) k.Lathe(new Vector2[] { new(r * 0.70f, 0), new(r * 0.75f, 0.018f), new(r * 0.75f, 0.052f), new(r * 0.70f, 0.07f) }, Paints.Rubber, 20, P(0, 0.08f + i * (d - 0.16f) / turns, 0));
        k.Pop();
        k.Pipe(new[] { P(r * 0.6f, 0.4f, 0.1f), P(r + 0.1f, 0.03f, 0.12f), P(r + 0.5f, 0.03f, 0.3f), P(r + 0.8f, 0.03f, 0.1f) }, 0.03f, Paints.Rubber, 0.2f, 6);
    }

    // Plant ------------------------------------------------------------------------------------------------------------------------------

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

}
