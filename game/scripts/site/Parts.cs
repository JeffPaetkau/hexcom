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
internal static partial class Parts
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
            case "rock": Rock(k, p, w, d, h, rng); break;
            case "crate": Crate(k, w, d, h, rng); break;
            case "crate-tall": TallCrate(k, w, d, h, rng); break;
            case "barrier": Barrier(k, p, w, d, h, rng); break;
            case "block": ConcreteBlock(k, w, d, h); break;
            case "container": Container(k, w, d, h, rng, 0, Coded(p)); break;
            case "container-stack":
                Container(k, w, d, h / 2, rng, 0, Coded(p));
                k.Push(new Vector3(0.09f, h / 2, 0.04f), 0.8f);
                Container(k, w, d, h / 2, rng, 1, Coded(p) + 3);
                k.Pop();
                break;
            case "carrier": Walker(k, w, d, h); break;
            case "rover": Skiff(k, w, d, h); break;
            case "wreck": Downed(k, w, d, h); break;
            case "loader": Stevedore(k, w, d, h); break;
            case "shuttle": Shuttle(k, w, d, h); break;
            case "generator": Generator(k, w, d, h); break;
            case "cooler": Cooler(k, Vector3.Zero, w, d, h); break;
            case "tank-round": RoundTank(k, w / 2, h, p.Id.Contains("fuel")); break;
            case "tank-long": LongTank(k, w, d, h); break;
            case "drums": Flasks(k, w, d, h); break;
            case "drum": Coil(k, w, d, h); break;
            case "pipes": PipeStack(k, w, d, h); break;
            case "dish": RelayFoot(k, w, d, h); break;
            case "core": Cradle(k, w, d, h); break;
            case "rack": Rack(k, w, d, h, rng); break;
            case "switchgear": Switchgear(k, w, d, h); break;
            case "console": Console(k, w, d, h, rng); break;
            case "holotable": MapTable(k, w, d, h, rng); break;
            case "desk": Desk(k, w, d, h, rng); break;
            case "table": Table(k, w, d, h, rng); break;
            case "counter": Counter(k, w, d, h, rng); break;
            case "cabinet": Lockers(k, w, d, h, 3, Locker); break;
            case "lockers": Lockers(k, w, d, h, 6, Locker.Darker(0.88f)); break;
            case "shelf": Shelf(k, w, d, h, rng); break;
            case "couch": Couch(k, w, d, h); break;
            case "bunk": Bunk(k, w, d, h, rng); break;
            default: k.Block(Vector3.Zero, new Vector3(w, h, d), Paints.Slate); break;
        }
        k.Pop();
        k.Floor = 0;
    }

    private static readonly string[] Stones = { "boulder-a", "boulder-b", "boulder-c", "boulder-d", "boulder-e", "boulder-f" };

    /// <summary>A boulder that is cover: whichever scanned one, turned whichever way, comes nearest to the box, and a little of it below ground.</summary>
    private static void Rock(Kit k, Prop p, float w, float d, float h, Random rng)
    {
        const float sunk = 0.34f;
        var box = P(w * 1.05f, h * (1 + sunk), d * 1.05f);
        var best = (Id: Stones[0], Turn: 0, Off: float.MaxValue);
        foreach (var id in Stones)
            for (var turn = 0; turn < 4; turn++)
            {
                var s = Scans.Of(id).Size;
                var by = turn % 2 == 0 ? P(box.X / s.X, box.Y / s.Y, box.Z / s.Z) : P(box.Z / s.X, box.Y / s.Y, box.X / s.Z);
                // Chance breaks near ties, so that a row of like boxes is not a row of like stones.
                var off = Mathf.Log(Mathf.Max(by.X, Mathf.Max(by.Y, by.Z)) / Mathf.Min(by.X, Mathf.Min(by.Y, by.Z))) + 0.30f * (float)rng.NextDouble();
                if (off < best.Off) best = (id, turn, off);
            }
        var g = 0.46f + 0.07f * (float)rng.NextDouble();
        k.Scan(best.Id, P(0, -h * sunk, 0), best.Turn % 2 == 0 ? box : P(box.Z, box.Y, box.X), best.Turn * 90, new Color(g, g, g));
    }

    private static Vector3 P(float x, float y, float z) => new(x, y, z);

    private static readonly Finish Locker = new(Stuff.Dark, new Color(0.43f, 0.45f, 0.43f), 0.62f, 0.05f);
    private static readonly Finish Plastic = new(Stuff.Dark, new Color(0.19f, 0.19f, 0.19f), 0.5f);
    private static readonly Finish Sheet = new(Stuff.Cloth, new Color(0.80f, 0.79f, 0.74f), 0.95f);

    private static void PipeStack(Kit k, float w, float d, float h)
    {
        foreach (var x in new[] { -w * 0.33f, w * 0.33f })
        {
            k.Block(P(x, 0, 0), P(0.14f, 0.10f, d), Board.Darker(0.8f), 0.008f);
            foreach (var z in new[] { -1f, 1f }) k.Block(P(x, 0, z * (d / 2 - 0.04f)), P(0.08f, h, 0.07f), Board.Darker(0.9f), 0.006f);
        }
        var r = (d - 0.18f) / 6;
        var rows = 0;
        for (var y = 0.10f + r; y + r < h + 0.03f; y += r * 1.75f, rows++)
            for (var i = 0; i < 3 - rows % 2; i++)
            {
                var z = (i - (2 - rows % 2) / 2f) * r * 2.02f;
                var shift = ((i * 7 + rows * 5) % 4 - 1.5f) * 0.09f;
                // Wound composite, straight from the works and left: two makes of it.
                var f = (i + rows) % 3 == 0 ? Composite[2].Darker(1.05f) : Composite[1].Darker(1.02f);
                k.Bar(P(-w / 2 + 0.16f + shift, y, z), P(w / 2 - 0.16f + shift, y, z), r, f, 18, false);
                foreach (var e in new[] { -1f, 1f })
                {
                    k.Push(new Transform3D(new Basis(Vector3.Up, Vector3.Right * e, Vector3.Forward * e), P(e * (w / 2 - 0.16f) + shift, y, z)));
                    k.Lathe(new Vector2[] { new(r, 0), new(r * 0.93f, 0.001f) }, f, 18);
                    k.Lathe(new Vector2[] { new(r * 0.93f, 0.0005f), new(0, 0.0005f) }, Paints.Black.Darker(0.3f), 18);
                    k.Pop();
                }
            }
    }

    // Plant ----------------------------------------------------------------------------------------------------------------------------

    private static void LongTank(Kit k, float w, float d, float h)
    {
        var r = d * 0.46f;
        var y = h - r - 0.16f;
        var f = new Finish(Stuff.Paint, new Color(0.585f, 0.580f, 0.550f), 0.62f, 0.05f);
        foreach (var x in new[] { -w * 0.29f, w * 0.29f }) k.Prism(new Vector2[] { new(x - 0.16f, 0), new(x + 0.16f, 0), new(x + 0.16f, y - r * 0.45f), new(x - 0.16f, y - r * 0.45f) }, d * 0.88f, Paints.Concrete, 0.02f);
        k.Push(new Transform3D(new Basis(Vector3.Down, Vector3.Right, Vector3.Back), P(-w / 2, y, 0)));
        k.Lathe(new Vector2[] { new(0, 0), new(r * 0.45f, 0.03f), new(r * 0.80f, 0.13f), new(r * 0.95f, 0.26f), new(r, 0.42f), new(r, w - 0.42f), new(r * 0.95f, w - 0.26f), new(r * 0.80f, w - 0.13f), new(r * 0.45f, w - 0.03f), new(0, w) }, f, 32);
        foreach (var x in new[] { w * 0.21f, w * 0.79f }) k.Lathe(new Vector2[] { new(r, x - 0.06f), new(r + 0.012f, x - 0.055f), new(r + 0.012f, x + 0.055f), new(r, x + 0.06f) }, Paints.Galvanised, 32);
        foreach (var x in new[] { 0.43f, w / 2, w - 0.43f }) k.Lathe(new Vector2[] { new(r + 0.003f, x - 0.008f), new(r + 0.003f, x + 0.008f) }, f.Darker(0.7f), 32);
        k.Pop();
        k.Drum(P(-w * 0.14f, y + r - 0.03f, 0), 0.24f, 0.13f, f.Darker(0.92f), 16, 0.012f);
        k.Box(P(w * 0.16f, y + r + 0.06f, 0), P(w * 0.36f, 0.03f, 0.42f), Paints.Tread, 0.005f);
        k.Bar(P(w * 0.40f, y + r - 0.05f, 0), P(w * 0.40f, y + r + 0.35f, 0), 0.03f, Paints.Galvanised, 8);
        foreach (var z in new[] { -1f, 1f })
        {
            k.Decal(Marks.Flame, P(0.55f, y, z * (r + 0.004f)), Vector3.Back * z, Vector3.Up, 0.34f, 0.34f, null, 0, 0.012f);
            foreach (var x in new[] { -w * 0.22f, w * 0.18f }) k.Decal(Marks.RustRuns, P(x, y - 0.1f, z * (r + 0.004f)), Vector3.Back * z, Vector3.Up, 1.3f, 0.9f, new Color(1, 1, 1, 0.6f), 0, 0.02f);
        }
        foreach (var z in new[] { -0.17f, 0.17f }) k.Bar(P(w * 0.30f, 0.05f, r + 0.10f + z * 0.02f), P(w * 0.30f + z, y + r * 0.6f, r * 0.9f), 0.014f, Paints.Galvanised, 5);
        k.Pipe(new[] { P(w * 0.2f, 0.6f, r * 0.3f), P(w * 0.2f, 0.22f, r * 0.7f), P(w * 0.46f, 0.22f, r * 0.7f), P(w * 0.46f, 0.02f, r * 0.7f) }, 0.04f, Paints.Iron);
        k.Lathe(new Vector2[] { new(0.08f, 0), new(0.095f, 0.012f), new(0.08f, 0.024f) }, Paints.Red, 12, P(w * 0.33f, 0.31f, r * 0.7f));
    }

    // Indoors ----------------------------------------------------------------------------------------------------------------------------

    /// <summary>The core: a machined cell in a cage with a carrying handle, a small window in it that is lit.</summary>
    public static void Core(Kit k)
    {
        k.Lathe(new Vector2[] { new(0, 0), new(0.16f, 0), new(0.18f, 0.02f), new(0.18f, 0.12f), new(0.14f, 0.14f) }, Paints.Steel, 20);
        k.Lathe(new Vector2[] { new(0.12f, 0.13f), new(0.12f, 0.22f) }, Plastic, 20);
        k.Lathe(new Vector2[] { new(0.112f, 0.22f), new(0.112f, 0.36f) }, Paints.WhiteLight with { Tint = new Color(0.72f, 0.92f, 1f), Glow = 2.6f }, 20);
        k.Lathe(new Vector2[] { new(0.12f, 0.36f), new(0.12f, 0.45f) }, Plastic, 20);
        k.Lathe(new Vector2[] { new(0.14f, 0.43f), new(0.18f, 0.46f), new(0.18f, 0.55f), new(0.15f, 0.58f), new(0, 0.58f) }, Paints.Steel, 20);
        for (var i = 0; i < 4; i++)
        {
            var a = Mathf.Tau * i / 4 + 0.4f;
            Vector3 o = P(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.158f;
            k.Bar(o + Vector3.Up * 0.1f, o + Vector3.Up * 0.48f, 0.014f, Paints.Galvanised, 6);
        }
        k.Pipe(new[] { P(-0.10f, 0.57f, 0), P(-0.10f, 0.68f, 0), P(0.10f, 0.68f, 0), P(0.10f, 0.57f, 0) }, 0.014f, Paints.Rubber, 0.04f, 6);
    }

    private static void Switchgear(Kit k, float w, float d, float h)
    {
        k.Push(Vector3.Zero, -90);
        (w, d) = (d, w);
        var n = Mathf.RoundToInt(w / 0.7f);
        for (var b = 0; b < n; b++)
        {
            float x = -w / 2 + w * (b + 0.5f) / n, wide = w / n - 0.012f;
            k.Block(P(x, 0, 0), P(wide, h - (b % 2) * 0.12f, d - 0.04f), Locker.Darker(0.96f + 0.03f * (b % 3)), 0.01f);
            foreach (var s in new[] { -1f, 1f })
            {
                k.Box(P(x, h * 0.44f, s * (d / 2 - 0.014f)), P(wide - 0.06f, h * 0.72f, 0.02f), Locker.Darker(0.93f), 0.006f);
                k.Decal(Marks.Volts, P(x, h * 0.62f, s * (d / 2 - 0.002f)), Vector3.Back * s, Vector3.Up, 0.20f, 0.20f);
                k.Box(P(x + wide * 0.36f, h * 0.46f, s * (d / 2 + 0.008f)), P(0.03f, 0.16f, 0.03f), Plastic, 0.006f);
                for (var i = 0; i < 3; i++) k.Box(P(x - 0.12f + 0.12f * i, h * 0.77f, s * (d / 2)), P(0.09f, 0.10f, 0.015f), i == b % 3 ? Paints.Black : Paints.Bone, 0.004f);
            }
        }
        for (var i = 0; i < 5; i++) k.Pipe(new[] { P(-w * 0.4f + 0.22f * i, h - 0.1f, 0.1f), P(-w * 0.4f + 0.22f * i, h + 0.1f, 0.1f), P(w * 0.45f, h + 0.1f + 0.03f * i, 0.1f - 0.05f * i) }, 0.02f, Paints.Rubber, 0.12f, 6);
        k.Pop();
    }

    private static void Desk(Kit k, float w, float d, float h, Random rng)
    {
        // One slab that turns down into its own two ends, with a drawer let into one of them.
        k.Box(P(0, h - 0.03f, 0), P(w, 0.06f, d), Moulded, 0.025f);
        foreach (var s in new[] { -1f, 1f }) k.Block(P(s * (w / 2 - 0.20f), 0, 0), P(0.36f, h - 0.05f, d - 0.10f), Moulded.Darker(0.84f), 0.03f);
        k.Box(P(0, h * 0.56f, d * 0.30f), P(w - 0.7f, h * 0.62f, 0.03f), Moulded.Darker(0.78f), 0.008f);
        foreach (var z in new[] { -1f, 1f }) foreach (var y in new[] { 0.24f, 0.50f }) { k.Box(P(-w / 2 + 0.20f, y, z * (d / 2 - 0.052f)), P(0.30f, 0.225f, 0.012f), Moulded.Darker(0.94f), 0.005f); k.Box(P(-w / 2 + 0.20f, y + 0.07f, z * (d / 2 - 0.046f)), P(0.16f, 0.022f, 0.012f), Ebon, 0.004f); }
        k.Push(P(0.12f, h, d * 0.22f), 172);
        k.Block(P(0, 0, -0.02f), P(0.2f, 0.015f, 0.15f), Plastic, 0.004f);
        k.Box(P(0, 0.10f, -0.03f), P(0.05f, 0.18f, 0.03f), Plastic, 0.004f);
        k.Box(P(0, 0.27f, 0), P(0.52f, 0.31f, 0.03f), Plastic, 0.006f);
        k.Decal(Marks.Screen(1), P(0, 0.27f, 0.016f), Vector3.Back, Vector3.Up, 0.49f, 0.28f, null, 0.55f, 0.002f);
        k.Pop();
        k.Block(P(0.10f, h, -d * 0.16f), P(0.42f, 0.018f, 0.14f), Plastic.Darker(1.2f), 0.004f);
        for (var i = 0; i < 6; i++) k.Decal(Marks.Paper(i), P(-w * (0.18f + 0.24f * (float)rng.NextDouble()), h, d * 0.6f * ((float)rng.NextDouble() - 0.5f)), Vector3.Up, P((float)rng.NextDouble() - 0.5f, 0, 1), 0.21f, 0.29f, null, 0, 0.004f + 0.002f * i);
        for (var i = 0; i < 4; i++) k.Box(P(-w * 0.40f, h + 0.02f + 0.035f * i, d * 0.26f), P(0.24f + 0.02f * (i % 2), 0.033f, 0.31f), i % 2 == 0 ? Paints.Olive : Paints.Slate, 0.003f);
        k.Drum(P(w * 0.38f, h, -d * 0.15f), 0.04f, 0.09f, Paints.Bone, 10, 0.004f);
        // His own corner of it: a lamp, one bent bar, and a picture in a frame.
        k.Drum(P(w * 0.40f, h, d * 0.28f), 0.07f, 0.02f, Plastic, 12, 0.004f);
        k.Pipe(new[] { P(w * 0.40f, h, d * 0.28f), P(w * 0.42f, h + 0.26f, d * 0.24f), P(w * 0.33f, h + 0.42f, d * 0.10f) }, 0.009f, Plastic, 0.05f, 6);
        k.Box(P(w * 0.30f, h + 0.42f, d * 0.09f), P(0.34f, 0.022f, 0.05f), Plastic, 0.008f);
        k.Box(P(-w * 0.20f, h + 0.08f, d * 0.34f), P(0.13f, 0.16f, 0.02f), Board.Darker(0.7f), 0.004f);
        k.Push(P(0.15f, 0, -d * 0.5f - 0.04f), 6);
        k.Block(P(0, 0.43f, 0), P(0.44f, 0.05f, 0.42f), Paints.Blanket, 0.02f, true);
        k.Box(P(0, 0.72f, -0.21f), P(0.42f, 0.34f, 0.04f), Paints.Blanket, 0.02f);
        foreach (var x in new[] { -0.19f, 0.19f }) foreach (var z in new[] { -0.19f, 0.19f }) k.Bar(P(x, 0, z), P(x, z < 0 ? 0.86f : 0.43f, z), 0.011f, Plastic, 6);
        k.Pop();
    }

    private static void Table(Kit k, float w, float d, float h, Random rng)
    {
        // A slab with round edges on two broad feet, drawn from one mould.
        k.Box(P(0, h - 0.035f, 0), P(w, 0.07f, d), Moulded.Darker(1.06f), 0.03f);
        k.Box(P(0, h - 0.001f, 0), P(w - 0.10f, 0.006f, d - 0.10f), Moulded.Darker(0.86f), 0);
        foreach (var x in new[] { -w * 0.32f, w * 0.32f }) k.Taper(P(x, 0, 0), new Vector2(0.30f, d * 0.62f), new Vector2(0.16f, d * 0.46f), h - 0.06f, Moulded.Darker(0.80f), 0.03f);
        for (var i = 0; i < 7; i++)
        {
            var at = P((float)(rng.NextDouble() - 0.5) * w * 0.8f, h, (float)(rng.NextDouble() - 0.5) * d * 0.7f);
            if (i % 3 == 0) k.Drum(at, 0.038f, 0.09f, i == 0 ? Paints.Olive : Paints.Bone, 10, 0.004f);
            else if (i % 3 == 1) { k.Push(at, (float)rng.NextDouble() * 40); k.Block(Vector3.Zero, P(0.34f, 0.018f, 0.26f), Paints.Galvanised.Darker(0.9f), 0.004f); k.Drum(P(0.05f, 0.018f, 0), 0.08f, 0.03f, Paints.Bone, 12, 0.005f); k.Pop(); }
            else k.Decal(Marks.Paper(i), at, Vector3.Up, P((float)rng.NextDouble() - 0.5f, 0, -1), 0.21f, 0.29f);
        }
        // Two benches moulded in one piece, pushed in: whoever walks round the table must not walk through them.
        foreach (var s in new[] { -1f, 1f })
        {
            k.Push(P(0.05f * s, 0, s * (d / 2 + 0.02f)), 2f * s);
            k.Box(P(0, 0.425f, 0), P(w * 0.86f, 0.055f, 0.34f), Moulded, 0.025f);
            foreach (var x in new[] { -w * 0.30f, w * 0.30f }) k.Taper(P(x, 0, 0), new Vector2(0.20f, 0.30f), new Vector2(0.12f, 0.22f), 0.41f, Moulded.Darker(0.80f), 0.02f);
            k.Pop();
        }
    }

    /// <summary>A coat on a hook, seen from close by: it hangs from its collar, the shoulders fall, the skirt of it is all folds, and a sleeve hangs down either side.</summary>
    /// <param name="hook">Where the hook is, on the wall, with z out of it.</param>
    public static void Coat(Kit k, Vector3 hook, Finish cloth, Random rng)
    {
        const int down = 12, round = 30;
        float phase = (float)rng.NextDouble() * Mathf.Tau, longer = 0.90f + 0.18f * (float)rng.NextDouble();
        k.Bar(hook, hook + P(0, 0.02f, 0.07f), 0.008f, Paints.Steel, 6);
        var p = new Vector3[down + 1, round + 1];
        for (var i = 0; i <= down; i++)
        {
            var t = i / (float)down;
            // Narrow at the collar, broad where the shoulders were, drawn in, and wider again to the hem.
            float half = Mathf.Lerp(0.055f, 0.168f, Mathf.SmoothStep(0f, 0.13f, t)) - 0.026f * Mathf.SmoothStep(0.2f, 0.5f, t) + 0.035f * t, deep = Mathf.Lerp(0.030f, 0.052f, Mathf.SmoothStep(0f, 0.3f, t)) + 0.012f * t;
            for (var j = 0; j <= round; j++)
            {
                var a = Mathf.Tau * j / round;
                var fold = 1 + (0.05f + 0.20f * t) * (0.6f * Mathf.Sin(5 * a + phase + 1.2f * t) + 0.4f * Mathf.Sin(9 * a - 2 * phase - 0.8f * t));
                p[i, j] = hook + P(Mathf.Cos(a) * half * fold + 0.012f * Mathf.Sin(3 * t + phase), -0.80f * longer * t + 0.012f * Mathf.Sin(2 * a + phase) * t, 0.066f + Mathf.Max(-0.055f, Mathf.Sin(a) * deep * fold));
            }
        }
        k.Net(p, cloth, hook + P(0, -0.4f, 0.066f), true);
        foreach (var s in new[] { -1f, 1f })
        {
            const int n = 9, m = 10;
            var q = new Vector3[n + 1, m + 1];
            var swing = 0.02f * ((float)rng.NextDouble() - 0.5f);
            for (var i = 0; i <= n; i++)
            for (var j = 0; j <= m; j++)
            {
                float t = i / (float)n, a = Mathf.Tau * j / m, r = Mathf.Lerp(0.046f, 0.036f, t) * (1 + 0.10f * Mathf.Sin(7 * t * Mathf.Pi + a * 2 + phase)) * (i == 0 ? 0.55f : 1);
                q[i, j] = hook + P(s * (0.118f + 0.064f * Mathf.SmoothStep(0f, 0.35f, t)) + swing * t + Mathf.Cos(a) * r, -0.055f - 0.58f * longer * t, 0.070f + 0.014f * t + Mathf.Sin(a) * r * 0.8f);
            }
            k.Net(q, cloth.Darker(0.94f), hook + P(s * 0.13f, -0.35f, 0.085f), true);
        }
        // The collar, and its shadow inside.
        k.Lathe(new Vector2[] { new(0.050f, -0.05f), new(0.058f, 0.005f), new(0.050f, 0.012f), new(0.040f, -0.03f), new(0, -0.035f) }, cloth.Darker(0.85f), 14, hook + P(0, 0, 0.066f));
    }

    private static void Counter(Kit k, float w, float d, float h, Random rng)
    {
        k.Block(Vector3.Zero, P(w - 0.02f, h - 0.04f, d - 0.05f), Locker, 0.006f);
        k.Block(P(0, h - 0.04f, 0), P(w, 0.04f, d), Paints.Steel, 0.006f, true);
        for (var i = 0; i < 4; i++) { k.Box(P(-w / 2 + w * (i + 0.5f) / 4, h * 0.46f, d / 2 - 0.02f), P(w / 4 - 0.02f, h * 0.78f, 0.02f), Locker.Darker(0.95f), 0.005f); k.Box(P(-w / 2 + w * (i + 0.8f) / 4, h * 0.76f, d / 2), P(0.09f, 0.012f, 0.02f), Paints.Steel, 0.002f); }
        k.Box(P(w * 0.30f, h - 0.005f, 0), P(0.5f, 0.012f, d * 0.7f), Paints.Steel.Darker(0.6f), 0);
        k.Pipe(new[] { P(w * 0.30f, h, -d * 0.36f), P(w * 0.30f, h + 0.26f, -d * 0.36f), P(w * 0.30f, h + 0.26f, -d * 0.1f), P(w * 0.30f, h + 0.18f, -d * 0.1f) }, 0.012f, Paints.Steel, 0.06f, 6);
        k.Block(P(-w * 0.32f, h, -0.04f), P(0.46f, 0.28f, 0.36f), Plastic, 0.01f);
        k.Box(P(-w * 0.35f, h + 0.14f, 0.142f), P(0.30f, 0.20f, 0.006f), DarkGlass, 0);
        k.Drum(P(-w * 0.04f, h, -0.05f), 0.11f, 0.20f, Paints.Steel, 16, 0.01f);
        for (var i = 0; i < 5; i++) k.Drum(P(w * 0.08f + (i % 3) * 0.10f, h, 0.12f - 0.10f * (i / 3)), 0.038f, 0.09f, i % 2 == 0 ? Paints.Bone : Paints.Olive, 10, 0.004f);
    }

    private static void Lockers(Kit k, float w, float d, float h, int doors, Finish paint)
    {
        k.Block(Vector3.Zero, P(w, 0.08f, d - 0.04f), Paints.Black, 0.004f);
        k.Block(P(0, 0.08f, 0), P(w, h - 0.08f, d - 0.03f), paint.Darker(0.9f), 0.006f);
        for (var i = 0; i < doors; i++)
            foreach (var s in new[] { -1f, 1f })
            {
                var x = -w / 2 + w * (i + 0.5f) / doors;
                k.Box(P(x, h * 0.53f, s * (d / 2 - 0.014f)), P(w / doors - 0.012f, h - 0.13f, 0.016f), paint.Darker(0.96f + 0.05f * ((i * 3) % 4) / 3f), 0.004f);
                foreach (var y in new[] { 0.86f, 0.18f }) for (var q = 0; q < 3; q++) k.Box(P(x, h * y + q * 0.025f, s * (d / 2 - 0.005f)), P(w / doors * 0.45f, 0.008f, 0.004f), Paints.Black, 0);
                k.Box(P(x + w / doors * 0.34f, h * 0.55f, s * d / 2), P(0.018f, 0.10f, 0.02f), Paints.Steel, 0.004f);
            }
        k.Block(P(-w * 0.24f, h, 0), P(w * 0.26f, 0.17f, d * 0.62f), Paints.Canvas, 0.05f);
        k.Scan("ammo", P(w * 0.22f, h, 0.02f), null, 12);
        k.Scan("ammo", P(w * 0.32f, h, -0.02f), null, 80);
    }

    private static void Shelf(Kit k, float w, float d, float h, Random rng)
    {
        var n = Mathf.Max(1, Mathf.RoundToInt(d / 1.0f));
        var g = new Color(0.46f, 0.46f, 0.46f);
        for (var i = 0; i < n; i++)
        {
            var z = -d / 2 + d * (i + 0.5f) / n;
            k.Scan("rack", P(0, 0, z), P(d / n - 0.02f, h, w), 90, g);
            // The rack's own shelves stand at about these heights.
            foreach (var y in new[] { 0.12f, 0.58f, 1.04f, 1.50f })
                for (var q = 0; q < 2; q++)
                {
                    if (rng.NextDouble() < 0.14) continue;
                    var at = P(0.02f, y * h / 1.9f, z + (q - 0.5f) * d / n * 0.46f);
                    var t = 90 + 12 * ((float)rng.NextDouble() - 0.5f);
                    switch (rng.Next(5))
                    {
                        case 0: k.Scan("crate-tote", at, P(0.42f, 0.24f, 0.36f), t, g); break;
                        case 1: k.Scan("ammo", at, null, t); k.Scan("ammo", at + P(0, 0, 0.13f), null, t + 4); break;
                        case 2: Case(k, at, P(0.42f, 0.28f, 0.28f), t, Composite[rng.Next(Composite.Length)]); break;
                        case 3: Keg(k, at, 0.15f, 0.30f, Composite[rng.Next(Composite.Length)]); break;
                        default: k.Scan("jerrycan", at, P(0.33f, 0.40f, 0.16f), t, g); break;
                    }
                }
        }
    }

    private static void Couch(Kit k, float w, float d, float h)
    {
        var cloth = Paints.Canvas with { Tint = new Color(0.345f, 0.320f, 0.275f) };
        k.Block(P(0.02f, 0.05f, 0), P(w - 0.06f, 0.24f, d - 0.02f), cloth.Darker(0.85f), 0.03f);
        k.Block(P(-w * 0.36f, 0.1f, 0), P(w * 0.26f, h - 0.1f, d - 0.1f), cloth.Darker(0.95f), 0.09f);
        for (var i = 0; i < 2; i++) k.Block(P(w * 0.11f, 0.27f, (i - 0.5f) * (d / 2 - 0.12f)), P(w * 0.68f, 0.17f, d / 2 - 0.14f), cloth, 0.06f);
        foreach (var s in new[] { -1f, 1f }) k.Block(P(0.03f, 0.05f, s * (d / 2 - 0.09f)), P(w * 0.92f, 0.52f, 0.17f), cloth.Darker(0.9f), 0.07f);
        k.Push(new Transform3D(Basis.FromEuler(new Vector3(0.1f, 0.5f, 0.5f)), P(-w * 0.10f, 0.42f, -d * 0.28f)));
        k.Block(Vector3.Zero, P(0.10f, 0.34f, 0.34f), Paints.Blanket, 0.05f);
        k.Pop();
        k.Block(P(w * 0.10f, 0.43f, d * 0.22f), P(w * 0.66f, 0.03f, d * 0.30f), Paints.Blanket, 0.012f);
    }

    private static void Bunk(Kit k, float w, float d, float h, Random rng)
    {
        foreach (var x in new[] { -1f, 1f }) foreach (var z in new[] { -1f, 1f }) k.Block(P(x * (w / 2 - 0.03f), 0, z * (d / 2 - 0.03f)), P(0.045f, h, 0.045f), Locker.Darker(0.75f), 0.006f);
        foreach (var y in new[] { 0.34f, h - 0.40f })
        {
            foreach (var x in new[] { -1f, 1f }) k.Box(P(x * (w / 2 - 0.03f), y + 0.03f, 0), P(0.035f, 0.06f, d - 0.08f), Locker.Darker(0.75f), 0.005f);
            foreach (var z in new[] { -1f, 1f }) foreach (var up in new[] { 0.03f, 0.30f }) k.Bar(P(-w / 2 + 0.03f, y + up, z * (d / 2 - 0.03f)), P(w / 2 - 0.03f, y + up, z * (d / 2 - 0.03f)), 0.014f, Locker.Darker(0.75f), 6);
            k.Block(P(0, y + 0.04f, 0), P(w - 0.10f, 0.12f, d - 0.10f), Sheet.Darker(0.92f), 0.04f, true);
            // The blanket as somebody got out of it.
            var noise = new Hexcom.Rules.Noise(rng.Next(9999));
            var pulled = 0.50f + 0.3f * (float)rng.NextDouble();
            var p = new Vector3[13, 11];
            for (var i = 0; i < 13; i++)
            for (var j = 0; j < 11; j++)
            {
                float t = j / 10f * 2 - 1, over = Mathf.Max(0, Mathf.Abs(t) - 0.8f) / 0.2f, z = Mathf.Lerp(d / 2 - 0.05f, d / 2 - d * pulled, i / 12f) + 0.10f * (float)noise.Fbm(t * 1.5, 3, 2) * i / 12f;
                p[i, j] = P(Mathf.Clamp(t / 0.8f, -1, 1) * (w / 2 - 0.045f), y + 0.17f - over * 0.17f + 0.035f * (float)noise.Fbm(t * 2.4, z * 2.4, 3) + (i > 10 ? 0.035f : 0), z);
            }
            k.Net(p, rng.NextDouble() < 0.6 ? Paints.Blanket : Paints.Canvas, P(0, y - 0.4f, 0));
            k.Block(P(0.03f, y + 0.15f, -d / 2 + 0.26f), P(w * 0.58f, 0.09f, 0.32f), Sheet, 0.04f);
        }
        for (var i = 0; i < 4; i++) k.Bar(P(w / 2 - 0.02f, 0.45f + i * 0.28f, d / 2 - 0.45f), P(w / 2 - 0.02f, 0.45f + i * 0.28f, d / 2 - 0.08f), 0.010f, Locker.Darker(0.75f), 5);
        Case(k, P(-0.05f, 0, d * 0.20f), P(0.62f, 0.27f, 0.36f), 90, Composite[2]);
        k.Block(P(0.02f, 0, -d * 0.16f), P(w * 0.6f, 0.24f, 0.5f), Paints.Canvas, 0.09f);
        // Boots half under it, a towel over the rail.
        for (var i = 0; i < 2; i++)
        {
            k.Block(P(w / 2 + 0.02f, 0, -d * 0.10f + i * 0.13f), P(0.26f, 0.08f, 0.09f), Paints.Rubber, 0.025f);
            k.Block(P(w / 2 - 0.06f, 0.07f, -d * 0.10f + i * 0.13f), P(0.11f, 0.17f, 0.09f), Paints.Rubber, 0.025f);
        }
        k.Box(P(-w * 0.10f, h - 0.16f, d / 2 - 0.01f), P(0.34f, 0.46f, 0.02f), rng.NextDouble() < 0.5 ? Paints.Blanket : Sheet.Darker(0.8f), 0.008f);
    }
}
