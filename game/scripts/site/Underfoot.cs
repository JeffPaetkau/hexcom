using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// What the ground is made of when the eye is a man's height above it: matted dry grass, grit, stones that sit in the soil and dead stems, as things and not as a
/// picture. A picture of ground laid flat and looked along is drawn out into streaks, however fine it is; only what stands up from it holds.
/// </summary>
/// <remarks>
/// None of it is higher than a boot's sole is thick, or a hand's breadth for the grass, so it is no cover and does not look like it. It shrinks into the
/// ground from <see cref="Full"/> to <see cref="Gone"/> metres, and from play height there is none.
/// </remarks>
internal static class Underfoot
{
    public const float Gone = 13.5f, Full = 7f;
    private const int Square = 5;
    /// <summary>Beyond that, up to here, single tufts and stones, fewer and fewer: from the side a slope is what stands up from it.</summary>
    public const float Furthest = 85f;
    private const int Field = 15, Edge = 90;
    // As far as anybody walks, and a little more.
    private const int West = -70, East = 75, North = -60, South = 60;

    private sealed class Bed
    {
        public required string Name;
        public readonly List<Transform3D> Turf = new(), Grit = new();
        public readonly List<Color> TurfShade = new(), GritShade = new();
        public Litter.Packed Tufts = null!, Stones = null!;

        /// <summary>Nothing here is half a metre across at its own size.</summary>
        public Bed Pack()
        {
            (Tufts, Stones) = (Litter.Pack(Turf, TurfShade, 0.6f), Litter.Pack(Grit, GritShade, 0.6f));
            return this;
        }
    }

    public static Action<Node3D, Paints> Scatter(Site site)
    {
        int wide = (East - West) / Square, deep = (South - North) / Square;
        var beds = new Bed[wide * deep];
        var noise = new Hexcom.Rules.Noise(91);
        var lanes = GroundPaint.Lanes();
        // Each square has its own dice, so they may be thrown side by side.
        Parallel.For(0, beds.Length, k => beds[k] = Lay(site, noise, lanes, West + k % wide * Square, North + k / wide * Square, k));
        var fields = new Bed[4 * Edge / Field * Edge / Field];
        Parallel.For(0, fields.Length, k => fields[k] = Afar(site, noise, -Edge + k % (2 * Edge / Field) * Field, -Edge + k / (2 * Edge / Field) * Field, k));
        return (into, paints) =>
        {
            Mesh tufts = Grass.Tuft(51, 13, 1, 0.19f, 0.19f, 0.024f, 0.9f, 0.16f), stones = Grit(52, 4, 0, true);
            foreach (var field in fields)
            {
                Put(into, "turf_far_" + field.Name, tufts, field.Tufts, paints.TurfFar, Furthest + Field * 0.75f);
                Put(into, "grit_far_" + field.Name, stones, field.Stones, paints.GritFar, Furthest + Field * 0.75f);
            }
            var turf = new[] { Turf(31), Turf(32) };
            var grit = new[] { Grit(41, 15, 4), Grit(42, 15, 4) };
            for (var k = 0; k < beds.Length; k++)
            {
                var bed = beds[k];
                Put(into, "turf_" + bed.Name, turf[k % 2], bed.Tufts, paints.Turf);
                Put(into, "grit_" + bed.Name, grit[k / 2 % 2], bed.Stones, paints.Grit);
            }
        };
    }

    private static void Put(Node3D into, string name, Mesh mesh, Litter.Packed at, Material material, float seen = Gone + Square * 0.75f)
    {
        if (at.Count == 0) return;
        into.AddChild(new MultiMeshInstance3D
        {
            Name = name, Multimesh = Litter.Copies(mesh, at), MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = seen,
        });
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static Bed Lay(Site site, Hexcom.Rules.Noise noise, Func<Point, double> lanes, int x0, int z0, int seed)
    {
        var rng = new Random(9000 + seed);
        var bed = new Bed { Name = $"{x0}_{z0}" };
        // How thick the grass is, how far off concrete and the wash are and where the ways go changes over metres, and is dear to ask: once a metre, and between by proportion.
        const int n = Square + 1;
        Span<double> thick = stackalloc double[n * n], paved = stackalloc double[n * n], way = stackalloc double[n * n], washed = stackalloc double[n * n];
        for (var k = 0; k < n * n; k++)
        {
            var q = new Point(x0 + k % n, z0 + k / n);
            (thick[k], paved[k], way[k], washed[k]) = (GroundPaint.Grass(q), OutpostGround.PavedDistance(q), lanes(q), OutpostGround.WashDistance(q));
        }
        static double Between(Span<double> of, double u, double v)
        {
            int i = Math.Min((int)u, Square - 1), j = Math.Min((int)v, Square - 1), k = j * n + i;
            (u, v) = (u - i, v - j);
            return (of[k] * (1 - u) + of[k + 1] * u) * (1 - v) + (of[k + n] * (1 - u) + of[k + n + 1] * u) * v;
        }

        for (var i = 0; i < 9 * Square * Square; i++)
        {
            var p = new Point(x0 + rng.NextDouble() * Square, z0 + rng.NextDouble() * Square);
            double chance = rng.NextDouble(), size = rng.NextDouble(), kind = rng.NextDouble();
            double u = p.X - x0, v = p.Z - z0, off = Between(paved, u, v);
            if (off < -1.5 || off < 1.5 && OutpostGround.PavedDistance(p) < 0.12) continue;
            var patch = noise.Fbm(p.X / 1.3, p.Z / 1.3, 2);
            var grass = Between(thick, u, v);
            if (chance < Math.Min(0.95, grass * (1.15 + 1.5 * patch)))
            {
                if (site.Buildings.Any(b => Plan.Inside(b.Outline, p))) continue;
                var s = 0.70f + 0.60f * (float)size;
                bed.Turf.Add(On(site, p, new Vector3(s, s * (0.55f + 0.75f * (float)kind), s), rng));
                var pale = (float)Math.Clamp(0.5 + 0.9 * patch + 0.35 * (kind - 0.5), 0, 1);
                bed.TurfShade.Add(new Color(0.44f, 0.395f, 0.31f).Lerp(new Color(0.60f, 0.535f, 0.41f), pale));
            }
            else if (i % 2 == 0)
            {
                // Where wheels go it is pressed in; where water went the fine stuff is gone and the stones are left.
                double wash = Between(washed, u, v), lane = Between(way, u, v);
                var want = (0.42 + 1.5 * Math.Max(0, noise.Fbm(p.X / 2.9 + 40, p.Z / 2.9, 3) + 0.05) + (wash < 3 ? 0.35 : 0)) * (1 - 0.75 * Math.Clamp(lane, 0, 1)) * (1 - 0.35 * grass);
                if (chance > want || site.Buildings.Any(b => Plan.Inside(b.Outline, p))) continue;
                var s = 0.65f + 0.75f * (float)(size * size);
                bed.Grit.Add(On(site, p, Vector3.One * s, rng));
                bed.GritShade.Add(new Color(0.55f, 0.515f, 0.455f).Lerp(new Color(0.42f, 0.385f, 0.34f), (float)kind));
            }
        }
        return bed.Pack();
    }

    /// <summary>The same ground from fifteen metres on. What grows and lies there is asked every metre and a half; between, by proportion.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static Bed Afar(Site site, Hexcom.Rules.Noise noise, int x0, int z0, int seed)
    {
        const double step = 1.5;
        const int n = (int)(Field / step) + 1;
        var rng = new Random(19000 + seed);
        var bed = new Bed { Name = $"{x0}_{z0}" };
        var thick = new double[n * n];
        for (var k = 0; k < thick.Length; k++) thick[k] = GroundPaint.Grass(new Point(x0 + k % n * step, z0 + k / n * step));
        for (var i = 0; i < 10 * Field * Field; i++)
        {
            double u = rng.NextDouble() * Field, v = rng.NextDouble() * Field, chance = rng.NextDouble(), size = rng.NextDouble(), kind = rng.NextDouble();
            var p = new Point(x0 + u, z0 + v);
            (u, v) = (u / step, v / step);
            int a = Math.Min((int)u, n - 2), b = Math.Min((int)v, n - 2), at = b * n + a;
            (u, v) = (u - a, v - b);
            var grass = (thick[at] * (1 - u) + thick[at + 1] * u) * (1 - v) + (thick[at + n] * (1 - u) + thick[at + n + 1] * u) * v;
            // Most throws come to nothing whatever the patch is like, and need not ask.
            if (i % 7 != 0 && chance >= Math.Max(grass, 0.45)) continue;
            var patch = noise.Fbm(p.X / 3.1 + 7, p.Z / 3.1, 3);
            // Hardly any of this ground is quite bare but where water runs.
            var tuft = chance < Math.Max(grass, OutpostGround.WashDistance(p) < 1.8 ? 0 : 0.45) * Math.Clamp(0.42 + 1.9 * patch, 0.05, 1);
            if (!tuft && (i % 7 != 0 || chance > 0.55 + 1.3 * patch)) continue;
            if (OutpostGround.PavedDistance(p) < 0.3 || OutpostGround.RoadDistance(p) < 0.4 || OutpostGround.ShelfDistance(p) < -1 || site.Buildings.Any(q => Plan.Inside(q.Outline, p))) continue;
            if (tuft)
            {
                var s = 0.60f + 0.75f * (float)(size * size);
                bed.Turf.Add(On(site, p, new Vector3(s, s * (0.55f + 0.7f * (float)kind), s), rng));
                bed.TurfShade.Add(new Color(0.42f, 0.375f, 0.29f).Lerp(new Color(0.60f, 0.535f, 0.41f), (float)Math.Clamp(0.45 + 0.7 * patch + 0.6 * (kind - 0.5), 0, 1)));
            }
            else
            {
                var s = 0.9f + 1.9f * (float)(size * size * size);
                bed.Grit.Add(On(site, p, new Vector3(s, s * 0.75f, s), rng));
                bed.GritShade.Add(new Color(0.64f, 0.60f, 0.54f).Lerp(new Color(0.48f, 0.445f, 0.395f), (float)kind));
            }
        }
        return bed.Pack();
    }

    /// <summary>Lying on the slope as the slope lies.</summary>
    private static Transform3D On(Site site, Point p, Vector3 size, Random rng)
    {
        double x = p.X, z = p.Z;
        var up = new Vector3((float)(site.Ground.Height(x - 0.3, z) - site.Ground.Height(x + 0.3, z)), 0.6f, (float)(site.Ground.Height(x, z - 0.3) - site.Ground.Height(x, z + 0.3))).Normalized();
        var side = up.Cross(Vector3.Forward).Normalized();
        return new Transform3D(new Basis(side, up, side.Cross(up)) * new Basis(Vector3.Up, (float)rng.NextDouble() * Mathf.Tau) * Basis.FromScale(size), new Vector3((float)x, (float)site.Ground.Height(x, z), (float)z));
    }

    /// <summary>Last year's grass, trodden and rained flat: short, thin and in every direction.</summary>
    private static ArrayMesh Turf(int seed) => Grass.Tuft(seed, 32, 2, 0.135f, 0.30f, 0.0072f, 1.35f);

    /// <summary>A forearm's length of soil: a few stones, more grit, two or three dead stems.</summary>
    private static ArrayMesh Grit(int seed, int count, int stems, bool rough = false)
    {
        var rng = new Random(seed);
        float R() => (float)rng.NextDouble();
        var scan = Scans.Of("pebble-a");
        List<Vector3> v = new(), n = new();
        List<float> t = new();
        List<Vector2> uv = new(), uv2 = new();
        var index = new List<int>();
        void Add(Vector3 at, Vector3 normal, Vector2 picture, float tone, float high)
        {
            v.Add(at);
            n.Add(normal.Normalized());
            var along = Vector3.Up.Cross(normal).LengthSquared() > 0.01f ? Vector3.Up.Cross(normal).Normalized() : Vector3.Right;
            t.AddRange(new[] { along.X, along.Y, along.Z, 1f });
            uv.Add(picture);
            uv2.Add(new Vector2(tone, high));
        }

        // From afar a stone is a light side and a dark one.
        var sides = rough ? 4 : 5;
        var rings = rough ? new[] { (-0.25f, 1f), (0.62f, 0.72f) } : new[] { (-0.25f, 0.95f), (0.30f, 1f), (0.86f, 0.62f) };
        var last = (rings.Length - 1) * sides;
        for (var s = 0; s < count; s++)
        {
            float r = s < 2 ? 0.026f + 0.026f * R() * R() : s < 8 ? 0.012f + 0.010f * R() : 0.007f + 0.004f * R(), a = R() * Mathf.Tau, off = 0.36f * Mathf.Sqrt(R()), tone = 0.72f + 0.50f * R(), tall = r * (0.50f + 0.45f * R());
            var middle = new Vector3(Mathf.Cos(a) * off, 0, Mathf.Sin(a) * off);
            var long_ = new Basis(Vector3.Up, R() * Mathf.Tau) * Basis.FromScale(new Vector3(1.25f, 1, 0.8f));
            var picture = scan.Uv[rng.Next(scan.Uv.Length)];
            var first = v.Count;
            // Rings and a top, none of them round: under the soil, at its widest, and where it breaks off.
            foreach (var (high, out_) in rings)
                for (var k = 0; k < sides; k++)
                {
                    var b = (k + 0.55f * (R() - 0.5f)) * Mathf.Tau / sides;
                    var d = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b));
                    var from = long_ * (d * r * out_ * (0.80f + 0.35f * R())) + Vector3.Up * tall * (high + 0.16f * (R() - 0.5f));
                    Add(middle + from, long_ * d + Vector3.Up * (high * 1.5f), picture + new Vector2(d.X, d.Z) * 0.03f * out_, tone, Mathf.Clamp(high + 0.1f, 0, 1));
                }
            Add(middle + long_ * new Vector3((R() - 0.5f) * r * 0.5f, 0, 0) + Vector3.Up * tall, Vector3.Up, picture, tone, 1);
            for (var k = 0; k < sides; k++)
            {
                var q = (k + 1) % sides;
                for (var ring = 0; ring < rings.Length - 1; ring++)
                {
                    int a0 = first + ring * sides + k, a1 = first + ring * sides + q, b0 = a0 + sides, b1 = a1 + sides;
                    index.AddRange(new[] { a0, a1, b0, a1, b1, b0 });
                }
                index.AddRange(new[] { first + last + k, first + last + q, first + last + sides });
            }
        }
        for (var s = 0; s < stems; s++)
        {
            float a = R() * Mathf.Tau, b = R() * Mathf.Tau, half = 0.03f + 0.06f * R(), thick = 0.0012f + 0.0012f * R(), tone = 0.55f + 0.7f * R();
            Vector3 middle = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.3f * R(), way = new(Mathf.Cos(b), 0, Mathf.Sin(b)), side = new(-way.Z, 0, way.X);
            var bend = side * (R() - 0.5f) * 0.04f + Vector3.Up * 0.006f * R();
            var first = v.Count;
            foreach (var (along, up) in new[] { (-1f, 0f), (0f, 1f), (1f, 0f) })
            {
                var at = middle + way * half * along + bend * up;
                Add(at - side * thick, Vector3.Up - side, scan.Uv[0], tone, 0.5f);
                Add(at + Vector3.Up * thick * 2.4f, Vector3.Up, scan.Uv[0], tone, 1);
                Add(at + side * thick, Vector3.Up + side, scan.Uv[0], tone, 0.5f);
            }
            for (var k = 0; k < 2; k++)
            for (var e = 0; e < 2; e++)
            {
                int c = first + k * 3 + e, d = c + 1, f = c + 3, g = d + 3;
                index.AddRange(new[] { c, d, f, d, g, f });
            }
        }

        // Whichever way round they were put, outwards is where the normals point.
        for (var i = 0; i < index.Count; i += 3)
        {
            int a = index[i], b = index[i + 1], c = index[i + 2];
            if ((v[b] - v[a]).Cross(v[c] - v[a]).Dot(n[a] + n[b] + n[c]) > 0) (index[i + 1], index[i + 2]) = (c, b);
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = v.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = n.ToArray();
        arrays[(int)Mesh.ArrayType.Tangent] = t.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = uv2.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
