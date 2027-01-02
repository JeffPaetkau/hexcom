using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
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

    /// <summary>
    /// How the land lies, and where every stone, tuft and bush lies on it: a second or two of sums and nothing of the engine's, so any thread may do it, early. What it gives back is
    /// for the one thread that puts the outpost together; the engine does not bear two of them handling the same material for the first time.
    /// </summary>
    public static Action<Node3D, Paints> Strew(Site site)
    {
        var land = Task.Run(() => Land(site));
        var litter = Task.Run(() => Litter.Scatter(site));
        var underfoot = Task.Run(() => Underfoot.Scatter(site));
        var stones = Scatter(site);
        return Lay(land) + stones + litter.Result + underfoot.Result;
    }

    public static void Build(Node3D into, Site site, Paints paints, Action<Node3D, Paints> strewn)
    {
        var material = paints.Ground;
        material.SetShaderParameter("colour_map", GD.Load<Texture2D>("res://assets/site/ground_colour.jpg"));
        material.SetShaderParameter("mask_map", GD.Load<Texture2D>("res://assets/site/ground_masks.png"));
        material.SetShaderParameter("reach", (float)OutpostGround.Baked);

        strewn(into, paints);
    }

    /// <summary>One sheet of the land, as sums: nothing of the engine's yet.</summary>
    private sealed record Sheet(string Name, Vector3[] V, Vector3[] N, Color[] C, int[] I);

    private static Sheet[] Land(Site site)
    {
        var places = new List<(float X, float Z, float Cell, int Quads)>();
        void Ring(float inner, float outer, float cell, int quads)
        {
            var size = cell * quads;
            for (var x = -outer; x < outer - 1; x += size)
            for (var z = -outer; z < outer - 1; z += size)
                if (x < -inner - 1 || x + size > inner + 1 || z < -inner - 1 || z + size > inner + 1) places.Add((x, z, cell, quads));
        }

        var reach = (float)OutpostGround.Baked;
        Ring(0, reach, (float)OutpostGround.Cell, Quads);

        // The country beyond, coarser with distance. A patch is half as wide as the hole inside its ring, so that they begin and end at its edge, or a second sheet of land would lie
        // over the first, to be paid for in every pixel and to show through floors.
        Ring(reach, 576, 6, (int)(reach / 6));
        Ring(576, 2880, 48, 6);

        var lee = Lee(site);
        var made = new Sheet[places.Count];
        Parallel.For(0, made.Length, k => made[k] = Fitted(site, places[k].X, places[k].Z, places[k].Cell, places[k].Quads, lee));
        return made;
    }

    private static Action<Node3D, Paints> Lay(Task<Sheet[]> land) => (into, paints) =>
    {
        foreach (var sheet in land.Result)
            into.AddChild(new MeshInstance3D { Name = sheet.Name, Mesh = Mesh(sheet.V, sheet.N, sheet.C, sheet.I, paints.Ground), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    };

    /// <summary>A plain needs few triangles and a wall of rock many, or its ledges are lost: as many as the land there is rough, and as it is near.</summary>
    private static Sheet Fitted(Site site, float x0, float z0, float cell, int quads, Func<Vector3, float> lee)
    {
        float side = cell * quads, low = float.MaxValue, high = float.MinValue;
        if (cell > OutpostGround.Cell)
        {
            for (var j = 0; j <= 6; j++)
            for (var i = 0; i <= 6; i++)
            {
                var y = (float)site.Ground.Height(x0 + side * i / 6, z0 + side * j / 6);
                (low, high) = (Math.Min(low, y), Math.Max(high, y));
            }
            var finer = high - low < 13 ? 1 : cell < 10 ? new Vector2(x0 + side / 2, z0 + side / 2).Length() < 330 ? 3 : 2 : new Vector2(x0 + side / 2, z0 + side / 2).Length() < 1300 ? 4 : 2;
            (cell, quads) = (cell / finer, quads * finer);
        }
        var sheet = Patch(site, x0, z0, cell, quads);
        if (high > 12) for (var k = 0; k < sheet.V.Length; k++) sheet.C[k] = new Color(lee(sheet.V[k]), 0, 0);
        return sheet;
    }

    /// <summary>
    /// How far a spot up on the rock lies in the shade of rock behind it: the sun's own shadows end a hundred and thirty metres out, and without any a ledge under a wall
    /// is lit through the wall. Only for what is up there: that a mesa ought to shade half the field is nobody's business.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static Func<Vector3, float> Lee(Site site)
    {
        const float wide = 640, step = 8;
        const int n = (int)(2 * wide / step) + 1;
        var high = new float[n * n];
        Parallel.For(0, n, j => { for (var i = 0; i < n; i++) high[j * n + i] = (float)site.Ground.Height(i * step - wide, j * step - wide); });
        var sun = SiteView.ToSun;
        var way = new Vector2(sun.X, sun.Z).Normalized();
        var rise = sun.Y / new Vector2(sun.X, sun.Z).Length();
        return [MethodImpl(MethodImplOptions.AggressiveOptimization)] (p) =>
        {
            var up = Mathf.SmoothStep(10f, 18f, p.Y);
            if (up <= 0) return 0;
            var over = -9f;
            for (var t = 9f; t < 260 && p.Y + rise * t < 105; t += 5 + t * 0.12f)
            {
                float u = (p.X + way.X * t + wide) / step, v = (p.Z + way.Y * t + wide) / step;
                if (u < 0 || v < 0 || u >= n - 1 || v >= n - 1) break;
                int i = (int)u, j = (int)v, k = j * n + i;
                (u, v) = (u - i, v - j);
                over = Math.Max(over, (high[k] * (1 - u) + high[k + 1] * u) * (1 - v) + (high[k + n] * (1 - u) + high[k + n + 1] * u) * v - p.Y - rise * t);
            }
            return up * Mathf.SmoothStep(-4.5f, 0f, over);
        };
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static Sheet Patch(Site site, float x0, float z0, float cell, int quads)
    {
        var n = quads + 1;
        var v = new Vector3[n * n + 8 * quads];
        var nor = new Vector3[v.Length];
        var col = new Color[v.Length];
        Array.Fill(col, Colors.Black);
        // Heights with a border of one, so that slopes are had from the same numbers.
        var w = n + 2;
        var h = new float[w * w];
        for (var j = 0; j < w; j++)
        for (var i = 0; i < w; i++) h[j * w + i] = (float)site.Ground.Height(x0 + (i - 1) * cell, z0 + (j - 1) * cell);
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
            idx.Add(a); idx.Add(b); idx.Add(c); idx.Add(b); idx.Add(d); idx.Add(c);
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

        return new Sheet($"ground_{x0}_{z0}_{cell}", v, nor, col, idx.ToArray());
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

    private sealed class Lump
    {
        public readonly List<Vector3> V = new(), N = new();
        public readonly List<Vector2> Uv = new(), Uv2 = new();
        public readonly List<int> I = new();
        public ArrayMesh Mesh(Material material)
        {
            var a = new Godot.Collections.Array();
            a.Resize((int)Godot.Mesh.ArrayType.Max);
            a[(int)Godot.Mesh.ArrayType.Vertex] = V.ToArray();
            a[(int)Godot.Mesh.ArrayType.Normal] = N.ToArray();
            a[(int)Godot.Mesh.ArrayType.TexUV] = Uv.ToArray();
            a[(int)Godot.Mesh.ArrayType.TexUV2] = Uv2.ToArray();
            a[(int)Godot.Mesh.ArrayType.Index] = I.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, a);
            mesh.SurfaceSetMaterial(0, material);
            return mesh;
        }
    }

    /// <summary>Loose stones, dry grass and a few low bushes. The grass stands where the painted ground says it does.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static Action<Node3D, Paints> Scatter(Site site)
    {
        var rng = new Random(5);
        var noise = new Hexcom.Rules.Noise(77);
        var boxes = site.Props.Select(p => (p.Centre, Radius: Math.Sqrt(p.Width * p.Width + p.Depth * p.Depth) / 2)).ToArray();
        // How far off the nearest thing or wall is matters only close to one: further away any number does that is large enough.
        var around = new Nearby<(Point Centre, double Radius)>(boxes, b => (b.Centre, b.Radius, b.Radius), 1.35);
        var walls = new Nearby<Wall>(site.Walls.Where(w => w.Foot == 0), w => (new Point((w.A.X + w.B.X) / 2, (w.A.Z + w.B.Z) / 2), Math.Abs(w.A.X - w.B.X) / 2, Math.Abs(w.A.Z - w.B.Z) / 2), 0.95);
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        double Near(Point p, double least = 0)
        {
            var best = 9.0;
            foreach (var b in around.At(p)) if (b.Radius > least) best = Math.Min(best, b.Centre.DistanceTo(p) - b.Radius);
            return best;
        }
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        double Wall(Point p)
        {
            var best = 9.0;
            foreach (var w in walls.At(p)) best = Math.Min(best, Plan.DistanceTo(w.A, w.B, p));
            return best;
        }

        var stones = Enumerable.Range(0, 4).Select(_ => new List<Transform3D>()).ToArray();
        for (var i = 0; i < 9000; i++)
        {
            var p = new Point(rng.NextDouble() * 180 - 90, rng.NextDouble() * 170 - 85);
            double shelf = OutpostGround.ShelfDistance(p), wash = OutpostGround.WashDistance(p), road = OutpostGround.RoadDistance(p);
            if (road < 0.3 || shelf < 0.2 && (road < 1.2 || shelf > -3.5 && rng.NextDouble() < 0.6 || rng.NextDouble() < 0.82) || OutpostGround.PavedDistance(p) < 0.5) continue;
            var near = Near(p, 1.2);
            var want = 0.10 + (wash < 3.4 ? 0.65 : 0) + (near < 1.3 ? 1.1 : 0) + Math.Max(0, noise.Fbm(p.X / 16, p.Z / 16, 2) + 0.6 * noise.Fbm(p.X / 3.5, p.Z / 3.5, 2)) * 1.2 - 0.06;
            if (rng.NextDouble() > want || near < 0) continue;
            var s = 0.07f + (shelf < 0.2 ? 0.10f : wash < 3.4 ? 0.42f : 0.30f) * (float)Math.Pow(rng.NextDouble(), 3.8);
            var basis = new Basis(Vector3.Up, (float)rng.NextDouble() * Mathf.Tau).Scaled(new Vector3(s * 1.3f, s * (0.6f + 0.4f * (float)rng.NextDouble()), s));
            stones[i % 4].Add(new Transform3D(basis, Ground(site, p, -0.26f * s)));
        }
        // What has come off a boulder in a thousand winters lies at the foot of it, thickest close in.
        foreach (var rock in site.Props.Where(p => p.Look == "rock"))
            for (var i = 0; i < 46; i++)
            {
                double a = rng.NextDouble() * Math.Tau, off = 1.0 + 0.55 * rng.NextDouble() * rng.NextDouble();
                var p = Plan.ToWorld(rock.Centre, rock.TurnDegrees, Math.Cos(a) * rock.Width / 2 * off, Math.Sin(a) * rock.Depth / 2 * off);
                var s = 0.05f + 0.27f * (float)Math.Pow(rng.NextDouble(), 3.2);
                stones[i % 4].Add(new Transform3D(new Basis(Vector3.Up, (float)rng.NextDouble() * Mathf.Tau).Scaled(new Vector3(s * 1.3f, s * (0.6f + 0.4f * (float)rng.NextDouble()), s)), Ground(site, p, -0.32f * s)));
            }

        // In squares, so that what the camera does not see is not drawn.
        const int square = 32;
        var beds = new Dictionary<(int, int), (List<Transform3D> At, List<Color> Shade)>();
        // The same tufts again in smaller squares, for as long as the camera is near enough to count the blades.
        const int close = 12;
        var beside = new Dictionary<(int, int), (List<Transform3D> At, List<Color> Shade)>();
        for (var i = 0; i < 125000; i++)
        {
            var p = new Point(rng.NextDouble() * 190 - 95, rng.NextDouble() * 190 - 95);
            var near = Near(p);
            var wall = Wall(p);
            if (near < -0.1 || wall < 0.25) continue;
            // The dear question, how thick the grass is, is put only where the answer can still matter: it is never more than one.
            double chance = rng.NextDouble(), most = 0.35 + 2.2 * Math.Max(0, noise.Fbm(p.X / 2.3 + 90, p.Z / 2.3, 3) + 0.12);
            if (chance > most - 0.07 || chance > GroundPaint.Grass(p, Math.Max(1 - near / 0.55, 1 - wall / 0.9)) * most - 0.07 || site.Buildings.Any(b => Plan.Inside(b.Outline, p))) continue;
            var within = OutpostGround.ShelfDistance(p) < 0;
            var s = (within ? 0.40f : 0.45f) + 1.15f * (float)(rng.NextDouble() * rng.NextDouble());
            var key = ((int)Math.Floor(p.X / square), (int)Math.Floor(p.Z / square));
            if (!beds.TryGetValue(key, out var bed)) beds[key] = bed = (new(), new());
            var stand = new Transform3D(new Basis(Vector3.Up, (float)rng.NextDouble() * Mathf.Tau).Scaled(new Vector3(s, s * (0.65f + 0.5f * (float)rng.NextDouble()), s)), Ground(site, p, -0.02f));
            var t = (float)rng.NextDouble();
            var hay = new Color(0.50f, 0.455f, 0.365f).Lerp(new Color(0.39f, 0.345f, 0.275f), t);
            var shade = hay.Lerp(new Color(0.395f, 0.385f, 0.285f), (float)Math.Clamp(noise.Fbm(p.X / 17, p.Z / 17, 2) * 1.4 + 0.15 + (within ? 0.2 : 0), 0, 0.75));
            bed.At.Add(stand);
            bed.Shade.Add(shade);
            var by = ((int)Math.Floor(p.X / close), (int)Math.Floor(p.Z / close));
            if (!beside.TryGetValue(by, out var patch)) beside[by] = patch = (new(), new());
            patch.At.Add(stand);
            patch.Shade.Add(shade);
        }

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
            leaves.Add(new Color(0.355f, 0.35f, 0.285f).Lerp(new Color(0.45f, 0.405f, 0.325f), (float)rng.NextDouble()));
        }
        return (into, paints) =>
        {
            for (var k = 0; k < stones.Length; k++)
            {
                var kit = new Kit { Floor = -1 };
                kit.Scan("rock-" + "abcd"[k], new Vector3(0, -0.55f, 0), new Vector3(2, 1.5f, 2), 0, new Color(0.57f, 0.565f, 0.55f));
                var stone = kit.Build(paints.Outside, paints.Decals, true);
                foreach (var bed in stones[k].GroupBy(s => (X: Mathf.FloorToInt(s.Origin.X / square), Z: Mathf.FloorToInt(s.Origin.Z / square)))) into.AddChild(Many($"stones_{k}_{bed.Key.X}_{bed.Key.Z}", stone, bed.ToList(), null, 90));
            }
            var tuft = Grass.Tuft(3, 13, 2, 0.42f, 0.08f, 0.014f, 0.9f);
            tuft.SurfaceSetMaterial(0, paints.Scrub);
            foreach (var ((x, z), bed) in beds) into.AddChild(Many($"scrub_{x}_{z}", tuft, bed.At, bed.Shade, 70));
            var blades = Grass.Tuft(3, 28, 4, 0.42f, 0.085f, 0.0068f, 0.9f);
            blades.SurfaceSetMaterial(0, paints.ScrubNear);
            foreach (var ((x, z), bed) in beside)
            {
                var many = Many($"scrub_beside{x}_{z}", blades, bed.At, bed.Shade, 0);
                many.VisibilityRangeEnd = Grass.Near + close * 0.75f;
                into.AddChild(many);
            }
            into.AddChild(Many("scrub_bushes", Bush(paints.Scrub), bushes, leaves, 110));
        };
    }

    private static Vector3 Ground(Site site, Point p, float lift) => new((float)p.X, (float)site.Ground.Height(p.X, p.Z) + lift, (float)p.Z);

    private static MultiMeshInstance3D Many(string name, Mesh mesh, List<Transform3D> at, List<Color>? colours, float seen)
    {
        return new MultiMeshInstance3D { Name = name, Multimesh = Litter.Copies(mesh, at, colours), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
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
                made.Uv.Add(new Vector2((i % 8 + 0.5f) / 8, 0.3f + 0.3f * (made.V.Count % 4) / 4));
                made.Uv2.Add(new Vector2(shade, 1));
            }
            made.I.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
        }
        return made.Mesh(material);
    }
}
