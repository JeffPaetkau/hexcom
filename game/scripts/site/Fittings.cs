using System;
using Godot;

namespace Hexcom.Game.SiteParts;

/// <summary>What the rooms were fitted out with, last: seamless, dull, wiped down once a week. People have since put their mugs on it.</summary>
internal static partial class Parts
{
    /// <summary>The dark half of it: plastic right through, so no edge of it wears to anything else.</summary>
    private static readonly Finish Ebon = new(Stuff.Dark, new Color(0.190f, 0.192f, 0.192f), 0.62f);

    private static readonly Finish Moulded = new(Stuff.Dark, new Color(0.450f, 0.455f, 0.435f), 0.66f);

    /// <summary>What holds the core: a turned pedestal, three claws shut over it, and its leads run off over the floor. The core itself is separate, since it gets stolen.</summary>
    private static void Cradle(Kit k, float w, float d, float h)
    {
        var dark = Ebon;
        k.Block(Vector3.Zero, P(w, 0.05f, d), Paints.Tread.Darker(0.8f), 0.02f);
        k.Lathe(new Vector2[] { new(0.50f, 0.05f), new(0.50f, 0.12f), new(0.43f, 0.18f), new(0.37f, 0.30f), new(0.37f, 0.42f), new(0.44f, 0.54f), new(0.45f, 0.62f), new(0.42f, 0.66f), new(0.25f, 0.66f), new(0.23f, 0.62f), new(0, 0.62f) }, Moulded, 30);
        k.Lathe(new Vector2[] { new(0.374f, 0.31f), new(0.380f, 0.32f), new(0.380f, 0.40f), new(0.374f, 0.41f) }, dark, 30);
        for (var i = 0; i < 3; i++)
        {
            k.Push(Vector3.Zero, 30 + 120 * i);
            k.Pipe(new[] { P(0.43f, 0.55f, 0), P(0.52f, 0.72f, 0), P(0.52f, 1.02f, 0), P(0.30f, h - 0.10f, 0) }, 0.042f, dark, 0.20f, 10);
            k.Box(P(0.27f, h - 0.11f, 0), P(0.13f, 0.07f, 0.13f), Moulded.Darker(0.85f), 0.02f);
            k.Box(P(0.53f, 0.86f, 0), P(0.05f, 0.20f, 0.11f), Moulded, 0.02f);
            k.Pop();
        }
        for (var i = 0; i < 3; i++) k.Pipe(new[] { P(-0.10f + 0.10f * i, 0.20f, -d * 0.36f), P(-0.14f + 0.13f * i, 0.04f, -d * 0.50f), P(-0.34f + 0.26f * i, 0.04f, -d * 0.5f - 0.5f), P(-0.1f + 0.1f * i, 0.04f, -d * 0.5f - 0.9f) }, 0.028f, Paints.Rubber, 0.15f, 6);
        k.Decal(Marks.Volts, P(0, 0.36f, 0.382f), Vector3.Back, Vector3.Up, 0.09f, 0.09f);
    }

    /// <summary>Servers of that time: a rank of upright cells, each as big as a boiler, plugged into a dark spine. One pulls a cell and wheels it away.</summary>
    private static void Rack(Kit k, float w, float d, float h, Random rng)
    {
        // The long side is the front, whichever way the box lies.
        if (d > w) { k.Push(Vector3.Zero, 90); (w, d) = (d, w); }
        else k.Push(Vector3.Zero, 0);
        var dark = Ebon;
        k.Block(Vector3.Zero, P(w, 0.12f, d - 0.02f), dark, 0.02f);
        k.Block(P(0, 0.12f, 0), P(w - 0.05f, h - 0.26f, d * 0.42f), dark.Darker(0.9f), 0.01f);
        var bays = Mathf.Max(1, Mathf.RoundToInt(w / Mathf.Min(d, 0.72f)));
        var r = Mathf.Min(w / bays, d) / 2 - 0.012f;
        for (var b = 0; b < bays; b++)
        {
            var x = -w / 2 + w * (b + 0.5f) / bays;
            var f = Moulded.Darker(0.93f + 0.10f * (float)rng.NextDouble());
            var top = h - 0.05f;
            k.Lathe(new Vector2[] { new(r - 0.03f, 0.12f), new(r, 0.16f), new(r, 0.44f), new(r - 0.022f, 0.45f), new(r - 0.022f, 0.48f), new(r, 0.49f), new(r, top - 0.36f), new(r - 0.022f, top - 0.35f), new(r - 0.022f, top - 0.32f), new(r, top - 0.31f), new(r, top - 0.10f), new(r - 0.05f, top - 0.02f), new(r - 0.10f, top), new(r - 0.13f, top - 0.03f), new(0, top - 0.03f) }, f, 26, P(x, 0, 0));
            k.Lathe(new Vector2[] { new(r * 0.52f, top - 0.026f), new(0, top - 0.026f) }, Paints.Grille.Darker(0.6f), 18, P(x, 0, 0));
            foreach (var s in new[] { -1f, 1f })
            {
                // A strip down the front of each: slots, a grip, and one lamp in three alight.
                var z = s * (r + 0.001f);
                k.Box(P(x, h * 0.50f, z), P(0.13f, h * 0.46f, 0.014f), dark, 0.004f);
                for (var q = 0; q < 6; q++) k.Box(P(x, h * (0.33f + 0.062f * q), z + s * 0.007f), P(0.09f, 0.022f, 0.006f), Paints.Black.Darker(0.7f), 0);
                if (rng.NextDouble() < 0.5) k.Box(P(x, h * 0.715f, z + s * 0.007f), P(0.012f, 0.008f, 0.004f), Paints.GreenLight with { Glow = 1.4f, Lit = Lit.Flicker }, 0);
                k.Box(P(x, h * 0.20f, z), P(0.20f, 0.03f, 0.03f), dark, 0.008f);
            }
        }
        // Trunks of cable from head to head.
        for (var i = 0; i < 2; i++) k.Pipe(new[] { P(-w / 2 + 0.1f, h - 0.02f, -0.06f + 0.12f * i), P(w / 2 - 0.1f, h - 0.02f, -0.05f + 0.11f * i) }, 0.026f, Paints.Rubber, 0.05f, 6);
        k.Pop();
    }

    /// <summary>A control desk: one slab on a solid foot, one dark band of glass leaning along the back of it for all who sit there, and what gathers in front of people who watch screens.</summary>
    private static void Console(Kit k, float w, float d, float h, Random rng)
    {
        const float top = 0.74f;
        var dark = Ebon;
        k.Block(P(0, 0, -d * 0.12f), P(w - 0.10f, top - 0.05f, d * 0.62f), Moulded.Darker(0.80f), 0.04f);
        k.Block(P(0, 0, -d * 0.12f), P(w - 0.06f, 0.09f, d * 0.68f), dark, 0.01f);
        k.Box(P(0, top - 0.03f, 0), P(w, 0.06f, d), Moulded, 0.025f);
        foreach (var x in new[] { -w / 2 + 0.05f, w / 2 - 0.05f }) k.Box(P(x, (top + h) / 2 - 0.03f, -d * 0.30f), P(0.05f, h - top + 0.02f, d * 0.34f), Moulded.Darker(0.9f), 0.02f);
        var tall = h - top - 0.03f;
        k.Push(new Transform3D(new Basis(Vector3.Right, -0.30f), P(0, top + tall / 2 + 0.015f, -d * 0.25f)));
        k.Box(Vector3.Zero, P(w - 0.12f, tall, 0.05f), dark, 0.015f);
        k.Box(P(0, 0, 0.022f), P(w - 0.17f, tall - 0.05f, 0.012f), Paints.Black.Darker(0.45f), 0.004f);
        var n = Mathf.Max(1, Mathf.RoundToInt(w / 0.62f));
        // Whoever comes in sees it from behind: a shell to each screen, with slots for its heat.
        for (var i = 0; i < n; i++)
        {
            float x = -w / 2 + 0.06f + (w - 0.12f) * (i + 0.5f) / n, wide = (w - 0.12f) / n - 0.015f;
            k.Box(P(x, 0, -0.032f), P(wide, tall - 0.02f, 0.035f), Moulded.Darker(0.90f), 0.012f);
            for (var q = 0; q < 3; q++) k.Box(P(x, tall * 0.22f - 0.035f * q, -0.050f), P(wide * 0.55f, 0.012f, 0.004f), Paints.Black.Darker(0.7f), 0);
        }
        for (var i = 0; i < n; i++) k.Decal(Marks.Screen(rng.Next(4)), P(-w / 2 + 0.085f + (w - 0.17f) * (i + 0.5f) / n, 0, 0.028f), Vector3.Back, Vector3.Up, (w - 0.17f) / n - 0.05f, tall - 0.08f, null, 0.42f, 0.003f);
        k.Pop();
        for (var i = 0; i < n; i++)
        {
            float x = -w / 2 + w * (i + 0.5f) / n, wide = w / n * 0.86f;
            k.Box(P(x, top + 0.004f, d * 0.20f), P(wide * 0.86f, 0.012f, 0.17f), dark, 0.005f);
            if (rng.NextDouble() < 0.6) k.Drum(P(x + wide * 0.48f, top, d * 0.12f), 0.038f, 0.09f, i % 2 == 0 ? Paints.Bone : Paints.Olive, 10, 0.004f);
            if (rng.NextDouble() < 0.6) k.Decal(Marks.Paper(rng.Next(3)), P(x - wide * 0.35f, top + 0.010f, d * 0.24f), Vector3.Up, P(0.1f, 0, -1), 0.21f, 0.29f);
        }
    }

    /// <summary>The chart table: a thick slab on one foot, the chart under its glass, and all the same things lying on it as on any other table.</summary>
    private static void MapTable(Kit k, float w, float d, float h, Random rng)
    {
        var dark = Ebon;
        // It stands on a dark kick plate that is wider than it, with its weight on the floor; a hatch in each long side, and its feed goes down beside it.
        k.Block(Vector3.Zero, P(w * 0.58f, 0.075f, d * 0.60f), dark, 0.012f);
        k.Taper(P(0, 0.070f, 0), new Vector2(w * 0.52f, d * 0.52f), new Vector2(w * 0.46f, d * 0.44f), h - 0.19f, Moulded.Darker(0.80f), 0.045f);
        k.Block(P(0, h - 0.165f, 0), P(w * 0.52f, 0.035f, d * 0.52f), dark, 0.010f);
        foreach (var s in new[] { -1f, 1f })
        {
            k.Push(new Transform3D(new Basis(Vector3.Right, -s * 0.060f), P(0, h * 0.46f, s * d * 0.243f)));
            k.Box(P(0, 0, 0), P(w * 0.34f, h * 0.48f, 0.012f), Moulded.Darker(0.40f), 0.004f);
            k.Box(P(0, 0, s * 0.006f), P(w * 0.33f, h * 0.465f, 0.012f), Moulded.Darker(0.84f), 0.006f);
            for (var q = 0; q < 4; q++) k.Box(P(-w * 0.08f, h * 0.15f - 0.028f * q, s * 0.013f), P(w * 0.12f, 0.011f, 0.003f), Paints.Black.Darker(0.7f), 0);
            k.Box(P(w * 0.12f, 0, s * 0.015f), P(0.018f, 0.09f, 0.010f), dark, 0.004f);
            k.Pop();
        }
        k.Pipe(new[] { P(w * 0.30f, h - 0.12f, d * 0.10f), P(w * 0.305f, 0.05f, d * 0.10f), P(w * 0.38f, 0.014f, d * 0.16f), P(w * 0.62f, 0.014f, d * 0.05f) }, 0.014f, Paints.Rubber, 0.08f, 7);
        k.Box(P(0, h - 0.07f, 0), P(w, 0.14f, d), Moulded, 0.05f);
        k.Box(P(0, h - 0.004f, 0), P(w - 0.16f, 0.012f, d - 0.16f), dark, 0.004f);
        k.Decal(Marks.Map, P(-w * 0.15f, h + 0.003f, 0), Vector3.Up, P(0, 0, -1), d * 0.84f, d * 0.84f, new Color(0.88f, 0.90f, 0.86f), 0, 0.004f);
        k.Decal(Marks.Screen(0), P(w * 0.29f, h + 0.003f, -d * 0.20f), Vector3.Up, P(0, 0, -1), w * 0.26f, d * 0.36f, null, 0.35f, 0.004f);
        for (var i = 0; i < 4; i++) k.Decal(Marks.Paper(i), P(w * (0.20f + 0.22f * (float)rng.NextDouble()), h + 0.003f, d * (0.08f + 0.28f * (float)rng.NextDouble())), Vector3.Up, P((float)rng.NextDouble() - 0.5f, 0, -1), 0.21f, 0.29f, null, 0, 0.007f + 0.002f * i);
        k.Drum(P(-w * 0.40f, h, -d * 0.36f), 0.04f, 0.09f, Paints.Olive, 10, 0.004f);
        k.Drum(P(-w * 0.02f, h, d * 0.38f), 0.04f, 0.09f, Paints.Bone, 10, 0.004f);
    }

    /// <summary>
    /// Coolers in a row: round-shouldered shells on a rail, each with its one great fan behind a ring of slats, facing out on both sides.
    /// </summary>
    public static void Cooler(Kit k, Vector3 at, float w, float d, float h)
    {
        k.Push(at);
        const float foot = 0.12f;
        var n = Mathf.Max(1, Mathf.RoundToInt(w / Mathf.Max(0.70f, h - foot)));
        var shell = new Finish(Stuff.Dark, new Color(0.500f, 0.500f, 0.475f), 0.70f, 0.04f);
        foreach (var z in new[] { -d * 0.30f, d * 0.30f }) k.Box(P(0, foot / 2, z), P(w, foot, 0.10f), Paints.Concrete.Darker(0.85f), 0.01f);
        for (var i = 0; i < n; i++)
        {
            float x = -w / 2 + w * (i + 0.5f) / n, wide = w / n - 0.04f, tall = h - foot;
            k.Box(P(x, foot + tall / 2, 0), P(wide, tall, d - 0.04f), shell.Darker(0.95f + 0.07f * ((i * 3) % 4) / 3f), Mathf.Min(0.10f, d * 0.2f));
            k.Box(P(x, h - 0.004f, 0), P(wide * 0.62f, 0.012f, d * 0.44f), Paints.Grille.Darker(0.62f), 0);
            foreach (var s in new[] { -1f, 1f })
            {
                k.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back * s, Vector3.Down * s), P(x, foot + tall * 0.5f, s * (d / 2 - 0.022f))));
                FanFace(k, Mathf.Min(wide, tall) * 0.38f, shell.Darker(0.80f), i);
                k.Pop();
            }
            k.Decal(Marks.Runs, P(x, foot + tall * 0.45f, d / 2 - 0.02f), Vector3.Back, Vector3.Up, wide * 0.8f, tall * 0.8f, new Color(1, 1, 1, 0.6f), 0, 0.034f);
        }
        k.Pop();
    }

    /// <summary>A fan let into a face that lies in x and z, blowing up along y: a ring, the dark behind it, broad blades, a boss.</summary>
    public static void FanFace(Kit k, float r, Finish ring, int turn)
    {
        k.Lathe(new Vector2[] { new(r + 0.05f, 0), new(r + 0.04f, 0.025f), new(r, 0.03f), new(r - 0.02f, 0.012f), new(r - 0.02f, 0.004f), new(0, 0.004f) }, ring, 22);
        k.Lathe(new Vector2[] { new(r - 0.02f, 0.006f), new(0, 0.006f) }, Paints.Black.Darker(0.55f), 18);
        for (var i = 0; i < 6; i++) { k.Push(new Transform3D(new Basis(Vector3.Up, i * Mathf.Tau / 6 + turn) * new Basis(Vector3.Right, 0.18f), P(0, 0.016f, 0))); k.Box(P(r * 0.55f, 0, 0), P(r * 0.74f, 0.006f, r * 0.34f), Chassis.Darker(1.4f), 0); k.Pop(); }
        k.Lathe(new Vector2[] { new(r * 0.24f, 0.006f), new(r * 0.22f, 0.035f), new(0, 0.040f) }, ring, 14);
    }

    /// <summary>
    /// What watches a door or a gate: a squat drum with a dark band all round it, that needs to turn no more than a wall does. It stands out from its bracket along z.
    /// </summary>
    public static void Eye(Kit k, Vector3 at, float r = 0.085f)
    {
        k.Push(at);
        k.Box(P(0, 0.06f, 0.06f), P(0.09f, 0.14f, 0.12f), Ebon, 0.02f);
        k.Bar(P(0, 0.05f, 0.10f), P(0, 0.05f, 0.24f), 0.032f, Ebon, 10);
        k.Lathe(new Vector2[] { new(0, -r * 1.25f), new(r * 0.55f, -r * 1.10f), new(r * 0.95f, -r * 0.55f), new(r, -r * 0.35f), new(r, r * 0.75f), new(r * 0.90f, r), new(0, r * 1.05f) }, Moulded, 20, P(0, 0.05f, 0.27f));
        k.Lathe(new Vector2[] { new(r + 0.003f, -r * 0.28f), new(r + 0.003f, r * 0.30f) }, DarkGlass, 20, P(0, 0.05f, 0.27f));
        k.Pop();
    }
}
