using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// The things standing about, one drawing for each <see cref="Prop.Look"/>. Each fills the box the rules give it and no more, up to about head height, so what
/// looks like cover is cover; aerials and fins may stand above.
/// </summary>
internal static class Parts
{
    /// <summary>Draw a prop into a kit, in the prop's own axes: x along its width, z along its depth.</summary>
    public static void Draw(Kit k, Prop p, float ground)
    {
        float w = (float)p.Width, d = (float)p.Depth, h = (float)p.Height;
        var rng = new Random(p.Id.Aggregate(17, (a, c) => a * 31 + c));
        k.Floor = ground;
        k.Push(new Vector3((float)p.Centre.X, ground, (float)p.Centre.Z), (float)p.TurnDegrees);
        switch (p.Look)
        {
            case "crate": Crate(k, w, d, h, rng); break;
            case "crate-tall": TallCrate(k, w, d, h, rng); break;
            case "barrier": Barrier(k, w, d, h, rng); break;
            case "block": ConcreteBlock(k, w, d, h); break;
            case "container": Container(k, w, d, h, rng, 0); break;
            case "container-stack":
                Container(k, w, d, h / 2, rng, 0);
                k.Push(new Vector3(0.12f, h / 2, 0.05f), 2.2f);
                Container(k, w, d, h / 2, rng, 1);
                k.Pop();
                break;
            case "carrier": Carrier(k, w, d, h); break;
            case "rover": Rover(k, w, d, h, false); break;
            case "wreck": Hauler(k, w, d, h); break;
            case "loader": Loader(k, w, d, h); break;
            case "shuttle": Shuttle(k, w, d, h); break;
            case "generator": Generator(k, w, d, h); break;
            case "cooler": Cooler(k, Vector3.Zero, w, d, h, Paints.Bone, 2); break;
            case "tank-round": RoundTank(k, w / 2, h, p.Id.Contains("fuel")); break;
            case "tank-long": LongTank(k, w, d, h); break;
            case "drums": Drums(k, w, d, h, rng); break;
            case "drum": CableDrum(k, w, d, h); break;
            case "pipes": PipeStack(k, w, d, h); break;
            case "dish": Dish(k, w, d, h); break;
            case "core": Cradle(k, w, d, h); break;
            case "rack": Rack(k, w, d, h, rng); break;
            case "switchgear": Switchgear(k, w, d, h); break;
            case "console": Console(k, w, d, h, rng); break;
            case "holotable": HoloTable(k, w, d, h); break;
            case "desk": Desk(k, w, d, h); break;
            case "table": Table(k, w, d, h, rng); break;
            case "counter": Counter(k, w, d, h, rng); break;
            case "cabinet": Lockers(k, w, d, h, 2, Paints.Slate); break;
            case "lockers": Lockers(k, w, d, h, Mathf.RoundToInt(w / 0.45f), Paints.Teal); break;
            case "shelf": Shelf(k, w, d, h, rng); break;
            case "couch": Couch(k, w, d, h); break;
            case "bunk": Bunk(k, w, d, h, rng); break;
            default: k.Block(Vector3.Zero, new Vector3(w, h, d), Paints.Slate); break;
        }
        k.Pop();
        k.Floor = 0;
    }

    private static Vector3 P(float x, float y, float z) => new(x, y, z);

    // Stores and barriers --------------------------------------------------------------------------------------------------------------

    private static readonly Finish[] CrateColours = { Paints.Olive, Paints.Sand, Paints.Teal, Paints.Slate, Paints.Olive };

    /// <summary>A moulded case: a body, raised lid with a gasket line, corner armour, latches, a stencil.</summary>
    private static void Crate(Kit k, float w, float d, float h, Random rng)
    {
        var paint = CrateColours[rng.Next(CrateColours.Length)];
        foreach (var x in new[] { -w * 0.32f, w * 0.32f }) k.Block(P(x, 0, 0), P(0.16f, 0.09f, d * 0.96f), Paints.Black, 0.01f);
        k.Block(P(0, 0.09f, 0), P(w - 0.08f, h * 0.70f - 0.09f, d - 0.08f), paint, 0.05f, true);
        k.Block(P(0, h * 0.70f - 0.015f, 0), P(w - 0.12f, 0.05f, d - 0.12f), Paints.Black, 0);
        k.Block(P(0, h * 0.70f + 0.03f, 0), P(w - 0.04f, h * 0.30f - 0.07f, d - 0.04f), paint.Darker(1.06f), 0.06f, true);
        // Lid ribs, armour at the corners, latches in front and behind.
        for (var i = -1; i <= 1; i++) k.Block(P(i * w * 0.27f, h - 0.045f, 0), P(w * 0.15f, 0.045f, d * 0.74f), paint.Darker(0.88f), 0.015f);
        foreach (var x in new[] { -1f, 1f })
        foreach (var z in new[] { -1f, 1f })
            k.Block(P(x * (w / 2 - 0.07f), 0.06f, z * (d / 2 - 0.07f)), P(0.14f, h * 0.64f, 0.14f), Paints.DarkSteel, 0.03f, true);
        foreach (var z in new[] { -1f, 1f })
        {
            foreach (var x in new[] { -w * 0.2f, w * 0.2f }) k.Box(P(x, h * 0.68f, z * (d / 2 - 0.015f)), P(0.10f, 0.20f, 0.05f), Paints.Steel, 0.012f);
            k.Decal(Marks.Number(rng.Next(1, 7)), P(0, h * 0.38f, z * (d / 2 - 0.04f)), Vector3.Back * z, Vector3.Up, h * 0.36f, h * 0.36f, new Color(1, 1, 1, 0.8f));
        }
        // Most lids are bare: a yard where everything is labelled is a yard of labels.
        if (rng.NextDouble() < 0.4) k.Decal(rng.NextDouble() < 0.5 ? Marks.K07 : Marks.Arrow, P(0, h + 0.002f, 0), Vector3.Up, rng.NextDouble() < 0.5 ? Vector3.Forward : Vector3.Back, w * 0.62f, w * 0.31f, new Color(1, 1, 1, 0.8f));
    }

    private static void TallCrate(Kit k, float w, float d, float h, Random rng)
    {
        var paint = rng.NextDouble() < 0.5 ? Paints.Sand : Paints.Olive;
        k.Block(Vector3.Zero, P(w * 0.98f, 0.14f, d * 0.98f), Paints.DarkSteel, 0.02f);
        k.Block(P(0, 0.14f, 0), P(w - 0.10f, h - 0.24f, d - 0.10f), paint, 0.06f);
        k.Block(P(0, h - 0.14f, 0), P(w, 0.14f, d), Paints.DarkSteel, 0.04f, true);
        foreach (var x in new[] { -1f, 1f })
        foreach (var z in new[] { -1f, 1f })
            k.Block(P(x * (w / 2 - 0.06f), 0, z * (d / 2 - 0.06f)), P(0.12f, h, 0.12f), Paints.DarkSteel, 0.03f);
        for (var i = 0; i < 2; i++) k.Block(P(0, h * (0.36f + 0.3f * i), 0), P(w - 0.03f, 0.10f, d - 0.03f), paint.Darker(0.8f), 0.02f, true);
        foreach (var x in new[] { -1f, 1f })
        {
            k.Decal(Marks.Danger, P(x * (w / 2 - 0.05f), h * 0.56f, d * 0.18f), Vector3.Right * x, Vector3.Up, 0.42f, 0.42f);
            k.Decal(Marks.Runs, P(x * (w / 2 - 0.045f), h * 0.6f, -d * 0.1f), Vector3.Right * x, Vector3.Up, d * 0.6f, h * 0.6f);
        }
        k.Decal(Marks.K07, P(0, h + 0.002f, 0), Vector3.Up, Vector3.Right, d * 0.72f, d * 0.36f, new Color(1, 1, 1, 0.85f));
    }

    /// <summary>A cast barrier: wide foot, waisted sides, a steel cap with a stripe.</summary>
    private static void Barrier(Kit k, float w, float d, float h, Random rng)
    {
        float a = d / 2, b = d * 0.17f;
        k.Push(new Transform3D(new Basis(Vector3.Back, Vector3.Up, Vector3.Left), Vector3.Zero));
        k.Prism(new Vector2[] { new(a, 0), new(a, h * 0.12f), new(b + 0.06f, h * 0.42f), new(b + 0.02f, h - 0.08f), new(-b - 0.02f, h - 0.08f), new(-b - 0.06f, h * 0.42f), new(-a, h * 0.12f), new(-a, 0) }, w - 0.04f, Paints.Concrete, 0.045f);
        k.Prism(new Vector2[] { new(b + 0.07f, h - 0.20f), new(b + 0.07f, h - 0.05f), new(b + 0.02f, h), new(-b - 0.02f, h), new(-b - 0.07f, h - 0.05f), new(-b - 0.07f, h - 0.20f) }, w * 0.96f, Paints.DarkSteel, 0.02f);
        k.Pop();
        foreach (var z in new[] { -1f, 1f })
        {
            k.Decal(Marks.Hazard, P(0, h - 0.125f, z * (b + 0.072f)), Vector3.Back * z, Vector3.Up, w * 0.9f, 0.13f);
            k.Decal(Marks.Runs, P(0, h * 0.58f, z * (b + 0.05f)), P(0, 0.12f, z), Vector3.Up, w * 0.9f, h * 0.45f, new Color(1, 1, 1, 0.8f));
        }
        // Lifting eyes, and a small lamp at one end.
        foreach (var x in new[] { -w * 0.3f, w * 0.3f }) k.Block(P(x, h - 0.01f, 0), P(0.22f, 0.05f, 0.06f), Paints.Steel, 0.015f);
        if (rng.NextDouble() < 0.6) k.Block(P(w * 0.45f, h - 0.01f, 0), P(0.09f, 0.10f, 0.09f), Paints.WarmStrip with { Glow = 2.2f }, 0.015f);
    }

    private static void ConcreteBlock(Kit k, float w, float d, float h)
    {
        k.Taper(Vector3.Zero, new Vector2(w, d), new Vector2(w * 0.94f, d * 0.88f), h, Paints.Concrete, 0.07f);
        k.Block(P(0, h - 0.02f, 0), P(0.5f, 0.06f, 0.10f), Paints.Rust, 0.02f);
        foreach (var z in new[] { -1f, 1f }) k.Decal(Marks.Cracks, P(w * 0.1f, h * 0.5f, z * d * 0.475f), P(0, 0.06f, z), Vector3.Up, h * 0.8f, h * 0.8f);
    }

    /// <summary>A shipping container with real corrugations, because the dusk light rakes them.</summary>
    private static void Container(Kit k, float w, float d, float h, Random rng, int which)
    {
        var paint = ((rng.Next(3) + which) % 3) switch { 0 => Paints.Rust, 1 => Paints.Teal, _ => Paints.Sand };
        const float post = 0.17f;
        k.Block(P(0, 0.10f, 0), P(w - 0.10f, h - 0.16f, d - 0.16f), paint.Darker(0.85f), 0, true);
        foreach (var x in new[] { -1f, 1f })
        foreach (var z in new[] { -1f, 1f })
        {
            k.Block(P(x * (w / 2 - post / 2), 0, z * (d / 2 - post / 2)), P(post, h, post), paint.Darker(0.7f), 0.025f, true);
            foreach (var y in new[] { 0.0f, h - 0.13f }) k.Block(P(x * (w / 2 - 0.1f), y, z * (d / 2 - 0.09f)), P(0.21f, 0.135f, 0.19f), Paints.DarkSteel, 0.02f, true);
        }
        foreach (var z in new[] { -1f, 1f })
        {
            k.Block(P(0, 0.02f, z * (d / 2 - 0.08f)), P(w - 0.3f, 0.16f, 0.14f), paint.Darker(0.7f), 0.02f, true);
            k.Block(P(0, h - 0.13f, z * (d / 2 - 0.07f)), P(w - 0.3f, 0.12f, 0.12f), paint.Darker(0.7f), 0.02f, true);
            Ribs(k, w - 0.44f, 0.18f, h - 0.13f, z * (d / 2 - 0.10f), z, paint);
        }
        // Roof ribs, the door end with its bars, and a stencil on each long side.
        var ribs = Mathf.RoundToInt((w - 0.4f) / 0.36f);
        for (var i = 0; i < ribs; i++) k.Block(P(-w / 2 + 0.2f + (w - 0.4f) * (i + 0.5f) / ribs, h - 0.07f, 0), P(0.20f, 0.05f, d - 0.30f), paint, 0.022f);
        for (var i = 0; i < 2; i++)
        {
            var z = (i - 0.5f) * (d / 2 - 0.10f);
            k.Box(P(w / 2 - 0.055f, h / 2 + 0.01f, z), P(0.06f, h - 0.36f, d / 2 - 0.20f), paint.Darker(1.05f), 0.02f);
            foreach (var o in new[] { -0.22f, 0.22f }) k.Bar(P(w / 2 - 0.01f, 0.16f, z + o), P(w / 2 - 0.01f, h - 0.16f, z + o), 0.022f, Paints.Steel, 6);
            k.Box(P(w / 2, h * 0.44f, z), P(0.04f, 0.06f, 0.34f), Paints.Steel, 0.01f);
        }
        k.Box(P(-w / 2 + 0.05f, h / 2, 0), P(0.05f, h - 0.36f, d - 0.36f), paint, 0.02f);
        k.Decal(Marks.Number(rng.Next(1, 7)), P(-w / 2 + 0.022f, h * 0.56f, 0), Vector3.Left, Vector3.Up, 1.1f, 1.1f, new Color(1, 1, 1, 0.85f));
        foreach (var z in new[] { -1f, 1f }) k.Decal(which == 0 ? Marks.Kestrel : Marks.Fuel, P(-w * 0.12f, h * 0.6f, z * (d / 2 - 0.045f)), Vector3.Back * z, Vector3.Up, which == 0 ? 3.0f : 1.6f, which == 0 ? 0.75f : 0.8f, new Color(1, 1, 1, 0.8f), 0, 0.004f);
        k.Decal(Marks.Number(rng.Next(1, 7)), P(w * 0.3f, h - 0.018f, 0), Vector3.Up, Vector3.Right, 1.5f, 1.5f, new Color(1, 1, 1, 0.75f));
    }

    /// <summary>A pressed sheet: trapezoid ribs all along.</summary>
    private static void Ribs(Kit k, float w, float y0, float y1, float z, float side, Finish f)
    {
        var count = Mathf.RoundToInt(w / 0.30f);
        var p = w / count;
        var n = Vector3.Back * side;
        for (var i = 0; i < count; i++)
        {
            float a = -w / 2 + i * p, b = a + p * 0.30f, c = a + p * 0.5f, e = a + p * 0.80f, g = a + p, up = z + 0.055f * side;
            k.Quad(P(a, y0, z), P(b, y0, z), P(b, y1, z), P(a, y1, z), n, f.Darker(0.92f));
            k.Quad(P(b, y0, z), P(c, y0, up), P(c, y1, up), P(b, y1, z), P(-0.055f, 0, (c - b) * side).Normalized(), f);
            k.Quad(P(c, y0, up), P(e, y0, up), P(e, y1, up), P(c, y1, up), n, f);
            k.Quad(P(e, y0, up), P(g, y0, z), P(g, y1, z), P(e, y1, up), P(0.055f, 0, (g - e) * side).Normalized(), f);
        }
    }

    private static void Drums(Kit k, float w, float d, float h, Random rng)
    {
        var r = d * 0.34f;
        (float, float, Finish)[] at = { (-w / 2 + r, -d / 2 + r, Paints.Red), (-w / 2 + r * 3.05f, -d / 2 + r * 1.1f, Paints.Slate), (w / 2 - r, d / 2 - r * 1.3f, Paints.Red), (-w / 2 + r * 2f, d / 2 - r, Paints.Amber) };
        foreach (var (x, z, f) in at)
        {
            k.Lathe(new Vector2[] { new(r - 0.02f, 0), new(r, 0.02f), new(r, h * 0.30f), new(r + 0.015f, h * 0.32f), new(r, h * 0.34f), new(r, h * 0.64f), new(r + 0.015f, h * 0.66f), new(r, h * 0.68f), new(r, h - 0.02f), new(r - 0.02f, h), new(r - 0.04f, h - 0.02f), new(0, h - 0.02f) }, f, 16, P(x, 0, z));
            k.Drum(P(x + r * 0.45f, h - 0.03f, z), 0.045f, 0.04f, Paints.Steel, 8, 0.01f);
        }
        k.Decal(Marks.Oil, P(0.1f, 0.012f, d * 0.4f), Vector3.Up, Vector3.Forward, 1.9f, 1.6f, new Color(1, 1, 1, 0.75f));
    }

    private static void CableDrum(Kit k, float w, float d, float h)
    {
        var r = h / 2;
        k.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), P(0, r, -d / 2)));
        foreach (var y in new[] { 0f, d - 0.09f }) k.Drum(P(0, y, 0), r, 0.09f, Paints.Sand, 24, 0.02f);
        k.Drum(P(0, 0.09f, 0), r * 0.74f, d - 0.18f, Paints.Rubber, 20, 0);
        for (var i = 0; i < 7; i++) k.Lathe(new Vector2[] { new(r * 0.74f, 0), new(r * 0.79f, 0.045f), new(r * 0.74f, 0.09f) }, Paints.Black, 20, P(0, 0.13f + i * (d - 0.32f) / 7, 0));
        k.Drum(P(0, -0.02f, 0), 0.12f, d + 0.04f, Paints.Steel, 12);
        k.Pop();
        foreach (var x in new[] { -r * 0.75f, r * 0.75f }) k.Block(P(x, 0, 0), P(0.22f, 0.16f, d * 0.9f), Paints.DarkSteel, 0.04f);
    }

    private static void PipeStack(Kit k, float w, float d, float h)
    {
        foreach (var x in new[] { -w * 0.33f, w * 0.33f })
        {
            k.Block(P(x, 0, 0), P(0.16f, 0.12f, d), Paints.DarkSteel, 0.02f);
            foreach (var z in new[] { -1f, 1f }) k.Block(P(x, 0, z * (d / 2 - 0.05f)), P(0.12f, h, 0.10f), Paints.DarkSteel, 0.02f);
        }
        var r = (d - 0.24f) / 6;
        var rows = 0;
        for (var y = 0.12f + r; y + r < h + 0.03f; y += r * 1.75f, rows++)
            for (var i = 0; i < 3 - rows % 2; i++)
            {
                var z = (i - (2 - rows % 2) / 2f) * r * 2.02f;
                var shift = ((i * 7 + rows * 5) % 4 - 1.5f) * 0.05f;
                var f = (i + rows) % 3 == 0 ? Paints.Rust : Paints.Steel;
                // Open ends: a ring and a dark bore.
                k.Bar(P(-w / 2 + 0.1f + shift, y, z), P(w / 2 - 0.1f + shift, y, z), r, f, 14, false);
                foreach (var e in new[] { -1f, 1f })
                {
                    k.Push(new Transform3D(new Basis(Vector3.Up, Vector3.Right * e, Vector3.Forward * e), P(e * (w / 2 - 0.1f) + shift, y, z)));
                    k.Lathe(new Vector2[] { new(r, 0), new(r * 0.82f, 0.001f) }, f, 14);
                    k.Lathe(new Vector2[] { new(r * 0.82f, 0.0005f), new(0, 0.0005f) }, Paints.Black.Darker(0.3f), 14);
                    k.Pop();
                }
            }
    }

    // Plant ----------------------------------------------------------------------------------------------------------------------------

    /// <summary>A cooling unit with fans in its top. On the ground or on a roof.</summary>
    public static void Cooler(Kit k, Vector3 at, float w, float d, float h, Finish f, int fans)
    {
        k.Push(at);
        k.Block(Vector3.Zero, P(w * 0.9f, 0.10f, d * 0.86f), Paints.Black, 0.01f);
        k.Block(P(0, 0.09f, 0), P(w - 0.04f, h - 0.17f, d - 0.04f), f, 0.05f, true);
        foreach (var z in new[] { -1f, 1f }) k.Box(P(-w * 0.08f, h * 0.48f, z * (d / 2 - 0.015f)), P(w * 0.68f, h * 0.52f, 0.02f), Paints.Grille, 0);
        k.Box(P(w / 2 - 0.02f, h * 0.5f, 0), P(0.04f, h * 0.5f, d * 0.5f), Paints.Slate, 0.015f);
        k.Decal(Marks.Volts, P(w * 0.38f, h * 0.55f, d / 2 - 0.018f), Vector3.Back, Vector3.Up, 0.26f, 0.13f);
        var r = Mathf.Min(d * 0.38f, w / fans * 0.40f);
        for (var i = 0; i < fans; i++)
        {
            var c = P((i - (fans - 1) / 2f) * w / fans, h - 0.10f, 0);
            k.Lathe(new Vector2[] { new(r + 0.07f, 0), new(r + 0.05f, 0.10f), new(r, 0.10f), new(r - 0.02f, 0.01f) }, Paints.DarkSteel, 20, c);
            k.Lathe(new Vector2[] { new(r, 0.022f), new(0, 0.022f) }, Paints.Black.Darker(0.5f), 20, c);
            for (var b = 0; b < 5; b++)
            {
                var a = Mathf.Tau * b / 5 + i;
                Vector3 e = P(Mathf.Cos(a), 0, Mathf.Sin(a)), s = P(-e.Z, 0, e.X);
                k.Quad(c + e * 0.06f - s * 0.05f + Vector3.Up * 0.05f, c + e * r * 0.92f - s * 0.10f + Vector3.Up * 0.05f, c + e * r * 0.92f + s * 0.10f + Vector3.Up * 0.075f, c + e * 0.06f + s * 0.05f + Vector3.Up * 0.075f, Vector3.Up, Paints.Slate);
            }
            k.Drum(c + Vector3.Up * 0.03f, 0.08f, 0.06f, Paints.Steel, 10, 0.015f);
            for (var b = 0; b < 2; b++)
            {
                var o = b == 0 ? P(r, 0, 0) : P(0, 0, r);
                k.Bar(c - o + Vector3.Up * 0.105f, c + o + Vector3.Up * 0.105f, 0.01f, Paints.Steel, 4, false);
            }
        }
        k.Pop();
    }

    private static void Generator(Kit k, float w, float d, float h)
    {
        k.Block(Vector3.Zero, P(w, 0.16f, d), Paints.DarkSteel, 0.03f);
        k.Block(P(0, 0.16f, 0), P(w - 0.12f, h - 0.40f, d - 0.12f), Paints.Amber.Darker(0.92f), 0.09f);
        k.Block(P(0, h - 0.27f, 0), P(w - 0.30f, 0.14f, d - 0.36f), Paints.DarkSteel, 0.03f);
        var fans = d > 2.7f ? 2 : 1;
        for (var i = 0; i < fans; i++)
        {
            var c = P(0, h - 0.14f, (i - (fans - 1) / 2f) * 1.25f + 0.1f);
            k.Lathe(new Vector2[] { new(0.52f, 0), new(0.50f, 0.10f), new(0.44f, 0.10f), new(0.42f, 0.02f), new(0, 0.02f) }, Paints.Black, 20, c);
            k.Drum(c, 0.12f, 0.09f, Paints.Steel, 12, 0.02f);
            for (var b = 0; b < 6; b++)
            {
                var a = Mathf.Tau * b / 6;
                Vector3 e = P(Mathf.Cos(a), 0, Mathf.Sin(a)), s = P(-e.Z, 0, e.X);
                k.Quad(c + e * 0.1f + Vector3.Up * 0.04f, c + e * 0.41f - s * 0.08f + Vector3.Up * 0.04f, c + e * 0.41f + s * 0.08f + Vector3.Up * 0.07f, c + e * 0.1f + s * 0.05f + Vector3.Up * 0.07f, Vector3.Up, Paints.Slate);
            }
        }
        foreach (var x in new[] { -1f, 1f })
        {
            k.Box(P(x * (w / 2 - 0.05f), h * 0.42f, -d * 0.16f), P(0.03f, h * 0.44f, d * 0.5f), Paints.Grille, 0);
            k.Decal(Marks.Hazard, P(x * (w / 2 - 0.055f), h * 0.76f, 0), Vector3.Right * x, Vector3.Up, d - 0.4f, 0.13f);
            k.Decal(Marks.Danger, P(x * (w / 2 - 0.055f), h * 0.44f, d * 0.29f), Vector3.Right * x, Vector3.Up, 0.4f, 0.4f);
            k.Box(P(x * (w / 2 - 0.04f), h * 0.62f, d * 0.40f), P(0.03f, 0.05f, 0.16f), Paints.CyanStrip, 0);
        }
        k.Pipe(new[] { P(w * 0.3f, h - 0.3f, -d / 2 + 0.25f), P(w * 0.3f, h + 0.55f, -d / 2 + 0.25f), P(w * 0.3f, h + 0.62f, -d / 2 + 0.05f) }, 0.085f, Paints.Rust, 0.1f, 10);
        k.Decal(Marks.Oil, P(w * 0.4f, 0.013f, d * 0.45f), Vector3.Up, Vector3.Forward, 1.7f, 1.5f, new Color(1, 1, 1, 0.8f));
    }

    private static void RoundTank(Kit k, float r, float h, bool fuel)
    {
        var f = fuel ? Paints.Slate.Darker(1.2f) : Paints.Bone;
        k.Drum(Vector3.Zero, r, 0.22f, Paints.DarkConcrete, 28, 0.05f);
        k.Lathe(new Vector2[] { new(r * 0.90f, 0.20f), new(r * 0.90f, h * 0.30f), new(r * 0.93f, h * 0.315f), new(r * 0.93f, h * 0.345f), new(r * 0.90f, h * 0.36f), new(r * 0.90f, h * 0.66f), new(r * 0.93f, h * 0.675f), new(r * 0.93f, h * 0.705f), new(r * 0.90f, h * 0.72f), new(r * 0.90f, h * 0.88f), new(r * 0.80f, h * 0.94f), new(r * 0.45f, h * 0.985f), new(0, h) }, f, 28);
        k.Lathe(new Vector2[] { new(r * 0.905f, h * 0.44f), new(r * 0.905f, h * 0.56f) }, fuel ? Paints.Orange : Paints.Teal, 28);
        k.Drum(P(0, h * 0.97f, 0), 0.26f, 0.12f, Paints.DarkSteel, 14);
        // A ladder up one side, pipework at the foot, rails on top.
        foreach (var z in new[] { -0.2f, 0.2f }) k.Bar(P(r * 0.96f, 0.2f, z), P(r * 0.96f, h + 0.25f, z), 0.022f, Paints.Steel, 6);
        for (var y = 0.45f; y < h + 0.1f; y += 0.3f) k.Bar(P(r * 0.96f, y, -0.2f), P(r * 0.96f, y, 0.2f), 0.015f, Paints.Steel, 5);
        k.Pipe(new[] { P(-r * 0.85f, 0.5f, 0.2f), P(-r * 0.99f, 0.5f, 0.2f), P(-r * 0.99f, 0.05f, 0.2f) }, 0.07f, Paints.Steel, 0.1f);
        k.Lathe(new Vector2[] { new(0.12f, 0), new(0.14f, 0.02f), new(0.12f, 0.04f) }, Paints.Red, 14, P(-r * 0.93f, 0.62f, 0.2f));
        for (var i = 0; i < 4; i++)
        {
            var a = Mathf.Pi / 4 + i * Mathf.Pi / 2;
            var n = P(Mathf.Cos(a), 0, Mathf.Sin(a));
            if (fuel) k.Decal(Marks.Fuel, n * r * 0.93f + Vector3.Up * h * 0.80f, n, Vector3.Up, 0.9f, 0.45f, null, 0, 0.02f);
            else k.Decal(Marks.K07, n * r * 0.93f + Vector3.Up * h * 0.80f, n, Vector3.Up, 0.9f, 0.45f, new Color(0.16f, 0.17f, 0.18f), 0, 0.02f);
        }
    }

    private static void LongTank(Kit k, float w, float d, float h)
    {
        var r = d * 0.46f;
        foreach (var x in new[] { -w * 0.3f, w * 0.3f }) k.Block(P(x, 0, 0), P(0.3f, h - r * 1.5f, d * 0.9f), Paints.DarkConcrete, 0.04f);
        k.Push(new Transform3D(new Basis(Vector3.Down, Vector3.Right, Vector3.Back), P(-w / 2, h - r - 0.12f, 0)));
        k.Lathe(new Vector2[] { new(0, 0), new(r * 0.55f, 0.05f), new(r * 0.88f, 0.20f), new(r, 0.42f), new(r, w - 0.42f), new(r * 0.88f, w - 0.20f), new(r * 0.55f, w - 0.05f), new(0, w) }, Paints.Bone, 24);
        foreach (var y in new[] { 0.55f, w / 2, w - 0.55f }) k.Lathe(new Vector2[] { new(r, y - 0.07f), new(r + 0.03f, y - 0.05f), new(r + 0.03f, y + 0.05f), new(r, y + 0.07f) }, Paints.Red, 24);
        k.Pop();
        k.Block(P(0, h - 0.16f, 0), P(w * 0.55f, 0.05f, 0.5f), Paints.Tread, 0.01f);
        k.Drum(P(-w * 0.12f, h - 0.13f, 0), 0.2f, 0.12f, Paints.DarkSteel, 12);
        foreach (var z in new[] { -1f, 1f }) k.Decal(Marks.Fuel, P(0.55f, h - r - 0.12f, z * (r + 0.004f)), Vector3.Back * z, Vector3.Up, 1.2f, 0.6f, new Color(0.7f, 0.2f, 0.12f));
        k.Pipe(new[] { P(w * 0.2f, 0.7f, r * 0.4f), P(w * 0.2f, 0.25f, r * 0.7f), P(w * 0.46f, 0.25f, r * 0.7f), P(w * 0.46f, 0.02f, r * 0.7f) }, 0.06f, Paints.Steel);
    }

    private static void Dish(Kit k, float w, float d, float h)
    {
        k.Taper(Vector3.Zero, new Vector2(w, d), new Vector2(w * 0.5f, d * 0.5f), 0.5f, Paints.DarkConcrete, 0.05f);
        k.Drum(P(0, 0.5f, 0), 0.24f, h - 1.0f, Paints.Slate, 16);
        k.Drum(P(0, h - 0.55f, 0), 0.34f, 0.32f, Paints.DarkSteel, 16);
        // Tipped back at the sky; above head height, so it may be wider than its foot.
        k.Push(new Transform3D(Basis.FromEuler(new Vector3(0.75f, 0.6f, 0)), P(0, h + 0.25f, 0)));
        k.Block(P(0, -0.42f, 0), P(0.5f, 0.4f, 0.5f), Paints.DarkSteel, 0.05f, true);
        const float r = 1.75f;
        var profile = new List<Vector2>();
        for (var i = 0; i <= 7; i++) profile.Add(new Vector2(0.18f + (r - 0.18f) * i / 7f, 0.62f * Mathf.Pow(i / 7f, 2)));
        k.Lathe(profile, Paints.Slate, 28);
        profile.Add(new Vector2(r + 0.05f, 0.64f));
        profile.Add(new Vector2(r + 0.02f, 0.70f));
        for (var i = 7; i >= 0; i--) profile.Add(new Vector2((r - 0.04f) * i / 7f, 0.05f + 0.62f * Mathf.Pow(i / 7f, 2)));
        k.Lathe(profile.Skip(8).ToList(), Paints.Bone, 28);
        for (var i = 0; i < 3; i++)
        {
            var a = Mathf.Tau * i / 3;
            k.Bar(P(Mathf.Cos(a) * r * 0.8f, 0.46f, Mathf.Sin(a) * r * 0.8f), P(0, 1.25f, 0), 0.025f, Paints.Steel, 6);
        }
        k.Drum(P(0, 1.12f, 0), 0.13f, 0.28f, Paints.Orange, 12);
        k.Pop();
    }

    // Vehicles ---------------------------------------------------------------------------------------------------------------------------

    private static void Wheel(Kit k, float x, float z, float r, float wide, float side)
    {
        k.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back * side, Vector3.Down * side), P(x, r, z)));
        k.Lathe(new Vector2[] { new(r * 0.8f, 0), new(r * 0.96f, 0.03f), new(r, 0.08f), new(r, wide - 0.08f), new(r * 0.96f, wide - 0.03f), new(r * 0.66f, wide), new(r * 0.60f, wide - 0.05f) }, Paints.Rubber, 18);
        k.Lathe(new Vector2[] { new(r * 0.60f, wide - 0.05f), new(r * 0.30f, wide - 0.09f), new(r * 0.26f, wide - 0.02f), new(0, wide - 0.02f) }, Paints.DarkSteel, 12);
        for (var i = 0; i < 18; i++)
        {
            var a = Mathf.Tau * i / 18;
            k.Push(new Transform3D(new Basis(Vector3.Up, a), Vector3.Zero));
            k.Box(P(r + 0.005f, wide / 2, 0), P(0.035f, wide * 0.86f, r * 0.17f), Paints.Rubber, 0.01f);
            k.Pop();
        }
        k.Pop();
    }

    /// <summary>An eight-wheeled carrier: a faceted hull in two shells over dark running gear, a small turret, hatches and stowage.</summary>
    private static void Carrier(Kit k, float w, float d, float h)
    {
        float r = 0.52f, a = w / 2;
        var paint = Paints.Olive;
        for (var i = 0; i < 4; i++)
            foreach (var s in new[] { -1f, 1f }) Wheel(k, -a + 0.85f + i * (w - 1.7f) / 3, s * (d / 2 - 0.40f), r, 0.38f, s);
        k.Prism(new Vector2[] { new(-a + 0.3f, 0.45f), new(-a + 0.12f, 0.9f), new(a - 0.35f, 0.9f), new(a - 0.75f, 0.42f) }, d - 0.95f, Paints.Black, 0.03f);
        // Lower shell with a prow, then the upper one stepping in.
        k.Prism(new Vector2[] { new(-a + 0.05f, 0.88f), new(-a, 1.22f), new(-a + 0.06f, 1.30f), new(a - 0.55f, 1.30f), new(a, 1.02f), new(a - 0.12f, 0.86f) }, d - 0.02f, paint, 0.10f);
        k.Prism(new Vector2[] { new(-a + 0.10f, 1.29f), new(-a + 0.28f, 1.80f), new(-a + 0.42f, 1.86f), new(a - 1.75f, 1.86f), new(a - 0.62f, 1.31f) }, d - 0.42f, paint.Darker(1.04f), 0.20f);
        foreach (var s in new[] { -1f, 1f })
        {
            for (var i = 0; i < 4; i++) k.Box(P(-a + 0.85f + i * (w - 1.7f) / 3, 1.06f, s * (d / 2 - 0.02f)), P(1.18f, 0.30f, 0.06f), paint.Darker(0.9f), 0.03f);
            k.Block(P(-a + 1.5f, 1.31f, s * (d / 2 - 0.16f)), P(1.6f, 0.26f, 0.26f), Paints.Sand, 0.05f, true);
            k.Block(P(0.55f, 1.31f, s * (d / 2 - 0.15f)), P(0.9f, 0.20f, 0.22f), Paints.Canvas, 0.07f, true);
            k.Box(P(a - 0.10f, 1.10f, s * (d / 2 - 0.36f)), P(0.10f, 0.13f, 0.30f), Paints.WarmLight with { Glow = 3f }, 0.02f);
            k.Box(P(-a + 0.0f, 1.12f, s * (d / 2 - 0.3f)), P(0.04f, 0.10f, 0.26f), Paints.RedLight, 0.01f);
            k.Decal(Marks.Badge, P(-0.7f, 1.57f, s * (d / 2 - 0.27f)), P(0, 0.12f, s), Vector3.Up, 0.42f, 0.42f, null, 0, 0.03f);
            k.Decal(Marks.Number(3), P(-1.6f, 1.68f, s * (d / 2 - 0.27f)), P(0, 0.12f, s), Vector3.Up, 0.34f, 0.34f, null, 0, 0.03f);
        }
        // Windscreen slits in the glacis.
        foreach (var z in new[] { -0.52f, 0.52f }) k.Box(P(a - 1.28f, 1.66f, z), P(0.36f, 0.10f, 0.62f), Paints.Black with { Rough = 0.15f }, 0.03f);
        // Turret.
        k.Drum(P(-0.35f, 1.85f, 0), 0.72f, 0.07f, Paints.DarkSteel, 20);
        k.Taper(P(-0.35f, 1.91f, 0), new Vector2(1.35f, 1.15f), new Vector2(0.95f, 0.82f), h - 1.93f, paint, 0.05f);
        k.Box(P(0.38f, 2.08f, 0), P(0.34f, 0.22f, 0.30f), Paints.DarkSteel, 0.04f);
        k.Bar(P(0.5f, 2.09f, 0), P(1.75f, 2.09f, 0), 0.045f, Paints.DarkSteel, 10);
        k.Bar(P(1.52f, 2.09f, 0), P(1.80f, 2.09f, 0), 0.07f, Paints.Black, 10);
        k.Drum(P(-0.52f, h - 0.03f, 0.15f), 0.24f, 0.06f, Paints.DarkSteel, 14);
        foreach (var z in new[] { -0.55f, 0.55f }) k.Block(P(-1.75f, 1.855f, z), P(0.72f, 0.06f, 0.62f), paint.Darker(0.86f), 0.02f);
        k.Block(P(1.05f, 1.45f, 0), P(0.6f, 0.05f, 0.5f), Paints.Grille, 0);
        k.Bar(P(-a + 0.5f, 1.85f, -0.8f), P(-a + 0.35f, 3.5f, -0.86f), 0.012f, Paints.Black, 5);
        k.Decal(Marks.Badge, P(-1.0f, 1.866f, 0), Vector3.Up, Vector3.Right, 0.8f, 0.8f, new Color(1, 1, 1, 0.9f));
    }

    /// <summary>An open utility truck; or the same thing burnt out and settled on its rims.</summary>
    private static void Rover(Kit k, float w, float d, float h, bool dead)
    {
        float a = w / 2, r = 0.46f;
        var paint = dead ? Paints.Rust.Darker(0.7f) : Paints.Sand;
        var trim = dead ? Paints.Black.Darker(0.8f) : Paints.DarkSteel;
        if (dead) k.Push(new Transform3D(Basis.FromEuler(new Vector3(0.055f, 0, -0.045f)), P(0, -0.12f, 0)));
        foreach (var x in new[] { -a + 0.75f, a - 0.80f })
            foreach (var s in new[] { -1f, 1f })
                if (!dead || x < 0 || s > 0) Wheel(k, x, s * (d / 2 - 0.36f), r, 0.34f, s);
        k.Block(P(0, 0.42f, 0), P(w - 0.3f, 0.22f, d - 0.8f), Paints.Black, 0.04f, true);
        // Bonnet, tub, bed.
        k.Prism(new Vector2[] { new(a - 0.06f, 0.55f), new(a, 0.95f), new(a - 0.10f, 1.05f), new(a - 1.35f, 1.20f), new(a - 1.45f, 0.62f) }, d - 0.30f, paint, 0.10f);
        k.Block(P(-0.05f, 0.60f, 0), P(1.5f, 0.42f, d - 0.24f), paint, 0.06f, true);
        k.Block(P(-a + 0.85f, 0.66f, 0), P(1.65f, 0.12f, d - 0.12f), trim, 0.03f, true);
        foreach (var s in new[] { -1f, 1f })
        {
            k.Block(P(-a + 0.85f, 0.76f, s * (d / 2 - 0.09f)), P(1.65f, 0.36f, 0.08f), paint.Darker(0.94f), 0.025f, true);
            foreach (var x in new[] { -a + 0.75f, a - 0.80f }) k.Prism2(P(x, 0.92f, s * (d / 2 - 0.20f)), 1.20f, 0.36f, trim);
            k.Box(P(a - 0.0f, 0.86f, s * (d / 2 - 0.40f)), P(0.05f, 0.16f, 0.26f), dead ? Paints.Black : Paints.WarmLight with { Glow = 3f }, 0.02f);
            // Roll cage.
            k.Pipe(new[] { P(a - 1.40f, 1.12f, s * (d / 2 - 0.22f)), P(a - 1.95f, h - 0.06f, s * (d / 2 - 0.30f)), P(-0.75f, h - 0.04f, s * (d / 2 - 0.30f)), P(-0.95f, 0.9f, s * (d / 2 - 0.20f)) }, 0.04f, trim, 0.2f);
        }
        k.Block(P(-a + 0.05f, 0.76f, 0), P(0.08f, 0.36f, d - 0.16f), paint.Darker(0.94f), 0.02f, true);
        foreach (var x in new[] { a - 1.95f, -0.75f }) k.Bar(P(x, h - 0.05f, -d / 2 + 0.30f), P(x, h - 0.05f, d / 2 - 0.30f), 0.04f, trim, 8);
        if (!dead) k.Block(P(0.0f, h - 0.05f, 0), P(1.0f, 0.05f, d - 0.7f), Paints.Slate, 0.015f, true);
        foreach (var z in new[] { -0.42f, 0.42f })
        {
            k.Block(P(-0.1f, 0.98f, z), P(0.5f, 0.12f, 0.5f), Paints.Canvas.Darker(dead ? 0.3f : 0.8f), 0.04f, true);
            k.Box(P(-0.36f, 1.30f, z), P(0.13f, 0.6f, 0.48f), Paints.Canvas.Darker(dead ? 0.3f : 0.8f), 0.05f);
        }
        k.Block(P(0.52f, 0.98f, 0), P(0.26f, 0.24f, d - 0.4f), trim, 0.05f, true);
        if (dead)
        {
            k.Decal(Marks.Scorch, P(a - 0.7f, 1.21f, 0), P(0.12f, 1, 0), Vector3.Right, 1.9f, 1.7f);
            k.Pop();
            k.Decal(Marks.Scorch, P(0.6f, 0.03f, 0.2f), Vector3.Up, Vector3.Right, 5.5f, 5.0f, new Color(1, 1, 1, 0.8f), 0, 0.05f);
            k.Block(P(-a + 0.6f, 0.62f, 0), P(1.1f, 0.6f, 1.2f), Paints.Rust.Darker(0.55f), 0.06f, true);
            k.Block(P(-a + 0.8f, 1.1f, 0.1f), P(1.2f, h - 1.15f, 1.5f), Paints.Rust.Darker(0.8f), 0.05f, true);
            return;
        }
        k.Block(P(-a + 0.62f, 0.78f, -0.35f), P(0.8f, 0.55f, 0.7f), Paints.Olive, 0.05f, true);
        k.Block(P(-a + 0.95f, 0.78f, 0.5f), P(1.0f, 0.38f, 0.5f), Paints.Teal, 0.05f, true);
        k.Decal(Marks.Badge, P(a - 0.72f, 1.135f, 0), P(0.12f, 1, 0), Vector3.Right, 0.8f, 0.8f, new Color(0.2f, 0.2f, 0.2f), 0, 0.012f);
    }

    /// <summary>A mudguard: a flat arch over a wheel.</summary>
    private static void Prism2(this Kit k, Vector3 at, float w, float d, Finish f)
    {
        k.Push(at);
        k.Prism(new Vector2[] { new(-w / 2, -0.10f), new(-w * 0.38f, 0.10f), new(w * 0.38f, 0.10f), new(w / 2, -0.10f), new(w * 0.45f, -0.12f), new(w * 0.34f, 0.04f), new(-w * 0.34f, 0.04f), new(-w * 0.45f, -0.12f) }, d, f, 0.02f);
        k.Pop();
    }

    /// <summary>A hauler that burnt out on the verge and was pushed aside: cab stove in, ribs of its load frame bare, one axle gone.</summary>
    private static void Hauler(Kit k, float w, float d, float h)
    {
        float a = w / 2;
        Finish shell = Paints.Rust.Darker(0.62f), burnt = Paints.Black.Darker(0.85f), bare = Paints.DarkSteel.Darker(0.7f);
        k.Decal(Marks.Scorch, P(0.4f, 0.05f, 0.1f), Vector3.Up, Vector3.Right, w * 1.25f, d * 2.1f, null, 0, 0.05f);
        k.Push(new Transform3D(Basis.FromEuler(new Vector3(0.07f, 0, -0.035f)), P(0, -0.10f, 0)));
        foreach (var (x, s) in new[] { (a - 0.95f, -1f), (-a + 0.8f, 1f), (-a + 0.8f, -1f), (-a + 1.95f, -1f) }) Wheel(k, x, s * (d / 2 - 0.40f), 0.47f, 0.36f, s);
        foreach (var s in new[] { -1f, 1f }) k.Box(P(-0.2f, 0.62f, s * 0.42f), P(w - 0.5f, 0.20f, 0.14f), burnt, 0.02f);
        for (var i = 0; i < 5; i++) k.Box(P(-a + 0.4f + i * 1.0f, 0.62f, 0), P(0.12f, 0.14f, d - 0.6f), burnt, 0.02f);
        // The cab: a shell with its windows out.
        k.Prism(new Vector2[] { new(a - 0.03f, 0.50f), new(a, 1.15f), new(a - 0.16f, 1.30f), new(a - 1.72f, 1.30f), new(a - 1.76f, 0.50f) }, d - 0.16f, shell, 0.09f);
        k.Prism(new Vector2[] { new(a - 0.42f, h - 0.16f), new(a - 0.62f, h), new(a - 1.62f, h), new(a - 1.74f, h - 0.12f), new(a - 1.74f, h - 0.22f), new(a - 0.44f, h - 0.24f) }, d - 0.30f, shell, 0.07f);
        foreach (var s in new[] { -1f, 1f })
        {
            k.Bar(P(a - 0.20f, 1.28f, s * (d / 2 - 0.2f)), P(a - 0.50f, h - 0.18f, s * (d / 2 - 0.24f)), 0.045f, shell, 6);
            k.Bar(P(a - 1.05f, 1.28f, s * (d / 2 - 0.16f)), P(a - 1.05f, h - 0.18f, s * (d / 2 - 0.22f)), 0.045f, shell, 6);
            k.Box(P(a - 1.66f, 1.62f, s * (d / 2 - 0.22f)), P(0.14f, 0.84f, 0.10f), shell, 0.02f);
            k.Box(P(a - 0.10f, 0.86f, s * 0.72f), P(0.10f, 0.20f, 0.34f), burnt, 0.03f);
        }
        k.Box(P(a - 1.68f, 1.55f, 0), P(0.10f, 0.9f, d - 0.6f), burnt, 0.02f);
        k.Box(P(a - 0.05f, 0.80f, 0), P(0.08f, 0.34f, 0.8f), Paints.Grille.Darker(0.4f), 0.01f);
        k.Box(P(a - 0.95f, 1.36f, 0.3f), P(0.4f, 0.22f, 0.5f), burnt, 0.05f);
        // The bed, its hoops, and what is left of the load.
        k.Box(P(-0.92f, 0.80f, 0), P(w - 2.0f, 0.12f, d - 0.10f), shell.Darker(0.8f), 0.025f);
        for (var i = 0; i < 4; i++)
        {
            var x = -a + 0.18f + i * 1.12f;
            var top = i == 2 ? h * 0.72f : h - 0.06f;
            foreach (var s in new[] { -1f, 1f }) if (i != 2 || s > 0) k.Bar(P(x, 0.85f, s * (d / 2 - 0.10f)), P(x, top, s * (d / 2 - 0.10f)), 0.045f, bare, 6);
            if (i != 2) k.Bar(P(x, top, -d / 2 + 0.10f), P(x, top, d / 2 - 0.10f), 0.045f, bare, 6);
        }
        foreach (var s in new[] { -1f, 1f }) k.Box(P(-a + 0.95f, 1.12f, s * (d / 2 - 0.07f)), P(1.7f, 0.52f, 0.05f), s > 0 ? shell : Paints.Sand.Darker(0.45f), 0.02f);
        k.Bar(P(-a + 0.18f, h - 0.06f, d / 2 - 0.10f), P(-a + 1.30f, h - 0.06f, d / 2 - 0.10f), 0.04f, bare, 6);
        k.Block(P(-1.9f, 0.86f, -0.35f), P(1.2f, 0.92f, 1.1f), Paints.Olive.Darker(0.42f), 0.06f, true);
        k.Block(P(-0.65f, 0.86f, 0.30f), P(1.0f, 0.66f, 1.2f), Paints.Rust.Darker(0.5f), 0.06f, true);
        k.Pop();
        // A wheel lying where it came off.
        k.Push(new Transform3D(Basis.FromEuler(new Vector3(-Mathf.Pi / 2 + 0.14f, 0, 0)), P(a - 0.9f, 0.10f, d / 2 - 0.42f)));
        Wheel(k, 0, 0, 0.40f, 0.30f, 1);
        k.Pop();
    }

    private static void Loader(Kit k, float w, float d, float h)
    {
        var a = w / 2;
        foreach (var x in new[] { -a + 0.42f, a - 1.0f }) foreach (var s in new[] { -1f, 1f }) Wheel(k, x, s * (d / 2 - 0.27f), 0.30f, 0.26f, s);
        k.Block(P(-0.30f, 0.26f, 0), P(w - 0.75f, 0.58f, d - 0.30f), Paints.Amber, 0.09f, true);
        k.Block(P(-a + 0.35f, 0.80f, 0), P(0.6f, 0.36f, d - 0.42f), Paints.DarkSteel, 0.06f);
        k.Box(P(-0.12f, 1.05f, 0), P(0.45f, 0.10f, 0.46f), Paints.Black, 0.04f);
        k.Box(P(-0.36f, 1.35f, 0), P(0.10f, 0.55f, 0.44f), Paints.Black, 0.04f);
        foreach (var s in new[] { -1f, 1f })
        {
            k.Pipe(new[] { P(-a + 0.35f, 1.1f, s * 0.50f), P(-a + 0.45f, h - 0.02f, s * 0.46f), P(0.30f, h - 0.02f, s * 0.46f), P(0.45f, 0.8f, s * 0.50f) }, 0.035f, Paints.DarkSteel, 0.12f);
            k.Block(P(a - 0.70f, 0.05f, s * 0.42f), P(0.10f, h - 0.15f, 0.12f), Paints.DarkSteel, 0.02f);
            k.Block(P(a - 0.32f, 0.10f, s * 0.30f), P(0.66f, 0.06f, 0.14f), Paints.Steel, 0.015f, true);
        }
        k.Block(P(-0.05f, h - 0.05f, 0), P(0.95f, 0.05f, 0.94f), Paints.Amber, 0.015f, true);
        k.Decal(Marks.Hazard, P(-a + 0.075f, 0.56f, 0), Vector3.Left, Vector3.Up, 0.9f, 0.2f, null, 0, 0.02f);
        k.Drum(P(-0.05f, h, 0.3f), 0.06f, 0.10f, Paints.WarmStrip with { Glow = 4 }, 10);
    }

    /// <summary>
    /// A cargo shuttle on its skids, nose along +x: a faceted hull, a dark glazed cockpit, engine pods at the tail corners and folded tail fins.
    /// </summary>
    private static void Shuttle(Kit k, float w, float d, float h)
    {
        float a = w / 2;
        Finish skin = Paints.Bone, belly = Paints.Slate, mark = Paints.Orange;
        // Skids.
        foreach (var s in new[] { -1f, 1f })
        {
            k.Block(P(-0.6f, 0, s * 1.05f), P(5.4f, 0.14f, 0.26f), Paints.DarkSteel, 0.05f);
            foreach (var x in new[] { -2.6f, 1.4f })
            {
                k.Bar(P(x, 0.1f, s * 1.05f), P(x + 0.25f, 0.85f, s * 0.75f), 0.075f, Paints.Steel, 8);
                k.Bar(P(x + 0.5f, 0.1f, s * 1.05f), P(x + 0.25f, 0.85f, s * 0.75f), 0.045f, Paints.Steel, 6);
            }
        }
        // Belly, waist and back: three shells, each set in from the last, so the light finds edges all along.
        k.Prism(new Vector2[] { new(-a + 0.5f, 0.95f), new(-a + 1.4f, 0.55f), new(a - 2.6f, 0.55f), new(a - 0.7f, 0.95f), new(a - 0.4f, 1.2f), new(-a + 0.3f, 1.2f) }, 2.2f, belly, 0.22f);
        k.Prism(new Vector2[] { new(-a + 0.25f, 1.18f), new(-a + 0.15f, 1.95f), new(a - 1.5f, 1.95f), new(a - 0.15f, 1.52f), new(a, 1.34f), new(a - 0.25f, 1.18f) }, 2.72f, skin, 0.24f);
        k.Prism(new Vector2[] { new(-a + 0.3f, 1.93f), new(-a + 0.55f, h - 0.12f), new(-a + 0.8f, h), new(a - 4.0f, h), new(a - 3.0f, h - 0.16f), new(a - 1.7f, 1.94f) }, 2.2f, skin, 0.36f);
        // Cockpit glass: raked panes on the shoulder, and side lights.
        k.Push(new Transform3D(new Basis(Vector3.Back, -0.82f), P(a - 2.28f, 2.63f, 0)));
        foreach (var z in new[] { -0.47f, 0.47f }) k.Box(P(0, 0.02f, z), P(1.25f, 0.07f, 0.80f), Paints.Black with { Rough = 0.06f, Metal = 0.4f }, 0.03f);
        k.Pop();
        foreach (var s in new[] { -1f, 1f })
        {
            // Engine pods: intake forward, a hot ring behind.
            k.Push(new Transform3D(new Basis(Vector3.Up, Vector3.Right, Vector3.Forward), P(-a + 0.05f, 1.75f, s * 1.22f)));
            k.Lathe(new Vector2[] { new(0.30f, 0.02f), new(0.42f, 0), new(0.47f, 0.10f), new(0.48f, 0.55f), new(0.54f, 0.75f), new(0.54f, 2.2f), new(0.46f, 2.75f), new(0.40f, 2.80f), new(0.34f, 2.62f), new(0, 2.5f) }, Paints.DarkSteel, 20);
            k.Lathe(new Vector2[] { new(0.55f, 1.0f), new(0.57f, 1.03f), new(0.57f, 1.7f), new(0.55f, 1.73f) }, mark, 20);
            k.Lathe(new Vector2[] { new(0, 0.10f), new(0.30f, 0.10f), new(0.30f, 0.02f) }, Paints.WarmLight with { Tint = new Color(1, 0.45f, 0.2f), Glow = 1.3f }, 20);
            k.Pop();
            // Side doors, panel lines, vents, a stripe and the name.
            k.Box(P(-0.3f, 1.56f, s * 1.355f), P(1.7f, 0.62f, 0.05f), skin.Darker(0.88f), 0.03f);
            k.Box(P(-0.3f, 2.52f, s * 1.095f), P(1.7f, 0.85f, 0.05f), skin.Darker(0.88f), 0.03f);
            k.Box(P(2.0f, 1.58f, s * 1.36f), P(1.5f, 0.40f, 0.04f), mark, 0.02f);
            k.Box(P(-2.45f, 2.6f, s * 1.09f), P(1.3f, 0.5f, 0.04f), Paints.Grille, 0.01f);
            k.Box(P(-0.3f, 2.05f, s * 1.30f), P(6.0f, 0.05f, 0.05f), Paints.CyanStrip with { Glow = 2.4f }, 0);
            k.Decal(Marks.Kestrel, P(1.35f, 2.62f, s * 1.105f), Vector3.Back * s, Vector3.Up, 1.7f, 0.42f, new Color(0.18f, 0.18f, 0.2f), 0, 0.012f);
            k.Decal(Marks.Runs, P(-1.9f, 1.58f, s * 1.362f), Vector3.Back * s, Vector3.Up, 1.6f, 0.8f, null, 0, 0.004f);
            // Tail fins leaning out, above everybody's head.
            k.Push(new Transform3D(Basis.FromEuler(new Vector3(s * 0.38f, 0, 0)), P(-a + 1.2f, h - 0.3f, s * 0.72f)));
            k.Prism(new Vector2[] { new(-0.75f, 0), new(-1.25f, 1.55f), new(-0.70f, 1.60f), new(0.95f, 0) }, 0.13f, skin, 0.04f);
            k.Box(P(-0.95f, 1.40f, 0), P(0.5f, 0.24f, 0.15f), mark, 0.02f);
            k.Box(P(-1.0f, 1.60f, 0), P(0.18f, 0.06f, 0.08f), Paints.RedBlink with { Glow = 5f }, 0);
            k.Pop();
        }
        // Spine: a hatch, plates, an aerial.
        k.Block(P(-0.4f, h - 0.02f, 0), P(1.3f, 0.08f, 1.0f), Paints.Slate, 0.03f);
        k.Block(P(-2.5f, h - 0.02f, 0), P(1.7f, 0.10f, 1.1f), Paints.Grille, 0.02f);
        k.Decal(Marks.Badge, P(1.05f, h + 0.002f, 0), Vector3.Up, Vector3.Right, 1.2f, 1.2f, new Color(0.85f, 0.40f, 0.16f));
        k.Bar(P(0.5f, h, 0.5f), P(0.35f, h + 1.0f, 0.55f), 0.012f, Paints.Black, 5);
        // The loading ramp, down, at the tail.
        k.Box(P(-a + 0.28f, 1.52f, 0), P(0.10f, 0.72f, 1.7f), Paints.Black, 0.02f);
        k.Box(P(-a + 0.21f, 1.88f, 0), P(0.04f, 0.05f, 1.4f), Paints.WarmLight, 0);
    }

    // Indoors ----------------------------------------------------------------------------------------------------------------------------

    /// <summary>What holds the core: a heavy plinth, a ring of clamps, light from below. The core itself is separate, since it gets stolen.</summary>
    private static void Cradle(Kit k, float w, float d, float h)
    {
        k.Block(Vector3.Zero, P(w, 0.16f, d), Paints.DarkSteel, 0.05f);
        k.Taper(P(0, 0.16f, 0), new Vector2(w * 0.84f, d * 0.84f), new Vector2(w * 0.62f, d * 0.62f), 0.46f, Paints.Bone, 0.05f);
        k.Drum(P(0, 0.62f, 0), 0.30f, 0.05f, Paints.CyanStrip, 20, 0.01f);
        k.Lathe(new Vector2[] { new(0.31f, 0.60f), new(0.42f, 0.60f), new(0.44f, 0.66f), new(0.36f, 0.72f), new(0.31f, 0.70f) }, Paints.DarkSteel, 20);
        for (var i = 0; i < 4; i++)
        {
            k.Push(Vector3.Zero, 45 + 90 * i);
            k.Prism(new Vector2[] { new(0.36f, 0.6f), new(0.54f, 0.6f), new(0.52f, 1.08f), new(0.40f, h), new(0.30f, h), new(0.40f, 1.05f) }, 0.12f, Paints.Orange, 0.02f);
            k.Pop();
            k.Push(Vector3.Zero, 90 * i);
            k.Box(P(0, 0.09f, w / 2 - 0.0f), P(w * 0.6f, 0.05f, 0.02f), Paints.CyanStrip, 0);
            k.Pop();
        }
        k.Decal(Marks.Core, P(0, 0.37f, w * 0.385f), P(0, 0.22f, 1), Vector3.Up, 0.6f, 0.3f, null, 0, 0.012f);
    }

    /// <summary>The core: a caged glass cell of light, the brightest thing indoors.</summary>
    public static void Core(Kit k)
    {
        k.Lathe(new Vector2[] { new(0, 0), new(0.15f, 0), new(0.18f, 0.03f), new(0.18f, 0.12f), new(0.13f, 0.15f) }, Paints.Steel, 16);
        k.Lathe(new Vector2[] { new(0.115f, 0.13f), new(0.12f, 0.45f) }, Paints.CyanLight with { Glow = 7.9f, Lit = Lit.Strip }, 16);
        k.Lathe(new Vector2[] { new(0.13f, 0.43f), new(0.18f, 0.46f), new(0.18f, 0.55f), new(0.14f, 0.59f), new(0, 0.59f) }, Paints.Steel, 16);
        for (var i = 0; i < 4; i++)
        {
            var a = Mathf.Tau * i / 4 + 0.4f;
            Vector3 o = P(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.155f;
            k.Bar(o + Vector3.Up * 0.1f, o + Vector3.Up * 0.48f, 0.017f, Paints.Amber, 6);
        }
        k.Pipe(new[] { P(-0.10f, 0.58f, 0), P(-0.10f, 0.68f, 0), P(0.10f, 0.68f, 0), P(0.10f, 0.58f, 0) }, 0.016f, Paints.Black, 0.04f, 6);
    }

    private static void Rack(Kit k, float w, float d, float h, Random rng)
    {
        // The long side is the front, whichever way the box lies.
        if (d > w) { k.Push(Vector3.Zero, 90); (w, d) = (d, w); }
        else k.Push(Vector3.Zero, 0);
        var bays = Mathf.Max(1, Mathf.RoundToInt(w / 0.8f));
        k.Block(Vector3.Zero, P(w, 0.12f, d), Paints.Black, 0.02f);
        for (var b = 0; b < bays; b++)
        {
            var x = -w / 2 + w * (b + 0.5f) / bays;
            k.Block(P(x, 0.12f, 0), P(w / bays - 0.02f, h - 0.12f, d - 0.05f), Paints.Slate, 0.03f);
            foreach (var s in new[] { -1f, 1f })
            {
                k.Box(P(x, h / 2 + 0.05f, s * (d / 2 - 0.025f)), P(w / bays - 0.12f, h - 0.34f, 0.02f), Paints.Black, 0);
                for (var y = 0.34f; y < h - 0.25f; y += 0.22f)
                {
                    k.Box(P(x, y, s * (d / 2 - 0.012f)), P(w / bays - 0.16f, 0.17f, 0.02f), Paints.DarkSteel, 0);
                    for (var i = 0; i < 3; i++)
                        if (rng.NextDouble() < 0.8)
                            k.Box(P(x - w / bays * 0.32f + i * 0.055f, y, s * (d / 2 + 0.001f)), P(0.03f, 0.022f, 0.004f), rng.NextDouble() < 0.7 ? Paints.CyanLight with { Lit = Lit.Flicker } : Paints.WarmLight, 0);
                }
            }
            k.Box(P(x, h + 0.0f, 0), P(w / bays * 0.7f, 0.03f, d * 0.4f), Paints.CyanStrip with { Glow = 1.8f }, 0);
        }
        k.Pop();
    }

    private static void Switchgear(Kit k, float w, float d, float h)
    {
        k.Push(Vector3.Zero, -90);
        (w, d) = (d, w);
        for (var b = 0; b < 3; b++)
        {
            var x = -w / 2 + w * (b + 0.5f) / 3;
            k.Block(P(x, 0, 0), P(w / 3 - 0.03f, h, d - 0.04f), Paints.Sage, 0.04f);
            foreach (var s in new[] { -1f, 1f })
            {
                k.Box(P(x, h * 0.36f, s * (d / 2 - 0.01f)), P(w / 3 - 0.16f, h * 0.5f, 0.03f), Paints.Slate, 0.015f);
                k.Decal(b == 1 ? Marks.Danger : Marks.Volts, P(x, h * 0.42f, s * (d / 2 + 0.006f)), Vector3.Back * s, Vector3.Up, 0.36f, b == 1 ? 0.36f : 0.18f);
                k.Decal(Marks.Screen(b + 1), P(x, h * 0.78f, s * (d / 2 - 0.018f)), Vector3.Back * s, Vector3.Up, 0.42f, 0.32f, null, 1.6f);
                k.Box(P(x + 0.27f, h * 0.36f, s * (d / 2 + 0.03f)), P(0.05f, 0.34f, 0.05f), Paints.Red, 0.012f);
            }
        }
        k.Pop();
    }

    private static void Console(Kit k, float w, float d, float h, Random rng)
    {
        // Operator's side is +z: a sloping desk with screens leaning back from it.
        k.Block(P(0, 0, -d * 0.08f), P(w - 0.06f, h * 0.66f, d * 0.72f), Paints.Slate, 0.03f);
        k.Push(new Transform3D(new Basis(Vector3.Back, Vector3.Up, Vector3.Left), Vector3.Zero));
        k.Prism(new Vector2[] { new(d / 2, h * 0.66f), new(d / 2, h * 0.73f), new(-d * 0.05f, h * 0.82f), new(-d * 0.22f, h), new(-d / 2, h), new(-d / 2, h * 0.62f) }, w, Paints.Bone, 0.025f);
        k.Pop();
        var n = Mathf.Max(1, Mathf.RoundToInt(w / 0.75f));
        for (var i = 0; i < n; i++)
        {
            var x = -w / 2 + w * (i + 0.5f) / n;
            k.Decal(Marks.Screen(i + rng.Next(4)), P(x, h * 0.91f, -d * 0.135f), P(0, d * 0.17f, h * 0.18f), Vector3.Up, w / n * 0.8f, h * 0.2f, null, 2.2f, 0.012f);
            for (var b = 0; b < 5; b++) k.Box(P(x - 0.2f + b * 0.1f, h * 0.765f, d * 0.25f), P(0.05f, 0.03f, 0.05f), b % 3 == 0 ? Paints.WarmLight with { Glow = 1.5f } : Paints.Black, 0.008f);
        }
    }

    private static void HoloTable(Kit k, float w, float d, float h)
    {
        k.Taper(Vector3.Zero, new Vector2(w * 0.62f, d * 0.62f), new Vector2(w * 0.8f, d * 0.8f), h * 0.72f, Paints.Slate, 0.04f);
        k.Block(P(0, h * 0.72f, 0), P(w, h * 0.22f, d), Paints.DarkSteel, 0.07f, true);
        k.Block(P(0, h * 0.93f, 0), P(w - 0.3f, 0.05f, d - 0.3f), Paints.Black with { Rough = 0.15f }, 0.01f);
        k.Decal(Marks.Screen(0), P(-w * 0.17f, h * 0.93f + 0.051f, 0), Vector3.Up, Vector3.Forward, d * 0.7f, d * 0.7f, null, 2.6f);
        k.Decal(Marks.Screen(3), P(w * 0.25f, h * 0.93f + 0.051f, 0), Vector3.Up, Vector3.Forward, d * 0.42f, d * 0.6f, null, 2.0f);
        foreach (var s in new[] { -1f, 1f }) k.Box(P(0, h * 0.80f, s * (d / 2)), P(w * 0.7f, 0.04f, 0.02f), Paints.CyanStrip, 0);
    }

    private static void Desk(Kit k, float w, float d, float h)
    {
        k.Block(P(0, h - 0.07f, 0), P(w, 0.07f, d), Paints.Sand.Darker(0.7f), 0.02f, true);
        k.Block(P(-w / 2 + 0.26f, 0, 0), P(0.46f, h - 0.07f, d - 0.10f), Paints.Slate, 0.025f);
        k.Block(P(w / 2 - 0.05f, 0, 0), P(0.06f, h - 0.07f, d - 0.10f), Paints.Slate, 0.015f);
        k.Box(P(0.1f, h + 0.24f, d * 0.26f), P(0.62f, 0.38f, 0.04f), Paints.Black, 0.015f);
        k.Block(P(0.1f, h, d * 0.28f), P(0.2f, 0.06f, 0.14f), Paints.Black, 0.01f);
        foreach (var s in new[] { -1f, 1f }) k.Decal(Marks.Screen(s > 0 ? 3 : 2), P(0.1f, h + 0.24f, d * 0.26f + s * 0.021f), Vector3.Back * s, Vector3.Up, 0.56f, 0.33f, null, 1.8f, 0.002f);
        k.Box(P(-w * 0.25f, h + 0.01f, -d * 0.1f), P(0.3f, 0.02f, 0.22f), Paints.Bone, 0.004f);
        k.Drum(P(w * 0.38f, h, -d * 0.15f), 0.045f, 0.1f, Paints.Orange, 10, 0.008f);
        // His own corner of it: a picture in a frame, a lamp, papers he has not got to.
        k.Box(P(-w * 0.40f, h + 0.09f, d * 0.24f), P(0.15f, 0.18f, 0.025f), Paints.Orange.Darker(0.6f), 0.006f);
        k.Box(P(-w * 0.40f, h + 0.09f, d * 0.24f - 0.015f), P(0.11f, 0.14f, 0.004f), Paints.Bone, 0);
        k.Drum(P(w * 0.40f, h, d * 0.28f), 0.06f, 0.02f, Paints.DarkSteel, 12, 0.005f);
        k.Bar(P(w * 0.40f, h, d * 0.28f), P(w * 0.36f, h + 0.34f, d * 0.20f), 0.012f, Paints.DarkSteel, 6);
        k.Box(P(w * 0.33f, h + 0.34f, d * 0.12f), P(0.12f, 0.05f, 0.18f), Paints.WarmLight with { Glow = 1.4f }, 0.015f);
        for (var i = 0; i < 4; i++) k.Box(P(-w * 0.10f + i * 0.02f, h + 0.012f + i * 0.012f, -d * 0.26f), P(0.22f, 0.012f, 0.30f), i == 2 ? Paints.Teal : Paints.Bone.Darker(0.95f), 0);
    }

    private static void Table(Kit k, float w, float d, float h, Random rng)
    {
        k.Block(P(0, h - 0.07f, 0), P(w, 0.07f, d), Paints.Steel with { Metal = 0.4f }, 0.025f, true);
        foreach (var x in new[] { -w * 0.38f, w * 0.38f })
        {
            k.Block(P(x, 0, 0), P(0.10f, h - 0.07f, d * 0.3f), Paints.DarkSteel, 0.02f);
            k.Block(P(x, 0, 0), P(0.14f, 0.05f, d * 0.8f), Paints.DarkSteel, 0.015f);
        }
        for (var i = 0; i < 6; i++)
        {
            var at = P((float)(rng.NextDouble() - 0.5) * w * 0.8f, h, (float)(rng.NextDouble() - 0.5) * d * 0.7f);
            if (i % 2 == 0) k.Drum(at, 0.04f, 0.10f, i == 0 ? Paints.Orange : Paints.Bone, 10, 0.008f);
            else k.Block(at, P(0.32f, 0.025f, 0.22f), i == 1 ? Paints.Olive : Paints.Slate, 0.01f);
        }
        // A hand of cards left face down, and the pot.
        for (var i = 0; i < 9; i++)
        {
            k.Push(P((float)(rng.NextDouble() - 0.5) * w * 0.5f, h, (float)(rng.NextDouble() - 0.5) * d * 0.6f), (float)rng.NextDouble() * 360);
            k.Block(P(0, 0.001f, 0), P(0.065f, 0.004f, 0.095f), i % 3 == 0 ? Paints.Bone : Paints.Red, 0);
            k.Pop();
        }
    }

    private static void Counter(Kit k, float w, float d, float h, Random rng)
    {
        k.Block(Vector3.Zero, P(w - 0.04f, h - 0.06f, d - 0.06f), Paints.Bone, 0.02f);
        k.Block(P(0, h - 0.06f, 0), P(w, 0.06f, d), Paints.DarkSteel, 0.015f, true);
        for (var i = 0; i < 4; i++) k.Box(P(-w / 2 + w * (i + 0.5f) / 4, h * 0.46f, d / 2 - 0.02f), P(w / 4 - 0.06f, h * 0.7f, 0.03f), Paints.Teal, 0.012f);
        k.Block(P(-w * 0.3f, h, -0.04f), P(0.42f, 0.32f, 0.36f), Paints.DarkSteel, 0.03f);
        k.Box(P(-w * 0.3f, h + 0.16f, 0.145f), P(0.24f, 0.16f, 0.01f), Paints.WarmLight with { Glow = 1.6f }, 0);
        k.Drum(P(w * 0.1f, h, 0), 0.09f, 0.24f, Paints.Steel, 14, 0.02f);
        for (var i = 0; i < 3; i++) k.Drum(P(w * 0.25f + i * 0.12f, h, 0.05f * (i % 2)), 0.04f, 0.09f, i == 1 ? Paints.Orange : Paints.Bone, 10, 0.008f);
    }

    private static void Lockers(Kit k, float w, float d, float h, int doors, Finish paint)
    {
        k.Block(Vector3.Zero, P(w, 0.10f, d), Paints.Black, 0.01f);
        k.Block(P(0, 0.10f, 0), P(w, h - 0.10f, d - 0.04f), paint.Darker(0.8f), 0.02f);
        for (var i = 0; i < doors; i++)
            foreach (var s in new[] { -1f, 1f })
            {
                var x = -w / 2 + w * (i + 0.5f) / doors;
                k.Box(P(x, h * 0.53f, s * (d / 2 - 0.02f)), P(w / doors - 0.03f, h - 0.22f, 0.03f), paint, 0.014f);
                k.Box(P(x, h * 0.80f, s * (d / 2 - 0.003f)), P(w / doors * 0.5f, 0.14f, 0.006f), Paints.Grille, 0);
                k.Box(P(x + w / doors * 0.32f, h * 0.52f, s * (d / 2 + 0.002f)), P(0.03f, 0.16f, 0.03f), Paints.Steel, 0.008f);
            }
        k.Block(P(-w * 0.2f, h, 0), P(w * 0.3f, 0.2f, d * 0.6f), Paints.Olive, 0.04f);
    }

    private static void Shelf(Kit k, float w, float d, float h, Random rng)
    {
        foreach (var z in new[] { -d / 2 + 0.03f, 0, d / 2 - 0.03f }) foreach (var x in new[] { -w / 2 + 0.03f, w / 2 - 0.03f }) k.Block(P(x, 0, z), P(0.05f, h, 0.05f), Paints.Orange, 0.01f);
        for (var i = 0; i < 4; i++)
        {
            var y = 0.10f + i * (h - 0.18f) / 3;
            k.Block(P(0, y, 0), P(w, 0.05f, d), Paints.Steel, 0.01f, true);
            if (i == 3) break;
            for (var z = -d / 2 + 0.25f; z < d / 2 - 0.2f; z += 0.42f)
            {
                if (rng.NextDouble() < 0.18) continue;
                var f = CrateColours[rng.Next(CrateColours.Length)];
                k.Block(P(0, y + 0.05f, z), P(w * (0.7f + 0.2f * (float)rng.NextDouble()), 0.18f + 0.26f * (float)rng.NextDouble(), 0.36f), f, 0.025f);
            }
        }
    }

    private static void Couch(Kit k, float w, float d, float h)
    {
        k.Block(P(0, 0, 0), P(w - 0.06f, 0.20f, d - 0.06f), Paints.Black, 0.02f);
        k.Block(P(-w * 0.38f, 0.1f, 0), P(w * 0.24f, h - 0.1f, d), Paints.Canvas.Darker(0.8f), 0.07f);
        for (var i = 0; i < 2; i++) k.Block(P(w * 0.10f, 0.20f, (i - 0.5f) * (d / 2 - 0.1f)), P(w * 0.72f, 0.24f, d / 2 - 0.14f), Paints.Canvas, 0.07f);
        foreach (var s in new[] { -1f, 1f }) k.Block(P(0.04f, 0.1f, s * (d / 2 - 0.08f)), P(w * 0.9f, 0.48f, 0.16f), Paints.Canvas.Darker(0.8f), 0.05f);
        k.Push(new Transform3D(Basis.FromEuler(new Vector3(0.1f, 0.5f, 0.5f)), P(-w * 0.10f, 0.42f, -d * 0.28f)));
        k.Block(Vector3.Zero, P(0.12f, 0.36f, 0.36f), Paints.Orange with { Stuff = Stuff.Cloth }, 0.05f);
        k.Pop();
        k.Block(P(w * 0.10f, 0.43f, d * 0.22f), P(w * 0.66f, 0.05f, d * 0.26f), Paints.Blanket, 0.02f);
    }

    private static void Bunk(Kit k, float w, float d, float h, Random rng)
    {
        foreach (var x in new[] { -1f, 1f }) foreach (var z in new[] { -1f, 1f }) k.Block(P(x * (w / 2 - 0.04f), 0, z * (d / 2 - 0.04f)), P(0.07f, h, 0.07f), Paints.DarkSteel, 0.015f);
        foreach (var y in new[] { 0.36f, h - 0.42f })
        {
            k.Block(P(0, y, 0), P(w - 0.04f, 0.09f, d - 0.04f), Paints.DarkSteel, 0.02f, true);
            k.Block(P(0, y + 0.09f, 0), P(w - 0.14f, 0.13f, d - 0.14f), Paints.Bone.Darker(0.85f), 0.05f);
            var pulled = 0.55f + 0.2f * (float)rng.NextDouble();
            k.Block(P(0, y + 0.13f, d * (1 - pulled) / 2 - 0.05f), P(w - 0.10f, 0.12f, d * pulled - 0.05f), rng.NextDouble() < 0.5 ? Paints.Blanket : Paints.Olive with { Stuff = Stuff.Cloth }, 0.05f);
            k.Block(P(0, y + 0.20f, -d / 2 + 0.30f), P(w * 0.6f, 0.10f, 0.34f), Paints.Bone, 0.045f);
        }
        for (var i = 0; i < 4; i++) k.Bar(P(w / 2 - 0.02f, 0.5f + i * 0.28f, d / 2 - 0.45f), P(w / 2 - 0.02f, 0.5f + i * 0.28f, d / 2 - 0.08f), 0.014f, Paints.Steel, 5);
        k.Block(P(0, 0, d * 0.22f), P(w * 0.7f, 0.26f, 0.6f), Paints.Olive, 0.03f);
        // Boots half under it, a book on the blanket, a towel over the rail, pictures by the pillow.
        for (var i = 0; i < 2; i++)
        {
            k.Block(P(w / 2 + 0.02f, 0, -d * 0.10f + i * 0.14f), P(0.26f, 0.09f, 0.10f), Paints.Rubber, 0.025f);
            k.Block(P(w / 2 - 0.06f, 0.08f, -d * 0.10f + i * 0.14f), P(0.11f, 0.16f, 0.10f), Paints.Rubber, 0.025f);
        }
        k.Block(P(0.06f, h - 0.17f, d * 0.05f), P(0.15f, 0.03f, 0.21f), CrateColours[rng.Next(CrateColours.Length)], 0.004f);
        k.Box(P(-w * 0.10f, h - 0.16f, d / 2 - 0.02f), P(0.34f, 0.46f, 0.03f), rng.NextDouble() < 0.5 ? Paints.Blanket : Paints.Canvas, 0.012f);
    }
}
