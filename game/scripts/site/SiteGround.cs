using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// The land: a half-metre mesh on the same grid the rules read their heights off, coarser country out to the horizon, boulders, stones and
/// scrub. What lies where is painted by site_ground.gdshader from two maps worked out here.
/// </summary>
internal static class SiteGround
{
    private const int Quads = 64;

    public static void Build(Node3D into, Site site, Paints paints)
    {
        var material = paints.Ground;
        material.SetShaderParameter("distances", Distances(site));
        material.SetShaderParameter("contact", Contact(site));
        material.SetShaderParameter("reach", (float)OutpostGround.Baked);
        material.SetShaderParameter("pad_at", new Vector2((float)OutpostGround.Pad.X, (float)OutpostGround.Pad.Z));
        material.SetShaderParameter("pad_turn", Mathf.DegToRad((float)OutpostGround.PadTurn));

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

    // Maps -------------------------------------------------------------------------------------------------------------------------

    private static ImageTexture Distances(Site site)
    {
        const int size = 384;                // half a metre a texel: distances run straight, so what lies between is right too
        var bytes = new byte[size * size * 8];
        var step = 2 * OutpostGround.Baked / size;
        Parallel.For(0, size, j =>
        {
            for (var i = 0; i < size; i++)
            {
                var p = new Point(-OutpostGround.Baked + (i + 0.5) * step, -OutpostGround.Baked + (j + 0.5) * step);
                var o = (j * size + i) * 8;
                Half(bytes, o, OutpostGround.PavedDistance(p));
                Half(bytes, o + 2, OutpostGround.RoadDistance(p));
                Half(bytes, o + 4, OutpostGround.ShelfDistance(p));
                Half(bytes, o + 6, OutpostGround.WashDistance(p));
            }
        });
        return ImageTexture.CreateFromImage(Image.CreateFromData(size, size, false, Image.Format.Rgbah, bytes));
    }

    private static void Half(byte[] bytes, int at, double metres) => BitConverter.TryWriteBytes(bytes.AsSpan(at), (Half)metres);

    /// <summary>
    /// Red: how shut in each spot is by walls and props close by, which is ambient shade nobody has to work out again each frame. Green: where
    /// boots and wheels go, round doors and along the round.
    /// </summary>
    private static ImageTexture Contact(Site site)
    {
        const int size = 1536;
        var shut = new float[size * size];
        var tread = new float[size * size];
        var step = 2 * OutpostGround.Baked / size;

        void Mark(float[] map, IReadOnlyList<Point> outline, double reach, Func<double, float> value, bool add)
        {
            int From(double v) => Math.Clamp((int)((v + OutpostGround.Baked - reach) / step), 0, size - 1);
            int To(double v) => Math.Clamp((int)((v + OutpostGround.Baked + reach) / step), 0, size - 1);
            for (var j = From(outline.Min(p => p.Z)); j <= To(outline.Max(p => p.Z)); j++)
            for (var i = From(outline.Min(p => p.X)); i <= To(outline.Max(p => p.X)); i++)
            {
                var p = new Point(-OutpostGround.Baked + (i + 0.5) * step, -OutpostGround.Baked + (j + 0.5) * step);
                var d = double.MaxValue;
                for (var k = 0; k < outline.Count; k++) d = Math.Min(d, Plan.DistanceTo(outline[k], outline[(k + 1) % outline.Count], p));
                if (outline.Count > 2 && Plan.Inside(outline, p)) d = 0;
                if (d > reach) continue;
                var v = value(d);
                map[j * size + i] = add ? 1 - (1 - map[j * size + i]) * (1 - v) : Math.Max(map[j * size + i], v);
            }
        }

        static double Fall(double d, double reach) => Math.Pow(1 - Math.Clamp(d / reach, 0, 1), 2.2);

        foreach (var prop in site.Props)
        {
            var reach = 0.5 + 0.55 * Math.Min(prop.Height, 3);
            Mark(shut, Plan.Corners(prop.Centre, prop.Width, prop.Depth, prop.TurnDegrees), reach, d => (float)(0.75 * Fall(d, reach)), true);
        }
        foreach (var wall in site.Walls.Where(w => w.Foot == 0 && w.Matter is Matter.Solid && w.Height > 0.9 && w.Building is null))
            Mark(shut, new[] { wall.A, wall.B }, 1.2, d => (float)(0.6 * Fall(d, 1.2)), true);
        foreach (var building in site.Buildings) Mark(shut, building.Outline, 2.2, d => (float)(0.8 * Fall(d, 2.2)), true);
        foreach (var door in site.Doors) Mark(tread, new[] { door.A, door.B }, 3.2, d => (float)(0.9 * Fall(d, 3.2)), true);
        foreach (var round in site.Places.Where(p => p.Kind == PlaceKind.Patrol).GroupBy(p => p.Group))
        {
            var stops = round.ToList();
            for (var i = 0; i < stops.Count; i++) Mark(tread, new[] { stops[i].At, stops[(i + 1) % stops.Count].At }, 1.1, d => (float)(0.45 * Fall(d, 1.1)), false);
        }

        // Where vehicles have been driven: from the gate to where each of them stands, and round by the pad.
        var wheels = new float[size * size];
        foreach (var drive in Drives)
        {
            var path = Curve(drive);
            for (var i = 0; i + 1 < path.Count; i++)
            {
                double dx = path[i + 1].X - path[i].X, dz = path[i + 1].Z - path[i].Z, l = Math.Sqrt(dx * dx + dz * dz);
                foreach (var side in new[] { -0.82, 0.82 })
                {
                    Point a = new(path[i].X - dz / l * side, path[i].Z + dx / l * side), b = new(path[i + 1].X - dz / l * side, path[i + 1].Z + dx / l * side);
                    Mark(wheels, new[] { a, b }, 0.34, d => (float)Math.Clamp(1.5 - d / 0.2, 0, 1), false);
                }
            }
        }

        var bytes = new byte[size * size * 3];
        for (var i = 0; i < shut.Length; i++)
        {
            bytes[i * 3] = (byte)(shut[i] * 255);
            bytes[i * 3 + 1] = (byte)(tread[i] * 255);
            bytes[i * 3 + 2] = (byte)(wheels[i] * 255);
        }
        var image = Image.CreateFromData(size, size, false, Image.Format.Rgb8, bytes);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static readonly Point[][] Drives =
    {
        new Point[] { new(5, 31), new(4.6, 24), new(6.5, 16), new(10.5, 15.4), new(14.4, 17.4), new(17.8, 15.6) },
        new Point[] { new(5, 30), new(4.4, 22), new(1, 17), new(-4.5, 16.6), new(-7.0, 19.2) },
        new Point[] { new(4.8, 26), new(5.4, 17), new(9, 8.5), new(14.5, 2.5), new(20.4, 1.6), new(26, -1), new(31, -3) },
        new Point[] { new(4.4, 20), new(-1.4, 10.4), new(-8, 8.6), new(-12.4, 3), new(-15.4, -6), new(-15.4, -11.8) },
        new Point[] { new(20, 1.6), new(26.6, -4), new(29.4, -11.4), new(30.4, -18), new(26, -20), new(20, -19.6) },
    };

    private static List<Point> Curve(Point[] c)
    {
        var points = new List<Point>();
        for (var i = 0; i + 1 < c.Length; i++)
        {
            Point p0 = c[Math.Max(i - 1, 0)], p1 = c[i], p2 = c[i + 1], p3 = c[Math.Min(i + 2, c.Length - 1)];
            var steps = Math.Max(2, (int)p1.DistanceTo(p2));
            for (var s = 0; s < steps; s++) points.Add(new Point(At(p0.X, p1.X, p2.X, p3.X, (double)s / steps), At(p0.Z, p1.Z, p2.Z, p3.Z, (double)s / steps)));
        }
        points.Add(c[^1]);
        return points;
        static double At(double a, double b, double c, double d, double t) => 0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);
    }

    // Stone and scrub ----------------------------------------------------------------------------------------------------------------

    /// <summary>The boulders that are cover, all in one mesh. Each fills the box the rules give it.</summary>
    private static MeshInstance3D Boulders(Site site, Material material)
    {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var c = new List<Color>();
        var idx = new List<int>();
        foreach (var rock in site.Props.Where(p => p.Look == "rock"))
        {
            var seed = rock.Id.Aggregate(17, (h, ch) => h * 31 + ch) & 0xffff;
            var at = new Vector3((float)rock.Centre.X, (float)site.Ground.Height(rock.Centre.X, rock.Centre.Z), (float)rock.Centre.Z);
            var frame = new Transform3D(new Basis(Vector3.Up, -Mathf.DegToRad((float)rock.TurnDegrees)), at);
            Boulder(seed, new Vector3((float)rock.Width, (float)rock.Height, (float)rock.Depth), 16, 14, frame, v, n, c, idx);
        }
        return new MeshInstance3D { Name = "boulders", Mesh = Mesh(v.ToArray(), n.ToArray(), c.ToArray(), idx.ToArray(), material) };
    }

    /// <summary>
    /// A cube blown into a pillow and then sliced by planes at random, which is how stone breaks: flat faces, sharp arrises, no two alike.
    /// </summary>
    private static void Boulder(int seed, Vector3 size, int cuts, int grid, Transform3D frame, List<Vector3> v, List<Vector3> n, List<Color> c, List<int> idx)
    {
        var rng = new Random(seed);
        var planes = new List<(Vector3 N, float D)>();
        for (var i = 0; i < cuts; i++)
        {
            var a = (float)rng.NextDouble() * Mathf.Tau;
            var y = (float)rng.NextDouble() * 1.5f - 0.35f;
            planes.Add((new Vector3(Mathf.Cos(a), y, Mathf.Sin(a)).Normalized(), 0.62f + 0.34f * (float)rng.NextDouble()));
        }
        // Beds: a couple of ledges round it.
        var ledges = Enumerable.Range(0, 3).Select(_ => (float)rng.NextDouble() * 1.4f - 0.5f).ToArray();

        Vector3 Shape(Vector3 d)
        {
            var p = d;
            foreach (var (pn, pd) in planes)
            {
                var over = p.Dot(pn) - pd;
                if (over > 0) p -= pn * over * 0.94f;
            }
            foreach (var ledge in ledges) if (p.Y > ledge) p = new Vector3(p.X * 0.90f, p.Y, p.Z * 0.90f);
            return p;
        }

        // Shaped first in a cube two metres across, then fitted to its box so that what is cover is what is seen.
        var points = new Vector3[6 * (grid + 1) * (grid + 1)];
        for (var f = 0; f < 6; f++)
        for (var j = 0; j <= grid; j++)
        for (var i = 0; i <= grid; i++)
        {
            float a = 2f * i / grid - 1, b = 2f * j / grid - 1;
            var q = f switch { 0 => new Vector3(1, a, b), 1 => new Vector3(-1, a, b), 2 => new Vector3(a, 1, b), 3 => new Vector3(a, -1, b), 4 => new Vector3(a, b, 1), _ => new Vector3(a, b, -1) };
            points[(f * (grid + 1) + j) * (grid + 1) + i] = Shape(q.Lerp(q.Normalized() * 1.32f, 0.62f));
        }
        Vector3 lo = Vector3.One * 9, hi = -lo;
        foreach (var p in points) (lo, hi) = (lo.Min(p), hi.Max(p));
        for (var i = 0; i < points.Length; i++)
        {
            var q = (points[i] - lo) / (hi - lo);
            points[i] = new Vector3((q.X - 0.5f) * size.X * 1.06f, (q.Y - 0.14f) / 0.86f * size.Y, (q.Z - 0.5f) * size.Z * 1.06f);
        }

        // Shaded from each point's own surroundings, sharper than smooth: half the face, half the average.
        for (var f = 0; f < 6; f++)
        for (var j = 0; j < grid; j++)
        for (var i = 0; i < grid; i++)
        {
            int k = (f * (grid + 1) + j) * (grid + 1) + i;
            Vector3 a = points[k], b = points[k + 1], d = points[k + grid + 1], e = points[k + grid + 2];
            Add(a, b, e);
            Add(a, e, d);
        }

        void Add(Vector3 a, Vector3 b, Vector3 d)
        {
            var m = (b - a).Cross(d - a);
            if (m.LengthSquared() < 1e-10f) return;
            m = m.Normalized();
            var middle = (a + b + d) / 3f - new Vector3(0, size.Y * 0.4f, 0);
            if (m.Dot(middle) < 0) m = -m;
            var first = v.Count;
            foreach (var p in new[] { a, b, d })
            {
                var round = (new Vector3(p.X / size.X, (p.Y - size.Y * 0.4f) / size.Y, p.Z / size.Z)).Normalized();
                v.Add(frame * p);
                n.Add((frame.Basis * (m * 0.93f + round * 0.07f)).Normalized());
                c.Add(new Color(1, Mathf.Clamp(p.Y / size.Y, 0f, 1f) * 0.7f + 0.1f, 0));
            }
            var turn = (v[first + 2] - v[first]).Cross(v[first + 1] - v[first]).Dot(frame.Basis * m);
            idx.AddRange(turn >= 0 ? new[] { first, first + 1, first + 2 } : new[] { first, first + 2, first + 1 });
        }
    }

    /// <summary>Loose stones and dry scrub, thick in the open and thin in the yard, where they would be mistaken for something.</summary>
    private static void Scatter(Node3D into, Site site, Paints paints)
    {
        var rng = new Random(5);
        var noise = new Hexcom.Rules.Noise(77);
        var boxes = site.Props.Select(p => (p.Centre, Radius: Math.Sqrt(p.Width * p.Width + p.Depth * p.Depth) / 2)).ToArray();

        var stones = Enumerable.Range(0, 3).Select(_ => new List<Transform3D>()).ToArray();
        for (var i = 0; i < 7000; i++)
        {
            var p = new Point(rng.NextDouble() * 180 - 90, rng.NextDouble() * 170 - 85);
            double shelf = OutpostGround.ShelfDistance(p), wash = OutpostGround.WashDistance(p), road = OutpostGround.RoadDistance(p);
            if (road < 0.3 || shelf < 0.2 || OutpostGround.PavedDistance(p) < 0.5) continue;
            var near = boxes.Where(b => b.Radius > 1.2).Select(b => b.Centre.DistanceTo(p) - b.Radius).DefaultIfEmpty(9).Min();
            var want = 0.10 + (wash < 3.4 ? 0.65 : 0) + (near < 1.6 ? 0.45 : 0) + Math.Max(0, noise.Fbm(p.X / 16, p.Z / 16, 2)) * 0.9;
            if (rng.NextDouble() > want || near < 0) continue;
            var s = 0.08f + (wash < 3.4 ? 0.42f : 0.30f) * (float)Math.Pow(rng.NextDouble(), 3.2);
            var basis = new Basis(Vector3.Up, (float)rng.NextDouble() * Mathf.Tau).Scaled(new Vector3(s * 1.3f, s * (0.6f + 0.4f * (float)rng.NextDouble()), s));
            stones[i % 3].Add(new Transform3D(basis, Ground(site, p, -0.12f * s)));
        }
        for (var k = 0; k < 3; k++)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var c = new List<Color>();
            var idx = new List<int>();
            Boulder(900 + k, new Vector3(2, 1.6f, 2), 9, 3, Transform3D.Identity, v, n, c, idx);
            into.AddChild(Many($"stones_{k}", Mesh(v.ToArray(), n.ToArray(), c.ToArray(), idx.ToArray(), paints.Ground), stones[k], null, 90));
        }

        var tufts = new List<Transform3D>();
        var shades = new List<Color>();
        for (var i = 0; i < 26000; i++)
        {
            var p = new Point(rng.NextDouble() * 180 - 90, rng.NextDouble() * 170 - 85);
            double shelf = OutpostGround.ShelfDistance(p), wash = OutpostGround.WashDistance(p);
            if (OutpostGround.RoadDistance(p) < 0.4 || shelf < -1.2 || OutpostGround.PavedDistance(p) < 0.4 || wash < 1.4) continue;
            var want = (noise.Fbm(p.X / 13 + 4, p.Z / 13, 3) - 0.02) * 2.6 * Math.Clamp((shelf + 1.2) / 5, 0.12, 1);
            if (rng.NextDouble() > want || boxes.Any(b => b.Centre.DistanceTo(p) < b.Radius * 0.9)) continue;
            var s = 0.65f + 0.85f * (float)rng.NextDouble();
            tufts.Add(new Transform3D(new Basis(Vector3.Up, (float)rng.NextDouble() * Mathf.Tau).Scaled(new Vector3(s, s * (0.7f + 0.5f * (float)rng.NextDouble()), s)), Ground(site, p, -0.02f)));
            var t = (float)rng.NextDouble();
            // Blue-green where Earth would be straw, a few gone to violet; dull, since bright means a lamp or a sign here.
            shades.Add(new Color(0.33f, 0.47f, 0.48f).Lerp(new Color(0.46f, 0.52f, 0.46f), t * t).Lerp(new Color(0.52f, 0.36f, 0.52f), rng.NextDouble() < 0.16 ? 0.85f : 0f));
        }
        into.AddChild(Many("scrub", Tuft(paints.Scrub), tufts, shades, 75));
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

    /// <summary>What grows here: nine fleshy leaves curling up out of one root, pale at the tips. Nothing like grass.</summary>
    private static ArrayMesh Tuft(Material material)
    {
        var rng = new Random(3);
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var c = new List<Color>();
        var idx = new List<int>();
        for (var i = 0; i < 9; i++)
        {
            var a = Mathf.Tau * i / 9 + (float)rng.NextDouble() * 0.4f;
            float reach = 0.20f + 0.14f * (float)rng.NextDouble(), tall = 0.17f + 0.20f * (float)rng.NextDouble();
            Vector3 d = new(Mathf.Cos(a), 0, Mathf.Sin(a)), side = new(-d.Z, 0, d.X), root = d * 0.03f;
            // Out low, up, and in again at the tip.
            (Vector3 At, float Wide, float Shade)[] leaf = { (root, 0.022f, 0.42f), (root + d * reach * 0.85f + Vector3.Up * tall * 0.38f, 0.050f, 0.75f), (root + d * reach + Vector3.Up * tall * 0.82f, 0.034f, 1.05f), (root + d * reach * 0.72f + Vector3.Up * tall * 1.08f, 0.006f, 1.5f) };
            var k = v.Count;
            foreach (var (at, wide, shade) in leaf)
                foreach (var s in new[] { -1f, 1f })
                {
                    v.Add(at + side * wide * s);
                    n.Add((Vector3.Up + d * 0.35f).Normalized());
                    c.Add(new Color(shade, shade, shade));
                }
            for (var q = 0; q < 6; q += 2) idx.AddRange(new[] { k + q, k + q + 1, k + q + 2, k + q + 1, k + q + 3, k + q + 2 });
        }
        return Mesh(v.ToArray(), n.ToArray(), c.ToArray(), idx.ToArray(), material);
    }
}
