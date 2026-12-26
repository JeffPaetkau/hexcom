using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// The station's machines, freight and barriers: whatever would otherwise say which century this is. They share one way of being made, moulded
/// shells with their corners cut, a dark gap between two shells, and a line of light where something is alive.
/// </summary>
/// <remarks>Nothing here rolls on wheels or is nailed together. Each still fills the box the rules give it, because that box is what stops a shot.</remarks>
internal static partial class Parts
{
    private static readonly Finish Graphite = new(Stuff.Paint, new Color(0.215f, 0.230f, 0.255f), 0.45f, 0.15f);
    private static readonly Finish Canopy = Paints.Black with { Tint = new Color(0.17f, 0.27f, 0.33f), Rough = 0.06f, Metal = 0.75f };
    private static readonly Finish LiftGlow = Paints.CyanStrip with { Glow = 2.6f, Lit = Lit.Steady };

    // Ways of shaping --------------------------------------------------------------------------------------------------------------------

    /// <summary>A section in (across, up) drawn out along x about a point.</summary>
    private static void Along(Kit k, Vector2[] section, float x, float length, Finish f, float bevel = 0.04f)
    {
        k.Push(new Transform3D(new Basis(Vector3.Back, Vector3.Up, Vector3.Left), P(x, 0, 0)));
        k.Prism(section, length, f, bevel);
        k.Pop();
    }

    /// <summary>A plan in (x, z) raised from a height: a moulded case seen from above.</summary>
    private static void Raise(Kit k, Vector2[] plan, float y, float height, Finish f, float bevel = 0.04f)
    {
        k.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), P(0, y + height / 2, 0)));
        k.Prism(plan, height, f, bevel);
        k.Pop();
    }

    /// <summary>A rectangle with its corners cut off, about a point.</summary>
    private static Vector2[] Cut(float w, float d, float c, float x = 0, float z = 0)
    {
        float a = w / 2, b = d / 2;
        return new Vector2[] { new(x - a + c, z - b), new(x + a - c, z - b), new(x + a, z - b + c), new(x + a, z + b - c), new(x + a - c, z + b), new(x - a + c, z + b), new(x - a, z + b - c), new(x - a, z - b + c) };
    }

    /// <summary>A square-sectioned limb between two joints, thinner at the far end.</summary>
    private static void Limb(Kit k, Vector3 a, Vector3 b, float near, float far, Finish f)
    {
        var y = (b - a).Normalized();
        var x = (Mathf.Abs(y.X) > 0.9f ? Vector3.Back : Vector3.Right).Cross(y).Normalized();
        k.Push(new Transform3D(new Basis(x, y, x.Cross(y)), a));
        k.Taper(Vector3.Zero, new Vector2(near, near), new Vector2(far, far), a.DistanceTo(b), f, 0.03f);
        k.Pop();
    }

    // Freight ----------------------------------------------------------------------------------------------------------------------------

    /// <summary>A moulded case: two shells with the corners cut and a dark gasket between them, a lock light on each long side.</summary>
    private static void Crate(Kit k, float w, float d, float h, Random rng)
    {
        var paint = CrateColours[rng.Next(CrateColours.Length)];
        var c = Mathf.Min(w, d) * 0.17f;
        Raise(k, Cut(w - 0.16f, d - 0.16f, c), 0, h * 0.97f, Graphite, 0.02f);
        Raise(k, Cut(w - 0.03f, d - 0.03f, c), 0.07f, h * 0.50f, paint, 0.05f);
        Raise(k, Cut(w - 0.03f, d - 0.03f, c), h * 0.64f + 0.03f, h * 0.36f - 0.06f, paint.Darker(1.08f), 0.06f);
        Raise(k, Cut(w * 0.66f, d * 0.66f, c * 0.8f), h - 0.05f, 0.05f, paint.Darker(0.72f), 0.015f);
        foreach (var z in new[] { -1f, 1f })
        {
            k.Box(P(0, h * 0.60f, z * (d / 2 - 0.05f)), P(w * 0.34f, 0.16f, 0.09f), Graphite, 0.02f);
            k.Box(P(0, h * 0.60f, z * (d / 2 - 0.002f)), P(w * 0.20f, 0.03f, 0.012f), Paints.WarmStrip with { Glow = 1.8f }, 0);
        }
        if (rng.NextDouble() < 0.5) k.Decal(Marks.Freight, P(0, h + 0.002f, 0), Vector3.Up, Vector3.Forward, w * 0.52f, w * 0.52f, new Color(1, 1, 1, 0.75f));
    }

    private static void TallCrate(Kit k, float w, float d, float h, Random rng)
    {
        var paint = rng.NextDouble() < 0.5 ? Paints.Sand : Paints.Teal;
        var c = Mathf.Min(w, d) * 0.19f;
        Raise(k, Cut(w - 0.18f, d - 0.18f, c), 0, h - 0.06f, Graphite, 0.02f);
        Raise(k, Cut(w, d, c), 0, 0.26f, Graphite, 0.05f);
        Raise(k, Cut(w - 0.04f, d - 0.04f, c), 0.33f, h * 0.47f, paint, 0.07f);
        Raise(k, Cut(w - 0.04f, d - 0.04f, c), 0.43f + h * 0.47f, h * 0.53f - 0.50f, paint.Darker(1.06f), 0.09f);
        Raise(k, Cut(w - 0.34f, d - 0.34f, c), h - 0.09f, 0.09f, Graphite, 0.03f);
        foreach (var x in new[] { -1f, 1f }) k.Box(P(x * (w / 2 - 0.085f), 0.38f + h * 0.47f, 0), P(0.02f, 0.045f, d - c * 2.4f), Paints.CyanStrip with { Glow = 1.7f }, 0);
        k.Decal(Marks.Freight, P(0, h + 0.002f, 0), Vector3.Up, Vector3.Right, Mathf.Min(w, d) * 0.62f, Mathf.Min(w, d) * 0.62f, new Color(1, 1, 1, 0.8f));
    }

    /// <summary>A freight pod: an eight-sided pressure hull between two dark docking collars, made to be flown, not stacked on a ship.</summary>
    private static void Container(Kit k, float w, float d, float h, Random rng, int which)
    {
        var paint = ((rng.Next(3) + which) % 3) switch { 0 => Paints.Slate.Darker(1.18f), 1 => Paints.Teal, _ => Paints.Sand };
        float b = d / 2;
        Vector2[] Hull(float s) => new Vector2[] { new(b - s, 0.52f), new(b - s, h - 0.62f), new(b - 0.50f - s * 0.6f, h - s), new(-b + 0.50f + s * 0.6f, h - s), new(-b + s, h - 0.62f), new(-b + s, 0.52f), new(-b + 0.34f, 0.10f + s), new(b - 0.34f, 0.10f + s) };
        Along(k, Hull(0.13f), 0, w - 0.4f, Graphite, 0.02f);
        // Three bays of shell with a gap between; the middle one carries the number.
        var bay = (w - 0.98f) / 3;
        for (var i = 0; i < 3; i++) Along(k, Hull(0.045f), (i - 1) * bay, bay - 0.11f, paint.Darker(i == 1 ? 1.07f : 0.97f), 0.07f);
        foreach (var s in new[] { -1f, 1f })
        {
            Along(k, Hull(0), s * (w / 2 - 0.23f), 0.40f, Graphite.Darker(1.25f), 0.06f);
            // The docking face: a round hatch in a ring.
            k.Push(new Transform3D(new Basis(Vector3.Down * s, Vector3.Right * s, Vector3.Back), P(s * (w / 2 - 0.04f), h * 0.50f, 0)));
            k.Lathe(new Vector2[] { new(0.80f, 0), new(0.80f, 0.035f), new(0.68f, 0.035f), new(0.66f, 0.01f) }, Paints.Bone.Darker(0.85f), 20);
            k.Lathe(new Vector2[] { new(0.66f, 0.01f), new(0.20f, 0.03f), new(0, 0.03f) }, paint.Darker(0.8f), 20);
            k.Pop();
            k.Block(P(s * (w / 2 - 0.9f), 0, 0), P(0.5f, 0.2f, d * 0.72f), Graphite, 0.03f);
            // Alive, and locked: a short line of light under the shoulder of the middle bay.
            k.Box(P(0, h - 0.70f, s * (b - 0.045f)), P(0.9f, 0.04f, 0.03f), Paints.CyanStrip with { Glow = 1.9f }, 0);
            k.Box(P(0, h * 0.42f, s * (b - 0.04f)), P(bay * 0.62f, 0.62f, 0.03f), paint.Darker(0.78f), 0.012f);
        }
        k.Box(P(0, h - 0.04f, 0), P(w - 1.3f, 0.05f, 0.34f), Graphite, 0.015f);
        k.Decal(Marks.Number(rng.Next(1, 7)), P(bay, h - 0.043f, -0.02f), Vector3.Up, Vector3.Right, 0.95f, 0.95f, new Color(1, 1, 1, 0.8f), 0, 0.03f);
    }

    /// <summary>A barrier that folds out of a crate: cut ends, a waist, a dark spine and a marker lamp.</summary>
    private static void Barrier(Kit k, float w, float d, float h, Random rng)
    {
        float a = d / 2, b = d * 0.20f;
        var shell = Paints.Bone.Darker(0.86f);
        Along(k, new Vector2[] { new(a - 0.03f, 0), new(a - 0.03f, 0.10f), new(b - 0.03f, h * 0.5f), new(b - 0.03f, h - 0.03f), new(-b + 0.03f, h - 0.03f), new(-b + 0.03f, h * 0.5f), new(-a + 0.03f, 0.10f), new(-a + 0.03f, 0) }, 0, w - 0.02f, Graphite, 0.03f);
        for (var i = 0; i < 2; i++)
        {
            var x = (i - 0.5f) * (w / 2 - 0.02f);
            Along(k, new Vector2[] { new(a, 0.06f), new(a, 0.17f), new(b + 0.07f, h * 0.44f), new(b + 0.05f, h * 0.78f), new(-b - 0.05f, h * 0.78f), new(-b - 0.07f, h * 0.44f), new(-a, 0.17f), new(-a, 0.06f) }, x, w / 2 - 0.16f, shell, 0.06f);
            Along(k, new Vector2[] { new(b + 0.05f, h * 0.82f), new(b + 0.03f, h - 0.03f), new(b - 0.03f, h), new(-b + 0.03f, h), new(-b - 0.03f, h - 0.03f), new(-b - 0.05f, h * 0.82f) }, x, w / 2 - 0.10f, shell.Darker(1.06f), 0.03f);
        }
        if (rng.NextDouble() < 0.6) k.Box(P(w / 2 - 0.10f, h - 0.02f, 0), P(0.07f, 0.06f, b * 1.6f), Paints.WarmStrip with { Glow = 2.4f }, 0.01f);
    }

    /// <summary>Gas flasks standing in a tray, domed at both ends.</summary>
    private static void Flasks(Kit k, float w, float d, float h)
    {
        Raise(k, Cut(w, d, 0.16f), 0, 0.14f, Graphite, 0.03f);
        Raise(k, Cut(w, d, 0.16f), h * 0.52f, 0.09f, Graphite, 0.02f);
        var r = Mathf.Min(d / 4, w / 7) * 0.96f;
        for (var i = 0; i < 6; i++)
        {
            var at = P((i % 3 - 1) * w * 0.31f, 0.10f, (i / 3 - 0.5f) * d * 0.50f);
            var f = i is 1 or 5 ? Paints.Teal : Paints.Bone.Darker(0.9f);
            k.Lathe(new Vector2[] { new(r, 0), new(r, h - 0.36f), new(r * 0.80f, h - 0.24f), new(r * 0.34f, h - 0.18f), new(r * 0.34f, h - 0.11f), new(0, h - 0.10f) }, f, 12, at);
        }
    }

    /// <summary>A coil of conductor on its cradle, for the relay's own supply.</summary>
    private static void Coil(Kit k, float w, float d, float h)
    {
        var r = h / 2;
        k.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), P(0, r, -d / 2)));
        foreach (var y in new[] { 0f, d - 0.14f }) k.Lathe(new Vector2[] { new(r * 0.80f, 0), new(r - 0.03f, 0), new(r, 0.03f), new(r, 0.11f), new(r - 0.03f, 0.14f), new(r * 0.80f, 0.14f) }, Paints.Bone, 16, P(0, y, 0));
        k.Lathe(new Vector2[] { new(0, 0.05f), new(r * 0.82f, 0.05f), new(r * 0.82f, d - 0.05f), new(0, d - 0.05f) }, Graphite, 16);
        for (var i = 0; i < 4; i++) k.Lathe(new Vector2[] { new(r * 0.82f, 0), new(r * 0.93f, 0.05f), new(r * 0.93f, 0.11f), new(r * 0.82f, 0.16f) }, Paints.Sand.Darker(0.80f) with { Metal = 0.6f, Rough = 0.35f }, 16, P(0, 0.17f + i * (d - 0.34f) / 4, 0));
        k.Lathe(new Vector2[] { new(0.20f, 0.02f), new(0.20f, d - 0.02f), new(0, d - 0.02f) }, Paints.CyanStrip with { Glow = 1.8f }, 12);
        k.Pop();
        foreach (var x in new[] { -r * 0.72f, r * 0.72f }) k.Block(P(x, 0, 0), P(0.24f, 0.22f, d * 0.94f), Graphite, 0.05f);
    }

    // Plant ------------------------------------------------------------------------------------------------------------------------------

    /// <summary>A reactor on its skid: a drum on its side with three windows round it, held in a cradle.</summary>
    private static void Generator(Kit k, float w, float d, float h)
    {
        var r = Mathf.Min(w / 2 - 0.10f, (h - 0.24f) / 2);
        var y = h - r - 0.02f;
        Raise(k, Cut(w, d, 0.22f), 0, 0.30f, Graphite, 0.05f);
        Raise(k, Cut(w - 0.12f, d - 0.10f, 0.22f), 0.30f, h * 0.30f, Paints.Amber.Darker(0.80f), 0.06f);
        k.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), P(0, y, -d / 2)));
        k.Lathe(new Vector2[] { new(0, 0.02f), new(r * 0.48f, 0.04f), new(r * 0.86f, 0.20f), new(r * 0.92f, 0.34f), new(r * 0.92f, d - 0.34f), new(r * 0.86f, d - 0.20f), new(r * 0.48f, d - 0.04f), new(0, d - 0.02f) }, Graphite, 24);
        // Shell, window, shell, window, shell.
        float from = 0.30f, to = d - 0.30f, gap = 0.13f, each = (to - from - 2 * gap) / 3;
        for (var i = 0; i < 3; i++)
        {
            var at = from + i * (each + gap);
            k.Lathe(new Vector2[] { new(r * 0.92f, at), new(r - 0.03f, at), new(r, at + 0.04f), new(r, at + each - 0.04f), new(r - 0.03f, at + each), new(r * 0.92f, at + each) }, i == 1 ? Paints.Amber : Paints.Bone.Darker(0.92f), 24);
            if (i < 2) k.Lathe(new Vector2[] { new(r * 0.935f, at + each), new(r * 0.935f, at + each + gap) }, Paints.CyanStrip with { Glow = 2.6f }, 24);
        }
        k.Pop();
        foreach (var x in new[] { -1f, 1f })
        {
            foreach (var z in new[] { -d * 0.33f, d * 0.33f }) k.Block(P(x * (w / 2 - 0.09f), 0.1f, z), P(0.16f, y - 0.05f, 0.30f), Graphite, 0.05f);
            k.Decal(Marks.Danger, P(x * (w / 2 - 0.055f), 0.50f, 0), Vector3.Right * x, Vector3.Up, 0.36f, 0.36f);
        }
    }

    /// <summary>What the relay stands on. The spire and its rings above are a <see cref="Relay"/>, for they move.</summary>
    private static void RelayFoot(Kit k, float w, float d, float h)
    {
        Raise(k, Cut(w, d, w * 0.29f), 0, 0.42f, Graphite, 0.06f);
        k.Lathe(new Vector2[] { new(w * 0.46f, 0.40f), new(w * 0.40f, 0.95f), new(w * 0.40f, 1.55f), new(w * 0.33f, h) }, Paints.Bone, 8);
        k.Lathe(new Vector2[] { new(w * 0.415f, 1.18f), new(w * 0.415f, 1.28f) }, Paints.CyanStrip, 8);
        for (var i = 0; i < 4; i++)
        {
            k.Push(Vector3.Zero, 45 + 90 * i);
            k.Prism(new Vector2[] { new(w * 0.30f, 0.38f), new(w * 0.58f, 0.38f), new(w * 0.56f, 0.70f), new(w * 0.36f, 2.05f), new(w * 0.28f, 2.05f) }, 0.16f, Paints.Slate, 0.03f);
            k.Pop();
        }
    }

    // Machines ---------------------------------------------------------------------------------------------------------------------------

    /// <summary>One of the four fans a skiff rides on: a cowl, a dark throat with vanes, light spilling out below.</summary>
    private static void Lift(Kit k, float x, float z, float r, float y, float tall, Finish cowl, bool dead = false)
    {
        var at = P(x, y, z);
        k.Lathe(new Vector2[] { new(r * 0.72f, 0.03f), new(r * 0.86f, 0), new(r, 0.09f), new(r, tall - 0.10f), new(r * 0.90f, tall), new(r * 0.74f, tall), new(r * 0.70f, tall - 0.07f) }, cowl, 16, at);
        k.Lathe(new Vector2[] { new(r * 0.70f, tall - 0.07f), new(r * 0.24f, tall - 0.11f), new(r * 0.22f, tall - 0.02f), new(0, tall) }, Paints.Black, 16, at);
        for (var i = 0; i < 3; i++)
        {
            k.Push(at + P(0, tall - 0.05f, 0), i * 60 + 15);
            k.Box(Vector3.Zero, P(r * 1.46f, 0.04f, 0.05f), Graphite, 0);
            k.Pop();
        }
        if (!dead) k.Lathe(new Vector2[] { new(r * 0.60f, -0.02f), new(r * 0.80f, -0.02f), new(r * 0.84f, 0.02f) }, LiftGlow, 16, at);
    }

    /// <summary>A patrol skiff, idling a hand's breadth off the ground: a glazed cockpit ahead of an open bed, a lift at each corner.</summary>
    private static void Skiff(Kit k, float w, float d, float h)
    {
        float a = w / 2;
        var skin = Paints.Bone.Darker(0.93f);
        foreach (var s in new[] { -1f, 1f })
        {
            foreach (var x in new[] { -a + 0.62f, a - 0.95f }) Lift(k, x, s * (d / 2 - 0.47f), 0.47f, 0.24f, 0.46f, Graphite.Darker(1.3f));
            k.Push(P(-0.15f, 0, s * (d / 2 - 0.34f)));
            k.Prism(new Vector2[] { new(-0.95f, 0.40f), new(-0.75f, 0.66f), new(0.62f, 0.66f), new(0.86f, 0.40f), new(0.66f, 0.28f), new(-0.80f, 0.28f) }, 0.30f, skin.Darker(0.9f), 0.05f);
            k.Pop();
        }
        // Keel, hull with a prow, cockpit.
        k.Prism(new Vector2[] { new(-a + 0.15f, 0.44f), new(-a + 0.4f, 0.22f), new(a - 0.75f, 0.22f), new(a - 0.2f, 0.50f), new(a - 0.4f, 0.70f), new(-a + 0.15f, 0.70f) }, d - 1.0f, Graphite, 0.06f);
        k.Prism(new Vector2[] { new(-a, 0.62f), new(-a + 0.06f, 0.92f), new(-0.45f, 1.02f), new(0.9f, 1.02f), new(a - 0.22f, 0.80f), new(a, 0.60f), new(a - 0.14f, 0.50f), new(-a + 0.1f, 0.52f) }, d - 0.72f, skin, 0.13f);
        k.Prism(new Vector2[] { new(-0.52f, 0.98f), new(-0.38f, h - 0.16f), new(-0.10f, h - 0.03f), new(0.42f, h - 0.03f), new(0.85f, h - 0.22f), new(1.42f, 0.90f) }, d - 0.94f, Canopy, 0.17f);
        foreach (var z in new[] { -0.36f, 0.36f }) { k.Push(P(0, 0, z)); k.Prism(new Vector2[] { new(-0.58f, 0.98f), new(-0.42f, h - 0.13f), new(-0.11f, h), new(0.43f, h), new(0.88f, h - 0.19f), new(1.48f, 0.90f) }, 0.09f, skin, 0.02f); k.Pop(); }
        k.Prism(new Vector2[] { new(-0.66f, 0.98f), new(-0.50f, h - 0.10f), new(-0.18f, h - 0.01f), new(-0.05f, h - 0.02f), new(-0.05f, 0.98f) }, d - 0.90f, skin, 0.10f);
        // The bed and what is strapped in it, filling it as high as it is cover.
        k.Block(P(-a + 0.78f, 0.90f, 0), P(1.35f, 0.10f, d - 0.86f), Graphite, 0.03f, true);
        k.Push(P(-a + 0.50f, 0.98f, 0.0f)); Raise(k, Cut(0.72f, d - 1.0f, 0.13f), 0, 0.50f, Paints.Teal, 0.06f); k.Pop();
        k.Push(P(-a + 1.18f, 0.98f, 0.0f)); Raise(k, Cut(0.52f, d - 1.1f, 0.11f), 0, 0.62f, Paints.Slate, 0.06f); k.Pop();
        k.Box(P(a - 0.055f, 0.64f, 0), P(0.05f, 0.05f, d - 1.15f), Paints.WhiteLight with { Glow = 3.2f }, 0);
        k.Box(P(-a - 0.0f, 0.76f, 0), P(0.03f, 0.05f, d - 1.15f), Paints.RedLight, 0);
        k.Box(P(1.56f, 0.93f, 0), P(0.50f, 0.03f, 0.55f), Paints.Orange, 0.01f);
    }

    /// <summary>
    /// A six-legged carrier squatting on the yard: an armoured hull slung between the knees, a sensor head and a lance on its back. The legs are
    /// the point of it: from above they make a shape nothing with wheels has.
    /// </summary>
    private static void Walker(Kit k, float w, float d, float h)
    {
        float a = w / 2, side = d / 2;
        var skin = Paints.Sage.Darker(0.98f);
        k.Prism(new Vector2[] { new(-a + 0.5f, 0.75f), new(-a + 0.95f, 0.30f), new(a - 1.3f, 0.30f), new(a - 0.5f, 0.75f), new(a - 0.7f, 1.25f), new(-a + 0.6f, 1.25f) }, 1.35f, Graphite, 0.12f);
        // Hull in three plates along its length, each over the next like a beetle's back.
        k.Prism(new Vector2[] { new(-a + 0.05f, 0.92f), new(-a, 1.25f), new(-a + 0.45f, 1.78f), new(-a + 0.85f, 1.92f), new(-0.75f, 1.92f), new(-0.60f, 0.92f) }, 1.72f, skin.Darker(0.93f), 0.30f);
        k.Prism(new Vector2[] { new(-0.70f, 0.90f), new(-0.85f, 1.97f), new(0.95f, 1.90f), new(1.20f, 0.90f) }, 1.80f, skin, 0.30f);
        k.Prism(new Vector2[] { new(1.12f, 0.80f), new(0.92f, 1.84f), new(1.30f, 1.80f), new(a - 0.55f, 1.42f), new(a, 1.06f), new(a - 0.05f, 0.88f), new(a - 0.5f, 0.66f) }, 1.70f, skin.Darker(1.05f), 0.30f);
        foreach (var x in new[] { -0.71f, 1.05f }) k.Box(P(x, 1.50f, 0), P(0.06f, 0.9f, 1.62f), Graphite, 0);
        // Its eyes: one slot of light right across the prow.
        k.Push(new Transform3D(new Basis(Vector3.Back, -0.68f), P(a - 0.33f, 1.31f, 0)));
        k.Box(P(0, 0.01f, 0), P(0.30f, 0.05f, 1.10f), Canopy, 0.015f);
        k.Box(P(0.02f, 0.035f, 0), P(0.06f, 0.02f, 0.90f), Paints.WarmLight with { Glow = 3.5f }, 0);
        k.Pop();
        k.Box(P(-a + 0.02f, 1.10f, 0), P(0.05f, 0.06f, 1.0f), Paints.RedLight, 0);
        foreach (var s in new[] { -1f, 1f })
            for (var i = 0; i < 3; i++)
            {
                float x = (i - 1) * 1.85f - 0.05f, lean = (i - 1) * 0.42f;
                Vector3 hip = P(x, 1.18f, s * 0.80f), knee = P(x + lean * 0.6f, 1.72f, s * (side - 0.24f)), foot = P(x + lean * 1.5f, 0.14f, s * (side - 0.22f));
                k.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back * s, Vector3.Down * s), hip - P(0, 0, s * 0.10f)));
                k.Drum(Vector3.Zero, 0.30f, 0.24f, Graphite, 12, 0.04f);
                k.Pop();
                Limb(k, hip, knee, 0.30f, 0.24f, skin.Darker(0.86f));
                k.Box(knee, P(0.36f, 0.34f, 0.34f), Graphite.Darker(1.3f), 0.08f);
                Limb(k, knee, foot, 0.32f, 0.17f, skin);
                k.Push(foot with { Y = 0 });
                Raise(k, Cut(0.60f, 0.42f, 0.13f), 0, 0.16f, Graphite, 0.04f);
                k.Pop();
                k.Box(knee + P(0, -0.42f, s * 0.13f), P(0.06f, 0.26f, 0.04f), Paints.CyanStrip with { Glow = 1.8f }, 0);
            }
        // The head: a low dome, and a lance of two rails with a charge between them.
        k.Drum(P(-0.15f, 1.90f, 0), 0.62f, 0.10f, Graphite, 8, 0.03f);
        k.Lathe(new Vector2[] { new(0.52f, 0), new(0.50f, 0.12f), new(0.30f, h - 2.02f), new(0, h - 1.99f) }, skin.Darker(1.05f), 8, P(-0.15f, 1.99f, 0));
        foreach (var z in new[] { -0.10f, 0.10f }) k.Box(P(0.95f, 2.08f, z), P(1.7f, 0.12f, 0.07f), Graphite, 0.02f);
        k.Box(P(0.85f, 2.08f, 0), P(1.2f, 0.035f, 0.10f), Paints.CyanStrip with { Glow = 1.6f }, 0);
        k.Decal(Marks.Number(3), P(-1.75f, 1.925f, 0), Vector3.Up, Vector3.Right, 0.72f, 0.72f, new Color(1, 1, 1, 0.8f), 0, 0.012f);
    }

    /// <summary>A freight skiff that came down on the verge and burnt: its keel in the dirt, its pod's ribs bare, one lift lying where it fell.</summary>
    private static void Downed(Kit k, float w, float d, float h)
    {
        float a = w / 2;
        Finish shell = Paints.Rust.Darker(0.60f), burnt = Paints.Black.Darker(0.85f), bare = Paints.DarkSteel.Darker(0.7f);
        k.Decal(Marks.Scorch, P(0.4f, 0.05f, 0.1f), Vector3.Up, Vector3.Right, w * 1.25f, d * 2.1f, null, 0, 0.05f);
        k.Push(new Transform3D(Basis.FromEuler(new Vector3(0.07f, 0, -0.045f)), P(0, -0.14f, 0)));
        k.Prism(new Vector2[] { new(-a + 0.1f, 0.62f), new(-a + 0.4f, 0.10f), new(a - 0.9f, 0.10f), new(a - 0.2f, 0.62f), new(a - 0.4f, 0.86f), new(-a + 0.1f, 0.86f) }, d - 0.7f, burnt, 0.08f);
        // The nose, its glass gone, and the lifts that stayed on.
        k.Prism(new Vector2[] { new(a - 1.95f, 0.55f), new(a - 1.95f, 1.30f), new(a - 0.75f, 1.24f), new(a - 0.05f, 0.88f), new(a, 0.62f), new(a - 0.25f, 0.46f) }, d - 0.45f, shell, 0.16f);
        foreach (var z in new[] { -0.70f, 0f, 0.70f }) k.Pipe(new[] { P(a - 0.72f, 1.18f, z), P(a - 1.15f, h - 0.16f, z * 0.8f), P(a - 1.85f, h - 0.04f, z * 0.8f), P(a - 2.0f, 1.2f, z) }, 0.05f, shell, 0.12f, 6);
        k.Box(P(a - 1.94f, 1.55f, 0), P(0.12f, 0.95f, d - 0.8f), burnt, 0.03f);
        foreach (var (x, s) in new[] { (a - 0.9f, -1f), (-a + 0.62f, 1f), (-a + 0.62f, -1f) }) Lift(k, x, s * (d / 2 - 0.44f), 0.44f, 0.20f, 0.46f, shell.Darker(0.85f), true);
        // What is left of its pod: a floor, hoops with their corners cut, two plates still hanging on, and the load.
        k.Box(P(-0.95f, 0.88f, 0), P(w - 2.0f, 0.12f, d - 0.12f), shell.Darker(0.8f), 0.025f);
        for (var i = 0; i < 4; i++)
        {
            float x = -a + 0.20f + i * 1.05f, z = d / 2 - 0.12f;
            var hoop = new List<Vector3> { P(x, 0.9f, z), P(x, h - 0.50f, z), P(x, h - 0.05f, z - 0.45f), P(x, h - 0.05f, -z + 0.45f), P(x, h - 0.50f, -z), P(x, 0.9f, -z) };
            if (i == 2) hoop.RemoveRange(3, 3);
            k.Pipe(hoop, 0.055f, bare, 0.08f, 6);
        }
        k.Box(P(-a + 0.72f, 1.30f, d / 2 - 0.09f), P(0.98f, 0.78f, 0.05f), shell, 0.02f);
        k.Box(P(-a + 1.78f, 1.20f, -d / 2 + 0.09f), P(0.98f, 0.60f, 0.05f), Paints.Sand.Darker(0.45f), 0.02f);
        k.Push(P(-1.9f, 0.92f, -0.30f)); Raise(k, Cut(1.2f, 1.1f, 0.2f), 0, 0.86f, Paints.Teal.Darker(0.42f), 0.06f); k.Pop();
        k.Push(P(-0.65f, 0.92f, 0.28f)); Raise(k, Cut(1.0f, 1.2f, 0.2f), 0, 0.62f, Paints.Rust.Darker(0.5f), 0.06f); k.Pop();
        k.Pop();
        k.Push(new Transform3D(Basis.FromEuler(new Vector3(-1.15f, 0.3f, 0)), P(a - 0.9f, 0.32f, d / 2 - 0.46f)));
        Lift(k, 0, 0, 0.40f, 0, 0.40f, shell.Darker(0.85f), true);
        k.Pop();
    }

    /// <summary>A loader on two legs, stooped over the case it is holding, its driver's frame empty.</summary>
    private static void Stevedore(Kit k, float w, float d, float h)
    {
        float a = w / 2;
        var skin = Paints.Amber;
        foreach (var s in new[] { -1f, 1f })
        {
            Vector3 hip = P(-0.42f, 0.98f, s * 0.36f), knee = P(-0.02f, 0.66f, s * 0.44f), ankle = P(-0.50f, 0.18f, s * 0.44f);
            Limb(k, hip, knee, 0.26f, 0.22f, skin.Darker(0.9f));
            Limb(k, knee, ankle, 0.24f, 0.16f, Graphite);
            k.Push(P(-0.38f, 0, s * 0.44f)); Raise(k, Cut(0.92f, 0.38f, 0.12f), 0, 0.17f, Graphite, 0.04f); k.Pop();
            // Arms: shoulder, elbow, a flat hand on each side of the case.
            Vector3 shoulder = P(-0.30f, h - 0.34f, s * 0.56f), elbow = P(0.42f, 1.22f, s * 0.60f), wrist = P(0.80f, 0.62f, s * 0.50f);
            k.Box(shoulder, P(0.44f, 0.40f, 0.26f), skin, 0.09f);
            Limb(k, shoulder, elbow, 0.22f, 0.18f, Graphite);
            k.Box(elbow, P(0.24f, 0.26f, 0.20f), skin, 0.06f);
            Limb(k, elbow, wrist, 0.20f, 0.14f, skin.Darker(0.95f));
            k.Box(P(0.88f, 0.46f, s * 0.46f), P(0.62f, 0.40f, 0.07f), Graphite, 0.02f);
        }
        k.Box(P(-0.45f, 0.98f, 0), P(0.50f, 0.30f, 0.62f), Graphite, 0.08f);
        // The frame a driver stands in, open at the front, and the pack behind him.
        k.Prism(new Vector2[] { new(-a + 0.06f, 0.95f), new(-a + 0.02f, h - 0.30f), new(-a + 0.24f, h - 0.06f), new(-0.72f, h - 0.06f), new(-0.66f, 0.95f) }, 0.86f, skin, 0.10f);
        k.Prism(new Vector2[] { new(-0.75f, h - 0.16f), new(-0.70f, h), new(-0.05f, h), new(0.14f, h - 0.14f), new(0.02f, h - 0.20f) }, 0.74f, skin.Darker(1.05f), 0.05f);
        k.Box(P(-0.30f, 1.16f, 0), P(0.55f, 0.08f, 0.60f), Graphite, 0.02f);
        k.Box(P(0.12f, h - 0.12f, 0), P(0.04f, 0.05f, 0.44f), Paints.WarmLight with { Glow = 3f }, 0);
        k.Box(P(-a + 0.02f, 1.36f, 0), P(0.05f, 0.34f, 0.10f), Paints.CyanStrip, 0);
        k.Push(P(0.90f, 0.22f, 0)); Raise(k, Cut(0.74f, 0.82f, 0.13f), 0, 0.56f, Paints.Slate, 0.05f); k.Pop();
    }
}
