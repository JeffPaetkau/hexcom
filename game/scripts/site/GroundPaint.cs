using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;
using Noise = Hexcom.Rules.Noise;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// Paints the ground once, off line, as one picture 192 metres across: soil and dry grass, gravel, cast slabs and asphalt, everything that has been
/// driven, dripped, burnt and trodden into them, and how much sky each spot sees.
/// </summary>
/// <remarks>
/// From where a commander sits a pixel is two centimetres and more, so what makes ground look like ground is not the grain of it but what happened
/// to it, at a hand's breadth to ten metres. That is far too much to work out in a shader sixty times a second and costs next to nothing to look up.
/// Run <c>SiteDemo -- --bake</c> after moving anything in the outpost, and commit what it writes: stains lie where things stand.
/// </remarks>
internal sealed class GroundPaint
{
    /// <summary>Picture points along a side. Half as many will do to try something out.</summary>
    private static int N = 4096;
    private const double Reach = OutpostGround.Baked;
    private static double Step => 2 * Reach / N;

    private static readonly Noise A = new(301), B = new(302), C = new(303), D = new(304), E = new(305);

    private readonly Site _site;
    private readonly Random _rng = new(11);
    /// <summary>Pressed by tyres, thrown up beside them, trodden by feet, oil, cracks, mud carried about, how near a wall, how much of a way it is, and what the wind has left in the lee.</summary>
    private readonly float[] _press = new float[N * N], _lip = new float[N * N], _foot = new float[N * N], _oil = new float[N * N], _crack = new float[N * N], _mud = new float[N * N], _wall = new float[N * N], _lane = new float[N * N], _drift = new float[N * N];

    private GroundPaint(Site site, string scans)
    {
        _site = site;
        Photo Of(string id, double metres) => new($"{scans}/{id}/{id}_diff_2k.jpg", metres);
        (_soil, _fines, _tar, _floor, _split) = (Of("dry_ground_rocks", 3.6), Of("sandy_gravel_02", 3.4), Of("tarred_gravel", 2.6), Of("damaged_concrete_floor", 6.5), Of("cracked_concrete", 4.0));
        // Of the loose stone only the stones are wanted: its half-metre blotches, laid over a whole yard, were what made all of it look alike.
        _gravel = new($"{scans}/brown_mud_dry/brown_mud_dry_diff_2k.jpg", 3.0, 0.22);
        (_packed, _mire) = (Of("sandy_gravel", 5.0), Of("muddy_tracks", 4.2));
    }

    private readonly Photo _soil, _gravel, _fines, _tar, _floor, _split, _packed, _mire;

    /// <summary>A photographed surface, looked up as how it differs from its own average, and never repeating: it is laid in patches, each from another part of it.</summary>
    private sealed class Photo
    {
        private readonly int _n;
        private readonly double _metres;
        private readonly float[] _v;

        /// <param name="even">Everything broader than this, metres, is taken out of it; nought leaves it as it is.</param>
        public Photo(string path, double metres, double even = 0)
        {
            var i = Image.LoadFromFile(path);
            _metres = metres;
            _n = 1024;
            while (_n > 32 && metres / _n < Step * 0.75) _n /= 2;
            i.Convert(Image.Format.Rgbf);
            i.GenerateMipmaps();
            i.Resize(_n, _n, Image.Interpolation.Trilinear);
            _v = new float[_n * _n * 3];
            var mean = new double[3];
            for (var y = 0; y < _n; y++) for (var x = 0; x < _n; x++) { var c = i.GetPixel(x, y); for (var q = 0; q < 3; q++) mean[q] += _v[(y * _n + x) * 3 + q] = c[q]; }
            for (var k = 0; k < _v.Length; k++) _v[k] = (float)(_v[k] / (mean[k % 3] / (_n * _n)));
            if (even <= 0) return;
            var broad = Image.CreateFromData(_n, _n, false, Image.Format.Rgbf, System.Runtime.InteropServices.MemoryMarshal.AsBytes(_v.AsSpan()).ToArray());
            var few = Math.Max(4, (int)(metres / even));
            broad.Resize(few, few, Image.Interpolation.Lanczos);
            for (var y = 0; y < _n; y++)
            for (var x = 0; x < _n; x++)
            {
                double u = (x + 0.5) * few / _n - 0.5, v = (y + 0.5) * few / _n - 0.5, tx = u - Math.Floor(u), ty = v - Math.Floor(v);
                int a = ((int)Math.Floor(u) + few) % few, b = ((int)Math.Floor(v) + few) % few, a1 = (a + 1) % few, b1 = (b + 1) % few;
                Color p = broad.GetPixel(a, b), q = broad.GetPixel(a1, b), l = broad.GetPixel(a, b1), m = broad.GetPixel(a1, b1);
                for (var k = 0; k < 3; k++) _v[(y * _n + x) * 3 + k] /= (float)Math.Max(0.2, (p[k] * (1 - tx) + q[k] * tx) * (1 - ty) + (l[k] * (1 - tx) + m[k] * tx) * ty);
            }
        }

        public Rgb At(double x, double z)
        {
            // Three patches meet at every point, as on a net of triangles; the nearest has nearly all the say.
            double s = 1.3 / _metres, u = (x - z * 0.57735) * s, v = z * 1.1547 * s, fu = u - Math.Floor(u), fv = v - Math.Floor(v);
            int i = (int)Math.Floor(u), j = (int)Math.Floor(v);
            var upper = fu + fv > 1;
            double r = 0, g = 0, b = 0, all = 0;
            void Add(int a, int c, double w)
            {
                w = Math.Pow(Math.Max(w, 0), 5);
                double px = (x / _metres + Hash(a, c, 71)) * _n, py = (z / _metres + Hash(a, c, 72)) * _n, tx = px - Math.Floor(px), ty = py - Math.Floor(py);
                int X = (int)Math.Floor(px) & (_n - 1), Y = (int)Math.Floor(py) & (_n - 1), X1 = (X + 1) & (_n - 1), Y1 = (Y + 1) & (_n - 1);
                double Of(int q) => (_v[(Y * _n + X) * 3 + q] * (1 - tx) + _v[(Y * _n + X1) * 3 + q] * tx) * (1 - ty) + (_v[(Y1 * _n + X) * 3 + q] * (1 - tx) + _v[(Y1 * _n + X1) * 3 + q] * tx) * ty;
                (r, g, b, all) = (r + Of(0) * w, g + Of(1) * w, b + Of(2) * w, all + w);
            }
            if (upper) { Add(i + 1, j + 1, fu + fv - 1); Add(i + 1, j, 1 - fv); Add(i, j + 1, 1 - fu); }
            else { Add(i, j, 1 - fu - fv); Add(i + 1, j, fu); Add(i, j + 1, fv); }
            return new Rgb(r / all, g / all, b / all);
        }
    }

    public static void Bake(Site site, string folder, string scans, int size)
    {
        N = size;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var paint = new GroundPaint(site, scans);
        paint.Marks();
        GD.Print($"marks {clock.ElapsedMilliseconds} ms");
        var sky = Skylight(site);
        GD.Print($"sky {clock.ElapsedMilliseconds} ms");
        paint.Colour(sky, folder);
        GD.Print($"ground painted in {clock.ElapsedMilliseconds} ms");
    }

    // Tools ----------------------------------------------------------------------------------------------------------------------------

    private static double S(double from, double to, double v)
    {
        var t = Math.Clamp((v - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static double Hash(int i, int j, int k = 0)
    {
        unchecked
        {
            var h = (uint)(i * 374761393 + j * 668265263 + k * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xffffff) / 16777216.0;
        }
    }

    /// <summary>A stroke along a line: the value is asked for the offset across it, from minus one to one, and the metres along. The strongest stroke wins.</summary>
    private static void Stroke(float[] map, IReadOnlyList<Point> line, double half, Func<double, double, double> value)
    {
        double run = 0;
        for (var i = 0; i + 1 < line.Count; i++)
        {
            Point a = line[i], b = line[i + 1];
            double dx = b.X - a.X, dz = b.Z - a.Z, l = Math.Sqrt(dx * dx + dz * dz);
            if (l < 1e-6) continue;
            int I(double v) => Math.Clamp((int)((v + Reach) / Step), 0, N - 1);
            for (var j = I(Math.Min(a.Z, b.Z) - half); j <= I(Math.Max(a.Z, b.Z) + half); j++)
            for (var k = I(Math.Min(a.X, b.X) - half); k <= I(Math.Max(a.X, b.X) + half); k++)
            {
                double px = -Reach + (k + 0.5) * Step - a.X, pz = -Reach + (j + 0.5) * Step - a.Z;
                double t = Math.Clamp((px * dx + pz * dz) / (l * l), 0, 1), qx = px - dx * t, qz = pz - dz * t;
                var d = Math.Sqrt(qx * qx + qz * qz) / half;
                if (d >= 1) continue;
                var v = (float)value(dx * pz - dz * px < 0 ? -d : d, run + t * l);
                if (v > map[j * N + k]) map[j * N + k] = v;
            }
            run += l;
        }
    }

    /// <summary>A ragged blot, added to what is there.</summary>
    private void Blot(float[] map, double x, double z, double rx, double rz, double strength, double ragged = 0.55, double turn = 0)
    {
        var seed = _rng.Next(1000);
        double c = Math.Cos(turn), s = Math.Sin(turn), r = Math.Max(rx, rz) * 1.7;
        int I(double v) => Math.Clamp((int)((v + Reach) / Step), 0, N - 1);
        for (var j = I(z - r); j <= I(z + r); j++)
        for (var k = I(x - r); k <= I(x + r); k++)
        {
            double px = -Reach + (k + 0.5) * Step - x, pz = -Reach + (j + 0.5) * Step - z;
            double u = (px * c + pz * s) / rx, v = (pz * c - px * s) / rz;
            var d = Math.Sqrt(u * u + v * v) + ragged * C.Fbm(px / (0.5 * rx + 0.12) + seed, pz / (0.5 * rz + 0.12), 4);
            var w = strength * S(1, 0.35, d);
            if (w > 0) map[j * N + k] = (float)(1 - (1 - map[j * N + k]) * (1 - w));
        }
    }

    private static List<Point> Smooth(params (double X, double Z)[] c)
    {
        var points = new List<Point>();
        for (var i = 0; i + 1 < c.Length; i++)
        {
            var (p0, p1, p2, p3) = (c[Math.Max(i - 1, 0)], c[i], c[i + 1], c[Math.Min(i + 2, c.Length - 1)]);
            var steps = Math.Max(2, (int)(Math.Sqrt((p2.X - p1.X) * (p2.X - p1.X) + (p2.Z - p1.Z) * (p2.Z - p1.Z)) / 0.6));
            for (var s = 0; s < steps; s++)
            {
                var t = (double)s / steps;
                double At(double a, double b, double q, double d) => 0.5 * (2 * b + (q - a) * t + (2 * a - 5 * b + 4 * q - d) * t * t + (3 * b - a - 3 * q + d) * t * t * t);
                points.Add(new Point(At(p0.X, p1.X, p2.X, p3.X), At(p0.Z, p1.Z, p2.Z, p3.Z)));
            }
        }
        points.Add(new Point(c[^1].X, c[^1].Z));
        return points;
    }

    /// <summary>The same line some way to one side, wandering as a driver does.</summary>
    private static List<Point> Beside(IReadOnlyList<Point> line, double off, double wander = 0, double seed = 0)
    {
        var made = new List<Point>();
        double run = 0;
        for (var i = 0; i < line.Count; i++)
        {
            Point a = line[Math.Max(i - 1, 0)], b = line[Math.Min(i + 1, line.Count - 1)];
            double dx = b.X - a.X, dz = b.Z - a.Z, l = Math.Sqrt(dx * dx + dz * dz) + 1e-9;
            if (i > 0) run += line[i].DistanceTo(line[i - 1]);
            var o = off + wander * A.Sample(run / 9 + seed, seed * 1.7);
            made.Add(new Point(line[i].X - dz / l * o, line[i].Z + dx / l * o));
        }
        return made;
    }

    // What has happened here -------------------------------------------------------------------------------------------------------------

    /// <summary>Everywhere anything has been driven, and how often.</summary>
    private static readonly ((double X, double Z)[] Way, int Times)[] Drives =
    {
        (new[] { (5.0, 34.0), (5.2, 27), (4.6, 22), (7.6, 15.4), (12, 14.6), (15.6, 16.6), (18.4, 13.4) }, 5),
        (new[] { (18.4, 13.4), (19.6, 18.0), (16.5, 21.5), (10.5, 21.0), (6.4, 23.6), (5.2, 28) }, 3),
        (new[] { (5.0, 32.0), (4.4, 22), (1, 17.4), (-4.5, 16.8), (-6.9, 21.3) }, 5),
        (new[] { (-6.9, 21.3), (-7.6, 15.5), (-3.5, 11.4), (1.2, 16.6), (4.6, 22) }, 3),
        (new[] { (4.8, 26.0), (5.4, 17), (9, 9.8), (14.5, 3.0), (20.4, 1.8), (26, -1), (31, -3) }, 9),
        (new[] { (4.4, 20.0), (-1.4, 10.4), (-8, 8.6), (-12.4, 3.6), (-15.4, -6), (-15.4, -11.8) }, 6),
        (new[] { (20.0, 1.6), (24.6, -4), (25.4, -11.4), (24.4, -17), (21, -20), (14, -23.6), (2, -28.4), (-9, -27.6), (-17, -23.8) }, 5),
        (new[] { (-15.4, -11.8), (-13.6, -15), (-14.6, -20), (-19, -24.4), (-25.5, -22.0), (-28.6, -14), (-27.4, -4), (-22.4, 8.4), (-15.4, 16.6), (-6, 18), (2.6, 19.4) }, 4),
        (new[] { (14.5, 3.0), (15.6, 9.6), (13.2, 17.4), (7.4, 21) }, 4),
        (new[] { (24.6, 17.8), (24.0, 9), (24.4, 1.6), (27.6, -3.6) }, 3),
        (new[] { (9.0, 11.0), (4.0, 10.6), (-1.5, 13.0), (0.6, 18), (4.6, 21) }, 3),
        // Outside: a track worn round the wire, and somebody who missed the bend.
        (new[] { (9.6, 33.6), (24, 31.4), (36.4, 25.6), (52.4, 13), (58, -4), (52, -21) }, 3),
        (new[] { (0.6, 33.8), (-10, 33.6), (-24, 28.6), (-37.4, 22) }, 2),
        (new[] { (40.0, 41.0), (30, 45.6), (17, 46.5), (4, 41), (3.4, 34) }, 2),
    };

    private static readonly (double X, double Z)[][] Walks =
    {
        new[] { (-13.0, 1.4), (-9, 1.9), (-4, 5.0), (0.2, 4.6) }, new[] { (4.9, 27.0), (3.4, 15), (1.4, 9.4), (1.2, 5.0) }, new[] { (-9.8, -9.0), (-13, -10.0), (-15.6, -11.2) },
        new[] { (7.6, 2.0), (12, 2.4), (18.4, -1.8), (26.4, -5.0) }, new[] { (-0.8, 21.6), (-3.0, 15), (-9, 7), (-13.2, 3.0) }, new[] { (-1.0, 21.4), (3.0, 22.6) }, new[] { (20.8, 13.6), (24.8, 14.6), (26.2, 16.6) },
        new[] { (-19.0, -2.6), (-19.4, -8.6), (-17.0, -11) }, new[] { (6.0, 8.0), (9.8, 9.6), (15.6, 12.4) }, new[] { (-9.6, -20), (-3.8, -24.8), (3.0, -27.2) }, new[] { (26.6, 16.4), (28.4, 8.6), (29.8, 2.4) },
    };

    /// <summary>The slabs' joints: where a grid of them starts, how it is turned, how large its bays are and which ground is laid in it.</summary>
    internal sealed record Grid(Point Corner, double Turn, double Bay, Func<Point, bool> Has)
    {
        public Point At(double along, double across) => Plan.ToWorld(Corner, Turn, along, across);
    }

    private static bool OnPad(Point p) => p.DistanceTo(OutpostGround.Pad) < 13;
    private static bool Tarred(double x, double z) => z > 15 || x < -7.2 && z > -7 && x > -16;
    private static bool OfShed(double x, double z) => x < -9.4 && z < -10.4;

    /// <summary>Cast in bays from the wall of the building outwards, so that the joints run with it: the command block's, the shed's, the pad's.</summary>
    internal static readonly Grid[] Grids =
    {
        new(Plan.ToWorld(new Point(4, -14), -11, -11, 6), -11, 4.0, p => OutpostGround.PavedDistance(p) < 0 && !OnPad(p) && !Tarred(p.X, p.Z) && !OfShed(p.X, p.Z)),
        new(Plan.ToWorld(new Point(-19, -17), -24, -3.3, 2.3), -24, 4.0, p => OutpostGround.PavedDistance(p) < 0 && !OnPad(p) && OfShed(p.X, p.Z)),
        new(Plan.ToWorld(OutpostGround.Pad, OutpostGround.PadTurn, -10.5, -10.5), OutpostGround.PadTurn, 4.2, p => OutpostGround.PavedDistance(p) < 0 && OnPad(p)),
    };

    /// <summary>How much of a way a spot is, nought to about one, by the same lines as the picture: what is strewn has to keep out of the same wheels.</summary>
    internal static Func<Point, double> Lanes()
    {
        var ways = Drives.Select(d => (Path: Smooth(d.Way), Half: 1.5 + 0.17 * d.Times, Much: 0.62 + 0.05 * d.Times)).Concat(Walks.Select(w => (Path: Smooth(w), Half: 1.0, Much: 0.75))).ToArray();
        var steps = new Nearby<(Point From, Point To, double Half, double Much)>(ways.SelectMany(w => Enumerable.Range(0, Math.Max(0, w.Path.Count - 1)).Select(i => (w.Path[i], w.Path[i + 1], w.Half, w.Much))),
            s => (s.From, s.Half + 1.5, s.Half + 1.5), 0.01);
        return [MethodImpl(MethodImplOptions.AggressiveOptimization)] (p) =>
        {
            var best = OutpostGround.RoadDistance(p) < 0 ? 0.9 : 0;
            foreach (var (from, to, half, much) in steps.At(p))
            {
                if (Math.Abs(from.X - p.X) > half + 1.5 || Math.Abs(from.Z - p.Z) > half + 1.5) continue;
                best = Math.Max(best, much * S(1, 0.35, Plan.DistanceTo(from, to, p) / half));
            }
            return best;
        };
    }

    private void Marks()
    {
        foreach (var (way, times) in Drives)
        {
            var path = Smooth(way);
            // Where so much has gone the same way the stones are pressed under and what is left on top is flour.
            Stroke(_lane, path, 1.5 + 0.17 * times, (u, _) => (0.62 + 0.05 * times) * S(1, 0.35, Math.Abs(u)));
            for (var t = 0; t < (times + 2) / 3; t++)
            {
                double off = t == 0 ? 0 : (_rng.NextDouble() - 0.5) * 2.6, seed = _rng.NextDouble() * 60, strength = 0.35 + 0.65 * Math.Pow(_rng.NextDouble(), 1.3), gauge = _rng.NextDouble() < 0.4 ? 1.02 : 0.80, wide = gauge > 1 ? 0.21 : 0.14;
                foreach (var side in new[] { -gauge, gauge })
                {
                    var rut = Beside(path, off + side, 1.1, seed);
                    // A slack in the line where the wheel was off the ground, or the ground was hard. The lugs are finer than a point of this picture, and would come out as beads.
                    Stroke(_press, rut, wide, (u, m) => strength * S(1, 0.72, Math.Abs(u)) * S(-0.34, 0.30, A.Fbm(m / 5.5 + seed, side, 2)));
                    Stroke(_lip, rut, wide * 2.1, (u, m) => strength * S(0.42, 0.56, Math.Abs(u)) * S(1, 0.62, Math.Abs(u)) * (0.5 + 0.5 * A.Sample(m / 1.4 + seed, side)));
                }
            }
        }
        // The road: a hundred lorries, all in the same two ruts.
        for (var t = 0; t < 12; t++)
        {
            double off = (_rng.NextDouble() - 0.5) * 0.9, seed = _rng.NextDouble() * 60;
            foreach (var side in new[] { -0.98, 0.98 }) Stroke(_press, Beside(OutpostGround.RoadLine, off + side, 0.4, seed), 0.20, (u, m) => 0.75 * S(1, 0.5, Math.Abs(u)) * (0.6 + 0.4 * A.Sample(m / 4 + seed, t)));
        }

        foreach (var walk in Walks)
        {
            var path = Smooth(walk);
            Stroke(_lane, path, 1.0, (u, _) => 0.75 * S(1, 0.2, Math.Abs(u)));
            for (var t = 0; t < 5; t++) Stroke(_foot, Beside(path, (_rng.NextDouble() - 0.5) * 0.7, 0.6, t * 7.3), 0.42, (u, m) => 0.8 * S(1, 0, Math.Abs(u)) * (0.65 + 0.5 * A.Fbm(m / 1.2 + t * 9, u, 2)));
        }
        foreach (var round in _site.Places.Where(p => p.Kind == PlaceKind.Patrol).GroupBy(p => p.Group))
        {
            var stops = round.Select(p => (p.At.X, p.At.Z)).ToList();
            stops.Add(stops[0]);
            for (var t = 0; t < 4; t++) Stroke(_foot, Beside(Smooth(stops.ToArray()), (_rng.NextDouble() - 0.5) * 0.4, 0.45, t * 3.1), 0.30, (u, m) => 0.65 * S(1, 0, Math.Abs(u)) * (0.6 + 0.5 * A.Fbm(m / 1.5 + t * 5, u, 2)));
        }
        foreach (var door in _site.Doors)
        {
            var c = new Point((door.A.X + door.B.X) / 2, (door.A.Z + door.B.Z) / 2);
            var big = door.Building is null;
            Blot(_mud, c.X, c.Z, big ? 4.6 : 2.1, big ? 4.2 : 2.1, 0.75);
            if (!big) Blot(_foot, c.X, c.Z, 1.7, 1.7, 0.7);
        }

        // Under and round whatever leaks or is lifted.
        foreach (var prop in _site.Props)
        {
            double x = prop.Centre.X, z = prop.Centre.Z, turn = prop.TurnDegrees * Math.PI / 180;
            (double X, double Z) On(double u, double v) { var p = Plan.ToWorld(prop.Centre, prop.TurnDegrees, u, v); return (p.X, p.Z); }
            switch (prop.Look)
            {
                case "carrier" or "rover" or "loader" or "generator":
                    for (var i = 0; i < 7; i++) { var (a, b) = On((_rng.NextDouble() - 0.5) * prop.Width * 1.25, (_rng.NextDouble() - 0.5) * prop.Depth * 1.5); var r = 0.12 + 0.6 * Math.Pow(_rng.NextDouble(), 2.2); Blot(_oil, a, b, r, r * 0.8, 0.45 + 0.4 * _rng.NextDouble(), 0.8); }
                    Blot(_oil, x, z, prop.Width * 0.52, prop.Depth * 0.6, 0.35, 0.7, turn);
                    break;
                case "tank-round" or "tank-long" or "drums":
                    Blot(_oil, x, z, prop.Width * 0.62, prop.Depth * 0.74, 0.5, 0.5, turn);
                    var (e, f) = On(-prop.Width * 0.7, 0.3);
                    Blot(_oil, e, f, 0.8, 0.5, 0.7, 0.9);
                    break;
                case "wreck":
                    Blot(_oil, x, z, prop.Width * 0.62, prop.Depth * 0.95, 0.92, 0.75, turn);
                    for (var i = 0; i < 9; i++) { var (a, b) = On((_rng.NextDouble() - 0.5) * 8, (_rng.NextDouble() - 0.5) * 5.4); Blot(_oil, a, b, 0.3 + _rng.NextDouble() * 0.5, 0.3, 0.5, 1); }
                    break;
                case "shuttle":
                    // Burnt by its own engines, darkest under the tail and drawn out behind it.
                    foreach (var s in new[] { -1.2, 1.2 }) { var (a, b) = On(-6.4, s); Blot(_oil, a, b, 3.4, 1.2, 0.72, 0.5, turn); }
                    var (g, h) = On(-0.5, 0);
                    Blot(_oil, g, h, 5.4, 3.6, 0.35, 0.6, turn);
                    break;
                case "container" or "container-stack":
                    foreach (var s in new[] { -1, 1 }) { var (a, b) = On(s * prop.Width * 0.62, 0); Blot(_mud, a, b, 1.3, 1.6, 0.6, 0.5, turn); }
                    break;
            }
        }
        foreach (var (x, z, r) in new[] { (13.0, 9.6, 1.1), (-7.0, 11.0, 0.8), (6.0, 15.0, 0.9), (27.0, -10.5, 1.0), (11.4, 11.6, 0.6), (-11.6, 14.6, 0.6), (-22.6, -11.8, 0.8), (19.0, -22.0, 0.7), (40.6, -9.0, 1.3), (33.0, 1.4, 1.0), (1.8, 9.2, 0.5), (9.4, 5.6, 0.6), (-2.4, 9.4, 0.7), (4.6, 22.5, 0.9), (3.8, 25.2, 0.6), (-14.2, 5.8, 0.7), (22.4, 1.2, 0.8) })
        {
            Blot(_oil, x, z, r, r * 0.75, 0.62, 0.8, x);
            for (var i = 0; i < 6; i++) Blot(_oil, x + (_rng.NextDouble() - 0.5) * 3.4 * r, z + (_rng.NextDouble() - 0.5) * 3.4 * r, 0.05 + 0.13 * _rng.NextDouble(), 0.07, 0.6, 0.3);
        }

        // Cracks: each wanders off from a joint or a corner, and forks.
        for (var i = 0; i < 46; i++)
        {
            double x = _rng.NextDouble() * 68 - 24, z = _rng.NextDouble() * 60 - 28;
            if (OutpostGround.PavedDistance(new Point(x, z)) > 0) continue;
            Split(x, z, _rng.NextDouble() * Math.Tau, 0.8 + 2.2 * _rng.NextDouble(), 0.030, 1);
        }

        // How close to a wall: what drips off the eaves and what is splashed back up, and where nobody treads.
        foreach (var building in _site.Buildings)
        {
            var o = building.Outline.ToList();
            o.Add(o[0]);
            Stroke(_wall, o, 1.6, (u, _) => 1 - Math.Abs(u));
        }
        // The wind is from the west: flour lies in the angle of whatever stands in it, deepest on the far side.
        void Lee(IReadOnlyList<Point> o, double wide, double much) => Stroke(_drift, o.Select(p => new Point(p.X + wide * 0.25, p.Z - wide * 0.12)).ToList(), wide, (u, _) => much * S(1, 0.15, Math.Abs(u)));
        foreach (var building in _site.Buildings) Lee(building.Outline.Append(building.Outline[0]).ToList(), 2.1, 1);
        foreach (var wall in _site.Walls.Where(w => w.Building is null && w.Foot == 0)) Lee(new[] { wall.A, wall.B }, wall.Matter == Matter.Solid ? 1.7 : 0.8, wall.Matter == Matter.Solid ? 1 : 0.55);
        foreach (var prop in _site.Props.Where(p => p.Look is not ("shuttle" or "loader"))) { var o = Plan.Corners(prop.Centre, prop.Width * 0.8, prop.Depth * 0.8, prop.TurnDegrees).Select(q => new Point(q.X + 0.32 * prop.Height, q.Z - 0.18 * prop.Height)).ToList(); o.Add(o[0]); Lee(o, 0.5 + 0.35 * prop.Height, 0.78); }
        foreach (var wall in _site.Walls.Where(w => w.Building is null && w.Foot == 0)) Stroke(_wall, new[] { wall.A, wall.B }, 0.9, (u, _) => 0.85 * (1 - Math.Abs(u)));
        foreach (var prop in _site.Props.Where(p => p.Look is not ("carrier" or "rover" or "loader" or "shuttle")))
        {
            var o = Plan.Corners(prop.Centre, prop.Width, prop.Depth, prop.TurnDegrees).ToList();
            o.Add(o[0]);
            Stroke(_wall, o, 0.55, (u, m) => 0.8 * (1 - Math.Abs(u)) * S(-0.35, 0.25, A.Fbm(m / 1.4 + prop.Centre.X, prop.Centre.Z, 2)));
        }
    }

    private void Split(double x, double z, double way, double length, double half, int depth)
    {
        var line = new List<Point> { new(x, z) };
        for (double m = 0; m < length; m += 0.14)
        {
            way += (_rng.NextDouble() - 0.5) * 0.62;
            x += Math.Cos(way) * 0.14;
            z += Math.Sin(way) * 0.14;
            line.Add(new Point(x, z));
            if (depth < 2 && _rng.NextDouble() < 0.06) Split(x, z, way + (_rng.NextDouble() < 0.5 ? -1 : 1) * (0.5 + 0.7 * _rng.NextDouble()), (length - m) * 0.7, half * 0.85, depth + 1);
        }
        Stroke(_crack, line, half, (u, m) => (1 - Math.Abs(u) * 0.6) * S(length, length * 0.6, m));
    }

    // How much sky ------------------------------------------------------------------------------------------------------------------------

    private static int Coarse => N / 2;

    /// <summary>
    /// The share of an overcast sky each spot of ground sees past everything standing round it. Under a sky like this one that is most of what
    /// there is to see of a thing's weight: the dark a wall stands in, and how it lets go of it a couple of metres out.
    /// </summary>
    private static float[] Skylight(Site site)
    {
        double step = 2 * Reach / Coarse;
        var h = new float[Coarse * Coarse];
        var stands = new float[Coarse * Coarse];
        Parallel.For(0, Coarse, j => { for (var i = 0; i < Coarse; i++) h[j * Coarse + i] = (float)site.Ground.Height(-Reach + (i + 0.5) * step, -Reach + (j + 0.5) * step); });
        void Raise(IReadOnlyList<Point> outline, Func<Point, double> height)
        {
            int I(double v) => Math.Clamp((int)((v + Reach) / step), 0, Coarse - 1);
            for (var j = I(outline.Min(p => p.Z)); j <= I(outline.Max(p => p.Z)); j++)
            for (var i = I(outline.Min(p => p.X)); i <= I(outline.Max(p => p.X)); i++)
            {
                var p = new Point(-Reach + (i + 0.5) * step, -Reach + (j + 0.5) * step);
                if (Plan.Inside(outline, p)) stands[j * Coarse + i] = Math.Max(stands[j * Coarse + i], (float)height(p));
            }
        }
        foreach (var b in site.Buildings) Raise(b.Outline, _ => b.RoofHeight);
        foreach (var w in site.Walls.Where(w => w.Building is null && w.Foot == 0 && w.Matter == Matter.Solid))
        {
            double dx = w.B.X - w.A.X, dz = w.B.Z - w.A.Z;
            Raise(Plan.Corners(new Point((w.A.X + w.B.X) / 2, (w.A.Z + w.B.Z) / 2), Math.Sqrt(dx * dx + dz * dz), Math.Max(0.2, w.Thickness), Math.Atan2(dz, dx) * 180 / Math.PI), _ => w.Height);
        }
        foreach (var p in site.Props)
        {
            var round = p.Look is "rock" or "tank-round" or "dish" or "drum";
            // A vehicle is open underneath; what counts is the shade it stands in, and that is made by the hull all the same.
            Raise(Plan.Corners(p.Centre, p.Width, p.Depth, p.TurnDegrees), q =>
            {
                if (!round) return p.Look == "shuttle" ? p.Height * 0.7 : p.Height;
                var (u, v) = Plan.ToLocal(p.Centre, p.TurnDegrees, q);
                var d = 4 * (u * u / (p.Width * p.Width) + v * v / (p.Depth * p.Depth));
                return d > 1 ? 0 : p.Look == "rock" ? p.Height * Math.Sqrt(1 - d * d) : p.Height;
            });
        }
        for (var i = 0; i < h.Length; i++) stands[i] += h[i];

        const int ways = 28;
        var steps = new List<double>();
        for (var d = step; d < 16; d = d * 1.24 + step * 0.35) steps.Add(d);
        var sky = new float[Coarse * Coarse];
        Parallel.For(0, Coarse, j =>
        {
            for (var i = 0; i < Coarse; i++)
            {
                double sum = 0, from = h[j * Coarse + i] + 0.02, turn = Hash(i, j) * Math.Tau / ways;
                for (var w = 0; w < ways; w++)
                {
                    double a = turn + Math.Tau * w / ways, c = Math.Cos(a) / step, s = Math.Sin(a) / step, best = 0;
                    foreach (var d in steps)
                    {
                        int x = (int)(i + 0.5 + c * d), z = (int)(j + 0.5 + s * d);
                        if (x < 0 || z < 0 || x >= Coarse || z >= Coarse) break;
                        var t = (stands[z * Coarse + x] - from) / d;
                        if (t > best) best = t;
                    }
                    sum += 1 / (1 + best * best);
                }
                sky[j * Coarse + i] = (float)(sum / ways);
            }
        });
        // The ways are turned from texel to texel, so that sixteen of them together look every way there is; now they are put together.
        var soft = new float[sky.Length];
        Parallel.For(0, Coarse, j =>
        {
            for (var i = 0; i < Coarse; i++)
            {
                float sum = 0, all = 0;
                for (var b = Math.Max(0, j - 1); b <= Math.Min(Coarse - 1, j + 1); b++)
                for (var a = Math.Max(0, i - 1); a <= Math.Min(Coarse - 1, i + 1); a++)
                    if (stands[b * Coarse + a] - h[b * Coarse + a] < 0.1f || stands[j * Coarse + i] - h[j * Coarse + i] > 0.1f) (sum, all) = (sum + sky[b * Coarse + a], all + 1);
                soft[j * Coarse + i] = all > 0 ? sum / all : sky[j * Coarse + i];
            }
        });
        return soft;
    }

    // What it is made of ------------------------------------------------------------------------------------------------------------------

    /// <summary>How thick the dry grass stands, nought to one. The tufts are set out by the same figure as the paint under them.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static double Grass(Point p, double wall = 0, double worn = 0)
    {
        double shelf = OutpostGround.ShelfDistance(p), road = OutpostGround.RoadDistance(p), wash = OutpostGround.WashDistance(p);
        if (OutpostGround.PavedDistance(p) < 0.15) return 0;
        double broad = B.Fbm(p.X / 19, p.Z / 19, 3), mid = A.Fbm(p.X / 4.6, p.Z / 4.6, 3);
        // Outside it is left alone; inside it lives where neither wheel nor boot comes: along the wire, behind things, at the foot of walls.
        var open = S(-3.0, 7.5, shelf + 2.0 + 3.4 * mid + 2.0 * broad) * S(0.2, 2.6, road + 1.0 * mid);
        var grown = open * Math.Clamp(0.66 + 1.05 * broad + 1.3 * C.Fbm(p.X / 47 + 3, p.Z / 47, 2) + 0.35 * mid, 0, 1) * S(0.9, 2.4, wash + 1.4 * mid);
        grown = Math.Max(grown, S(-4.5, 0, shelf) * S(-0.15, 0.5, mid + broad * 0.5) * 0.7 * S(0, 1.5, road));
        grown = Math.Max(grown, wall * S(-0.1, 0.45, mid + 0.4 * broad) * 0.8);
        return grown * (1 - S(0.15, 0.7, worn));
    }

    /// <summary>
    /// Low places that hold water after rain, no two at the same stage: how full it still is (well below nought it has dried to a crust), how far the ground round
    /// it has been churned to mud, and how thick the water is with silt.
    /// </summary>
    private static readonly (double X, double Z, double R, double Long, double Turn, double Full, double Churned, double Thick)[] Puddles =
    {
        (3.5, 22.2, 0.9, 1.9, 1.5, 0.05, 0.2, 0.2), (6.1, 19.6, 0.55, 1.6, 1.9, -0.05, 0.3, 0.1), (6.0, 32.4, 0.8, 2.2, 1.1, 0.0, 1.0, 0.8), (10.4, 34.6, 0.6, 2.6, 0.6, -0.55, 0.9, 1), (21.6, 38.2, 0.7, 2.4, 0.15, 0.10, 0.5, 0.5),
        (-12.8, 6.2, 0.9, 1.5, 0.7, 0.0, 0.45, 0.1), (-15.8, -7.6, 0.6, 1.9, 1.5, -0.12, 0.8, 0.9), (25.4, -9.0, 0.7, 2.2, 1.5, 0.05, 1.0, 1.0), (13.6, 5.4, 0.6, 1.5, 2.4, -0.60, 0.7, 1), (-1.0, 10.6, 0.5, 1.2, 0.4, -0.10, 0.15, 0.3),
        (17.2, -24.4, 0.8, 1.5, 0.3, -0.05, 0.4, 0.6), (-26.8, -9.8, 0.6, 1.8, 1.5, -0.5, 0.35, 1), (23.6, 12.8, 0.7, 1.3, 1.4, 0.0, 0.1, 0.0), (-19.4, 16.0, 1.0, 2.0, 0.4, 0.08, 0.7, 0.5), (31.0, 41.2, 0.7, 2.2, 0.0, -0.1, 0.6, 0.8),
    };

    /// <summary>One in the middle of such a place, about three tenths at the water's edge, below nought where it is dry.</summary>
    private static double Water(double x, double z, out double full, out double churned, out double thick)
    {
        double best = -1;
        (full, churned, thick) = (0, 0, 0);
        foreach (var q in Puddles)
        {
            double dx = x - q.X, dz = z - q.Z;
            if (dx * dx + dz * dz > 64) continue;
            double c = Math.Cos(q.Turn), s = Math.Sin(q.Turn), u = (dx * c + dz * s) / q.Long, v = (dz * c - dx * s) / q.R;
            var here = 1 - Math.Sqrt(u * u + v * v) * 0.62 + 0.5 * C.Fbm(x / 1.1, z / 1.1, 3) + 0.25 * A.Fbm(x / 2.7 + q.X, z / 2.7, 2);
            if (here > best) (best, full, churned, thick) = (here, q.Full, q.Churned, q.Thick);
        }
        return best;
    }

    /// <summary>Loose stones of about a size: whether there is one here, and how it is lit.</summary>
    private static double Stones(double x, double z, double size, double chance, int seed, out double lit)
    {
        lit = 1;
        int ci = (int)Math.Floor(x / size), cj = (int)Math.Floor(z / size);
        double on = 0;
        for (var j = cj - 1; j <= cj + 1; j++)
        for (var i = ci - 1; i <= ci + 1; i++)
        {
            if (Hash(i, j, seed) > chance) continue;
            double r = size * (0.16 + 0.30 * Math.Pow(Hash(i, j, seed + 1), 1.6)), sx = (i + 0.2 + 0.6 * Hash(i, j, seed + 2)) * size, sz = (j + 0.2 + 0.6 * Hash(i, j, seed + 3)) * size, a = Hash(i, j, seed + 4) * Math.PI;
            double dx = x - sx, dz = z - sz, c = Math.Cos(a), s = Math.Sin(a), u = (dx * c + dz * s) / r, v = (dz * c - dx * s) / (r * (0.6 + 0.3 * Hash(i, j, seed + 5)));
            var d = Math.Sqrt(u * u + v * v) + 0.18 * Math.Sin(3 * Math.Atan2(v, u) + i * 7 + j * 3);
            if (d < 1)
            {
                on = 1;
                // Bright where it leans west, dark where it leans away.
                lit = (0.84 + 0.34 * Hash(i, j, seed + 6)) * (1 - 0.34 * (dx * 0.9 - dz * 0.4) / r);
                return on;
            }
            double qx = dx - r * 0.75, qz = dz + r * 0.32, e = Math.Sqrt(qx * qx + qz * qz) / r;
            if (e < 1.05) lit = Math.Min(lit, 0.66 + 0.34 * S(0.6, 1.05, e));
        }
        return on;
    }

    private readonly struct Rgb
    {
        public readonly double R, G, B;
        public Rgb(double r, double g, double b) => (R, G, B) = (r, g, b);
        /// <summary>As it varies in a photograph, so much of it.</summary>
        /// <summary>Nearer to its own grey: mud that dried under a blue sky came out blue.</summary>
        public Rgb Grey(double much) { var g = (R + G + B) / 3; return new(R + (g - R) * much, G + (g - G) * much, B + (g - B) * much); }
        public Rgb By(Rgb p, double much) => new(R * (1 + (p.R - 1) * much), G * (1 + (p.G - 1) * much), B * (1 + (p.B - 1) * much));
        public static Rgb operator *(Rgb a, double k) => new(a.R * k, a.G * k, a.B * k);
        public Rgb To(Rgb b, double t) => new(R + (b.R - R) * t, G + (b.G - G) * t, B + (b.B - B) * t);
    }

    private static readonly Rgb Soil = new(0.495, 0.445, 0.378), DarkSoil = new(0.392, 0.344, 0.284), Silt = new(0.600, 0.555, 0.480), Mud = new(0.345, 0.306, 0.256), Dust = new(0.520, 0.480, 0.418);
    private static readonly Rgb Straw = new(0.555, 0.505, 0.400), OldStraw = new(0.440, 0.397, 0.312), Dead = new(0.335, 0.288, 0.232), Green = new(0.345, 0.348, 0.268);
    private static readonly Rgb Chippings = new(0.500, 0.490, 0.470), Fines = new(0.520, 0.490, 0.440), Pebble = new(0.475, 0.450, 0.412);
    private static readonly Rgb Cast = new(0.600, 0.588, 0.558), OldCast = new(0.500, 0.488, 0.462), Tar = new(0.352, 0.350, 0.348), NewTar = new(0.268, 0.268, 0.272);

    private void Colour(float[] sky, string folder)
    {
        var rgb = new byte[N * N * 3];
        int M = N / 2;
        var stone = new float[N * N];
        var hard = new float[N * N];
        var wet = new float[N * N];
        double cp = Math.Cos(OutpostGround.PadTurn * Math.PI / 180), sp = Math.Sin(OutpostGround.PadTurn * Math.PI / 180);

        Parallel.For(0, N, j =>
        {
            for (var i = 0; i < N; i++)
            {
                var o = j * N + i;
                double x = -Reach + (i + 0.5) * Step, z = -Reach + (j + 0.5) * Step;
                var p = new Point(x, z);
                double paved = OutpostGround.PavedDistance(p), road = OutpostGround.RoadDistance(p), shelf = OutpostGround.ShelfDistance(p), wash = OutpostGround.WashDistance(p);
                double broad = B.Fbm(x / 21, z / 21, 3), mid = A.Fbm(x / 4.6, z / 4.6, 3), small = C.Fbm(x / 1.05, z / 1.05, 3), grit = D.Fbm(x / 0.21, z / 0.21, 2), grain = Hash(i, j) - 0.5;
                double press = _press[o], lip = _lip[o], foot = _foot[o], oil = _oil[o], mud = _mud[o], wall = _wall[o];

                // Soil, with whatever the slope has done to it.
                double here = _site.Ground.Height(x, z), lean = (_site.Ground.Height(x + 0.6, z - 0.3) - _site.Ground.Height(x - 0.6, z + 0.3)) / 1.34;
                double hollow = (_site.Ground.Height(x + 1.6, z) + _site.Ground.Height(x - 1.6, z) + _site.Ground.Height(x, z + 1.6) + _site.Ground.Height(x, z - 1.6)) / 4 - here;
                var c = Soil.To(DarkSoil, S(-0.35, 0.55, broad * 0.6 + mid * 0.55 + hollow * 1.1 + 0.25 * small));
                c = c.By(_soil.At(x, z), 0.9) * (1 + 0.11 * small + 0.05 * grit + 0.05 * grain);
                double stony = 0.18 + 0.25 * S(0.0, 0.5, small + mid * 0.5);

                // The yard and the road are four things, not one: chippings where nobody goes, flour over a hard bed where everybody does, a ridge of thrown
                // stones between, and mire where water stands. Each lies on the other stone by stone, so an edge is as ragged as the stones are large.
                double bx = x + 0.75 * C.Fbm(x / 2.1 + 11, z / 2.1, 3) + 0.20 * D.Fbm(x / 0.5, z / 0.5 + 5, 2), bz = z + 0.75 * C.Fbm(x / 2.1, z / 2.1 + 23, 3) + 0.20 * D.Fbm(x / 0.5 + 9, z / 0.5, 2);
                var chips = _gravel.At(x, z).Grey(0.8);
                var stand = Math.Clamp((chips.R + chips.G + chips.B) / 3 - 1, -0.6, 0.6);
                float There(float[] map) => map[Math.Clamp((int)((bz + Reach) / Step), 0, N - 1) * N + Math.Clamp((int)((bx + Reach) / Step), 0, N - 1)];
                double Over(double by, double soft = 0.05) => S(-soft, soft, by);
                double water = Water(x, z, out var full, out var churned, out var thick), mire = 0;
                var reach = Math.Max(-shelf - 0.3 + 1.5 * A.Fbm(bx / 4.6, bz / 4.6, 4), 0.5 - road + 1.0 * A.Fbm(bx / 3.1 + 7, bz / 3.1, 4));
                // Beyond where it was tipped the load thins out to single stones.
                var spread = Math.Max(Over(reach + 0.8 * stand, 0.18), 0.55 * Over(reach + 1.3 + 2.2 * stand, 0.3));
                if (spread > 0)
                {
                    double sweep = B.Fbm(bx / 9 + 40, bz / 9, 3), load = B.Fbm(bx / 13 + 80, bz / 13, 2);
                    var way = Math.Max(There(_lane), 0.9 * S(0.4, -0.4, road + (bx - x))) + 0.55 * sweep + 0.40 * A.Fbm(bx / 2.6 + 31, bz / 2.6, 3) + 0.15 * press;
                    var hardpan = Over(way - 0.42 - 0.34 * stand, 0.07);
                    var ridge = S(0.10, 0.30, way) * (1 - hardpan);
                    // Loose: grey stone with its own shade between; two loads of it, one finer and browner than the other.
                    var loose = new Rgb(0.492, 0.476, 0.446).By(chips, 1.15) * (0.94 + 0.05 * grain + 0.10 * ridge);
                    loose = loose.To(new Rgb(0.450, 0.420, 0.375).By(chips, 0.7) * (1 + 0.05 * grain), Over(load - 0.05 - 0.25 * stand, 0.05));
                    // Hard: nearly nothing to see but the way it was last wetted and dried, and a stone here and there that would not go down.
                    var flour = new Rgb(0.505, 0.468, 0.408).By(_packed.At(x, z), 1.5) * (1 + 0.10 * sweep + 0.07 * A.Fbm(bx / 3.4 + 50, bz / 3.4, 2) + 0.02 * grain);
                    flour = flour.To(Chippings.By(chips, 0.9), 0.75 * Over(stand - Math.Min(0.42, 0.02 + 0.62 * (way - 0.34)), 0.06));
                    var g = loose.To(flour, hardpan);
                    c = c.To(g, spread);
                    stony += ((1 - hardpan) * (0.80 + 0.2 * ridge) + 0.03 * hardpan - stony) * spread;
                    // Mire: round the water, and where a door, a gate or a shaded wall keeps it wet.
                    mire = Over(S(-0.75, 0.25, water - 0.9 * (1 - churned)) + 0.55 * mud + 0.40 * sweep + 0.15 * mid - 0.62 - 0.30 * stand, 0.08) * spread;
                    var sodden = S(0.05, 0.45, water + full + 0.2 * small);
                    c = c.To(Mud.To(Soil, 0.55 * (1 - sodden)).By(_mire.At(x, z).Grey(0.7), 1.7) * (1.12 + 0.08 * small), mire * 0.9);
                    stony *= 1 - mire;
                }
                // And dust, blown into every angle: the calmest thing of all, pale, with its edge drawn out along the wind.
                var blownIn = Over(There(_drift) + 0.95 * A.Fbm(bx / 3.6, bz / 1.9 + 70, 3) + 0.25 * small - 0.66 - 0.22 * stand, 0.14) * (1 - 0.8 * press) * (1 - mire);
                blownIn *= 0.25 + 0.75 * S(1.5, -0.5, shelf);
                c = c.To(Dust.By(_packed.At(x + 9, z), 1.0) * (1 + 0.05 * mid), blownIn * 0.88);
                stony *= 1 - 0.95 * blownIn;

                // The wash: silt in its bed, stones in drifts, the banks cut and dark.
                var bed = wash + 0.8 * mid + 0.4 * small;
                c = c.To(Silt * (1 + 0.10 * small + 0.07 * grit), S(1.7, 0.4, bed) * 0.8);
                c *= 1 - 0.13 * S(1.3, 2.3, bed) * S(4.6, 2.8, bed) * S(-0.5, 0.4, broad + small * 0.5);
                stony = Math.Max(stony, S(3.4, 0.8, bed) * S(-0.2, 0.4, mid + small * 0.4));

                // Grass: felted straw, clump by clump, a little green left low down.
                var worn2 = Math.Max(Math.Max(press * 0.9, foot * 0.75) + oil, 0.6 * blownIn);
                var grass = Grass(p, wall, worn2);
                if (grass > 0.02)
                {
                    double way = 1.2 * B.Sample(x / 6, z / 6), ca = Math.Cos(way), sa = Math.Sin(way);
                    double clump = 0.55 * E.Fbm(x / 0.41, z / 0.41, 3) + 0.65 * D.Fbm(x / 1.9 + 14, z / 1.9, 3), after = 0.55 * E.Fbm((x + 0.10) / 0.41, (z - 0.05) / 0.41, 3) + 0.65 * D.Fbm((x + 0.10) / 1.9 + 14, (z - 0.05) / 1.9, 3), blades = D.Sample((x * ca + z * sa) / 0.34, (z * ca - x * sa) / 0.075);
                    var cover = S(0.36, 0.66, grass * 0.95 + 0.34 * clump + 0.10 * blades + 0.10 * small);
                    var hay = Straw.To(OldStraw, S(-0.45, 0.45, mid * 0.6 - clump * 0.8 + broad * 0.4)).To(Green, 0.62 * S(0.0, 0.5, broad * 0.9 + hollow * 1.6 - 0.25 * clump + 0.15 * mid + 0.3 * wall));
                    hay = hay.To(Dead, 0.8 * S(0.08, 0.42, C.Fbm(x / 2.7 + 31, z / 2.7, 4) + 0.35 * broad));
                    hay *= 1 + 0.17 * blades + 0.10 * grain + 0.42 * (clump - after);
                    // Between the clumps it is dark: that is shade, and last year's litter.
                    c *= 1 - 0.20 * S(0.1, 0.5, cover) * S(0.9, 0.5, cover);
                    c = c.To(hay, cover * 0.80);
                    stony *= 1 - cover;
                }

                // Stones lying about, two sizes.
                if (paved > 0.1)
                {
                    var many = Math.Clamp((0.05 + 0.5 * S(3.6, 1.0, bed) + 0.16 * S(0.15, 0.6, broad + mid) + 0.10 * (1 - spread)) * (0.15 + 2.1 * S(-0.12, 0.42, B.Fbm(x / 8.5 + 60, z / 8.5, 3) + 0.25 * small)), 0, 0.75) * (1 - 0.7 * Math.Max(press, foot));
                    foreach (var (size, share, seed) in new[] { (0.21, 1.0, 40), (0.40, 0.35, 50) })
                    {
                        var on = Stones(x, z, size, many * share, seed, out var lit);
                        c = on > 0 ? Pebble * (lit * (1 + 0.10 * grit)) : c * (1 - (1 - lit) * 0.8);
                    }
                }

                // Wheels: pressed smooth and dark in the damp, pale with dust where it is dry, a lip thrown up beside.
                c = c.To(Mud.To(Fines, S(-0.3, 0.4, mid + 0.5 * broad)) * (1 + 0.04 * grit), press * (0.34 + 0.30 * mire + 0.2 * S(0.3, 0.7, stony)));
                c *= 1 + 0.10 * lip - 0.12 * press;
                c = c.To(Fines * (0.97 + 0.08 * small), foot * 0.42 * S(-0.4, 0.3, small + 0.3 * mid));
                c = c.To(Mud * (1 + 0.1 * small), mud * 0.35);
                // A rut has two sides and what was in it lies along it: the one towards the sun is in shade, the other lit.
                double Up(double ox, double oz) { var k = Math.Clamp((int)((z + oz + Reach) / Step), 0, N - 1) * N + Math.Clamp((int)((x + ox + Reach) / Step), 0, N - 1); return 0.8 * _lip[k] - _press[k]; }
                c *= 1 + 0.20 * Math.Clamp(Up(0.055, -0.025) - Up(-0.055, 0.025), -1, 1);
                stony = Math.Max(stony * (1 - 0.8 * Math.Max(press, foot)), 0.5 * lip * spread * (1 - mire));
                // Eaves: a line washed clean half a metre out, dirt thrown up inside it.
                if (wall > 0) c *= 1 - 0.20 * S(0.55, 0.95, wall + 0.12 * small) + 0.05 * S(0.12, 0.02, Math.Abs(wall - 0.62));

                double firm = 0, damp = 0.8 * S(-0.75 + 0.5 * (1 - churned), 0.42, water + full + 0.25 * small + 0.12 * mid), pool = S(0.30, 0.62, water + full + 0.05 * grit);
                if (paved < 1.2)
                {
                    double px = x - OutpostGround.Pad.X, pz = z - OutpostGround.Pad.Z, u = px * cp + pz * sp, v = pz * cp - px * sp, au = Math.Abs(u), av = Math.Abs(v);
                    var pad = u * u + v * v < 170;
                    if (pad) paved = Math.Max(Math.Max(au, av), (au + av) * 0.70710678) - 10.5;
                    var tar = !pad && Tarred(x, z);
                    var grid = Grids[pad ? 2 : OfShed(x, z) ? 1 : 0];
                    var (a, b) = Plan.ToLocal(grid.Corner, grid.Turn, p);
                    var side = grid.Bay;
                    int ci = (int)Math.Floor(a / side), cj = (int)Math.Floor(b / side);
                    double fa = a - (ci + 0.5) * side, fb = b - (cj + 0.5) * side, joint = side / 2 - Math.Max(Math.Abs(fa), Math.Abs(fb)) + 0.012 * grit, corner = side - Math.Abs(fa) - Math.Abs(fb), tone = Hash(ci, cj, 5);
                    var edge = paved + 0.10 * stand + (tar ? 0.30 * small + 0.22 * mid + 0.07 * grit : 0.10 * small + 0.03 * grit + 0.35 * S(0.62, 0.8, small + 0.25 * mid) * (Hash(ci, cj, 6) > 0.55 ? 1 : 0));
                    firm = S(0.02, -0.03, edge);
                    if (firm > 0)
                    {
                        Rgb s;
                        var cracked = (double)_crack[o];
                        if (tar)
                        {
                            s = Tar.By(_tar.At(x, z), 1.2) * (1 + 0.08 * grit + 0.12 * grain + 0.09 * mid + 0.05 * small);
                            // Cut out and laid again, twice.
                            foreach (var (qx, qz, w, d, t) in new[] { (3.0, 21.4, 2.2, 1.3, 0.1), (6.9, 24.6, 1.4, 2.6, -0.05), (-11.6, -2.2, 1.7, 1.2, -0.4), (5.4, 27.4, 3.0, 0.8, 0.06) })
                            {
                                double ct = Math.Cos(t), st = Math.Sin(t), m = Math.Max(Math.Abs((x - qx) * ct + (z - qz) * st) - w / 2, Math.Abs((z - qz) * ct - (x - qx) * st) - d / 2) + 0.03 * small;
                                s = s.To(NewTar * (1 + 0.12 * grit + 0.1 * grain), S(0.02, -0.02, m) * 0.85);
                                s *= 1 - 0.3 * S(0.06, 0.0, Math.Abs(m));
                            }
                            // Crazed where it has carried too much.
                            var crazed = S(0.10, 0.4, mid + 0.6 * press) * S(0.10, 0.02, Math.Abs(C.Fbm(x / 0.30, z / 0.30, 2)));
                            s *= 1 - 0.38 * Math.Max(crazed * 0.8, cracked);
                        }
                        else
                        {
                            s = Cast.To(OldCast, 0.15 + 0.55 * tone + (pad ? 0.35 : 0)).By(_floor.At(x + tone * 40, z), 0.55) * (1 + 0.05 * grit + 0.05 * grain);
                            double fate = Hash(ci, cj, 21), low = 0;
                            if (fate > 0.72 && fate < 0.90) s = s.By(_split.At(x + tone * 17, z), 0.55 + 0.4 * Hash(ci, cj, 22));
                            // Mottled as it cured, and since: blotches with an edge to them, and long pale scrapes.
                            s *= 1 + 0.085 * mid + 0.075 * small - 0.11 * S(0.10, 0.30, B.Fbm(x / 2.3 + 9, z / 2.3, 4)) - 0.09 * S(0.12, 0.34, A.Fbm(x / 6.5, z / 6.5 + 20, 4));
                            // One bay in ten has been cut out and cast again; as many have gone down at a corner, and there the rain stands and leaves its silt.
                            if (fate > 0.90) s = new Rgb(0.640, 0.632, 0.606) * (1 + 0.04 * grit + 0.04 * mid + 0.03 * grain);
                            else if (fate < 0.12)
                            {
                                double ex = (Hash(ci, cj, 23) > 0.5 ? fa : -fa) - side / 2, ez = (Hash(ci, cj, 24) > 0.5 ? fb : -fb) - side / 2;
                                low = S(3.1, 0.5, Math.Sqrt(ex * ex * (0.7 + 0.8 * Hash(ci, cj, 25)) + ez * ez) + 1.3 * mid + 0.9 * small + 0.25 * stand) * 0.9;
                                s = (s * (1 - 0.16 * low)).To(Silt * 0.78, 0.55 * S(0.30, 0.55, low) * S(0.85, 0.6, low));
                                damp = Math.Max(damp, 0.45 * S(0.35, 0.95, low));
                            }
                            // Tar run into the joint from a can: a line that swells and stops, and earth where it has gone.
                            var ci2 = Math.Abs(fa) > Math.Abs(fb) ? Hash(ci * 2 + Math.Sign(fa), cj, 31) : Hash(ci, cj * 2 + Math.Sign(fb), 32);
                            var poured = S(-0.25, 0.05, C.Fbm(x / 1.3 + 60, z / 1.3, 2) + ci2 - 0.45);
                            var seam = S(0.040 + 0.035 * poured * (1 + small), 0.0, joint);
                            s *= 1 - 0.10 * S(0.30, 0.0, joint + 0.18 * small) * (0.5 + 0.5 * mid);
                            s = s.To(new Rgb(0.20, 0.19, 0.175).To(DarkSoil, 1 - poured), seam * (0.45 + 0.25 * poured));
                            // Corners go first, and are filled with whatever blows by.
                            var broken = Over(0.42 - corner - 0.75 * small - 0.2 * mid + 0.3 * stand, 0.06) * (Hash(ci * 2 + Math.Sign(fa), cj * 2 + Math.Sign(fb), 9) > 0.90 ? 1 : 0);
                            s = s.To(Chippings.By(chips, 1.1) * 0.86, broken * 0.9);
                            s *= 1 - 0.26 * cracked;
                            // Grass in the joints, where nobody drives.
                            var weed = S(0.10, 0.03, joint) * S(0.12, 0.5, C.Fbm(x / 0.8 + 7, z / 0.8, 3) + 0.3 * broad) * S(0.5, 0.1, press + foot);
                            s = s.To(Green * (0.95 + 0.5 * grit), weed * 0.7);
                        }
                        if (pad)
                        {
                            double r = Math.Sqrt(u * u + v * v), angle = Math.Atan2(v, u);
                            // White once: a circle and a T to come down on, and a yellow line round the edge.
                            var left = S(0.10, -0.22, 0.75 * C.Fbm(x / 0.7 + 3, z / 0.7, 4) + 0.35 * mid + 0.15 * grit + 0.25 * press);
                            var ring = S(0.13, 0.09, Math.Abs(r - 6.6)) * (Math.Abs(Math.IEEERemainder(angle, Math.PI / 2)) < 0.07 ? 0 : 1);
                            var bars = Math.Max(S(0.15, 0.11, Math.Abs(u)) * (Math.Abs(v) < 2.2 ? 1 : 0), S(0.15, 0.11, Math.Abs(v + 2.05)) * (Math.Abs(u) < 1.5 ? 1 : 0));
                            s = s.To(new Rgb(0.77, 0.765, 0.735), Math.Max(ring, bars) * left * 0.80);
                            s = s.To(new Rgb(0.66, 0.545, 0.295), S(0.11, 0.07, Math.Abs(paved + 0.75)) * left * 0.75);
                            // Scorched from the middle out, in streaks.
                            var streak = 0.5 + 0.5 * A.Fbm(angle * 5 + 11, r / 9, 3);
                            s *= 1 - 0.24 * S(9.0, 1.5, r * (0.72 + 0.6 * streak) + 0.8 * small);
                        }
                        // Tyres leave grey on pale ground, mud near the gate; rubber where they turn.
                        s = s.To(Mud * 0.95, press * (tar ? 0.22 : 0.24) + 0.45 * mud * S(-0.3, 0.3, small));
                        s *= 1 - 0.06 * lip;
                        // Dust over the edges and against the walls, and never quite swept off the rest.
                        var blown = Math.Max(S(-2.4, 0.05, edge + 1.3 * mid + 0.55 * small) * 0.95, wall * S(-0.35, 0.35, small + 0.35 * mid) * 1.05);
                        blown = Math.Max(blown, 0.40 * S(0.05, 0.6, broad * 0.6 + mid * 0.7 + 0.3 * small)) * (1 - 0.5 * press);
                        s = s.To(Dust * (0.94 + 0.10 * grit + 0.10 * grain), Math.Clamp(blown, 0, 1) * 0.72);
                        c = c.To(s, firm);
                        stony *= 1 - firm;
                    }
                    else c *= 1 - 0.30 * S(0.22, 0, edge);
                }

                // Oil soaks in and goes black; water darkens what it lies on and shows its bed.
                c = c.To(new Rgb(0.165, 0.155, 0.145) * (1 + 0.2 * grit), oil * (0.62 + 0.15 * small));
                c = c.To(Mud * (1 + 0.12 * small + 0.06 * grit), damp * (firm > 0.5 ? 0.30 : 0.62));
                c *= 1 - 0.30 * damp;
                // Silt has settled in the shallows; the middle is the colour of what it lies on, only darker.
                c = c.To((Mud * (0.62 + 0.28 * mid + 0.20 * small)).To(Silt * 0.62, thick), pool * (0.45 + 0.5 * thick));
                c = c.To(Silt * 0.80, 0.55 * S(0.05, 0.28, water + full * 0.5) * S(0.52, 0.34, water + full) * S(-0.3, 0.3, mid + small));
                // Where one has dried up its silt lies as a pale crust, cracked.
                if (full < -0.3) c = c.To(Silt * (0.95 - 0.35 * S(0.09, 0.01, Math.Abs(C.Fbm(x / 0.42, z / 0.42, 2)))), 0.75 * S(0.35, 0.6, water));

                // All of it a stop short of pale: soldiers and the lines drawn for the player have to be the lightest things on it.
                c = c.Grey(0.14) * (firm > 0.5 ? 0.86 : 0.80);
                rgb[o * 3] = Byte(c.R);
                rgb[o * 3 + 1] = Byte(c.G);
                rgb[o * 3 + 2] = Byte(c.B);
                stone[o] = (float)Math.Clamp(stony * (1 - pool), 0, 1);
                hard[o] = (float)firm;
                wet[o] = (float)Math.Clamp(Math.Max(0.45 * damp, 0.30 * mire * (1 - firm)) + (0.55 - 0.16 * thick) * pool + 0.30 * oil * firm, 0, 1);
            }
        });
        static byte Byte(double v) => (byte)Math.Clamp(v * 255 + 0.5, 0, 255);

        Image.CreateFromData(N, N, false, Image.Format.Rgb8, rgb).SaveJpg(folder + "/ground_colour.jpg", 0.93f);
        // Stone, hard, sky, wet.
        var masks = new byte[M * M * 4];
        Parallel.For(0, M, j =>
        {
            for (var i = 0; i < M; i++)
            {
                double Four(float[] m) => (m[2 * j * N + 2 * i] + m[2 * j * N + 2 * i + 1] + m[(2 * j + 1) * N + 2 * i] + m[(2 * j + 1) * N + 2 * i + 1]) / 4;
                var o = (j * M + i) * 4;
                masks[o] = Byte(Four(stone));
                masks[o + 1] = Byte(Four(hard));
                masks[o + 2] = Byte(sky[j * Coarse + i]);
                masks[o + 3] = Byte(Four(wet));
            }
        });
        Image.CreateFromData(M, M, false, Image.Format.Rgba8, masks).SavePng(folder + "/ground_masks.png");
    }
}
