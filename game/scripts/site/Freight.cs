using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.SiteParts;

/// <summary>What is stored and what is stood about: moulded, lidded, stackable, scuffed. And as much of it round as will stand up.</summary>
internal static partial class Parts
{
    /// <summary>The colours cases are moulded in: nothing that anybody chose.</summary>
    private static readonly Finish[] Composite =
    {
        new(Stuff.Dark, new Color(0.375f, 0.380f, 0.325f), 0.72f), new(Stuff.Dark, new Color(0.465f, 0.455f, 0.415f), 0.72f), new(Stuff.Dark, new Color(0.330f, 0.340f, 0.340f), 0.70f), new(Stuff.Dark, new Color(0.405f, 0.385f, 0.345f), 0.74f),
    };

    /// <summary>A moulded case: round-shouldered, its lid a shade off from the body, two latches in front, a grip let into either end, ribs so that the next one sits on it.</summary>
    public static void Case(Kit k, Vector3 foot, Vector3 size, float turn, Finish f)
    {
        k.Push(foot, turn);
        float lid = size.Y * 0.68f, e = Mathf.Min(0.045f, size.Y * 0.12f);
        var seam = f.Darker(0.42f);
        k.Box(P(0, size.Y * 0.5f, 0), P(size.X - 0.035f, size.Y - 0.03f, size.Z - 0.035f), seam, 0.01f);
        k.Box(P(0, lid * 0.5f, 0), P(size.X - 0.01f, lid - 0.012f, size.Z - 0.01f), f, e);
        k.Box(P(0, (lid + size.Y) * 0.5f, 0), P(size.X, size.Y - lid - 0.012f, size.Z), f.Darker(1.05f), e);
        foreach (var x in new[] { -0.30f, 0, 0.30f }) k.Box(P(size.X * x, size.Y - 0.004f, 0), P(size.X * 0.14f, 0.02f, size.Z * 0.72f), f.Darker(0.94f), 0.008f);
        foreach (var s in new[] { -1f, 1f })
        {
            foreach (var x in new[] { -0.27f, 0.27f }) k.Box(P(size.X * x, lid, s * (size.Z / 2 - 0.002f)), P(0.06f, 0.085f, 0.018f), Chassis, 0.005f);
            k.Box(P(s * (size.X / 2 - 0.004f), lid * 0.60f, 0), P(0.006f, lid * 0.30f, size.Z * 0.42f), seam, 0);
        }
        k.Pop();
    }

    /// <summary>A keg: pressed composite with two rolling hoops and a dished head.</summary>
    private static void Keg(Kit k, Vector3 foot, float r, float h, Finish f)
    {
        k.Lathe(new Vector2[]
        {
            new(r * 0.88f, 0), new(r * 0.935f, h * 0.012f), new(r * 0.95f, h * 0.04f), new(r * 0.95f, h * 0.295f), new(r * 0.962f, h * 0.302f), new(r, h * 0.318f), new(r, h * 0.342f), new(r * 0.962f, h * 0.358f), new(r * 0.95f, h * 0.365f),
            new(r * 0.95f, h * 0.635f), new(r * 0.962f, h * 0.642f), new(r, h * 0.658f), new(r, h * 0.682f), new(r * 0.962f, h * 0.698f), new(r * 0.95f, h * 0.705f), new(r * 0.95f, h * 0.945f),
            new(r * 0.965f, h * 0.965f), new(r * 0.955f, h * 0.992f), new(r * 0.90f, h), new(r * 0.84f, h * 0.99f), new(r * 0.81f, h * 0.960f), new(r * 0.45f, h * 0.972f), new(0, h * 0.975f),
        }, f, 28, foot, 0);
        // What is in it, on a label somebody has written over.
        var turn = (foot.X * 37 + foot.Z * 91) % 6.28f;
        var n = P(Mathf.Cos(turn), 0, Mathf.Sin(turn));
        k.Decal(Marks.Paper((int)(Mathf.Abs(foot.X) * 40)), foot + n * r * 0.951f + Vector3.Up * h * 0.50f, n, Vector3.Up, r * 0.34f, r * 0.46f, new Color(0.62f, 0.60f, 0.55f), 0, r * 0.018f);
        k.Drum(foot + P(r * 0.42f, h * 0.965f, 0), r * 0.13f, h * 0.035f, Chassis, 12, 0.006f);
    }

    private static void Skid(Kit k, float w, float d)
    {
        foreach (var z in new[] { -0.36f, 0, 0.36f }) k.Box(P(0, 0.045f, z * d), P(w, 0.09f, d * 0.13f), Chassis.Darker(1.2f), 0.015f);
        k.Box(P(0, 0.105f, 0), P(w, 0.035f, d), Composite[2].Darker(0.85f), 0.012f);
    }

    /// <summary>Stores on a skid: cases, or kegs, or a ball of something under pressure in its frame, or whatever it is under a net.</summary>
    private static void Crate(Kit k, float w, float d, float h, Random rng)
    {
        const float foot = 0.125f;
        var pick = rng.NextDouble();
        // Under a cover it would only come out through the folds.
        if (pick >= 0.20) Skid(k, w - 0.03f, d - 0.03f);
        if (pick < 0.20)
        {
            Tarp(k, w, d, h, Paints.Canvas with { Tint = rng.NextDouble() < 0.5 ? new Color(0.400f, 0.383f, 0.330f) : new Color(0.325f, 0.340f, 0.295f) }, rng.Next(999));
            return;
        }
        if (pick < 0.40 && Mathf.Abs(w - d) < 0.25f)
        {
            Ball(k, w, d, h, foot);
            return;
        }
        if (pick < 0.62)
        {
            int kx = Mathf.Max(1, Mathf.RoundToInt(w / 0.62f)), kz = Mathf.Max(1, Mathf.RoundToInt(d / 0.62f));
            var r = Mathf.Min(w / kx, d / kz) / 2 - 0.008f;
            var kind = Composite[rng.Next(4)];
            for (var i = 0; i < kx; i++)
            for (var j = 0; j < kz; j++)
                Keg(k, P(-w / 2 + w * (i + 0.5f) / kx, foot, -d / 2 + d * (j + 0.5f) / kz), r, h - foot - 0.01f, (rng.NextDouble() < 0.18 ? Composite[rng.Next(4)] : kind).Darker(0.95f + 0.1f * (float)rng.NextDouble()));
            // A band round the lot.
            k.Box(P(0, h * 0.62f, d / 2 - 0.02f), P(w * 0.62f, 0.035f, 0.012f), Chassis, 0);
            k.Box(P(0, h * 0.62f, -d / 2 + 0.02f), P(w * 0.62f, 0.035f, 0.012f), Chassis, 0);
            return;
        }
        var turned = w < d;
        if (turned) { k.Push(Vector3.Zero, 90); (w, d) = (d, w); }
        int nx = Mathf.Max(1, Mathf.RoundToInt(w / 0.78f)), nz = Mathf.Max(1, Mathf.RoundToInt(d / 0.62f)), ny = Mathf.Max(1, Mathf.RoundToInt((h - foot) / 0.42f));
        var most = Composite[rng.Next(4)];
        for (var c = 0; c < ny; c++)
        for (var a = 0; a < nx; a++)
        for (var b = 0; b < nz; b++)
        {
            var size = P(w / nx - 0.012f, (h - foot) / ny, d / nz - 0.012f);
            var at = P(-w / 2 + w * (a + 0.5f) / nx + J(0.008f), foot + size.Y * c, -d / 2 + d * (b + 0.5f) / nz + J(0.008f));
            Case(k, at, size, (rng.NextDouble() < 0.5 ? 180 : 0) + J(1.2f), (rng.NextDouble() < 0.25 ? Composite[rng.Next(4)] : most).Darker(0.95f + 0.10f * (float)rng.NextDouble()));
        }
        foreach (var x in new[] { -w * 0.24f, w * 0.26f }) k.Pipe(new[] { P(x, foot, -d / 2 - 0.004f), P(x, h + 0.012f, -d / 2 - 0.004f), P(x, h + 0.012f, d / 2 + 0.004f), P(x, foot, d / 2 + 0.004f) }, 0.010f, Paints.Rubber, 0.03f, 4);
        if (turned) k.Pop();
        float J(float by) => by * 2 * ((float)rng.NextDouble() - 0.5f);
    }

    /// <summary>A pressure ball in a frame of tubes, with what it feeds clipped to a corner post.</summary>
    private static void Ball(Kit k, float w, float d, float h, float foot)
    {
        float r = Mathf.Min(Mathf.Min(w, d) / 2 - 0.05f, (h - foot) / 2 - 0.01f), y = foot + r + 0.01f;
        var shell = Composite[1].Darker(1.08f);
        Round(k, P(0, y, 0), r, shell, 24);
        k.Lathe(new Vector2[] { new(r + 0.001f, y - 0.05f), new(r + 0.022f, y - 0.045f), new(r + 0.022f, y + 0.045f), new(r + 0.001f, y + 0.05f) }, Chassis.Darker(1.3f), 24);
        k.Drum(P(0, y + r - 0.02f, 0), 0.10f, 0.06f, Chassis, 12, 0.008f);
        float x = w / 2 - 0.05f, z = d / 2 - 0.05f;
        foreach (var s in new[] { -1f, 1f })
        foreach (var t in new[] { -1f, 1f })
        {
            k.Bar(P(s * x, foot, t * z), P(s * x, h - 0.03f, t * z), 0.030f, Composite[2], 8);
            k.Bar(P(s * x, y, t * z), P(s * r * 0.70f, y, t * r * 0.70f), 0.022f, Composite[2], 6);
        }
        foreach (var u in new[] { h - 0.03f, y })
        {
            foreach (var t in new[] { -1f, 1f }) { k.Bar(P(-x, u, t * z), P(x, u, t * z), 0.024f, Composite[2], 8); k.Bar(P(t * x, u, -z), P(t * x, u, z), 0.024f, Composite[2], 8); }
            if (u == y) break;
        }
        // Low down it is boxed in: a skirt of sheet from post to post.
        foreach (var t in new[] { -1f, 1f }) { k.Box(P(0, foot + 0.25f, t * z), P(w - 0.12f, 0.48f, 0.02f), Composite[0], 0.006f); k.Box(P(t * x, foot + 0.25f, 0), P(0.02f, 0.48f, d - 0.12f), Composite[0], 0.006f); }
        k.Decal(Marks.Flame, P(0, foot + 0.20f, z + 0.011f), Vector3.Back, Vector3.Up, 0.22f, 0.22f, null, 0, 0.004f);
    }

    /// <summary>A ball, shaded as one.</summary>
    private static void Round(Kit k, Vector3 middle, float r, Finish f, int sides = 28, float from = -Mathf.Pi / 2)
    {
        var up = sides / 2;
        var p = new Vector3[up + 1, sides + 1];
        for (var i = 0; i <= up; i++)
        for (var j = 0; j <= sides; j++)
        {
            float a = Mathf.Lerp(from, Mathf.Pi / 2, i / (float)up), b = Mathf.Tau * j / sides;
            p[i, j] = middle + P(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(a), Mathf.Cos(a) * Mathf.Sin(b)) * r;
        }
        k.Net(p, f, middle, true);
    }

    /// <summary>Whose it is: no two that stand near each other have the same number on them.</summary>
    private static int Coded(Prop p) => Math.Max(0, Array.IndexOf(new[] { "container-stack", "container-west", "container-north", "", "container-far" }, p.Id));

    /// <summary>
    /// A freight container: a shell moulded in one piece with its long edges rounded over, broad flat pads down its sides, a cast lock at every corner by which it
    /// is lifted and pinned to the next, and one great door with a wheel to it.
    /// </summary>
    private static void Container(Kit k, float w, float d, float h, Random rng, int which, int code)
    {
        var paint = new Finish(Stuff.Dark, Freight[(rng.Next(5) + which) % 5], 0.72f, 0.04f);
        var seam = paint.Darker(0.45f);
        float a = w / 2, b = d / 2;
        const float inset = 0.035f, curve = 0.20f;
        Vector2[] Rounded(float half, float low, float high, float c)
        {
            var p = new List<Vector2>();
            foreach (var (x, y, q) in new[] { (half - c, high - c, 0), (-half + c, high - c, 1), (-half + c, low + c, 2), (half - c, low + c, 3) })
                for (var i = 0; i <= 4; i++) { var t = Mathf.Pi / 2 * (q + i / 4f); p.Add(new Vector2(x + Mathf.Cos(t) * c, y + Mathf.Sin(t) * c)); }
            return p.ToArray();
        }
        Along(k, Rounded(b - inset, 0.05f, h - inset, curve), 0, w - 0.10f, paint, 0.05f);
        // Two hoops go right round it, where the forks and slings take hold.
        var bays = Mathf.Max(1, Mathf.RoundToInt(w / 2.0f));
        for (var i = 1; i < bays; i++) Along(k, Rounded(b - 0.018f, 0.035f, h - 0.018f, curve), -a + w * i / bays, 0.17f, paint.Darker(0.88f), 0.012f);
        // Pads between them, their edges softened; one or two have been changed.
        for (var i = 0; i < bays; i++)
        {
            float x = -a + w * (i + 0.5f) / bays, l = w / bays - 0.34f;
            foreach (var s in new[] { -1f, 1f })
            {
                var f = rng.NextDouble() < 0.12 ? paint.Darker(0.86f) : paint.Darker(0.98f + 0.06f * (float)rng.NextDouble());
                k.Box(P(x, h * 0.5f, s * (b - inset)), P(l, h - 0.72f, 0.004f), seam, 0);
                foreach (var u in new[] { -0.25f, 0.25f }) k.Box(P(x + l * u, h * 0.5f, s * (b - inset + 0.004f)), P(l / 2 - 0.035f, h - 0.76f, 0.030f), f, 0.014f);
            }
            k.Box(P(x, h - inset, 0), P(l, 0.004f, d - 0.62f), seam, 0);
            foreach (var u in new[] { -0.25f, 0.25f }) k.Box(P(x + l * u, h - inset + 0.006f, 0), P(l / 2 - 0.035f, 0.030f, d - 0.66f), paint.Darker(1.0f + 0.05f * (float)rng.NextDouble()), 0.014f);
        }
        // The locks.
        foreach (var x in new[] { -1f, 1f }) foreach (var z in new[] { -1f, 1f }) foreach (var y in new[] { 0.10f, h - 0.10f })
        {
            k.Box(P(x * (a - 0.13f), y, z * (b - 0.12f)), P(0.26f, 0.20f, 0.24f), Chassis.Darker(1.5f), 0.045f);
            k.Box(P(x * (a - 0.13f), y, z * (b - 0.004f)), P(0.11f, 0.06f, 0.012f), Paints.Black.Darker(0.6f), 0.004f);
        }
        // The door at one end, and at the other a panel to plug it in by.
        k.Box(P(a - 0.045f, h * 0.5f, 0), P(0.03f, h - 0.34f, d - 0.34f), seam, 0.012f);
        k.Box(P(a - 0.030f, h * 0.5f, 0), P(0.05f, h - 0.40f, d - 0.40f), paint.Darker(0.97f), 0.024f);
        k.Push(new Transform3D(new Basis(Vector3.Down, Vector3.Right, Vector3.Back), P(a - 0.012f, h * 0.5f, b * 0.30f)));
        k.Lathe(new Vector2[] { new(0.17f, 0), new(0.20f, 0.008f), new(0.17f, 0.016f), new(0.15f, 0.008f) }, Chassis, 20);
        k.Pop();
        for (var i = 0; i < 2; i++) { k.Push(new Transform3D(new Basis(Vector3.Right, i * Mathf.Pi / 2 + 0.4f), P(a - 0.004f, h * 0.5f, b * 0.30f))); k.Box(Vector3.Zero, P(0.012f, 0.34f, 0.022f), Chassis, 0); k.Pop(); }
        k.Box(P(a - 0.004f, h * 0.5f, -b * 0.36f), P(0.012f, h * 0.44f, 0.05f), seam, 0);
        k.Box(P(-a + 0.040f, h * 0.44f, 0), P(0.03f, 0.62f, 0.80f), seam, 0.02f);
        k.Box(P(-a + 0.028f, h * 0.44f, 0), P(0.03f, 0.54f, 0.72f), Paints.Grille.Darker(0.7f), 0.01f);
        if (w < 4) return;
        var white = new Color(1, 1, 1, 0.75f);
        var n = code;
        rng.Next(4);
        foreach (var s in new[] { -1f, 1f })
        {
            k.Decal(Marks.Code(n), P(s * (a - 1.02f), h - 0.62f, s * (b - 0.012f)), P(0, 0, s), Vector3.Up, 1.15f, 0.29f, white, 0, 0.004f);
            foreach (var x in new[] { -a * 0.5f, a * 0.42f }) k.Decal(Marks.Runs, P(x, h * 0.55f, s * (b - 0.012f)), P(0, 0, s), Vector3.Up, 2.5f, h * 0.8f, new Color(1, 1, 1, 0.6f), 0, 0.007f);
        }
        k.Decal(Marks.Code(n), P(a, h - 0.40f, -b * 0.36f), Vector3.Right, Vector3.Up, 0.9f, 0.225f, white, 0, 0.002f);
        k.Decal(Marks.Code(n), P(-a + 1.02f, h, 0.2f), Vector3.Up, Vector3.Left, 1.2f, 0.30f, white with { A = 0.6f }, 0, 0.004f);
        foreach (var x in new[] { -a * 0.5f, a * 0.45f }) k.Decal(Marks.Runs, P(x, h, 0), Vector3.Up, Vector3.Forward, 2.6f, d * 0.95f, new Color(1, 1, 1, 0.55f), 0, 0.006f);
    }

    private static void Flasks(Kit k, float w, float d, float h)
    {
        var r = Mathf.Min(0.60f, d * 0.60f) / 2;
        (float X, float Z)[] at = { (-w / 2 + r, -d / 2 + r), (0.02f, -d / 2 + r + 0.02f), (w / 2 - r, -d / 2 + r + 0.03f), (-w * 0.17f, d / 2 - r), (w * 0.19f, d / 2 - r - 0.01f) };
        for (var i = 0; i < at.Length; i++) Keg(k, P(at[i].X, 0, at[i].Z), r, h * (i % 2 == 0 ? 0.98f : 0.95f), Composite[i % 4]);
    }

    /// <summary>
    /// A power set in a weather shell: rounded over like a loaf, slatted down the sides, two great fans let into its back. It hums; it does not smoke.
    /// </summary>
    private static void Generator(Kit k, float w, float d, float h)
    {
        var paint = new Finish(Stuff.Dark, new Color(0.515f, 0.505f, 0.455f), 0.70f, 0.04f);
        var seam = paint.Darker(0.40f);
        k.Block(Vector3.Zero, P(w - 0.02f, 0.16f, d), Chassis, 0.02f);
        var loaf = new List<Vector2> { new(-w / 2 + 0.04f, 0.14f), new(w / 2 - 0.04f, 0.14f) };
        const float c = 0.34f;
        for (var i = 0; i <= 6; i++) { var t = Mathf.Pi / 2 * i / 6; loaf.Add(new Vector2(w / 2 - 0.04f - c + Mathf.Cos(t) * c, h - 0.06f - c + Mathf.Sin(t) * c)); }
        for (var i = 0; i <= 6; i++) { var t = Mathf.Pi / 2 * (1 + i / 6f); loaf.Add(new Vector2(-w / 2 + 0.04f + c + Mathf.Cos(t) * c, h - 0.06f - c + Mathf.Sin(t) * c)); }
        k.Prism(loaf, d - 0.06f, paint, 0.05f);
        var bays = Mathf.Max(2, Mathf.RoundToInt(d / 1.0f));
        foreach (var s in new[] { -1f, 1f })
        {
            var x = s * (w / 2 - 0.036f);
            for (var i = 0; i < bays; i++)
            {
                float z = -d / 2 + d * (i + 0.5f) / bays, l = d / bays - 0.16f;
                k.Box(P(x, h * 0.44f, z), P(0.012f, h * 0.52f, l), seam, 0.004f);
                for (var q = 0; q < 5; q++) k.Box(P(x + s * 0.004f, h * (0.24f + 0.10f * q), z), P(0.03f, h * 0.060f, l - 0.03f), i == 0 && s > 0 ? paint.Darker(0.88f) : paint, 0.012f);
            }
            k.Decal(Marks.Runs, P(x + s * 0.02f, h * 0.45f, 0), P(s, 0, 0), Vector3.Up, d * 0.85f, h * 0.6f, new Color(1, 1, 1, 0.6f), 0, 0.006f);
            k.Decal(Marks.Volts, P(x, h * 0.13f + 0.10f, d * 0.5f - 0.10f), P(s, 0, 0), Vector3.Up, 0.13f, 0.13f, null, 0, 0.006f);
            k.Box(P(0, h * 0.46f, s * (d / 2 - 0.03f)), P(w - 0.60f, h * 0.44f, 0.02f), seam, 0.02f);
            k.Box(P(0, h * 0.46f, s * (d / 2 - 0.022f)), P(w - 0.68f, h * 0.38f, 0.02f), Paints.Grille.Darker(0.7f), 0.004f);
        }
        var fans = d > 2.7f ? new[] { -d * 0.24f, d * 0.24f } : new[] { d * 0.14f };
        var r = Mathf.Min(0.46f, w * 0.29f);
        foreach (var z in fans)
        {
            k.Lathe(new Vector2[] { new(r + 0.07f, 0), new(r + 0.05f, 0.05f), new(r, 0.06f), new(r - 0.03f, 0.03f), new(r - 0.03f, 0.005f), new(0, 0.005f) }, paint.Darker(0.82f), 24, P(0, h - 0.065f, z));
            k.Lathe(new Vector2[] { new(r - 0.03f, 0.008f), new(0, 0.008f) }, Paints.Black.Darker(0.6f), 20, P(0, h - 0.065f, z));
            for (var i = 0; i < 7; i++) { k.Push(new Transform3D(new Basis(Vector3.Up, i * Mathf.Tau / 7 + z) * new Basis(Vector3.Right, 0.4f), P(0, h - 0.040f, z))); k.Box(P(r * 0.55f, 0, 0), P(r * 0.76f, 0.008f, 0.13f), Chassis.Darker(1.3f), 0); k.Pop(); }
            k.Drum(P(0, h - 0.06f, z), r * 0.24f, 0.05f, paint.Darker(0.7f), 14, 0.008f);
        }
        k.Pipe(new[] { P(-w / 2 + 0.02f, 0.4f, d * 0.3f), P(-w / 2 - 0.10f, 0.08f, d * 0.34f), P(-w / 2 - 0.12f, 0.03f, d * 0.6f) }, 0.028f, Paints.Rubber, 0.12f, 6);
    }

    /// <summary>
    /// The two big tanks. Water stands in a plain drum of staves under a low dome; fuel is a gas now, and is kept in a ball on a skirt.
    /// </summary>
    private static void RoundTank(Kit k, float r, float h, bool fuel)
    {
        var f = new Finish(Stuff.Dark, fuel ? new Color(0.545f, 0.545f, 0.515f) : new Color(0.480f, 0.485f, 0.450f), 0.72f, 0.04f);
        var seam = f.Darker(0.60f);
        k.Drum(Vector3.Zero, r, 0.16f, Paints.Concrete.Darker(0.9f), 32, 0.02f);
        if (fuel)
        {
            float ball = r * 0.985f, y = h - ball - 0.04f;
            k.Lathe(new Vector2[] { new(r * 0.95f, 0.15f), new(r * 0.90f, y * 0.62f), new(r * 0.93f, y * 0.66f), new(r * 0.93f, y * 0.72f), new(r * 0.80f, y * 0.74f) }, f.Darker(0.80f), 32);
            Round(k, P(0, y, 0), ball, f, 36);
            foreach (var (off, rad) in new[] { (0f, 1.003f) }) k.Lathe(new Vector2[] { new(ball * rad, y + off - 0.05f), new(ball * rad + 0.02f, y + off - 0.045f), new(ball * rad + 0.02f, y + off + 0.045f), new(ball * rad, y + off + 0.05f) }, f.Darker(0.80f), 36);
            for (var i = 0; i < 8; i++)
            {
                var b = i * Mathf.Tau / 8;
                var line = new List<Vector3>();
                for (var q = 0; q <= 20; q++) { var a = Mathf.Lerp(-0.7f, 1.45f, q / 20f); line.Add(P(Mathf.Cos(a) * Mathf.Cos(b) * ball, y + Mathf.Sin(a) * ball, Mathf.Cos(a) * Mathf.Sin(b) * ball)); }
                k.Pipe(line, 0.013f, seam, 0.01f, 4);
            }
            k.Drum(P(0, y + ball - 0.05f, 0), 0.30f, 0.12f, f.Darker(0.75f), 20, 0.015f);
            k.Bar(P(0.12f, y + ball, 0), P(0.12f, y + ball + 0.42f, 0), 0.03f, Paints.Galvanised, 8);
            for (var i = 0; i < 5; i++)
            {
                var a = i * Mathf.Tau / 5 + 0.5f;
                var n = P(Mathf.Cos(a), 0, Mathf.Sin(a));
                k.Decal(Marks.Runs, n * (r * 0.925f) + Vector3.Up * y * 0.40f, n, Vector3.Up, 0.9f, y * 0.5f, new Color(1, 1, 1, 0.6f), 0, 0.05f);
            }
            k.Decal(Marks.Flame, P(0, y * 0.42f, r * 0.94f), Vector3.Back, Vector3.Up, 0.34f, 0.34f, null, 0, 0.03f);
            k.Pipe(new[] { P(-r * 0.92f + 0.05f, 0.42f, 0.2f), P(-r - 0.16f, 0.42f, 0.2f), P(-r - 0.16f, 0.02f, 0.2f) }, 0.05f, Paints.Galvanised, 0.08f);
            return;
        }
        var s = r * 0.965f;
        k.Lathe(new Vector2[] { new(s, 0.14f), new(s, h * 0.82f), new(s + 0.025f, h * 0.825f), new(s + 0.025f, h * 0.86f), new(s * 0.97f, h * 0.875f), new(s * 0.80f, h * 0.93f), new(s * 0.45f, h * 0.975f), new(0, h * 0.99f) }, f, 40);
        // Staves: broad shallow pads round it.
        for (var i = 0; i < 12; i++) { k.Push(Vector3.Zero, i * 30 + 6); k.Box(P(s - 0.004f, h * 0.48f, 0), P(0.024f, h * 0.60f, s * 0.44f), f.Darker(0.96f + 0.06f * (i * 5 % 4) / 3f), 0.010f); k.Pop(); }
        foreach (var y in new[] { h * 0.15f, h * 0.81f }) k.Lathe(new Vector2[] { new(s, y - 0.03f), new(s + 0.018f, y - 0.025f), new(s + 0.018f, y + 0.025f), new(s, y + 0.03f) }, f.Darker(0.72f), 40);
        k.Drum(P(s * 0.3f, h * 0.95f, s * 0.2f), 0.27f, 0.09f, f.Darker(0.85f), 18, 0.01f);
        k.Lathe(new Vector2[] { new(0.10f, 0), new(0.10f, 0.16f), new(0.15f, 0.17f), new(0.15f, 0.22f), new(0, 0.26f) }, f.Darker(0.8f), 14, P(-s * 0.35f, h * 0.94f, -s * 0.2f));
        // A ladder up one side of it, in a slot.
        k.Push(Vector3.Zero, 201);
        foreach (var z in new[] { -0.19f, 0.19f }) k.Bar(P(s + 0.10f, 0.25f, z), P(s + 0.10f, h * 0.98f, z), 0.014f, Paints.Galvanised, 5);
        for (var y = 0.4f; y < h * 0.95f; y += 0.3f) k.Bar(P(s + 0.10f, y, -0.19f), P(s + 0.10f, y, 0.19f), 0.010f, Paints.Galvanised, 4, false);
        k.Pop();
        k.Pipe(new[] { P(-s + 0.02f, 0.42f, 0.2f), P(-s - 0.22f, 0.42f, 0.2f), P(-s - 0.22f, 0.02f, 0.2f) }, 0.05f, Paints.Galvanised, 0.08f);
        for (var i = 0; i < 6; i++)
        {
            var a = i * Mathf.Tau / 6 + 0.35f;
            var n = P(Mathf.Cos(a), 0, Mathf.Sin(a));
            k.Decal(Marks.Runs, n * (s + 0.006f) + Vector3.Up * h * 0.52f, n, Vector3.Up, 0.7f, h * 0.7f, new Color(1, 1, 1, 0.75f), 0, 0.022f);
        }
    }
}
