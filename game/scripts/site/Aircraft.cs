using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.SiteParts;

internal static partial class Parts
{
    /// <summary>
    /// The transport on the pad: a squat hull of moulded composite, as wide as it is high, on three struts with broad feet; a stub wing over its shoulders with a
    /// great ducted fan at either end, left tipped half forward; its ramp down behind. Nobody has seen one, and anybody can tell what it is for.
    /// </summary>
    /// <remarks>
    /// The hull fills the box the rules give it. The fans and the tail reach outside of that, but only above two metres, where nobody stands and nothing is aimed;
    /// one looks through between their blades.
    /// </remarks>
    private static void Shuttle(Kit k, float w, float d, float h)
    {
        float a = w / 2;
        // Painted composite: it chalks, and streaks below every joint, and never rusts.
        var skin = new Finish(Stuff.Dark, new Color(0.462f, 0.482f, 0.480f), 0.62f, 0.06f);
        var dull = skin.Darker(0.84f);
        var seam = skin.Darker(0.42f);
        const float mid = 1.52f, half = 1.46f, top = 1.12f;
        var hull = new (float X, float Y, float Half, float Up, float Down, float Square)[]
        {
            (a - 0.02f, 1.18f, 0.16f, 0.08f, 0.10f, 2.4f), (a - 0.16f, 1.20f, 0.56f, 0.26f, 0.30f, 2.7f), (a - 0.55f, 1.26f, 0.93f, 0.50f, 0.52f, 3.1f), (a - 1.25f, 1.38f, 1.22f, 0.82f, 0.74f, 3.7f), (a - 2.1f, 1.48f, 1.39f, 1.05f, 0.87f, 4.4f),
            (a - 3.1f, mid, half, top, 0.92f, 5.0f), (-1.7f, mid, half, top, 0.92f, 5.0f), (-2.9f, mid + 0.10f, 1.42f, top - 0.11f, 0.80f, 4.6f), (-4.1f, mid + 0.42f, 1.24f, top - 0.48f, 0.46f, 3.8f), (-5.1f, mid + 0.68f, 1.02f, top - 0.76f, 0.26f, 3.2f), (-a + 0.05f, mid + 0.80f, 0.74f, 0.20f, 0.14f, 2.8f),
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
        // A piece let into the skin or laid on it, between two stations and two angles in degrees; raked, it lies further aft the further it is from the crown.
        void Piece(float x0, float x1, float r0, float r1, float off, Finish f, float rake = 0, int along = 9, int round = 9)
        {
            // Finely enough that the skin, which is only straight between its stations, comes through nowhere.
            var p = new Vector3[along + 1, round + 1];
            for (var i = 0; i <= along; i++)
            for (var j = 0; j <= round; j++)
            {
                var r = Mathf.Lerp(r0, r1, j / (float)round);
                p[i, j] = Skin(Mathf.Lerp(x0, x1, i / (float)along) - rake * Mathf.Abs(r - 90) / 90, Mathf.DegToRad(r), off);
            }
            k.Net(p, f, P((x0 + x1) / 2, mid, 0));
        }

        // What lies between the plates is dark. Aft it is open underneath, where the ramp has come down.
        const float hold = -2.55f;
        void Hull(float x0, float x1, float r0, float r1)
        {
            var at = hull.Select(q => q.X).Where(x => x < x0 - 0.01f && x > x1 + 0.01f).Prepend(x0).Append(x1).ToArray();
            var round = Mathf.CeilToInt((r1 - r0) / 9f);
            var p = new Vector3[at.Length, round + 1];
            for (var i = 0; i < at.Length; i++) for (var j = 0; j <= round; j++) p[i, j] = Skin(at[i], Mathf.DegToRad(Mathf.Lerp(r0, r1, j / (float)round)), 0);
            k.Net(p, seam, P((x0 + x1) / 2, mid, 0));
        }
        Hull(a - 0.02f, hold, 0, 360);
        Hull(hold, -4.75f, -28, 208);
        Hull(-4.75f, -a + 0.05f, 0, 360);
        // Few plates, and large, each a moulding from joint to joint: its shade tells which have been changed.
        var plater = new Random(7);
        float[] stations = { a - 0.60f, a - 1.95f, a - 3.05f, 1.35f, -0.35f, -1.75f, hold, -3.65f, -4.75f, -a + 0.12f };
        // Never a joint at nought or half a turn: on so square a hull the first degree there is a hand's breadth.
        float[] rounds = { -41, 41, 70, 110, 139, 221 };
        for (var i = 0; i + 1 < stations.Length; i++)
        for (var j = 0; j + 1 < rounds.Length; j++)
        {
            float r0 = rounds[j], r1 = rounds[j + 1];
            if (stations[i] <= hold + 0.01f) { r0 = Mathf.Max(r0, -26); r1 = Mathf.Min(r1, 206); }
            Piece(stations[i] - 0.011f, stations[i + 1] + 0.011f, r0 + 0.45f, r1 - 0.45f, 0.014f, skin.Darker(0.95f + 0.09f * (float)plater.NextDouble() - (plater.NextDouble() < 0.14 ? 0.13f : 0)));
        }
        foreach (var (x0, x1) in new[] { (a - 0.60f, a - 1.95f), (a - 1.95f, a - 3.05f), (a - 3.05f, 1.35f), (1.35f, -0.35f), (-0.35f, -1.75f), (-1.75f, hold) }) Piece(x0 - 0.01f, x1 + 0.01f, 222, 318, 0.012f, dull);
        // The nose is another material, as it is on anything that looks out through its own skin.
        {
            float[] at = { a - 0.02f, a - 0.09f, a - 0.16f, a - 0.30f, a - 0.44f, a - 0.585f };
            var p = new Vector3[at.Length, 41];
            for (var i = 0; i < at.Length; i++) for (var j = 0; j <= 40; j++) p[i, j] = Skin(at[i], Mathf.DegToRad(j * 9), 0.018f);
            k.Net(p, skin.Darker(0.70f), P(a - 0.4f, 1.25f, 0));
        }

        // Two people fly it, behind two narrow panes a side set deep in a dark brow; the rest it sees for itself, by a ball under the chin and an eye on each cheek.
        // In halves, for each half is raked its own way.
        foreach (var (r0, r1) in new[] { (40f, 90f), (90f, 140f) }) Piece(a - 0.98f, a - 2.02f, r0, r1, 0.020f, Ebon with { Rough = 0.17f }, 0.50f);
        foreach (var (r0, r1) in new[] { (43f, 64f), (66f, 89.92f), (90.08f, 114f), (116f, 137f) }) Piece(a - 1.08f, a - 1.88f, r0, r1, 0.042f, Canopy, 0.50f);
        k.Bar(P(a - 0.95f, 0.80f, 0), P(a - 0.95f, 0.62f, 0), 0.15f, dull, 14);
        k.Lathe(new Vector2[] { new(0, -0.17f), new(0.10f, -0.14f), new(0.165f, -0.05f), new(0.17f, 0.04f), new(0.13f, 0.12f) }, Chassis, 18, P(a - 0.95f, 0.55f, 0));
        k.Box(P(a - 0.79f, 0.55f, 0), P(0.03f, 0.10f, 0.13f), DarkGlass, 0.004f);
        foreach (var s in new[] { 9f, 171f }) Piece(a - 0.72f, a - 0.98f, s - 7, s + 7, 0.024f, DarkGlass, 0, 2, 4);

        foreach (var s in new[] { -1f, 1f })
        {
            var z = P(0, 0, s);
            // The door in the flank slides aft on a rail; a grip, a small port, a step below it.
            var side = s > 0 ? 0f : 180f;
            Piece(2.42f, 1.42f, side - 33, side + 37, 0.030f, skin.Darker(1.05f));
            Piece(2.06f, 1.78f, side + s * 15 - 6, side + s * 15 + 6, 0.036f, Canopy, 0, 2, 4);
            k.Bar(Skin(2.45f, Mathf.DegToRad(side + s * 39), 0.045f), Skin(0.10f, Mathf.DegToRad(side + s * 39), 0.045f), 0.020f, Chassis, 6);
            k.Box(P(1.50f, 1.48f, s * (half + 0.045f)), P(0.05f, 0.22f, 0.03f), Chassis, 0.008f);
            k.Box(P(1.92f, 0.52f, s * 1.50f), P(0.80f, 0.04f, 0.22f), Paints.Tread, 0.008f);
            // Along the sill a long pod: the cells it flies on, behind covers that come off, and the main legs' housing at the back of it.
            k.Push(P(-0.60f, 0.76f, s * 1.40f));
            k.Loft(new[] { (1.75f, 0.02f, 0.05f, 0.06f, 0.06f, 2.4f), (1.50f, 0f, 0.20f, 0.20f, 0.18f, 3.0f), (1.0f, 0f, 0.28f, 0.29f, 0.24f, 4.2f), (-1.15f, 0f, 0.28f, 0.29f, 0.24f, 4.2f), (-1.65f, 0.04f, 0.20f, 0.20f, 0.15f, 3.0f), (-1.95f, 0.08f, 0.05f, 0.06f, 0.05f, 2.4f) }, dull, 22);
            foreach (var x in new[] { 0.98f, 0.30f, -0.38f, -1.06f }) k.Box(P(x, 0, s * 0.02f), P(0.020f, 0.55f, 0.57f), seam, 0.03f);
            foreach (var x in new[] { 0.64f, -0.04f }) k.Box(P(x, 0.02f, s * 0.283f), P(0.44f, 0.26f, 0.012f), Paints.Grille.Darker(0.7f), 0);
            k.Pop();
            k.Decal(Marks.Tail, P(-1.05f, 1.72f, s * (half + 0.016f)), z, Vector3.Up, 1.5f, 0.375f, new Color(0.30f, 0.31f, 0.29f, 0.85f), 0, 0.006f);
            foreach (var x in new[] { 0.6f, -1.6f }) k.Decal(Marks.Runs, P(x, 1.62f, s * (half + 0.016f)), z, Vector3.Up, 2.2f, 1.4f, new Color(1, 1, 1, 0.5f), 0, 0.009f);
        }

        // The wing box over the shoulders, faired into the crown, and the drive in the middle of it.
        const float wing = 0.35f, high = 3.02f, out_ = 2.88f, r = 1.17f;
        k.Push(P(wing, 2.66f, 0));
        k.Loft(new[] { (1.55f, -0.06f, 0.50f, 0.04f, 0.10f, 3f), (1.10f, 0f, 0.86f, 0.22f, 0.20f, 3.4f), (0.45f, 0.02f, 1.02f, 0.34f, 0.24f, 3.8f), (-0.75f, 0.02f, 1.02f, 0.34f, 0.24f, 3.8f), (-1.50f, 0f, 0.80f, 0.20f, 0.20f, 3.2f), (-2.10f, -0.08f, 0.44f, 0.04f, 0.10f, 3f) }, skin.Darker(0.93f), 26);
        foreach (var s in new[] { -1f, 1f }) { k.Box(P(-0.16f, 0.356f, s * 0.46f), P(0.86f, 0.012f, 0.50f), Paints.Grille.Darker(0.6f), 0); foreach (var x in new[] { -0.60f, 0.28f }) k.Box(P(x, 0.358f, s * 0.46f), P(0.03f, 0.022f, 0.56f), dull, 0.004f); }
        k.Box(P(-0.15f, 0.36f, 0), P(1.5f, 0.02f, 0.10f), seam, 0);
        k.Decal(Marks.Runs, P(-0.2f, 0.37f, 0), Vector3.Up, Vector3.Forward, 1.7f, 1.9f, new Color(1, 1, 1, 0.55f), 0, 0.016f);
        k.Pop();
        foreach (var s in new[] { -1f, 1f })
        {
            // A short arm, deep at the root; a collar it turns in; the pipes and leads cross the gap in the open, slack enough for the turn.
            k.Push(new Transform3D(new Basis(P(0, 0, -s), Vector3.Up, P(s, 0, 0)), P(wing, 0, 0)));
            k.Loft(new[] { (-0.80f, 2.74f, 0.66f, 0.24f, 0.24f, 3.2f), (-1.20f, 2.84f, 0.50f, 0.20f, 0.22f, 3.2f), (-1.52f, 2.95f, 0.36f, 0.17f, 0.19f, 3.0f), (-1.62f, 2.97f, 0.34f, 0.16f, 0.18f, 3.0f) }, dull, 22);
            k.Pop();
            k.Bar(P(wing, high - 0.03f, s * 1.56f), P(wing, high, s * (out_ - r + 0.02f)), 0.21f, Chassis.Darker(1.25f), 18);
            foreach (var x in new[] { -0.30f, 0.32f }) k.Pipe(new[] { P(wing + x, 2.98f, s * 1.36f), P(wing + x * 1.15f, 3.22f, s * 1.54f), P(wing + x * 0.8f, 3.14f, s * (out_ - r + 0.04f)) }, 0.024f, Paints.Rubber, 0.14f, 6);

            // The fan. Its axis is tipped 38 degrees up from straight ahead, as it was when they shut it down.
            k.Push(new Transform3D(new Basis(Vector3.Back, -Mathf.DegToRad(52)), P(wing, high, s * out_)));
            k.Lathe(new Vector2[] { new(r - 0.13f, -0.40f), new(r - 0.09f, -0.42f), new(r - 0.05f, -0.38f), new(r - 0.01f, -0.10f), new(r, 0.16f), new(r - 0.01f, 0.30f), new(r - 0.05f, 0.38f), new(r - 0.10f, 0.40f), new(r - 0.15f, 0.36f), new(r - 0.175f, 0.24f), new(r - 0.18f, 0.05f), new(r - 0.13f, -0.40f) }, skin.Darker(0.90f), 36);
            k.Lathe(new Vector2[] { new(r + 0.001f, 0.255f), new(r - 0.006f, 0.305f), new(r - 0.046f, 0.386f), new(r - 0.10f, 0.407f), new(r - 0.154f, 0.366f) }, new Finish(Stuff.Dark, new Color(0.47f, 0.47f, 0.455f), 0.48f, 0.3f), 36);
            foreach (var y in new[] { -0.20f, 0.10f }) k.Lathe(new Vector2[] { new(r - 0.016f, y), new(r + 0.006f, y + 0.008f), new(r + 0.006f, y + 0.022f), new(r - 0.010f, y + 0.03f) }, seam, 36);
            // Blades broad as oars and swept back, standing at whatever angle they stopped; behind them the struts that hold the hub.
            const int blades = 7;
            var blade = new Finish(Stuff.Dark, new Color(0.205f, 0.205f, 0.20f), 0.42f);
            for (var i = 0; i < blades; i++)
            {
                k.Push(new Transform3D(new Basis(Vector3.Up, i * Mathf.Tau / blades + s * 0.3f), P(0, 0.12f, 0)));
                var p = new Vector3[5, 3];
                for (var u = 0; u <= 4; u++)
                for (var v = 0; v <= 2; v++)
                {
                    float t = u / 4f, reach = Mathf.Lerp(0.20f, r - 0.20f, t), chord = Mathf.Lerp(0.20f, 0.36f, Mathf.Sin(t * 2.2f)), twist = Mathf.Lerp(0.85f, 0.32f, t), across = (v / 2f - 0.5f) * chord;
                    p[u, v] = P(reach, across * Mathf.Sin(twist) * s, across * Mathf.Cos(twist) - 0.20f * t * t);
                }
                // Seen from either end, so it is laid twice.
                k.Net(p, blade, P(0.5f, -5, 0));
                k.Net(p, blade.Darker(0.8f), P(0.5f, 5, 0));
                k.Pop();
            }
            k.Lathe(new Vector2[] { new(0.10f, -0.52f), new(0.20f, -0.40f), new(0.235f, -0.10f), new(0.235f, 0.06f), new(0.22f, 0.20f), new(0.15f, 0.34f), new(0.06f, 0.42f), new(0, 0.43f) }, dull, 20);
            k.Lathe(new Vector2[] { new(0.10f, -0.52f), new(0, -0.50f) }, Chassis, 14);
            for (var i = 0; i < 5; i++) { k.Push(P(0, -0.24f, 0), i * 72 + 18); k.Box(P(0.61f, 0, 0), P(0.82f, 0.20f, 0.035f), dull.Darker(0.9f), 0.008f); k.Pop(); }
            k.Pop();
        }

        // Tail: a broad plane with a fin canted out at either end of it.
        k.Push(P(-a + 0.62f, 2.50f, 0));
        k.Box(P(0.05f, 0, 0), P(0.82f, 0.10f, 3.05f), skin.Darker(0.94f), 0.035f);
        k.Box(P(-0.30f, 0.004f, 0), P(0.02f, 0.105f, 2.9f), seam, 0);
        foreach (var s in new[] { -1f, 1f })
        {
            k.Push(new Transform3D(new Basis(Vector3.Right, s * 0.30f), P(0, 0, s * 1.50f)));
            k.Prism(new Vector2[] { new(0.62f, -0.22f), new(0.60f, 0.10f), new(-0.10f, 1.18f), new(-0.55f, 1.18f), new(-0.52f, -0.10f), new(-0.30f, -0.30f) }, 0.10f, skin.Darker(0.97f), 0.032f);
            k.Prism(new Vector2[] { new(-0.24f, -0.05f), new(-0.27f, 1.10f), new(-0.30f, 1.10f), new(-0.27f, -0.05f) }, 0.106f, seam, 0);
            k.Pop();
        }
        k.Pop();

        // The crown: flat plates for its aerials, a hatch, a walkway that is only rougher paint, the wear of boots.
        var crown = mid + top + 0.016f;
        k.Box(P(-2.30f, crown - 0.02f, 0), P(0.62f, 0.05f, 0.62f), dull, 0.02f);
        k.Box(P(a - 2.75f, crown + 0.005f, 0), P(0.60f, 0.045f, 0.82f), Chassis.Darker(1.35f), 0.015f);
        k.Lathe(new Vector2[] { new(0.20f, 0), new(0.19f, 0.07f), new(0.13f, 0.13f), new(0, 0.155f) }, Paints.Bone.Darker(0.95f), 18, P(a - 3.35f, crown - 0.01f, 0.42f));
        k.Prism(new Vector2[] { new(-1.62f, crown - 0.02f), new(-1.78f, crown + 0.30f), new(-1.88f, crown + 0.30f), new(-1.92f, crown - 0.02f) }, 0.02f, Chassis, 0.004f);
        k.Decal(Marks.Runs, P(a - 3.35f, crown, 0), Vector3.Up, Vector3.Forward, 1.5f, 1.9f, new Color(1, 1, 1, 0.5f), 0, 0.012f);
        k.Decal(Marks.Runs, P(-2.4f, crown - 0.04f, 0), Vector3.Up, Vector3.Forward, 1.6f, 1.9f, new Color(1, 1, 1, 0.55f), 0, 0.02f);
        k.Decal(Marks.Oil, P(-1.55f, crown, 0.5f), Vector3.Up, Vector3.Forward, 0.9f, 0.8f, new Color(1, 1, 1, 0.5f), 0, 0.02f);

        // Three struts, each a leg with its ram behind and a foot the size of a manhole.
        void Leg(float x, float z, float up, float lean)
        {
            k.Lathe(new Vector2[] { new(0.30f, 0), new(0.31f, 0.03f), new(0.29f, 0.07f), new(0.12f, 0.12f), new(0.08f, 0.17f) }, Chassis.Darker(1.2f), 18, P(x, 0, z));
            k.Bar(P(x, 0.12f, z), P(x - lean * 0.5f, up * 0.62f, z), 0.045f, Paints.Steel, 10);
            k.Bar(P(x - lean * 0.45f, up * 0.52f, z), P(x - lean, up, z), 0.078f, dull, 12);
            k.Bar(P(x - 0.02f, 0.22f, z), P(x - lean - 0.42f, up - 0.06f, z), 0.030f, Paints.Galvanised, 8);
        }
        Leg(a - 1.75f, 0, 0.72f, 0.12f);
        k.Box(P(a - 1.86f, 0.62f, 0), P(0.80f, 0.10f, 0.50f), seam, 0.02f);
        foreach (var s in new[] { -1f, 1f })
        {
            Leg(-1.55f, s * 1.28f, 0.66f, 0.10f);
            k.Box(P(a - 1.86f, 0.50f, s * 0.27f), P(0.80f, 0.24f, 0.025f), dull, 0.008f);
        }

        // The hold, as far as can be seen up the ramp: a ribbed deck, quilted walls, seats folded up, a tote still strapped in.
        k.Box(P(-2.10f, 0.76f, 0), P(2.0f, 0.06f, 2.5f), Paints.Tread.Darker(0.7f), 0);
        k.Box(P(-1.12f, 1.65f, 0), P(0.05f, 1.80f, 2.6f), Paints.Slate.Darker(0.45f), 0);
        k.Box(P(-2.10f, 2.50f, 0), P(2.0f, 0.04f, 2.4f), Paints.Slate.Darker(0.40f), 0);
        foreach (var s in new[] { -1f, 1f })
        {
            // The lining ends where the skin does, along the slant that the ramp has left.
            k.Push(P(0, 0, s * 1.20f));
            k.Prism(new Vector2[] { new(-1.12f, 0.78f), new(-2.60f, 0.86f), new(-3.35f, 1.26f), new(-4.10f, 1.68f), new(-4.25f, 2.10f), new(-1.12f, 2.50f) }, 0.05f, Paints.Canvas.Darker(0.5f), 0);
            k.Pop();
            for (var i = 0; i < 3; i++) k.Box(P(-1.50f - 0.52f * i, 1.52f, s * 1.13f), P(0.45f, 0.78f, 0.07f), new Finish(Stuff.Cloth, new Color(0.30f, 0.29f, 0.24f), 0.95f), 0.015f);
            k.Bar(P(-4.45f, 0.46f, s * 1.00f), P(-3.45f, 1.62f, s * 1.10f), 0.032f, Paints.Galvanised, 8);
            k.Bar(P(-3.95f, 1.04f, s * 1.05f), P(-3.45f, 1.62f, s * 1.10f), 0.055f, dull, 10);
        }
        k.Scan("crate-tote", P(-1.75f, 0.79f, 0.35f), null, 12, new Color(0.36f, 0.38f, 0.33f));
        k.Scan("crate-tote", P(-1.80f, 0.79f, -0.45f), null, 85, new Color(0.40f, 0.37f, 0.30f));
        k.Push(new Transform3D(new Basis(Vector3.Back, 0.282f), P(-4.37f, 0.415f, 0)));
        k.Box(Vector3.Zero, P(2.66f, 0.09f, 2.16f), Paints.Tread.Darker(0.75f), 0.02f);
        foreach (var s in new[] { -1f, 1f }) k.Box(P(0, 0.06f, s * 1.05f), P(2.6f, 0.05f, 0.06f), dull, 0.01f);
        k.Pop();
    }
}
