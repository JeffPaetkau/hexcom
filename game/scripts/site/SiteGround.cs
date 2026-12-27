using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// The land: a half-metre mesh on the same grid the rules read their heights off, coarser country out to the horizon, boulders, stones and
/// scrub. What lies where on it was painted beforehand by <see cref="GroundPaint"/>.
/// </summary>
internal static class SiteGround
{
    private const int Quads = 64;

    public static void Build(Node3D into, Site site, Paints paints)
    {
        var material = paints.Ground;
        material.SetShaderParameter("colour_map", GD.Load<Texture2D>("res://assets/site/ground_colour.jpg"));
        material.SetShaderParameter("mask_map", GD.Load<Texture2D>("res://assets/site/ground_masks.png"));
        material.SetShaderParameter("reach", (float)OutpostGround.Baked);

        var reach = (float)OutpostGround.Baked;
        const float cell = (float)OutpostGround.Cell;
        for (var x = -reach; x < reach - 1; x += Quads * cell)
        for (var z = -reach; z < reach - 1; z += Quads * cell)
            into.AddChild(Patch(site, x, z, cell, Quads, material));

        // The country beyond, coarser with distance. A patch is exactly as wide as the hole inside its ring, or a second sheet of land would lie
        // over the first, to be paid for in every pixel and to show through floors.
        Ring(into, site, material, reach, 576, 6, (int)(2 * reach / 6));
        Ring(into, site, material, 576, 2880, 48, 24);

        into.AddChild(Boulders(site, material));
        Scatter(into, site, paints);
    }

    private static void Ring(Node3D into, Site site, Material material, float inner, float outer, float cell, int quads)
    {
        var size = cell * quads;
        for (var x = -outer; x < outer - 1; x += size)
        for (var z = -outer; z < outer - 1; z += size)
        {
            if (x >= -inner - 1 && x + size <= inner + 1 && z >= -inner - 1 && z + size <= inner + 1) continue;
            into.AddChild(Patch(site, x, z, cell, quads, material));
        }
    }

    private static MeshInstance3D Patch(Site site, float x0, float z0, float cell, int quads, Material material)
    {
        var n = quads + 1;
        var v = new Vector3[n * n + 8 * quads];
        var nor = new Vector3[v.Length];
        var col = new Color[v.Length];
        Array.Fill(col, Colors.Black);
        // Heights with a border of one, so that slopes are had from the same numbers.
        var w = n + 2;
        var h = new float[w * w];
        Parallel.For(0, w, j =>
        {
            for (var i = 0; i < w; i++) h[j * w + i] = (float)site.Ground.Height(x0 + (i - 1) * cell, z0 + (j - 1) * cell);
        });
        for (var j = 0; j < n; j++)
        for (var i = 0; i < n; i++)
        {
            var k = (j + 1) * w + i + 1;
            v[j * n + i] = new Vector3(x0 + i * cell, h[k], z0 + j * cell);
            nor[j * n + i] = new Vector3(h[k - 1] - h[k + 1], 2 * cell, h[k - w] - h[k + w]).Normalized();
        }

        var idx = new List<int>(quads * quads * 6 + quads * 24);
        for (var j = 0; j < quads; j++)
        for (var i = 0; i < quads; i++)
        {
            int a = j * n + i, b = a + 1, c = a + n, d = c + 1;
            idx.AddRange(new[] { a, b, c, b, d, c });
        }

        // A skirt round the edge hides the seam between two finenesses.
        var at = n * n;
        var drop = Vector3.Down * Mathf.Max(0.5f, cell * 1.5f);
        void Skirt(Func<int, int> edge, bool flip)
        {
            for (var k = 0; k < quads; k++)
            {
                int a = edge(k), b = edge(k + 1), c = at++, d = at++;
                (v[c], v[d], nor[c], nor[d]) = (v[a] + drop, v[b] + drop, nor[a], nor[b]);
                idx.AddRange(flip ? new[] { a, c, b, b, c, d } : new[] { a, b, c, b, d, c });
            }
        }
        Skirt(k => k, true);
        Skirt(k => quads * n + k, false);
        Skirt(k => k * n, false);
        Skirt(k => k * n + quads, true);

        var mesh = Mesh(v, nor, col, idx.ToArray(), material);
        return new MeshInstance3D { Name = $"ground_{x0}_{z0}_{cell}", Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    private static ArrayMesh Mesh(Vector3[] v, Vector3[] n, Color[] c, int[] idx, Material material)
    {
        var a = new Godot.Collections.Array();
        a.Resize((int)Godot.Mesh.ArrayType.Max);
        a[(int)Godot.Mesh.ArrayType.Vertex] = v;
        a[(int)Godot.Mesh.ArrayType.Normal] = n;
        a[(int)Godot.Mesh.ArrayType.Color] = c;
        a[(int)Godot.Mesh.ArrayType.Index] = idx;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, a);
        mesh.SurfaceSetMaterial(0, material);
        return mesh;
    }

    // Stone and scrub ----------------------------------------------------------------------------------------------------------------

    /// <summary>The boulders that are cover, all in one mesh. Each fills the box the rules give it.</summary>
    private static MeshInstance3D Boulders(Site site, Material material)
    {
        var rocks = site.Props.Where(p => p.Look == "rock").ToArray();
        var made = new Lump[rocks.Length];
        Parallel.For(0, rocks.Length, i =>
        {
            var rock = rocks[i];
            var seed = rock.Id.Aggregate(17, (h, ch) => h * 31 + ch) & 0xffff;
            var at = new Vector3((float)rock.Centre.X, (float)site.Ground.Height(rock.Centre.X, rock.Centre.Z), (float)rock.Centre.Z);
            var frame = new Transform3D(new Basis(Vector3.Up, -Mathf.DegToRad((float)rock.TurnDegrees)), at);
            made[i] = Boulder(seed, new Vector3((float)rock.Width, (float)rock.Height, (float)rock.Depth), 30, frame);
        });
        var all = new Lump();
        foreach (var lump in made)
        {
            var first = all.V.Count;
            all.V.AddRange(lump.V);
            all.N.AddRange(lump.N);
            all.C.AddRange(lump.C);
            all.I.AddRange(lump.I.Select(k => k + first));
        }
        return new MeshInstance3D { Name = "boulders", Mesh = all.Mesh(material) };
    }

    private sealed class Lump
    {
        public readonly List<Vector3> V = new(), N = new();
        public readonly List<Color> C = new();
        public readonly List<int> I = new();
        public ArrayMesh Mesh(Material material) => SiteGround.Mesh(V.ToArray(), N.ToArray(), C.ToArray(), I.ToArray(), material);
    }

    private static float Hash(int x, int y, int z)
    {
        unchecked
        {
            var h = (uint)(x * 374761393 + y * 668265263 + z * 2147483647 + x * y * 7919);
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xffff) / 32768f - 1;
        }
    }

    private static float Noise3(Vector3 p)
    {
        int x = Mathf.FloorToInt(p.X), y = Mathf.FloorToInt(p.Y), z = Mathf.FloorToInt(p.Z);
        float u = p.X - x, v = p.Y - y, w = p.Z - z;
        (u, v, w) = (u * u * (3 - 2 * u), v * v * (3 - 2 * v), w * w * (3 - 2 * w));
        float Row(int b, int c) => Mathf.Lerp(Hash(x, y + b, z + c), Hash(x + 1, y + b, z + c), u);
        return Mathf.Lerp(Mathf.Lerp(Row(0, 0), Row(1, 0), v), Mathf.Lerp(Row(0, 1), Row(1, 1), v), w);
    }

    /// <summary>
    /// A block broken out of its bed by a dozen planes at random, its arrises worn round, joints weathered into it and smaller breaks out of every face.
    /// </summary>
    /// <remarks>COLOR: one; how open a point is, nought deep in a fold; how high it is, nought at the foot.</remarks>
    private static Lump Boulder(int seed, Vector3 size, int grid, Transform3D frame)
    {
        var rng = new Random(seed);
        var planes = new List<(Vector3 N, float D)>();
        for (var i = 0; i < 15; i++)
        {
            var a = (float)rng.NextDouble() * Mathf.Tau;
            var y = (float)rng.NextDouble() * 1.7f - 0.5f;
            planes.Add((new Vector3(Mathf.Cos(a), y, Mathf.Sin(a)).Normalized(), 0.66f + 0.30f * (float)rng.NextDouble()));
        }
        // Joints: two sets nearly at right angles, each a plane right through it that frost has opened.
        var joints = Enumerable.Range(0, 4).Select(k =>
        {
            var a = seed * 0.7f + (k % 2) * 1.5f + (float)rng.NextDouble() * 0.5f;
            var n = k == 3 ? new Vector3(0.25f, 1, 0.1f) : new Vector3(Mathf.Cos(a), 0.35f * (float)(rng.NextDouble() - 0.5), Mathf.Sin(a));
            return (N: n.Normalized(), D: (float)(rng.NextDouble() - 0.5) * 0.9f, Deep: 0.05f + 0.09f * (float)rng.NextDouble());
        }).ToArray();
        var off = new Vector3(seed % 97, seed % 53, seed % 31);

        float Out(Vector3 d)
        {
            // A soft least of the planes: straight faces, blunted edges.
            var sum = 0f;
            foreach (var (n, r) in planes)
            {
                var c = d.Dot(n);
                if (c > 0.02f) sum += Mathf.Exp(-22f * Mathf.Min(r / c, 3f));
            }
            var reach = sum > 0 ? Mathf.Clamp(-Mathf.Log(sum) / 22f, 0.3f, 1.5f) : 1.5f;
            var p = d * reach;
            // Flakes gone from the faces, in steps.
            var flake = Noise3(p * 2.6f + off) + 0.5f * Noise3(p * 5.3f + off);
            reach -= 0.055f * Mathf.SmoothStep(0.15f, 0.30f, flake) + 0.035f * Mathf.SmoothStep(-0.35f, -0.25f, -flake);
            foreach (var (n, at, deep) in joints)
            {
                var off2 = p.Dot(n) - at + 0.06f * Noise3(p * 3 + off);
                reach -= deep * Mathf.Exp(-off2 * off2 / 0.0016f);
            }
            return reach + 0.035f * Noise3(p * 4.2f + off * 2) + 0.018f * Noise3(p * 9 + off) + 0.009f * Noise3(p * 19 + off);
        }

        var side = grid + 1;
        var radius = new float[6 * side * side];
        var points = new Vector3[radius.Length];
        for (var f = 0; f < 6; f++)
        for (var j = 0; j < side; j++)
        for (var i = 0; i < side; i++)
        {
            float a = Mathf.Tan((2f * i / grid - 1) * 0.7854f), b = Mathf.Tan((2f * j / grid - 1) * 0.7854f);
            var q = (f switch { 0 => new Vector3(1, a, b), 1 => new Vector3(-1, a, b), 2 => new Vector3(a, 1, b), 3 => new Vector3(a, -1, b), 4 => new Vector3(a, b, 1), _ => new Vector3(a, b, -1) }).Normalized();
            var k = (f * side + j) * side + i;
            radius[k] = Out(q);
            points[k] = q * radius[k];
        }
        Vector3 lo = Vector3.One * 9, hi = -lo;
        foreach (var p in points) (lo, hi) = (lo.Min(p), hi.Max(p));
        for (var i = 0; i < points.Length; i++)
        {
            var q = (points[i] - lo) / (hi - lo);
            points[i] = new Vector3((q.X - 0.5f) * size.X * 1.06f, (q.Y - 0.14f) / 0.86f * size.Y, (q.Z - 0.5f) * size.Z * 1.06f);
        }

        var made = new Lump();
        var normals = new Vector3[points.Length];
        var middle = new Vector3(0, size.Y * 0.4f, 0);
        for (var f = 0; f < 6; f++)
        for (var j = 0; j < grid; j++)
        for (var i = 0; i < grid; i++)
        {
            int k = (f * side + j) * side + i, r = k + 1, d = k + side, e = d + 1;
            Add(k, r, e);
            Add(k, e, d);
        }
        void Add(int a, int b, int c)
        {
            var m = (points[b] - points[a]).Cross(points[c] - points[a]);
            var flip = m.Dot((points[a] + points[b] + points[c]) / 3 - middle) < 0;
            if (flip) m = -m;
            normals[a] += m;
            normals[b] += m;
            normals[c] += m;
            // Clockwise is outwards here.
            made.I.AddRange(flip ? new[] { a, b, c } : new[] { a, c, b });
        }
        // The faces of the cube were made apart; where they meet, their points agree but their slopes do not until they are put together.
        var meet = new Dictionary<(int, int, int), Vector3>();
        static (int, int, int) Key(Vector3 p) => ((int)Mathf.Round(p.X * 400), (int)Mathf.Round(p.Y * 400), (int)Mathf.Round(p.Z * 400));
        bool Rim(int k) { int i = k % side, j = k / side % side; return i == 0 || j == 0 || i == grid || j == grid; }
        for (var k = 0; k < points.Length; k++) if (Rim(k)) meet[Key(points[k])] = meet.GetValueOrDefault(Key(points[k])) + normals[k];
        for (var k = 0; k < points.Length; k++)
        {
            if (Rim(k)) normals[k] = meet[Key(points[k])];
            float around = 0;
            var n = 0;
            int f = k / (side * side), i = k % side, j = k / side % side;
            foreach (var (di, dj) in new[] { (3, 0), (-3, 0), (0, 3), (0, -3), (2, 2), (-2, -2), (2, -2), (-2, 2) })
            {
                int a = i + di, b = j + dj;
                if (a < 0 || b < 0 || a > grid || b > grid) continue;
                around += radius[(f * side + b) * side + a];
                n++;
            }
            var open = n == 0 ? 1 : Mathf.Clamp(0.86f + (radius[k] - around / n) * 9f, 0.15f, 1f);
            made.V.Add(frame * points[k]);
            made.N.Add((frame.Basis * normals[k]).Normalized());
            made.C.Add(new Color(1, open, Mathf.Clamp(points[k].Y / size.Y, 0f, 1f)));
        }
        return made;
    }

    /// <summary>Loose stones, dry grass and a few low bushes. The grass stands where the painted ground says it does.</summary>
    private static void Scatter(Node3D into, Site site, Paints paints)
    {
        var rng = new Random(5);
        var noise = new Hexcom.Rules.Noise(77);
        var boxes = site.Props.Select(p => (p.Centre, Radius: Math.Sqrt(p.Width * p.Width + p.Depth * p.Depth) / 2)).ToArray();
        double Near(Point p) => boxes.Min(b => b.Centre.DistanceTo(p) - b.Radius);

        var stones = Enumerable.Range(0, 4).Select(_ => new List<Transform3D>()).ToArray();
        for (var i = 0; i < 5200; i++)
        {
            var p = new Point(rng.NextDouble() * 180 - 90, rng.NextDouble() * 170 - 85);
            double shelf = OutpostGround.ShelfDistance(p), wash = OutpostGround.WashDistance(p), road = OutpostGround.RoadDistance(p);
            if (road < 0.3 || shelf < 0.2 || OutpostGround.PavedDistance(p) < 0.5) continue;
            var near = boxes.Where(b => b.Radius > 1.2).Select(b => b.Centre.DistanceTo(p) - b.Radius).DefaultIfEmpty(9).Min();
            var want = 0.10 + (wash < 3.4 ? 0.65 : 0) + (near < 1.6 ? 0.5 : 0) + Math.Max(0, noise.Fbm(p.X / 16, p.Z / 16, 2)) * 0.9;
            if (rng.NextDouble() > want || near < 0) continue;
            var s = 0.08f + (wash < 3.4 ? 0.42f : 0.30f) * (float)Math.Pow(rng.NextDouble(), 3.2);
            var basis = new Basis(Vector3.Up, (float)rng.NextDouble() * Mathf.Tau).Scaled(new Vector3(s * 1.3f, s * (0.6f + 0.4f * (float)rng.NextDouble()), s));
            stones[i % 4].Add(new Transform3D(basis, Ground(site, p, -0.12f * s)));
        }
        for (var k = 0; k < stones.Length; k++) into.AddChild(Many($"stones_{k}", Boulder(900 + k, new Vector3(2, 1.6f, 2), 5, Transform3D.Identity).Mesh(paints.Ground), stones[k], null, 90));

        // In squares, so that what the camera does not see is not drawn.
        const int square = 32;
        var beds = new Dictionary<(int, int), (List<Transform3D> At, List<Color> Shade)>();
        for (var i = 0; i < 74000; i++)
        {
            var p = new Point(rng.NextDouble() * 190 - 95, rng.NextDouble() * 190 - 95);
            var near = Near(p);
            var wall = site.Walls.Where(w => w.Foot == 0).Min(w => Plan.DistanceTo(w.A, w.B, p));
            var thick = GroundPaint.Grass(p, Math.Max(1 - near / 0.55, 1 - wall / 0.9));
            if (near < -0.1 || wall < 0.25 || rng.NextDouble() > thick * 1.15 - 0.22 || site.Buildings.Any(b => Plan.Inside(b.Outline, p))) continue;
            var within = OutpostGround.ShelfDistance(p) < 0;
            var s = (within ? 0.55f : 0.75f) + 0.75f * (float)(rng.NextDouble() * rng.NextDouble());
            var key = ((int)Math.Floor(p.X / square), (int)Math.Floor(p.Z / square));
            if (!beds.TryGetValue(key, out var bed)) beds[key] = bed = (new(), new());
            bed.At.Add(new Transform3D(new Basis(Vector3.Up, (float)rng.NextDouble() * Mathf.Tau).Scaled(new Vector3(s, s * (0.65f + 0.5f * (float)rng.NextDouble()), s)), Ground(site, p, -0.02f)));
            var t = (float)rng.NextDouble();
            var hay = new Color(0.66f, 0.59f, 0.44f).Lerp(new Color(0.50f, 0.45f, 0.34f), t);
            bed.Shade.Add(hay.Lerp(new Color(0.40f, 0.41f, 0.28f), (float)Math.Clamp(noise.Fbm(p.X / 17, p.Z / 17, 2) * 1.4 + 0.15 + (within ? 0.2 : 0), 0, 0.75)));
        }
        var tuft = Tuft(paints.Scrub);
        foreach (var ((x, z), bed) in beds) into.AddChild(Many($"scrub_{x}_{z}", tuft, bed.At, bed.Shade, 70));

        // Bushes, knee high: a man behind one is not hidden, and must not look as if he were.
        var bushes = new List<Transform3D>();
        var leaves = new List<Color>();
        for (var i = 0; i < 1500; i++)
        {
            var p = new Point(rng.NextDouble() * 184 - 92, rng.NextDouble() * 180 - 90);
            var wash = OutpostGround.WashDistance(p);
            if (OutpostGround.ShelfDistance(p) < 1.2 || OutpostGround.RoadDistance(p) < 1.4 || wash < 1.6 || Near(p) < 0.1) continue;
            if (rng.NextDouble() > noise.Fbm(p.X / 11 + 30, p.Z / 11, 2) * 1.5 + (wash < 5 ? 0.30 : 0.02)) continue;
            var s = 0.45f + 0.55f * (float)rng.NextDouble();
            bushes.Add(new Transform3D(new Basis(Vector3.Up, (float)rng.NextDouble() * Mathf.Tau).Scaled(new Vector3(s, s * (0.55f + 0.3f * (float)rng.NextDouble()), s)), Ground(site, p, -0.03f)));
            leaves.Add(new Color(0.37f, 0.38f, 0.28f).Lerp(new Color(0.49f, 0.45f, 0.35f), (float)rng.NextDouble()));
        }
        into.AddChild(Many("scrub_bushes", Bush(paints.Scrub), bushes, leaves, 110));
    }

    private static Vector3 Ground(Site site, Point p, float lift) => new((float)p.X, (float)site.Ground.Height(p.X, p.Z) + lift, (float)p.Z);

    private static MultiMeshInstance3D Many(string name, Mesh mesh, List<Transform3D> at, List<Color>? colours, float seen)
    {
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = colours is not null, Mesh = mesh, InstanceCount = at.Count };
        for (var i = 0; i < at.Count; i++)
        {
            many.SetInstanceTransform(i, at[i]);
            if (colours is not null) many.SetInstanceColor(i, colours[i]);
        }
        return new MultiMeshInstance3D { Name = name, Multimesh = many, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    /// <summary>A tuft of dead grass: a dozen blades flopping out of one root, dark at the bottom where they shade each other.</summary>
    private static ArrayMesh Tuft(Material material)
    {
        var rng = new Random(3);
        var made = new Lump();
        for (var i = 0; i < 13; i++)
        {
            var a = Mathf.Tau * i / 13 + (float)rng.NextDouble() * 0.6f;
            float reach = 0.10f + 0.24f * (float)rng.NextDouble(), tall = 0.13f + 0.21f * (float)rng.NextDouble();
            Vector3 d = new(Mathf.Cos(a), 0, Mathf.Sin(a)), side = new(-d.Z, 0, d.X), root = d * 0.05f + side * 0.05f * (float)(rng.NextDouble() - 0.5);
            Vector3 bend = root + d * reach * 0.45f + Vector3.Up * tall, tip = root + d * reach + Vector3.Up * tall * (0.55f + 0.5f * (float)rng.NextDouble());
            var k = made.V.Count;
            foreach (var (at, wide, shade) in new[] { (root, 0.013f, 0.50f), (bend, 0.011f, 0.92f), (tip, 0.0015f, 1.12f) })
                foreach (var s in new[] { -1f, 1f })
                {
                    made.V.Add(at + side * wide * s);
                    made.N.Add((Vector3.Up + d * 0.4f).Normalized());
                    made.C.Add(new Color(shade, shade, shade));
                }
            made.I.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2, k + 2, k + 3, k + 4 });
        }
        return made.Mesh(material);
    }

    /// <summary>A low wiry bush: twigs out of one root with small leaves all over the outside of it.</summary>
    private static ArrayMesh Bush(Material material)
    {
        var rng = new Random(9);
        var made = new Lump();
        for (var i = 0; i < 230; i++)
        {
            var a = (float)rng.NextDouble() * Mathf.Tau;
            float up = Mathf.Pow((float)rng.NextDouble(), 0.8f), r = 0.55f + 0.45f * (float)rng.NextDouble(), lump = 0.8f + 0.25f * Mathf.Sin(a * 3 + 1) + 0.12f * Mathf.Sin(a * 7);
            var n = new Vector3(Mathf.Cos(a) * Mathf.Sqrt(1 - up * up), up, Mathf.Sin(a) * Mathf.Sqrt(1 - up * up));
            var at = new Vector3(n.X * lump * 0.62f, n.Y * 0.62f, n.Z * lump * 0.62f) * r;
            var side = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f).Normalized();
            var along = side.Cross(n).Normalized();
            float shade = (0.42f + 0.62f * r * (0.45f + 0.55f * up)) * (0.85f + 0.3f * (float)rng.NextDouble()), big = 0.045f + 0.04f * (float)rng.NextDouble();
            var k = made.V.Count;
            foreach (var q in new[] { at - along * big, at + side * big * 0.45f, at + along * big, at - side * big * 0.45f })
            {
                made.V.Add(q);
                made.N.Add((n + Vector3.Up * 0.5f).Normalized());
                made.C.Add(new Color(shade, shade, shade));
            }
            made.I.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
        }
        return made.Mesh(material);
    }
}
