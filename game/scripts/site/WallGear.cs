using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// What a relay station has on its walls: a fire point, the box its circuits come out of, an intercom, pipes and conduit, a plan for the day it burns.
/// </summary>
/// <remarks>
/// A shot from over a man's shoulder looks along a wall two metres off, and a bare one is a box of cardboard. None of it stands out further than a hand is wide, so
/// it stops nobody and gives no cover; it is part of its wall, and goes with it when that is cut down to look in. Its small lamps are paint that glows, not lights.
/// Axes: x along the wall, y up from the floor, z out into the room.
/// </remarks>
internal static class WallGear
{
    private static readonly Finish Case = new(Stuff.Dark, new Color(0.415f, 0.422f, 0.405f), 0.46f, 0.03f);
    private static readonly Finish Fitting = new(Stuff.Dark, new Color(0.190f, 0.192f, 0.190f), 0.44f);
    private static readonly Finish Tube = new(Stuff.Dark, new Color(0.315f, 0.318f, 0.312f), 0.45f, 0.20f);
    private static readonly Finish Main = new(Stuff.Dark, new Color(0.345f, 0.190f, 0.155f), 0.46f, 0.05f);
    private static readonly Finish White = new(Stuff.Dark, new Color(0.590f, 0.585f, 0.560f), 0.44f);
    private static readonly Finish Lagging = new(Stuff.Cloth, new Color(0.520f, 0.510f, 0.475f), 0.90f);

    /// <summary>How high the cable tray runs: what needs a feed gets it from there.</summary>
    private const float Tray = 2.66f;

    private enum What { Fire, Supply, Intercom, Plan, Conduit, Aid, Sheets, Junction, Valve, Staff }

    /// <summary>How much wall it takes up, and how near the next of its kind may be.</summary>
    private static (float Half, float Apart) Of(What what) => what switch
    {
        What.Fire => (0.42f, 11), What.Supply => (0.40f, 8), What.Intercom => (0.20f, 7), What.Plan => (0.26f, 8), What.Conduit => (0.22f, 3.2f),
        What.Aid => (0.28f, 9), What.Sheets => (0.45f, 6), What.Junction => (0.20f, 4), What.Valve => (0.30f, 7), _ => (0.22f, 9),
    };

    /// <summary>Hangs it all, and says where, so that coats and papers find other places.</summary>
    public static List<Vector3> Hang(Site site, Func<Wall, Kit> inside, IReadOnlyCollection<Vector3> boards)
    {
        var hung = new List<(What What, string Building, Vector3 At, float Half)>();
        var order = new[] { What.Fire, What.Supply, What.Plan, What.Conduit, What.Intercom, What.Sheets, What.Junction, What.Aid, What.Conduit, What.Valve, What.Staff };
        var turn = 0;
        // The corridors first: that is where the fire point and the plan belong, and what most shots look along.
        foreach (var wall in site.Walls.Where(w => w.Building is not null && w.Foot == 0 && w.Height > 2 && w.A.DistanceTo(w.B) > 0.9).OrderBy(w => w.Id.Contains("corridor") ? 0 : 1))
        {
            var home = site.Buildings.First(b => b.Id == wall.Building);
            double l = wall.A.DistanceTo(wall.B), dx = (wall.B.X - wall.A.X) / l, dz = (wall.B.Z - wall.A.Z) / l;
            foreach (var side in new[] { 1.0, -1.0 })
            {
                var rng = new Random(wall.Id.Aggregate(side > 0 ? 11 : 12, (h, c) => h * 31 + c) & 0xffff);
                var n = new Vector3((float)(-dz * side), 0, (float)(dx * side));
                Vector3 On(double m) => new Vector3((float)(wall.A.X + dx * m), 0.03f, (float)(wall.A.Z + dz * m)) + n * ((float)wall.Thickness / 2 + 0.016f);
                if (!Plan.Inside(home.Outline, P(On(l / 2) + n * 0.3f))) continue;
                for (var m = 0.35 + 0.35 * rng.NextDouble(); m < l - 0.3; m += 0.30)
                {
                    var at = On(m);
                    var room = P(at + n * 0.3f);
                    // Whatever stands before it, up to where it hangs, hides it or goes through it.
                    bool Free(float from) => site.Props.All(p => { if (p.Height < from) return true; var (a, c) = Plan.ToLocal(p.Centre, p.TurnDegrees, P(at + n * 0.12f)); return Math.Abs(a) > p.Width / 2 + 0.3 || Math.Abs(c) > p.Depth / 2 + 0.15; });
                    // A wall with everything on it is as untrue as a bare one: people live in the barracks, and want it for their coats.
                    if (home.Id == "barracks" && hung.Any(h => Flat(h.At - at) < 2.1f)) continue;
                    if (!Free(1.2f)) continue;
                    var door = site.Doors.Where(d => d.Building == wall.Building).Select(d => Plan.DistanceTo(d.A, d.B, room)).DefaultIfEmpty(9).Min();
                    var found = -1;
                    for (var i = 0; i < order.Length && found < 0; i++)
                    {
                        var what = order[(turn + i) % order.Length];
                        var (half, apart) = Of(what);
                        if (m < half + 0.08 || m > l - half - 0.08 || door < half + 0.42) continue;
                        if (what is What.Fire or What.Valve && !Free(0.3f)) continue;
                        if (what == What.Valve && !wall.Id.Contains("corridor") && home.Id != "shed") continue;
                        if (what == What.Staff && home.Id != "main") continue;
                        if (boards.Any(b => Flat(b - at) < 0.72f + half)) continue;
                        if (hung.Any(h => Flat(h.At - at) < h.Half + half + (h.What == what ? apart : wall.Id.Contains("corridor") ? 0.55f : 0.9f))) continue;
                        found = (turn + i) % order.Length;
                    }
                    if (found < 0) continue;
                    turn = found + 1;
                    hung.Add((order[found], home.Id, at, Of(order[found]).Half));
                    var kit = inside(wall);
                    kit.Push(new Transform3D(new Basis(Vector3.Up.Cross(n), Vector3.Up, n), at));
                    var was = kit.Hung;
                    kit.Hung = 1;
                    Draw(kit, order[found], rng, home.Id);
                    kit.Hung = was;
                    kit.Pop();
                }
            }
        }
        Overhead(site, inside);
        return hung.Select(h => h.At).ToList();
    }

    private static float Flat(Vector3 v) => new Vector2(v.X, v.Z).Length();

    private static Point P(Vector3 v) => new(v.X, v.Z);

    /// <summary>
    /// Two pipes over the cable tray along one side of the corridor and one of the plant room, over the doors as well: a red one with water against fire and a wrapped one that
    /// is warm. They come out of one wall and go into the other.
    /// </summary>
    private static void Overhead(Site site, Func<Wall, Kit> inside)
    {
        foreach (var wall in site.Walls.Where(w => w.Id.StartsWith("main-corridor-north") || w.Id.StartsWith("shed-west") || w.Id.StartsWith("shed-north")).Where(w => w.Top > 2.9 && (w.Foot == 0 || w.Foot > 2)))
        {
            var home = site.Buildings.First(b => b.Id == wall.Building);
            double l = wall.A.DistanceTo(wall.B), dx = (wall.B.X - wall.A.X) / l, dz = (wall.B.Z - wall.A.Z) / l;
            var side = wall.Id.Contains("corridor") ? (Near(1) ? 1 : -1) : Plan.Inside(home.Outline, Beside(1, 0.5)) ? 1 : -1;
            Point Beside(double way, double off) => new(wall.A.X + dx * l / 2 - dz * off * way, wall.A.Z + dz * l / 2 + dx * off * way);
            bool Near(double way) => site.Walls.Any(w => w.Id.StartsWith("main-corridor-south") && Plan.DistanceTo(w.A, w.B, Beside(way, 0.6)) < 1.55);
            var n = new Vector3((float)(-dz * side), 0, (float)(dx * side));
            var kit = inside(wall);
            kit.Push(new Transform3D(new Basis(Vector3.Up.Cross(n), Vector3.Up, n), new Vector3((float)(wall.A.X + dx * l / 2), 0.03f, (float)(wall.A.Z + dz * l / 2)) + n * ((float)wall.Thickness / 2 + 0.012f)));
            var was = kit.Hung;
            kit.Hung = 2.6f;
            var h = (float)l / 2;
            kit.Bar(new Vector3(-h, 2.985f, 0.062f), new Vector3(h, 2.985f, 0.062f), 0.030f, Main, 12, false);
            kit.Bar(new Vector3(-h, 2.865f, 0.070f), new Vector3(h, 2.865f, 0.070f), 0.042f, Lagging, 12, false);
            for (var x = -h + Mathf.Min(0.35f, h); x < h; x += 1.35f)
            {
                kit.Box(new Vector3(x, 2.925f, 0.010f), new Vector3(0.035f, 0.26f, 0.018f), Paints.Galvanised, 0.004f);
                Ring(kit, new Vector3(x, 2.985f, 0.062f), 0.034f, 0.022f, Paints.Galvanised);
                Ring(kit, new Vector3(x, 2.865f, 0.070f), 0.046f, 0.022f, Paints.Galvanised);
                // Lagging is wrapped, and every length of it is taped to the next.
                if (x + 0.6f < h) Ring(kit, new Vector3(x + 0.6f, 2.865f, 0.070f), 0.0435f, 0.055f, Lagging.Darker(0.72f));
                if (x + 0.85f < h) Ring(kit, new Vector3(x + 0.85f, 2.985f, 0.062f), 0.038f, 0.05f, Main.Darker(0.85f));
            }
            kit.Hung = was;
            kit.Pop();
        }
    }

    /// <summary>A collar round a pipe that runs along x.</summary>
    private static void Ring(Kit k, Vector3 at, float r, float wide, Finish f)
    {
        k.Push(new Transform3D(new Basis(Vector3.Down, Vector3.Right, Vector3.Back), at));
        k.Lathe(new Vector2[] { new(r - 0.006f, -wide / 2), new(r, -wide / 2 + 0.004f), new(r, wide / 2 - 0.004f), new(r - 0.006f, wide / 2) }, f, 12);
        k.Pop();
    }

    private static void Screw(Kit k, float x, float y, float z) => Turned(k, new Vector3(x, y, z), new Vector2[] { new(0.006f, 0), new(0.005f, 0.002f), new(0, 0.003f) }, Paints.Steel, 6);

    /// <summary>A turned thing that stands out of the wall.</summary>
    private static void Turned(Kit k, Vector3 at, Vector2[] profile, Finish f, int sides = 16)
    {
        k.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), at));
        k.Lathe(profile, f, sides);
        k.Pop();
    }

    /// <summary>Conduit, straight down the wall between two heights, clipped.</summary>
    private static void Riser(Kit k, float x, float low, float high, float r = 0.011f)
    {
        k.Bar(new Vector3(x, low, r + 0.006f), new Vector3(x, high, r + 0.006f), r, Tube, 6, false);
        for (var y = low + 0.12f; y < high - 0.05f; y += 0.62f) k.Box(new Vector3(x, y, r * 0.7f + 0.003f), new Vector3(r * 2 + 0.026f, 0.016f, r * 2 + 0.012f), Paints.Galvanised, 0.004f);
    }

    private static void Lamp(Kit k, float x, float y, float z, Finish f)
    {
        Turned(k, new Vector3(x, y, z), new Vector2[] { new(0.0085f, 0), new(0.008f, 0.004f), new(0.006f, 0.005f) }, Fitting, 8);
        Turned(k, new Vector3(x, y, z), new Vector2[] { new(0.006f, 0.004f), new(0.004f, 0.008f), new(0, 0.009f) }, f, 8);
    }

    private static void Dirt(Kit k, float y, float w, float h, float much = 0.40f) => k.Blot(new Vector3(0.02f, y, 0), Vector3.Back, Vector3.Up, w, h, new Color(0.24f, 0.22f, 0.19f, much), 0.0035f);

    private static void Draw(Kit k, What what, Random rng, string building)
    {
        float Any(float much) => much * 2 * ((float)rng.NextDouble() - 0.5f);
        var green = Paints.GreenLight with { Glow = 1.1f };
        var amber = new Finish(Stuff.Dark, new Color(0.95f, 0.62f, 0.25f), 0.4f, 0, 1.2f);
        switch (what)
        {
            case What.Fire:
            {
                Dirt(k, 1.05f, 1.15f, 1.5f);
                var red = new Finish(Stuff.Dark, new Color(0.400f, 0.160f, 0.125f), 0.42f);
                k.Box(new Vector3(0, 1.10f, 0.009f), new Vector3(0.72f, 1.16f, 0.018f), Case.Darker(0.72f), 0.006f);
                foreach (var x in new[] { -0.33f, 0.33f }) foreach (var y in new[] { 0.56f, 1.64f }) Screw(k, x, y, 0.018f);
                k.Decal(Marks.FirePoint, new Vector3(-0.15f, 1.47f, 0.018f), Vector3.Back, Vector3.Up, 0.30f, 0.30f, null, 0, 0.003f);
                Bottle(k, new Vector3(-0.17f, 0.60f, 0.086f), 0.066f, 0.50f, red.Darker(1.18f));
                // A glass to break, a bell over it, and a blanket in its case.
                k.Box(new Vector3(0.20f, 1.34f, 0.035f), new Vector3(0.13f, 0.13f, 0.045f), red.Darker(1.15f), 0.010f);
                k.Box(new Vector3(0.20f, 1.34f, 0.059f), new Vector3(0.082f, 0.082f, 0.004f), White.Darker(1.1f), 0.002f);
                Turned(k, new Vector3(0.20f, 1.34f, 0.060f), new Vector2[] { new(0.018f, 0), new(0.017f, 0.004f), new(0, 0.005f) }, Fitting, 12);
                Turned(k, new Vector3(0.20f, 1.55f, 0.018f), new Vector2[] { new(0.030f, 0), new(0.030f, 0.016f), new(0.078f, 0.018f), new(0.080f, 0.026f), new(0.066f, 0.046f), new(0.030f, 0.056f), new(0.010f, 0.058f), new(0, 0.062f) }, red.Darker(1.10f), 22);
                k.Box(new Vector3(0.19f, 0.94f, 0.055f), new Vector3(0.23f, 0.30f, 0.075f), red.Darker(1.12f), 0.014f);
                k.Box(new Vector3(0.19f, 0.795f, 0.058f), new Vector3(0.05f, 0.045f, 0.012f), White, 0.004f);
                k.Box(new Vector3(0.19f, 0.98f, 0.0935f), new Vector3(0.15f, 0.07f, 0.002f), White.Darker(0.95f), 0);
                Riser(k, 0.20f, 1.66f, Tray);
                Lamp(k, 0.20f, 1.425f, 0.018f, Paints.RedLight with { Glow = 1.0f });
                break;
            }
            case What.Supply:
            {
                float w = 0.50f + Any(0.05f), h = 0.72f, y = 1.48f, z = 0.105f;
                Dirt(k, y - 0.1f, w + 0.45f, h + 0.5f);
                k.Box(new Vector3(0, y, z / 2), new Vector3(w, h, z), Case, 0.012f);
                k.Box(new Vector3(0, y, z + 0.001f), new Vector3(w - 0.035f, h - 0.035f, 0.004f), Case.Darker(0.38f), 0);
                k.Box(new Vector3(0, y, z + 0.005f), new Vector3(w - 0.045f, h - 0.045f, 0.010f), Case.Darker(1.05f), 0.005f);
                // Looked into through a pane: what it reads, and which of its switches are down.
                k.Box(new Vector3(-0.02f, y + 0.07f, z + 0.010f), new Vector3(w - 0.17f, w - 0.17f, 0.006f), Fitting, 0.003f);
                k.Decal(Marks.PanelFace, new Vector3(-0.02f, y + 0.07f, z + 0.013f), Vector3.Back, Vector3.Up, w - 0.19f, w - 0.19f, null, 0.06f, 0.002f);
                for (var i = 0; i < 5; i++) if (i != 3) Lamp(k, -0.14f + 0.055f * i, y + h / 2 - 0.085f, z + 0.010f, i == 4 ? amber : i == 2 && rng.NextDouble() < 0.5 ? green with { Lit = Lit.Flicker } : green);
                k.Decal(Marks.Volts, new Vector3(-0.13f, y - h / 2 + 0.11f, z + 0.010f), Vector3.Back, Vector3.Up, 0.10f, 0.10f, null, 0, 0.002f);
                k.Box(new Vector3(0.02f, y - h / 2 + 0.11f, z + 0.011f), new Vector3(0.13f, 0.045f, 0.003f), White.Darker(0.9f), 0);
                Turned(k, new Vector3(w / 2 - 0.055f, y - 0.02f, z + 0.010f), new Vector2[] { new(0.020f, 0), new(0.019f, 0.007f), new(0, 0.008f) }, Paints.DarkSteel, 14);
                k.Box(new Vector3(w / 2 - 0.055f, y - 0.045f, z + 0.024f), new Vector3(0.016f, 0.075f, 0.014f), Paints.DarkSteel, 0.005f);
                foreach (var v in new[] { -0.25f, 0.25f }) k.Bar(new Vector3(-w / 2 + 0.012f, y + v - 0.03f, z + 0.004f), new Vector3(-w / 2 + 0.012f, y + v + 0.03f, z + 0.004f), 0.008f, Paints.Galvanised, 8);
                foreach (var x in new[] { -0.15f, -0.09f, -0.03f, 0.13f })
                {
                    k.Lathe(new Vector2[] { new(0.019f, 0), new(0.019f, 0.016f), new(0.013f, 0.02f) }, Fitting, 10, new Vector3(x, y + h / 2, 0.020f));
                    Riser(k, x, y + h / 2 + 0.018f, Tray, x > 0 ? 0.017f : 0.011f);
                }
                k.Decal(Marks.Circuits, new Vector3(w / 2 + 0.17f, y + 0.12f, 0), Vector3.Back, new Vector3(Any(0.03f), 1, 0), 0.20f, 0.20f, null, 0, 0.004f);
                break;
            }
            case What.Intercom:
            {
                const float y = 1.46f;
                Dirt(k, y - 0.05f, 0.42f, 0.55f, 0.5f);
                k.Box(new Vector3(0, y, 0.022f), new Vector3(0.145f, 0.25f, 0.044f), Fitting, 0.012f);
                k.Box(new Vector3(0.022f, y + 0.055f, 0.045f), new Vector3(0.082f, 0.060f, 0.004f), Paints.Black.Darker(0.5f), 0.001f);
                k.Decal(Marks.Screen(1), new Vector3(0.022f, y + 0.055f, 0.047f), Vector3.Back, Vector3.Up, 0.074f, 0.052f, null, 0.5f, 0.0015f);
                for (var i = 0; i < 9; i++) k.Box(new Vector3(0.000f + 0.022f * (i % 3), y - 0.030f - 0.020f * (i / 3), 0.046f), new Vector3(0.016f, 0.013f, 0.005f), White.Darker(0.62f), 0.002f);
                // The handset on its hook, its lead in a loop.
                k.Box(new Vector3(-0.050f, y, 0.060f), new Vector3(0.036f, 0.20f, 0.024f), Paints.Black.Darker(1.25f), 0.010f);
                foreach (var v in new[] { -0.078f, 0.078f }) k.Box(new Vector3(-0.050f, y + v, 0.058f), new Vector3(0.042f, 0.046f, 0.034f), Paints.Black.Darker(1.25f), 0.012f);
                var lead = new List<Vector3>();
                for (var i = 0; i <= 40; i++) { var t = i / 40f; var a = i * 1.9f; lead.Add(new Vector3(-0.05f + 0.085f * t + 0.006f * Mathf.Cos(a), y - 0.11f - 0.30f * 4 * t * (1 - t) * (0.55f + 0.45f * t), 0.030f + 0.006f * Mathf.Sin(a))); }
                k.Pipe(lead, 0.0028f, Paints.Rubber.Darker(1.3f), 0.004f, 4);
                Lamp(k, 0.050f, y + 0.103f, 0.044f, green);
                Riser(k, 0, y + 0.125f, Tray, 0.009f);
                break;
            }
            case What.Plan:
                Dirt(k, 1.55f, 0.75f, 0.75f, 0.3f);
                Framed(k, new Vector3(0, 1.58f, 0), 0.42f, 0.42f, Marks.EscapePlan);
                k.Decal(Marks.WayOut, new Vector3(Any(0.04f), 1.98f, 0), Vector3.Back, Vector3.Up, 0.24f, 0.24f, null, 0, 0.004f);
                break;
            case What.Conduit:
            {
                // What comes down from the tray to the sockets; one of them was put in later by somebody else.
                var low = 0.44f;
                Riser(k, -0.05f, low, Tray, 0.013f);
                Riser(k, 0.00f, 1.24f, Tray);
                if (rng.NextDouble() < 0.6) Riser(k, 0.055f, low + 0.35f, Tray, 0.009f);
                k.Box(new Vector3(-0.05f, low - 0.04f, 0.022f), new Vector3(0.155f, 0.095f, 0.044f), White.Darker(0.80f), 0.010f);
                foreach (var x in new[] { -0.083f, -0.017f }) { k.Box(new Vector3(x, low - 0.04f, 0.045f), new Vector3(0.050f, 0.050f, 0.003f), White.Darker(0.62f), 0.001f); foreach (var q in new[] { -0.010f, 0.010f }) k.Box(new Vector3(x + q, low - 0.04f, 0.047f), new Vector3(0.005f, 0.014f, 0.001f), Paints.Black, 0); }
                k.Box(new Vector3(0.00f, 1.20f, 0.020f), new Vector3(0.085f, 0.085f, 0.040f), White.Darker(0.85f), 0.008f);
                k.Box(new Vector3(0.00f, 1.20f, 0.043f), new Vector3(0.030f, 0.046f, 0.008f), White.Darker(1.05f), 0.003f);
                // Where hands have looked for it in the dark.
                k.Blot(new Vector3(0.02f, 1.17f, 0), Vector3.Back, Vector3.Up, 0.34f, 0.40f, new Color(0.20f, 0.18f, 0.15f, 0.55f), 0.0035f);
                break;
            }
            case What.Aid:
            {
                const float y = 1.50f;
                Dirt(k, y - 0.06f, 0.62f, 0.65f, 0.35f);
                k.Box(new Vector3(0, y, 0.052f), new Vector3(0.38f, 0.30f, 0.104f), White.Darker(0.92f), 0.018f);
                k.Box(new Vector3(0, y + 0.012f, 0.1045f), new Vector3(0.345f, 0.235f, 0.004f), White.Darker(1.02f), 0.002f);
                var sign = new Finish(Stuff.Dark, new Color(0.225f, 0.360f, 0.270f), 0.6f);
                k.Box(new Vector3(0, y + 0.02f, 0.107f), new Vector3(0.13f, 0.13f, 0.002f), sign, 0);
                k.Box(new Vector3(0, y + 0.02f, 0.1085f), new Vector3(0.088f, 0.028f, 0.002f), White.Darker(1.1f), 0);
                k.Box(new Vector3(0, y + 0.02f, 0.1090f), new Vector3(0.028f, 0.088f, 0.002f), White.Darker(1.1f), 0);
                foreach (var x in new[] { -0.12f, 0.12f }) k.Box(new Vector3(x, y - 0.118f, 0.106f), new Vector3(0.030f, 0.045f, 0.008f), Fitting, 0.003f);
                break;
            }
            case What.Sheets:
                Dirt(k, 1.50f, 1.1f, 0.85f, 0.3f);
                Framed(k, new Vector3(-0.21f, 1.56f, 0), 0.36f, 0.44f, Marks.Watches);
                k.Decal(Marks.Month, new Vector3(0.20f, 1.60f, 0), Vector3.Back, new Vector3(Any(0.03f), 1, 0), 0.30f, 0.38f, new Color(0.92f, 0.90f, 0.85f), 0, 0.005f);
                k.Box(new Vector3(0.20f, 1.795f, 0.004f), new Vector3(0.30f, 0.014f, 0.008f), Fitting, 0.002f);
                if (rng.NextDouble() < 0.7) k.Decal(Marks.Paper(rng.Next(3)), new Vector3(0.24f + Any(0.05f), 1.25f, 0), Vector3.Back, new Vector3(Any(0.08f), 1, 0), 0.17f, 0.24f, new Color(0.86f, 0.84f, 0.77f), 0, 0.006f);
                break;
            case What.Junction:
            {
                var y = 2.05f + Any(0.12f);
                k.Box(new Vector3(0, y, 0.035f), new Vector3(0.19f, 0.19f, 0.070f), Case.Darker(0.92f), 0.014f);
                k.Box(new Vector3(0, y, 0.071f), new Vector3(0.165f, 0.165f, 0.006f), Case.Darker(1.04f), 0.004f);
                foreach (var x in new[] { -0.068f, 0.068f }) foreach (var v in new[] { -0.068f, 0.068f }) Screw(k, x, y + v, 0.074f);
                k.Decal(Marks.Volts, new Vector3(0, y, 0.074f), Vector3.Back, Vector3.Up, 0.085f, 0.085f, null, 0, 0.0015f);
                foreach (var x in new[] { -0.05f, 0.00f, 0.05f }) Riser(k, x, y + 0.095f, Tray);
                // One lead was pulled and only taped off.
                if (rng.NextDouble() < 0.35) k.Pipe(new[] { new Vector3(0.03f, y - 0.095f, 0.035f), new Vector3(0.035f, y - 0.24f, 0.030f), new Vector3(-0.03f, y - 0.36f, 0.034f), new Vector3(-0.015f, y - 0.50f - 0.1f * (float)rng.NextDouble(), 0.028f) }, 0.006f, Paints.Rubber.Darker(1.3f), 0.08f, 6);
                break;
            }
            case What.Valve:
            {
                // Down out of the main overhead, a wheel to shut it and a gauge that says it is full.
                const float x = 0;
                k.Bar(new Vector3(x, 0.16f, 0.060f), new Vector3(x, Tray - 0.02f, 0.060f), 0.028f, Main, 12, false);
                foreach (var y in new[] { 0.55f, 1.75f, 2.35f }) { k.Box(new Vector3(x, y, 0.018f), new Vector3(0.10f, 0.030f, 0.036f), Paints.Galvanised, 0.005f); k.Lathe(new Vector2[] { new(0.027f, -0.014f), new(0.033f, -0.010f), new(0.033f, 0.010f), new(0.027f, 0.014f) }, Paints.Galvanised, 12, new Vector3(x, y, 0.060f)); }
                k.Lathe(new Vector2[] { new(0.028f, -0.10f), new(0.046f, -0.098f), new(0.046f, -0.075f), new(0.036f, -0.070f), new(0.042f, 0), new(0.036f, 0.070f), new(0.046f, 0.075f), new(0.046f, 0.098f), new(0.028f, 0.10f) }, Main.Darker(0.78f), 14, new Vector3(x, 1.12f, 0.060f));
                k.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), new Vector3(x, 1.12f, 0.060f)));
                k.Drum(Vector3.Zero, 0.011f, 0.050f, Paints.Steel, 8, 0.001f);
                var wheel = new List<Vector3>();
                for (var i = 0; i <= 18; i++) wheel.Add(new Vector3(Mathf.Cos(i * Mathf.Tau / 18) * 0.070f, 0.050f, Mathf.Sin(i * Mathf.Tau / 18) * 0.070f));
                k.Pipe(wheel, 0.007f, Main.Darker(1.25f), 0.01f, 6);
                for (var i = 0; i < 3; i++) { k.Push(new Transform3D(new Basis(Vector3.Up, i * Mathf.Tau / 3), Vector3.Zero)); k.Bar(new Vector3(0, 0.050f, 0), new Vector3(0.070f, 0.050f, 0), 0.0055f, Main.Darker(1.25f), 6, false); k.Pop(); }
                k.Pop();
                Turned(k, new Vector3(x, 1.48f, 0.082f), new Vector2[] { new(0.046f, 0), new(0.048f, 0.004f), new(0.048f, 0.024f), new(0.042f, 0.028f), new(0.040f, 0.024f), new(0, 0.024f) }, Fitting, 18);
                Turned(k, new Vector3(x, 1.48f, 0.082f), new Vector2[] { new(0.040f, 0.0245f), new(0, 0.0245f) }, White.Darker(1.15f), 18);
                k.Box(new Vector3(x + 0.008f, 1.488f, 0.1085f), new Vector3(0.034f, 0.004f, 0.001f), Paints.Red, 0);
                k.Decal(Marks.RustRuns, new Vector3(x, 0.60f, 0), Vector3.Back, Vector3.Up, 0.22f, 0.85f, new Color(1, 1, 1, 0.7f), 0, 0.004f);
                break;
            }
            default:
                k.Box(new Vector3(0, 1.66f, 0.004f), new Vector3(0.31f, 0.31f, 0.006f), Paints.Galvanised, 0.002f);
                k.Decal(Marks.StaffOnly, new Vector3(0, 1.66f, 0.007f), Vector3.Back, Vector3.Up, 0.30f, 0.30f, null, 0, 0.002f);
                foreach (var x in new[] { -0.138f, 0.138f }) foreach (var v in new[] { -0.138f, 0.138f }) Screw(k, x, 1.66f + v, 0.009f);
                break;
        }
    }

    /// <summary>A sheet behind a pane in a thin frame, its four corners screwed to the wall.</summary>
    private static void Framed(Kit k, Vector3 at, float w, float h, Rect2 what)
    {
        k.Box(at + Vector3.Back * 0.004f, new Vector3(w, h, 0.008f), White.Darker(0.55f), 0);
        foreach (var s in new[] { -1f, 1f })
        {
            k.Box(at + new Vector3(s * w / 2, 0, 0.009f), new Vector3(0.018f, h + 0.018f, 0.018f), Fitting, 0.004f);
            k.Box(at + new Vector3(0, s * h / 2, 0.009f), new Vector3(w - 0.016f, 0.018f, 0.018f), Fitting, 0.004f);
        }
        k.Decal(what, at + Vector3.Back * 0.008f, Vector3.Back, Vector3.Up, w - 0.02f, h - 0.02f, new Color(0.95f, 0.94f, 0.90f), 0, 0.003f);
    }

    /// <summary>An extinguisher in its bracket: shoulders, a valve with its two levers and a pin, a hose clipped down its side, a label.</summary>
    public static void Bottle(Kit k, Vector3 foot, float r, float h, Finish f)
    {
        k.Lathe(new Vector2[] { new(r * 0.80f, 0), new(r * 0.97f, 0.008f), new(r, 0.022f), new(r, h * 0.80f), new(r * 0.93f, h * 0.86f), new(r * 0.74f, h * 0.92f), new(r * 0.42f, h * 0.965f), new(r * 0.30f, h * 0.98f), new(r * 0.30f, h) }, f, 24, foot, 0);
        k.Lathe(new Vector2[] { new(r * 1.004f, h * 0.30f), new(r * 1.012f, h * 0.31f), new(r * 1.012f, h * 0.60f), new(r * 1.004f, h * 0.61f) }, White.Darker(0.95f), 24, foot, 0);
        k.Lathe(new Vector2[] { new(r * 1.01f, h * 0.70f), new(r * 1.05f, h * 0.705f), new(r * 1.05f, h * 0.74f), new(r * 1.01f, h * 0.745f) }, Paints.DarkSteel, 24, foot, 0);
        k.Box(foot + new Vector3(0, h * 0.72f, -r * 1.05f), new Vector3(0.05f, 0.05f, 0.03f), Paints.DarkSteel, 0.004f);
        k.Drum(foot + new Vector3(0, h, 0), r * 0.27f, 0.032f, Paints.DarkSteel, 12, 0.004f);
        k.Push(new Transform3D(new Basis(Vector3.Right, -0.20f), foot + new Vector3(0, h + 0.040f, 0.020f)));
        k.Box(Vector3.Zero, new Vector3(0.018f, 0.010f, 0.105f), Fitting, 0.003f);
        k.Pop();
        k.Box(foot + new Vector3(0, h + 0.018f, 0.030f), new Vector3(0.016f, 0.010f, 0.085f), Fitting, 0.003f);
        k.Pipe(new[] { foot + new Vector3(0.012f, h + 0.015f, 0.005f), foot + new Vector3(r * 0.95f, h * 0.99f, 0.012f), foot + new Vector3(r * 1.16f, h * 0.84f, 0.012f), foot + new Vector3(r * 1.14f, h * 0.30f, 0.012f) }, 0.0085f, Paints.Rubber, 0.05f, 7);
        k.Lathe(new Vector2[] { new(0.016f, 0), new(0.012f, 0.05f), new(0.009f, 0.07f) }, Fitting, 10, foot + new Vector3(r * 1.14f, h * 0.20f, 0.012f));
    }
}
