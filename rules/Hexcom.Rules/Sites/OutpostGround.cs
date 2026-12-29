using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace Hexcom.Rules.Sites;

/// <summary>
/// The country the outpost stands in: a shelf levelled in dry upland, a road up from the south-east, a dry wash curling round the west and
/// north that a crouching man can follow unseen, and mesas far off for the horizon.
/// </summary>
/// <remarks>
/// Heights near the outpost are worked out once, on a half-metre grid, and read back off it, so asking is cheap enough for sight lines
/// and the picture can be built on the very same grid.
/// </remarks>
public sealed class OutpostGround : IGround
{
    /// <summary>The baked square reaches this far from the origin each way, metres.</summary>
    public const double Baked = 96;

    /// <summary>Spacing of the baked heights, metres.</summary>
    public const double Cell = 0.5;

    private const int Side = (int)(2 * Baked / Cell) + 1;

    /// <summary>The landing pad stands this much proud of the yard, with a bevel that is walked up.</summary>
    private const double PadRise = 0.3;

    /// <summary>The levelled shelf: a little wider than the fence.</summary>
    private static readonly Point[] Shelf =
    {
        new(-34.5, 20), new(-14, 26.5), new(2, 29), new(10, 28.5), new(24, 26.5), new(34, 21.5), new(49, 9.5), new(53.5, -5), new(47.5, -19.5),
        new(31, -31.5), new(4, -34), new(-15, -32), new(-29.5, -27.5), new(-34, -11), new(-36, 4),
    };

    /// <summary>The dry wash, from the squad's side round behind the rear wall.</summary>
    public static readonly IReadOnlyList<Point> Wash = new Point[]
    {
        new(-58, 26), new(-50, 19), new(-43, 9), new(-42, -3), new(-44, -15), new(-41, -27), new(-32, -36.5), new(-18, -40.5), new(-3, -40), new(10, -42), new(27, -48),
    };

    /// <summary>
    /// A gully the rain has cut down to the pad from the north-east: deep enough for a crouching man to come along unseen from the pad, the tower
    /// and the fence all at once, which no arrangement of rocks can do.
    /// </summary>
    public static readonly IReadOnlyList<Point> Gully = Curve(new Point[] { new(54.5, -37.5), new(48.4, -32.6), new(44.6, -27.6), new(41.6, -22.8), new(38.8, -18.8) });

    private const double GullyDepth = 1.7;

    /// <summary>The road in, from the lowlands to the gate and on into the yard.</summary>
    public static readonly IReadOnlyList<Point> RoadLine = Curve(new Point[]
    {
        new(210, 175), new(150, 120), new(104, 80), new(72, 52), new(50, 41.5), new(30, 40), new(14, 36.5), new(6.6, 30.5), new(4.9, 25), new(4.2, 17), new(5, 8),
    });

    public const double RoadHalfWidth = 2.6;

    /// <summary>Concrete: the apron before the main building, the strip to the barracks, and the shed's slab.</summary>
    private static readonly Point[][] Aprons =
    {
        new Point[] { new(-9.2, -10.2), new(-7.6, 0.6), new(-4.4, 2.6), new(12.2, -0.6), new(17.8, -3.4), new(16.6, -21.8), new(-6.4, -25.6), new(-9.8, -22.6) },
        new Point[] { new(-14.6, -5.0), new(-15.6, -2.6), new(-7.6, 0.6), new(-9.0, -6.4) },
        new Point[] { new(-23.2, -21.8), new(-14.2, -17.4), new(-11.0, -16.4), new(-9.2, -13.6), new(-14.6, -11.4), new(-23.0, -14.2), new(-25.6, -16.4) },
        new Point[] { new(1.0, 18.8), new(8.4, 18.2), new(8.6, 28.2), new(0.8, 28.8) },
    };

    public static readonly Point Pad = new(37, -5);
    public const double PadRadius = 10.5;

    private readonly Noise _relief = new(41), _warp = new(42);
    private readonly double[] _road;
    private readonly float[] _heights = new float[Side * Side];
    private readonly Surface[] _surfaces = new Surface[Side * Side];

    public OutpostGround()
    {
        // The road takes the lie of the land, evened out over thirty metres.
        var raw = new double[RoadLine.Count];
        for (var i = 0; i < raw.Length; i++) raw[i] = Natural(RoadLine[i].X, RoadLine[i].Z) * Shelved(RoadLine[i]);
        _road = new double[raw.Length];
        for (var i = 0; i < raw.Length; i++)
        {
            double sum = 0, weight = 0;
            for (var k = Math.Max(0, i - 8); k <= Math.Min(raw.Length - 1, i + 8); k++) (sum, weight) = (sum + raw[k] * (9 - Math.Abs(k - i)), weight + 9 - Math.Abs(k - i));
            _road[i] = sum / weight;
        }

        // Nothing one spot needs is worked out at another, so the rows can go side by side.
        Parallel.For(0, Side, j =>
        {
            for (var i = 0; i < Side; i++)
            {
                double x = -Baked + i * Cell, z = -Baked + j * Cell;
                var p = new Point(x, z);
                var road = AlongRoad(p, out var along);
                var shelf = ShelfDistance(p);
                _heights[j * Side + i] = (float)Raw(p, shelf, road, along);
                _surfaces[j * Side + i] = Raw(p, shelf, road - RoadHalfWidth);
            }
        });
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public double Height(double x, double z)
    {
        double fx = (x + Baked) / Cell, fz = (z + Baked) / Cell;
        if (fx < 0 || fz < 0 || fx >= Side - 1 || fz >= Side - 1) return Raw(x, z);
        int i = (int)fx, j = (int)fz;
        fx -= i;
        fz -= j;
        // The same two triangles a cell that the picture is made of, so nothing floats or sinks.
        double a = _heights[j * Side + i], b = _heights[j * Side + i + 1], c = _heights[(j + 1) * Side + i], d = _heights[(j + 1) * Side + i + 1];
        return fx + fz <= 1 ? a + (b - a) * fx + (c - a) * fz : d + (c - d) * (1 - fx) + (b - d) * (1 - fz);
    }

    public Surface SurfaceAt(double x, double z)
    {
        int i = (int)Math.Round((x + Baked) / Cell), j = (int)Math.Round((z + Baked) / Cell);
        return i < 0 || j < 0 || i >= Side || j >= Side ? Raw(new Point(x, z)) : _surfaces[j * Side + i];
    }

    /// <summary>How far outside the nearest concrete a point is; negative on it. For the picture's edges.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static double PavedDistance(Point p)
    {
        var best = OctagonDistance(p, PadRadius);
        foreach (var apron in Aprons) best = Math.Min(best, OutlineDistance(apron, p));
        return best;
    }

    /// <summary>How far outside the road a point is; negative on it.</summary>
    public static double RoadDistance(Point p) => AlongRoad(p, out _) - RoadHalfWidth;

    /// <summary>How far outside the levelled, trodden shelf a point is; negative on it.</summary>
    public static double ShelfDistance(Point p) => OutlineDistance(Shelf, p);

    /// <summary>How far a point is from the bed of the wash, or of the gully: for the picture, which strews both with stones.</summary>
    public static double WashDistance(Point p) => Math.Min(Along(Wash, p), AlongGully(p, out _) + 0.6);

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static double Along(IReadOnlyList<Point> line, Point p)
    {
        var best = double.MaxValue;
        for (var i = 0; i + 1 < line.Count; i++) best = Math.Min(best, SquareTo(line[i], line[i + 1], p));
        return Math.Sqrt(best);
    }

    /// <summary>The distance to the bed of the gully, and how far from there it still is to the mouth.</summary>
    private static double AlongGully(Point p, out double left)
    {
        left = p.DistanceTo(Gully[^1]);
        return p.X < 30 || p.Z > -10 ? 99 : Along(Gully, p);
    }

    private static Surface Raw(Point p) => Raw(p, ShelfDistance(p), RoadDistance(p));

    /// <summary>All the concrete is on the levelled shelf or within the pad's reach of it, so nothing far out need be asked.</summary>
    private static Surface Raw(Point p, double shelf, double road)
        => shelf < 16 && PavedDistance(p) <= 0 ? Surface.Paved : road <= 0 || shelf <= -2 ? Surface.Track : Surface.Open;

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private double Raw(double x, double z)
    {
        var p = new Point(x, z);
        var road = AlongRoad(p, out var at);
        if (x * x + z * z < Touched * Touched) return Raw(p, ShelfDistance(p), road, at);
        // Out in the country there is the land and the road, and the horizon is asked for half a million times.
        var h = Natural(x, z);
        return road >= RoadHalfWidth + 6 ? h : h + (Level(at) - h) * (1 - Smooth(RoadHalfWidth, RoadHalfWidth + 6, road));
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private double Raw(Point p, double shelf, double road, double at)
    {
        double x = p.X, z = p.Z;
        var h = shelf <= 0 ? 0 : Natural(x, z) * Smooth(0, 15, shelf);

        h += (Level(at) - h) * (1 - Smooth(RoadHalfWidth, RoadHalfWidth + 6, road));

        // The wash: a flat bed two metres wide, and banks a man can scramble up. Only the banks wander: the bed keeps its whole depth, for it is cover.
        var wash = Along(Wash, p);
        if (wash < 8) h -= 1.4 * (1 - Smooth(1.0, 6.4, wash + 1.0 * Smooth(0.8, 3.0, wash) * _warp.Fbm(x / 7, z / 7, 2)));

        // The gully: the same shape, shallowing over its last three metres so that one can walk out of it.
        var gully = AlongGully(p, out var left);
        if (gully < 5.4) h -= GullyDepth * Smooth(0, 4, left) * (1 - Smooth(0.8, 5.4, gully));

        h += PadRise * (1 - Smooth(PadRadius, PadRadius + 1.3, PadRadius + OctagonDistance(p, PadRadius)));
        return h;
    }

    /// <summary>How high the road lies there.</summary>
    private double Level(double at) => at >= _road.Length - 1 ? _road[^1] : _road[(int)at] + (_road[(int)at + 1] - _road[(int)at]) * (at - (int)at);

    /// <summary>Further from the middle than this nothing but the road has changed the land: not the shelf and its slope, not the pad, the wash or the gully.</summary>
    private static readonly double Touched = Shelf.Concat(Wash).Concat(Gully).Max(p => Math.Sqrt(p.X * p.X + p.Z * p.Z)) + 25;

    /// <summary>The country before anybody built on it.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private double Natural(double x, double z)
    {
        var wx = x + 14 * _warp.Fbm(x / 90, z / 90, 2);
        var wz = z + 14 * _warp.Fbm(x / 90 + 7.3, z / 90 - 2.1, 2);
        var h = 3.4 * _relief.Fbm(wx / 62, wz / 62, 3) + 0.35 * _relief.Fbm(x / 9, z / 9, 2);

        h += 2.2 * Smooth(34, 58, -z);                                  // rising behind the rear wall
        h -= 3.0 * Smooth(46, 80, x);                                   // falling away east of the pad
        h += 2.4 * Mound(x, z, -40, 31, 13) + 1.6 * Mound(x, z, -22, 38, 10);   // the knolls the squad starts behind

        // Mesas from a hundred and fifty metres out: flat tops at two levels, steep sides, for the horizon only.
        var far = Smooth(120, 260, Math.Sqrt(x * x + z * z));
        if (far > 0)
        {
            // Nearer than that there are none: they end in a wall and not in a ramp.
            var shape = _relief.Fbm(wx / 330 + 5.2, wz / 330 - 3.7, 3) - 0.35 * (1 - far);
            // The rim is cut into by gullies, with buttresses between them.
            var cut = shape is > 0.02 and < 0.34 ? 1 - Math.Abs(_warp.Fbm(x / 47 + 3.1, z / 47 - 8.4, 2)) * 3.2 : 0;
            var rim = shape - 0.030 * Math.Max(0, cut) + 0.012;
            var foot = Smooth(0.0, 0.115, shape);
            h += 13 * foot * foot + 36 * Tier((rim - 0.080) / 0.085) + 34 * Tier((rim - 0.225) / 0.075) + far * 26 * _relief.Fbm(wx / 420, wz / 420, 2);
        }
        return h;
    }

    /// <summary>A wall of rock from its foot to its rim, nought to one either way: three banks of hard stone, each standing back from the one below it behind a ledge.</summary>
    private static double Tier(double t)
        => t <= 0 ? 0 : t >= 1 ? 1
            : t < 0.14 ? 0.40 * t / 0.14 : t < 0.40 ? 0.40 + 0.08 * (t - 0.14) / 0.26
            : t < 0.54 ? 0.48 + 0.29 * (t - 0.40) / 0.14 : t < 0.84 ? 0.77 + 0.06 * (t - 0.54) / 0.30 : 0.83 + 0.17 * (t - 0.84) / 0.16;

    private static double Mound(double x, double z, double cx, double cz, double radius)
        => 1 - Smooth(0, radius, Math.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz)));

    /// <summary>Nought on the levelled shelf, one where the country is as it was.</summary>
    private static double Shelved(Point p) => Smooth(0, 15, OutlineDistance(Shelf, p));

    /// <summary>The distance to the middle of the road, and how far along it that is, in points of the line.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static double AlongRoad(Point p, out double at)
    {
        at = 0;
        var best = double.MaxValue;
        for (var i = 0; i + 1 < RoadLine.Count; i++)
        {
            Point a = RoadLine[i], b = RoadLine[i + 1];
            // The points are at most four metres apart, so one much further off than the best so far cannot beat it.
            if (Math.Abs(p.X - a.X) > best + 6 || Math.Abs(p.Z - a.Z) > best + 6) continue;
            double dx = b.X - a.X, dz = b.Z - a.Z;
            var t = Math.Clamp(((p.X - a.X) * dx + (p.Z - a.Z) * dz) / (dx * dx + dz * dz), 0, 1);
            var d = p.DistanceTo(new Point(a.X + dx * t, a.Z + dz * t));
            if (d < best) (best, at) = (d, i + t);
        }
        return best;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static double OutlineDistance(IReadOnlyList<Point> outline, Point p)
    {
        var best = double.MaxValue;
        for (var i = 0; i < outline.Count; i++) best = Math.Min(best, SquareTo(outline[i], outline[(i + 1) % outline.Count], p));
        best = Math.Sqrt(best);
        return Plan.Inside(outline, p) ? -best : best;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static double SquareTo(Point a, Point b, Point p)
    {
        double dx = b.X - a.X, dz = b.Z - a.Z, px = p.X - a.X, pz = p.Z - a.Z;
        var t = Math.Clamp((px * dx + pz * dz) / (dx * dx + dz * dz), 0, 1);
        (px, pz) = (px - dx * t, pz - dz * t);
        return px * px + pz * pz;
    }

    /// <summary>Distance outside the landing pad's eight-sided edge, near enough.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static double OctagonDistance(Point p, double radius)
    {
        var (x, z) = Plan.ToLocal(Pad, PadTurn, p);
        (x, z) = (Math.Abs(x), Math.Abs(z));
        return Math.Max(Math.Max(x, z), (x + z) * 0.70710678) - radius;
    }

    public const double PadTurn = 13;

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static double Smooth(double from, double to, double v)
    {
        var t = Math.Clamp((v - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static List<Point> Curve(Point[] c)
    {
        var points = new List<Point>();
        for (var i = 0; i + 1 < c.Length; i++)
        {
            Point p0 = c[Math.Max(i - 1, 0)], p1 = c[i], p2 = c[i + 1], p3 = c[Math.Min(i + 2, c.Length - 1)];
            var steps = Math.Max(1, (int)Math.Ceiling(p1.DistanceTo(p2) / 2.5));
            for (var s = 0; s < steps; s++)
            {
                var t = (double)s / steps;
                points.Add(new Point(Spline(p0.X, p1.X, p2.X, p3.X, t), Spline(p0.Z, p1.Z, p2.Z, p3.Z, t)));
            }
        }
        points.Add(c[^1]);
        return points;
    }

    private static double Spline(double a, double b, double c, double d, double t)
        => 0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);
}
