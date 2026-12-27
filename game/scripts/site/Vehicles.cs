using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.SiteParts;

/// <summary>What drives about here. None of it has a windscreen: whoever is inside sees by the narrow dark slots, and some of it has nobody inside.</summary>
internal static partial class Parts
{
    private static readonly Finish Char = new(Stuff.Dark, new Color(0.215f, 0.200f, 0.190f), 0.95f);

    /// <summary>A wheel that has no air in it: a broad band of tread carried on curved spokes, and the motor in its hub.</summary>
    private static void Rim(Kit k, Vector3 at, float r, float wide, Finish hub, float side)
    {
        k.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back * side, Vector3.Down * side), at - P(0, 0, side * wide / 2)));
        k.Lathe(new Vector2[] { new(r * 0.80f, 0.01f), new(r * 0.95f, 0), new(r, 0.03f), new(r, wide - 0.03f), new(r * 0.95f, wide), new(r * 0.80f, wide - 0.01f) }, Paints.Rubber, 22);
        for (var i = 0; i < 22; i++) { k.Push(Vector3.Zero, i * 360f / 22); k.Box(P(r, wide * (i % 2 == 0 ? 0.30f : 0.70f), 0), P(0.024f, wide * 0.46f, 0.055f), Paints.Rubber, 0); k.Pop(); }
        k.Lathe(new Vector2[] { new(r * 0.80f, wide - 0.05f), new(0, wide - 0.07f) }, Paints.Black.Darker(0.7f), 18);
        for (var i = 0; i < 9; i++) { k.Push(new Transform3D(new Basis(Vector3.Up, i * Mathf.Tau / 9), P(0, wide - 0.045f, 0))); k.Push(new Transform3D(new Basis(Vector3.Up, 0.5f), P(r * 0.62f, 0, 0))); k.Box(Vector3.Zero, P(r * 0.44f, 0.05f, 0.028f), Paints.Rubber.Darker(1.5f), 0); k.Pop(); k.Pop(); }
        k.Lathe(new Vector2[] { new(r * 0.46f, wide - 0.06f), new(r * 0.46f, wide - 0.025f), new(r * 0.40f, wide), new(r * 0.16f, wide + 0.012f), new(0, wide + 0.012f) }, hub, 18);
        k.Pop();
    }

    /// <summary>A side view with its wheels cut out of it, for a skirt or a body: along the top from tail to nose, then back along the sill.</summary>
    private static Vector2[] Arched(float tail, float nose, float sill, float low, float high, float chamfer, float r, params float[] wheels)
    {
        var p = new List<Vector2> { new(tail, sill + chamfer), new(tail + chamfer * 0.6f, high), new(nose - chamfer * 1.4f, high), new(nose, sill + chamfer), new(nose - chamfer * 0.4f, sill) };
        foreach (var x in wheels.OrderByDescending(x => x))
            for (var i = 0; i <= 6; i++) { var a = Mathf.Lerp(0.18f, Mathf.Pi - 0.18f, i / 6f); p.Add(new Vector2(x + Mathf.Cos(a) * r, Mathf.Max(sill, low + Mathf.Sin(a) * r))); }
        p.Add(new Vector2(tail + chamfer * 0.4f, sill));
        return p.ToArray();
    }

    /// <summary>
    /// The armoured carrier: a low moulded hull on six wheels under deep skirts, a flat gun house that nobody sits in, eyes where windows used to be.
    /// </summary>
    private static void Walker(Kit k, float w, float d, float h)
    {
        float a = w / 2, b = d / 2;
        const float r = 0.50f;
        var paint = new Finish(Stuff.Dark, new Color(0.355f, 0.350f, 0.290f), 0.76f, 0.05f);
        var dull = paint.Darker(0.86f);
        var seam = paint.Darker(0.40f);
        float[] wheels = { a - 0.98f, 0.02f, -a + 0.98f };
        foreach (var x in wheels) foreach (var s in new[] { -1f, 1f }) Rim(k, P(x, r, s * (b - 0.23f)), r, 0.30f, dull.Darker(0.8f), s);
        k.Loft(new[] { (a - 0.02f, 1.02f, 0.02f, 0.01f, 0.01f, 3f), (a - 0.03f, 1.02f, 0.62f, 0.07f, 0.12f, 3.2f), (a - 0.22f, 1.03f, 0.90f, 0.20f, 0.30f, 4.2f), (a - 0.95f, 1.12f, 1.08f, 0.44f, 0.56f, 6f), (a - 1.65f, 1.18f, 1.12f, 0.58f, 0.66f, 7f), (-a + 0.55f, 1.18f, 1.12f, 0.58f, 0.66f, 7f), (-a + 0.10f, 1.16f, 1.02f, 0.48f, 0.50f, 6f), (-a + 0.04f, 1.16f, 0.90f, 0.38f, 0.40f, 5f), (-a + 0.035f, 1.16f, 0.02f, 0.01f, 0.01f, 4f) }, paint, 32);
        // Skirts, in three lengths a side, each unbolted and bolted on again; the cells lie behind them.
        k.Push(Vector3.Zero);
        foreach (var s in new[] { -1f, 1f })
        {
            k.Push(P(0, 0, s * (b - 0.15f)));
            k.Prism(Arched(-a + 0.06f, a - 0.12f, 0.60f, r, 1.46f, 0.30f, r + 0.10f, wheels), 0.26f, dull, 0.05f);
            foreach (var x in new[] { a - 2.02f, -a + 2.02f }) k.Box(P(x, 1.08f, s * 0.004f), P(0.018f, 0.78f, 0.262f), seam, 0);
            foreach (var x in new[] { 1.02f, -1.02f }) { k.Box(P(x, 0.98f, s * 0.127f), P(0.52f, 0.30f, 0.02f), seam, 0.01f); k.Box(P(x, 0.98f, s * 0.134f), P(0.47f, 0.25f, 0.014f), Paints.Grille.Darker(0.7f), 0); }
            k.Decal(Marks.Runs, P(0.2f, 1.05f, s * 0.131f), P(0, 0, s), Vector3.Up, 4.6f, 0.9f, new Color(1, 1, 1, 0.6f), 0, 0.010f);
            k.Decal(Marks.Number(4), P(-a + 0.86f, 1.28f, s * 0.131f), P(0, 0, s), Vector3.Up, 0.26f, 0.26f, new Color(0.75f, 0.74f, 0.68f, 0.7f), 0, 0.012f);
            k.Pop();
            // Its eyes: a slot on each cheek of the nose, one in each flank, two behind.
            k.Push(new Transform3D(new Basis(Vector3.Up, -s * 0.42f) * new Basis(Vector3.Back, 0.32f), P(a - 0.50f, 1.375f, s * 0.60f)));
            k.Box(Vector3.Zero, P(0.10f, 0.13f, 0.46f), seam, 0.02f);
            k.Box(P(0.045f, 0.012f, 0), P(0.02f, 0.065f, 0.40f), DarkGlass, 0);
            k.Pop();
            k.Box(P(0.9f, 1.62f, s * 1.10f), P(0.34f, 0.10f, 0.06f), seam, 0.015f);
            k.Box(P(-a + 0.05f, 1.34f, s * 0.62f), P(0.05f, 0.09f, 0.22f), DarkGlass, 0.01f);
        }
        k.Pop();
        k.Box(P(-a + 0.045f, 1.05f, 0), P(0.05f, 0.80f, 0.98f), dull, 0.04f);
        k.Box(P(-a + 0.02f, 1.05f, 0.34f), P(0.03f, 0.16f, 0.05f), Chassis, 0.008f);
        k.Box(P(a - 0.10f, 0.78f, 0), P(0.12f, 0.12f, 1.1f), Chassis, 0.02f);
        // The deck: hatch covers let in flush, the cooler for the cells, a rail to hang kit on and the kit that hangs there.
        const float deck = 1.765f;
        foreach (var z in new[] { -0.52f, 0.52f }) k.Lathe(new Vector2[] { new(0.31f, 0), new(0.31f, 0.02f), new(0.28f, 0.035f), new(0, 0.04f) }, dull, 22, P(-a + 1.05f, deck - 0.01f, z));
        k.Box(P(-a + 1.75f, deck, 0), P(0.50f, 0.03f, 1.55f), seam, 0.01f);
        k.Box(P(-a + 1.75f, deck + 0.012f, 0), P(0.44f, 0.02f, 1.49f), Paints.Grille.Darker(0.7f), 0);
        k.Decal(Marks.Runs, P(a - 1.5f, deck + 0.004f, 0), Vector3.Up, Vector3.Right, 1.9f, 1.3f, new Color(1, 1, 1, 0.6f), 0, 0.02f);
        k.Push(P(-a + 0.42f, deck - 0.06f, 0));
        k.Block(P(0, 0, -0.35f), P(0.42f, 0.24f, 0.80f), Paints.Canvas, 0.09f);
        k.Block(P(0, 0, 0.48f), P(0.42f, 0.20f, 0.62f), Paints.Canvas.Darker(0.85f), 0.08f);
        k.Pop();
        // The gun house: a flat slab of a thing on its ring, the barrel in a thick jacket, a panning head beside it.
        k.Lathe(new Vector2[] { new(0.66f, 0), new(0.66f, 0.05f), new(0.60f, 0.07f), new(0, 0.07f) }, seam, 28, P(0.35f, deck - 0.01f, 0));
        k.Push(P(0.35f, deck + 0.05f, 0), 9);
        k.Loft(new[] { (0.80f, 0.15f, 0.26f, 0.05f, 0.09f, 4f), (0.55f, 0.16f, 0.46f, 0.13f, 0.14f, 5f), (-0.35f, 0.17f, 0.58f, 0.17f, 0.16f, 6f), (-0.72f, 0.17f, 0.48f, 0.13f, 0.13f, 5f) }, paint.Darker(0.97f), 26);
        k.Bar(P(0.66f, 0.16f, 0), P(1.42f, 0.17f, 0), 0.062f, dull, 14);
        k.Bar(P(1.40f, 0.17f, 0), P(1.95f, 0.175f, 0), 0.034f, Chassis, 12);
        k.Bar(P(-0.35f, 0.30f, 0.34f), P(-0.35f, 0.40f, 0.34f), 0.08f, seam, 14);
        k.Lathe(new Vector2[] { new(0.105f, 0), new(0.115f, 0.03f), new(0.115f, 0.10f), new(0.08f, 0.145f), new(0, 0.155f) }, Chassis, 18, P(-0.35f, 0.38f, 0.34f));
        k.Box(P(-0.245f, 0.445f, 0.34f), P(0.03f, 0.06f, 0.10f), DarkGlass, 0.004f);
        k.Box(P(0.05f, 0.33f, -0.24f), P(0.62f, 0.05f, 0.42f), dull, 0.02f);
        k.Pop();
        k.Bar(P(-a + 0.70f, deck, 0.92f), P(-a + 0.62f, deck + 1.15f, 0.94f), 0.007f, Chassis, 4);
    }

    /// <summary>The runabout: a closed cell of a cab at the front and a flat bed behind it with whatever was thrown on.</summary>
    private static void Skiff(Kit k, float w, float d, float h)
    {
        var paint = new Finish(Stuff.Dark, new Color(0.455f, 0.445f, 0.375f), 0.70f, 0.05f);
        Hauler(k, w, d, h, paint, 0.41f, false);
        float a = w / 2;
        k.Push(P(-a + 0.62f, 0.86f, 0));
        Case(k, P(0.02f, 0, -0.42f), P(0.86f, 0.40f, 0.62f), 2, Composite[2]);
        Case(k, P(0.06f, 0.40f, -0.40f), P(0.80f, 0.30f, 0.56f), -5, Composite[0]);
        Keg(k, P(-0.14f, 0, 0.36f), 0.24f, 0.62f, Composite[3]);
        Keg(k, P(0.38f, 0, 0.42f), 0.24f, 0.62f, Composite[1]);
        k.Pop();
        k.Push(new Transform3D(new Basis(Vector3.Back, Mathf.Pi / 2), P(-0.10f, 1.02f, 0)));
        k.Lathe(new Vector2[] { new(0.17f, 0), new(0.20f, 0.03f), new(0.20f, 0.15f), new(0.17f, 0.18f), new(0, 0.18f) }, Paints.Canvas, 14);
        k.Pop();
    }

    private static void Hauler(Kit k, float w, float d, float h, Finish paint, float r, bool burnt)
    {
        float a = w / 2, b = d / 2, front = a - r - 0.36f, rear = -a + r + 0.34f, floor = r * 2 + 0.02f;
        var dull = paint.Darker(0.84f);
        var seam = burnt ? Char.Darker(0.55f) : paint.Darker(0.38f);
        foreach (var x in new[] { front, rear })
        foreach (var s in new[] { -1f, 1f })
        {
            if (!burnt) Rim(k, P(x, r, s * (b - 0.17f)), r, 0.27f, dull.Darker(0.8f), s);
            else if (x > 0 || s > 0) k.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), P(x, r * 0.62f, s * (b - 0.20f) - 0.10f)));
            if (burnt && (x > 0 || s > 0)) { k.Lathe(new Vector2[] { new(r * 0.66f, 0), new(r * 0.70f, 0.02f), new(r * 0.70f, 0.18f), new(r * 0.60f, 0.20f), new(r * 0.45f, 0.10f), new(0, 0.10f) }, Paints.Iron.Darker(0.6f), 16); k.Pop(); }
        }
        // A sled of a chassis with the cells in it, arches over the wheels.
        k.Box(P(0, r + 0.02f, 0), P(w - 0.30f, 0.26f, d * 0.52f), Chassis, 0.03f);
        foreach (var s in new[] { -1f, 1f })
        {
            k.Push(P(0, 0, s * (b - 0.13f)));
            // Never thinner over a wheel than its own rounded edge, or there would be no face left to draw.
            k.Prism(Arched(-a + 0.03f, a - 0.05f, r - 0.02f, r, floor + 0.17f, 0.20f, r + 0.05f, front, rear), 0.24f, dull, 0.018f);
            k.Pop();
        }
        // The cab, one moulding from bumper to roof. What looks out of it is a slot a hand high, round three sides.
        float back = a - w * 0.40f, mid = (floor + h) / 2 - 0.04f, up = h - 0.03f - mid, down = mid - floor + 0.06f;
        var cab = new[] { (a - 0.02f, mid - 0.22f, 0.02f, 0.01f, 0.01f, 4f), (a - 0.03f, mid - 0.22f, b - 0.34f, up * 0.40f, down * 0.55f, 4f), (a - 0.14f, mid - 0.14f, b - 0.20f, up * 0.70f, down * 0.80f, 5f), (a - 0.55f, mid - 0.02f, b - 0.10f, up * 0.98f, down, 6f), (a - 0.85f, mid, b - 0.09f, up, down, 7f), (back + 0.14f, mid, b - 0.09f, up, down, 7f), (back, mid, b - 0.15f, up * 0.92f, down * 0.96f, 6f), (back - 0.005f, mid, 0.02f, 0.01f, 0.01f, 5f) };
        k.Loft(cab, paint, 34);
        k.Push(new Transform3D(new Basis(Vector3.Up, -Mathf.Pi / 2), P(back, mid, 0)));
        k.Box(Vector3.Zero, P(d - 0.42f, up + down - 0.20f, 0.05f), dull, 0.03f);
        k.Pop();
        if (burnt)
        {
            // The roof has gone in over the near corner, and what shows is black.
            k.Box(P(a - 0.62f, mid + up * 0.46f, 0), P(0.72f, 0.16f, d - 0.24f), Char.Darker(0.35f), 0.03f);
        }
        else
        {
            var eye = mid + up * 0.36f;
            k.Push(new Transform3D(new Basis(Vector3.Back, 0.34f), P(a - 0.24f, eye, 0)));
            k.Box(P(-0.03f, 0, 0), P(0.12f, 0.19f, d - 0.66f), seam, 0.03f);
            k.Box(P(0.025f, 0, 0), P(0.02f, 0.10f, d - 0.76f), DarkGlass, 0);
            k.Pop();
        }
        foreach (var s in new[] { -1f, 1f })
        {
            var z = s * (b - 0.088f);
            float x0 = back + 0.20f, x1 = a - 0.70f;
            k.Box(P((x0 + x1) / 2, mid - 0.03f, z), P(x1 - x0, (up + down) * 0.80f, 0.02f), seam, 0.06f);
            k.Box(P((x0 + x1) / 2, mid - 0.03f, z + s * 0.004f), P(x1 - x0 - 0.024f, (up + down) * 0.80f - 0.024f, 0.022f), burnt ? paint.Darker(0.85f) : paint.Darker(1.02f), 0.05f);
            if (!burnt) k.Box(P(x1 - 0.22f, mid + up * 0.36f, z + s * 0.012f), P(0.26f, 0.09f, 0.012f), DarkGlass, 0);
            k.Box(P(x0 + 0.10f, mid + 0.02f, z + s * 0.018f), P(0.13f, 0.035f, 0.014f), seam, 0.004f);
            if (!burnt) k.Box(P(a - 0.075f, mid - 0.26f, s * (b - 0.52f)), P(0.05f, 0.05f, 0.22f), new Finish(Stuff.Dark, new Color(0.60f, 0.60f, 0.58f), 0.25f, 0.2f), 0.012f);
            k.Decal(Marks.Runs, P((x0 + x1) / 2, mid - 0.05f, z), P(0, 0, s), Vector3.Up, x1 - x0 + 0.2f, up + down, new Color(1, 1, 1, 0.6f), 0, 0.022f);
        }
        if (!burnt)
        {
            k.Lathe(new Vector2[] { new(0.12f, 0), new(0.12f, 0.05f), new(0.08f, 0.09f), new(0, 0.10f) }, Chassis, 18, P(a - 0.95f, h - 0.045f, 0));
            k.Decal(Marks.Runs, P((back + a) / 2 - 0.1f, h - 0.03f, 0), Vector3.Up, Vector3.Right, 1.2f, 1.1f, new Color(1, 1, 1, 0.6f), 0, 0.012f);
        }
        // The bed: a flat tray with a low lip.
        float len = back + a - 0.10f, bed = -a + 0.05f + len / 2;
        k.Box(P(bed, floor, 0), P(len, 0.07f, d - 0.10f), dull.Darker(0.9f), 0.02f);
        foreach (var s in new[] { -1f, 1f }) k.Box(P(bed, floor + 0.09f, s * (b - 0.07f)), P(len, 0.16f, 0.05f), paint, 0.02f);
        k.Box(P(-a + 0.06f, floor + 0.09f, 0), P(0.05f, 0.16f, d - 0.16f), paint, 0.02f);
    }

    /// <summary>The lorry that did not get away: the same make, twice the size, burnt down on its hubs with its load of flasks still in the cradles.</summary>
    private static void Downed(Kit k, float w, float d, float h)
    {
        float a = w / 2, b = d / 2;
        k.Decal(Marks.Scorch, P(0, 0.02f, 0), Vector3.Up, Vector3.Right, d * 2.2f, w * 1.3f, new Color(1, 1, 1, 0.9f), 0, 0.02f);
        k.Push(new Transform3D(new Basis(Vector3.Right, 0.035f) * new Basis(Vector3.Back, 0.02f), P(0, -0.06f, 0)));
        // Paint blistered to rust colour on what is iron, to a dead grey on what was moulded.
        Hauler(k, w, d, h, new Finish(Stuff.Dark, new Color(0.330f, 0.295f, 0.265f), 0.95f), 0.50f, true);
        for (var i = 0; i < 3; i++)
        {
            var z = -0.70f + 0.70f * i;
            k.Push(new Transform3D(new Basis(Vector3.Down, Vector3.Right, Vector3.Back), P(-a + 0.22f, 1.44f, z)));
            const float r = 0.33f;
            var l = i == 1 ? 2.35f : 2.75f;
            k.Lathe(new Vector2[] { new(0, 0), new(r * 0.6f, 0.05f), new(r * 0.92f, 0.16f), new(r, 0.30f), new(r, l - 0.30f), new(r * 0.92f, l - 0.16f), new(r * 0.6f, l - 0.05f), new(0, l) }, i == 1 ? Paints.Iron.Darker(0.80f) : Burnt.Darker(0.75f + 0.1f * i), 20);
            k.Pop();
            foreach (var x in new[] { -a + 0.75f, -a + 2.15f }) k.Box(P(x, 1.15f, z), P(0.10f, 0.20f, 0.62f), Paints.Iron.Darker(0.6f), 0.01f);
        }
        k.Push(new Transform3D(new Basis(Vector3.Down, Vector3.Right, Vector3.Back) * new Basis(Vector3.Right, 0.06f), P(-a + 0.4f, 1.98f - 0.02f, -0.34f)));
        k.Lathe(new Vector2[] { new(0, 0), new(0.16f, 0.05f), new(0.24f, 0.18f), new(0.24f, 1.9f), new(0.16f, 2.03f), new(0, 2.08f) }, Burnt.Darker(0.6f), 18);
        k.Pop();
        k.Pop();
        // A door off it.
        k.Push(new Transform3D(Basis.FromEuler(new Vector3(0.05f, 0.5f, 0.04f)), P(a - 1.6f, 0.06f, b + 0.65f)));
        k.Box(Vector3.Zero, P(1.05f, 0.05f, 0.85f), Burnt.Darker(0.8f), 0.02f);
        k.Pop();
    }

    /// <summary>The yard's lifter, that goes about by itself: a low heavy body, a pair of flat masts, a head on top that turns to look.</summary>
    private static void Stevedore(Kit k, float w, float d, float h)
    {
        float a = w / 2, b = d / 2;
        var paint = new Finish(Stuff.Dark, new Color(0.465f, 0.400f, 0.255f), 0.70f);
        var seam = paint.Darker(0.36f);
        foreach (var s in new[] { -1f, 1f }) { Rim(k, P(0.12f, 0.30f, s * (b - 0.14f)), 0.30f, 0.22f, Chassis, s); Rim(k, P(-a + 0.36f, 0.24f, s * (b - 0.16f)), 0.24f, 0.18f, Chassis, s); }
        k.Loft(new[] { (0.36f, 0.52f, b - 0.32f, 0.20f, 0.30f, 5f), (0.24f, 0.56f, b - 0.27f, 0.34f, 0.36f, 6f), (-0.45f, 0.60f, b - 0.27f, 0.44f, 0.40f, 6f), (-a + 0.30f, 0.62f, b - 0.10f, 0.50f, 0.36f, 5f), (-a + 0.06f, 0.60f, b - 0.18f, 0.38f, 0.28f, 4f), (-a + 0.01f, 0.60f, b - 0.34f, 0.22f, 0.18f, 3.4f) }, paint, 28);
        k.Box(P(-a + 0.62f, 1.105f, 0), P(0.44f, 0.02f, d * 0.42f), Paints.Grille.Darker(0.7f), 0.004f);
        k.Box(P(-0.28f, 0.74f, 0), P(0.018f, 0.62f, d - 0.50f), seam, 0.04f);
        foreach (var s in new[] { -1f, 1f })
        {
            k.Box(P(0.46f, h / 2 - 0.02f, s * 0.36f), P(0.17f, h - 0.16f, 0.10f), paint.Darker(0.80f), 0.02f);
            k.Box(P(0.555f, h / 2 - 0.02f, s * 0.36f), P(0.02f, h - 0.26f, 0.05f), Paints.Steel, 0);
            k.Box(P(0.92f, 0.115f, s * 0.26f), P(0.74f, 0.045f, 0.13f), Chassis, 0.012f);
            k.Box(P(-a + 0.02f, 0.76f, s * 0.26f), P(0.03f, 0.05f, 0.16f), DarkGlass, 0.004f);
        }
        k.Box(P(0.46f, h - 0.14f, 0), P(0.15f, 0.12f, 0.80f), paint.Darker(0.80f), 0.02f);
        k.Box(P(0.57f, 0.44f, 0), P(0.05f, 0.30f, 0.86f), Chassis, 0.012f);
        k.Lathe(new Vector2[] { new(0.10f, 0), new(0.125f, 0.03f), new(0.125f, 0.10f), new(0.09f, 0.14f), new(0, 0.15f) }, Chassis, 18, P(0.46f, h - 0.09f, 0));
        k.Lathe(new Vector2[] { new(0.127f, 0.045f), new(0.127f, 0.085f) }, DarkGlass, 18, P(0.46f, h - 0.09f, 0));
        k.Push(P(0.94f, 0.14f, 0));
        Case(k, P(0, 0, -0.27f), P(0.66f, 0.44f, 0.52f), 0, Composite[0]);
        Case(k, P(0, 0, 0.27f), P(0.66f, 0.44f, 0.52f), 180, Composite[2]);
        Case(k, P(0, 0.44f, 0.02f), P(0.62f, 0.36f, 0.80f), 3, Composite[1]);
        k.Pop();
        k.Decal(Marks.Runs, P(-0.5f, 0.66f, b - 0.27f), Vector3.Back, Vector3.Up, 0.9f, 0.6f, new Color(1, 1, 1, 0.7f), 0, 0.03f);
    }
}
