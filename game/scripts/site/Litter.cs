using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// What a soldier sees at his feet and a commander does not: pebbles, weeds, dry stalks, scraps and cable ends, in relief, and the tar in the joints
/// of the slabs. It gathers where nobody sweeps or drives: at the feet of walls, of the wire and of rocks.
/// </summary>
/// <remarks>All of it is ankle high. Nothing here may be taken for cover, and it is gone at 25 metres, so play height pays nothing for it.</remarks>
internal static class Litter
{
    private const float Seen = 25f;
    /// <summary>Squares this wide are drawn or not drawn as one, metres.</summary>
    private const int Bed = 12;

    /// <returns>What is left to be done when the lying is worked out, by the thread that puts the outpost together.</returns>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static Action<Node3D, Paints> Scatter(Site site)
    {
        var rng = new Random(23);
        var noise = new Hexcom.Rules.Noise(78);
        // Whatever is further off than this does not gather anything, so how far off it is need not be known.
        const double reach = 0.9;
        var boxes = new Nearby<Prop>(site.Props.Where(p => !site.Buildings.Any(b => Plan.Inside(b.Outline, p.Centre))), p => { var far = Math.Sqrt(p.Width * p.Width + p.Depth * p.Depth) / 2; return (p.Centre, far, far); }, reach);
        var walls = new Nearby<Wall>(site.Walls.Where(w => w.Foot == 0), w => (new Point((w.A.X + w.B.X) / 2, (w.A.Z + w.B.Z) / 2), Math.Abs(w.A.X - w.B.X) / 2 + w.Thickness, Math.Abs(w.A.Z - w.B.Z) / 2 + w.Thickness), reach);
        var lanes = GroundPaint.Lanes();
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        double Beside(Point p)
        {
            var best = 9.0;
            foreach (var q in boxes.At(p))
            {
                var (u, v) = Plan.ToLocal(q.Centre, q.TurnDegrees, p);
                double a = Math.Abs(u) - q.Width / 2, b = Math.Abs(v) - q.Depth / 2;
                best = Math.Min(best, a < 0 && b < 0 ? -1 : Math.Sqrt(Math.Max(a, 0) * Math.Max(a, 0) + Math.Max(b, 0) * Math.Max(b, 0)));
            }
            foreach (var w in walls.At(p)) best = Math.Min(best, Plan.DistanceTo(w.A, w.B, p) - w.Thickness / 2);
            return best;
        }

        var pebbles = new Beds();
        var weeds = new Beds();
        var stalks = new Beds();
        var scraps = Enumerable.Range(0, Scraps).Select(_ => new List<Transform3D>()).ToArray();
        for (var i = 0; i < 115000; i++)
        {
            var p = new Point(rng.NextDouble() * 116 - 48, rng.NextDouble() * 92 - 46);
            if (site.Buildings.Any(b => Plan.Inside(b.Outline, p))) continue;
            double beside = Beside(p), paved = OutpostGround.PavedDistance(p), shelf = OutpostGround.ShelfDistance(p), broad = noise.Fbm(p.X / 5, p.Z / 5, 3);
            if (beside < 0.03) continue;
            double foot = Math.Clamp(1.15 - beside / 0.75, 0, 1), rim = paved < 0 ? Math.Clamp(1 + paved / 0.7, 0, 1) : 0;
            // On the concrete nothing asks after the ways.
            var lane = paved < 0 ? 0 : lanes(p);
            var open = paved < 0 ? 0.02 + 0.35 * rim : lane > 0.5 ? 0.05 : 0.20 + 0.45 * Math.Max(0, broad) + 0.35 * Math.Clamp(1 - Math.Abs(lane - 0.3) / 0.2, 0, 1);
            // In patches, where water or a wheel left them, with nothing between.
            double Patch() => Math.Clamp((noise.Fbm(p.X / 1.7 + 40, p.Z / 1.7, 3) + 0.5 * broad - 0.02) / 0.22, 0, 1);
            double most = Math.Max(open * 0.85, foot * (0.75 + broad)), chance = rng.NextDouble();
            if (chance < most && chance < most * (0.03 + 0.97 * Patch()))
                pebbles.Add(site, p, 0.50f + 0.95f * (float)(rng.NextDouble() * rng.NextDouble()), rng, new Color(0.50f, 0.465f, 0.41f).Lerp(new Color(0.40f, 0.36f, 0.31f), (float)rng.NextDouble()));
            if (paved > 0 && rng.NextDouble() < 0.5 * foot * (0.4 + 1.6 * Math.Max(0, broad + 0.15)) + (shelf > -2 && lane < 0.3 ? 0.03 : 0.004))
                weeds.Add(site, p, 0.45f + 0.6f * (float)rng.NextDouble(), rng, new Color(0.355f, 0.365f, 0.265f).Lerp(new Color(0.45f, 0.405f, 0.30f), (float)rng.NextDouble()));
            if (paved > 0 && rng.NextDouble() < 0.42 * foot * (0.3 + 1.8 * Math.Max(0, broad + 0.1)) + (shelf > -1 && lane < 0.3 ? 0.05 * Math.Max(0, broad) : 0))
                stalks.Add(site, p, 0.65f + 0.7f * (float)rng.NextDouble(), rng, new Color(0.60f, 0.53f, 0.40f).Lerp(new Color(0.46f, 0.40f, 0.31f), (float)rng.NextDouble()));
            if (shelf < 0 && rng.NextDouble() < 0.030 * foot + 0.0012) scraps[rng.Next(Scraps)].Add(Lie(site, p, 0.85f + 0.4f * (float)rng.NextDouble(), rng));
        }
        var seams = Seams(site, noise, rng, weeds);
        return (into, paints) =>
        {
            var tar = (ShaderMaterial)paints.Litter.Duplicate();
            tar.SetShaderParameter("gone", 100000f);
            into.AddChild(new MeshInstance3D { Name = "litter_tar", Mesh = seams.Mesh(), MaterialOverride = tar, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            pebbles.Into(into, "litter_pebbles", Pebbles(), paints.Pebble);
            weeds.Into(into, "litter_weeds", Grass.Tuft(6, 26, 4, 0.10f, 0.055f, 0.0042f, 1.25f), paints.ScrubNear);
            stalks.Into(into, "litter_stalks", Stalk(), paints.Litter);
            for (var k = 0; k < Scraps; k++)
            {
                var kit = new Kit { Floor = -1 };
                Scrap(kit, k);
                into.AddChild(Many($"litter_scrap_{k}", kit.Build(paints.Outside, paints.Decals), scraps[k], null, 45));
            }
        };
    }

    private static Transform3D Lie(Site site, Point p, float size, Random rng)
    {
        float x = (float)p.X, z = (float)p.Z, h = (float)site.Ground.Height(x, z);
        var up = new Vector3((float)(site.Ground.Height(x - 0.3, z) - site.Ground.Height(x + 0.3, z)), 0.6f, (float)(site.Ground.Height(x, z - 0.3) - site.Ground.Height(x, z + 0.3))).Normalized();
        var side = up.Cross(Vector3.Forward).Normalized();
        return new Transform3D(new Basis(side, up, side.Cross(up)) * new Basis(Vector3.Up, (float)rng.NextDouble() * Mathf.Tau).Scaled(Vector3.One * size), new Vector3(x, h, z));
    }

    /// <summary>Many of one thing, by the square they lie in.</summary>
    private sealed class Beds
    {
        private readonly Dictionary<(int, int), (List<Transform3D> At, List<Color> Shade)> _all = new();

        public void Add(Site site, Point p, float size, Random rng, Color shade)
        {
            var key = ((int)Math.Floor(p.X / Bed), (int)Math.Floor(p.Z / Bed));
            if (!_all.TryGetValue(key, out var bed)) _all[key] = bed = (new(), new());
            bed.At.Add(Lie(site, p, size, rng));
            bed.Shade.Add(shade);
        }

        public void Into(Node3D into, string name, Mesh mesh, Material material)
        {
            foreach (var ((x, z), bed) in _all)
            {
                var many = Many($"{name}_{x}_{z}", mesh, bed.At, bed.Shade, Seen + Bed * 0.75f);
                many.MaterialOverride = material;
                into.AddChild(many);
            }
        }
    }

    private static MultiMeshInstance3D Many(string name, Mesh mesh, List<Transform3D> at, List<Color>? shade, float seen)
    {
        return new MultiMeshInstance3D { Name = name, Multimesh = Copies(mesh, at, shade), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = seen };
    }

    /// <summary>
    /// The copies are handed over in one piece: told one by one from another thread, a hundred thousand of them pile up for the thread that draws,
    /// and the picture stands still for over a second.
    /// </summary>
    public static MultiMesh Copies(Mesh mesh, List<Transform3D> at, List<Color>? shade)
    {
        var one = mesh.GetAabb();
        return Copies(mesh, Pack(at, shade, Mathf.Max(one.Position.Length(), one.End.Length())));
    }

    public static MultiMesh Copies(Mesh mesh, Packed all)
    {
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = all.Shaded, Mesh = mesh, InstanceCount = all.Count };
        if (all.Count == 0) return many;
        many.Buffer = all.Numbers;
        many.CustomAabb = all.Box;
        return many;
    }

    /// <summary>Copies as the renderer wants them told, without anything of the engine's: this can be done on any thread, before there is a mesh.</summary>
    public sealed record Packed(int Count, bool Shaded, float[] Numbers, Aabb Box);

    /// <param name="reach">How far the thing goes from its own middle at its own size. How far all of them reach is told as well: to ask the renderer afterwards costs a whole
    /// frame each time from another thread, and there are two hundred of these.</param>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static Packed Pack(List<Transform3D> at, List<Color>? shade, float reach)
    {
        var each = shade is null ? 12 : 16;
        var all = new float[at.Count * each];
        float x0 = float.MaxValue, y0 = x0, z0 = x0, x1 = float.MinValue, y1 = x1, z1 = x1, most = 0;
        for (var i = 0; i < at.Count; i++)
        {
            var t = at[i];
            var (x, y, z, o, k) = (t.Basis.X, t.Basis.Y, t.Basis.Z, t.Origin, i * each);
            (all[k], all[k + 1], all[k + 2], all[k + 3]) = (x.X, y.X, z.X, o.X);
            (all[k + 4], all[k + 5], all[k + 6], all[k + 7]) = (x.Y, y.Y, z.Y, o.Y);
            (all[k + 8], all[k + 9], all[k + 10], all[k + 11]) = (x.Z, y.Z, z.Z, o.Z);
            if (shade is not null) { var c = shade[i]; (all[k + 12], all[k + 13], all[k + 14], all[k + 15]) = (c.R, c.G, c.B, c.A); }
            (x0, y0, z0) = (Math.Min(x0, o.X), Math.Min(y0, o.Y), Math.Min(z0, o.Z));
            (x1, y1, z1) = (Math.Max(x1, o.X), Math.Max(y1, o.Y), Math.Max(z1, o.Z));
            most = Math.Max(most, x.X * x.X + x.Y * x.Y + x.Z * x.Z + y.X * y.X + y.Y * y.Y + y.Z * y.Z + z.X * z.X + z.Y * z.Y + z.Z * z.Z);
        }
        var r = reach * MathF.Sqrt(most);
        return new Packed(at.Count, shade is not null, all, at.Count == 0 ? default : new Aabb(x0 - r, y0 - r, z0 - r, x1 - x0 + 2 * r, y1 - y0 + 2 * r, z1 - z0 + 2 * r));
    }

    // The things ------------------------------------------------------------------------------------------------------------------------------

    private sealed class Shape
    {
        private readonly List<Vector3> _v = new(), _n = new();
        private readonly List<Color> _c = new();

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 n, float sa, float sb, float sc)
        {
            // Clockwise is outwards; the wrong way round a stone is lit from inside and looks like a hole.
            if ((b - a).Cross(c - a).Dot(n) > 0) (b, c, sb, sc) = (c, b, sc, sb);
            foreach (var (p, s) in new[] { (a, sa), (b, sb), (c, sc) }) { _v.Add(p); _n.Add(n); _c.Add(new Color(s, s, s)); }
        }

        public ArrayMesh Mesh()
        {
            var a = new Godot.Collections.Array();
            a.Resize((int)Godot.Mesh.ArrayType.Max);
            a[(int)Godot.Mesh.ArrayType.Vertex] = _v.ToArray();
            a[(int)Godot.Mesh.ArrayType.Normal] = _n.ToArray();
            a[(int)Godot.Mesh.ArrayType.Color] = _c.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, a);
            return mesh;
        }
    }

    /// <summary>A handful of scanned stones, two as long as a thumb and the rest smaller, each sunk to its waist or deeper.</summary>
    private static ArrayMesh Pebbles()
    {
        var rng = new Random(4);
        float R() => (float)rng.NextDouble();
        List<Vector3> v = new(), n = new();
        List<float> t = new();
        List<Vector2> uv = new(), uv2 = new();
        var index = new List<int>();
        for (var s = 0; s < 6; s++)
        {
            var scan = Scans.Of("pebble-" + "abcde"[(s * 2 + 1) % 5]);
            float size = (s < 2 ? 0.055f + 0.040f * R() : 0.020f + 0.024f * R()) / scan.Size.X, a = R() * Mathf.Tau, off = 0.24f * Mathf.Sqrt(R()), tone = 0.80f + 0.35f * R();
            var turn = new Basis(Vector3.Up, R() * Mathf.Tau) * new Basis(Vector3.Right, 0.5f * (R() - 0.5f)) * Basis.FromScale(new Vector3(1, 0.85f, 1) * size);
            var tall = scan.Size.Y * size * 0.85f;
            var at = new Vector3(Mathf.Cos(a) * off, -tall * (0.28f + 0.20f * R()), Mathf.Sin(a) * off);
            var first = v.Count;
            for (var i = 0; i < scan.V.Length; i++)
            {
                v.Add(at + turn * scan.V[i]);
                n.Add((turn * scan.N[i]).Normalized());
                var along = (turn * new Vector3(scan.T[i * 4], scan.T[i * 4 + 1], scan.T[i * 4 + 2])).Normalized();
                t.AddRange(new[] { along.X, along.Y, along.Z, scan.T[i * 4 + 3] });
                uv.Add(scan.Uv[i]);
                uv2.Add(new Vector2(tone, Mathf.Clamp(v[^1].Y / (tall * 0.45f), 0, 1)));
            }
            index.AddRange(scan.I.Select(i => i + first));
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = v.ToArray();
        arrays[(int)Godot.Mesh.ArrayType.Normal] = n.ToArray();
        arrays[(int)Godot.Mesh.ArrayType.Tangent] = t.ToArray();
        arrays[(int)Godot.Mesh.ArrayType.TexUV] = uv.ToArray();
        arrays[(int)Godot.Mesh.ArrayType.TexUV2] = uv2.ToArray();
        arrays[(int)Godot.Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>Last year's thistle and dock: a few stiff stalks with what is left of the heads.</summary>
    private static ArrayMesh Stalk()
    {
        var rng = new Random(8);
        var made = new Shape();
        float R() => (float)rng.NextDouble();
        for (var i = 0; i < 8; i++)
        {
            float a = R() * Mathf.Tau, h = 0.16f + 0.26f * R(), lean = 0.10f + 0.5f * R(), tone = 0.8f + 0.35f * R();
            Vector3 d = new(Mathf.Cos(a), 0, Mathf.Sin(a)), foot = d * 0.03f * R(), top = foot + d * h * lean + Vector3.Up * h;
            foreach (var turn in new[] { a, a + 1.57f })
            {
                Vector3 s = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)) * 0.0018f, n = new Vector3(-Mathf.Sin(turn), 0.6f, Mathf.Cos(turn)).Normalized();
                made.Tri(foot - s, foot + s, top, n, tone * 0.5f, tone * 0.5f, tone);
                made.Tri(foot + s, top + s * 0.7f, top, n, tone * 0.5f, tone, tone);
                // What is left of the seed, husk by husk up the last of the stem, and a twig half way.
                var stem = (top - foot).Normalized();
                for (var q = 0; q < 6; q++)
                {
                    var from = top - stem * (0.008f * q - 0.004f);
                    var out_ = (s.Normalized() * (q % 2 == 0 ? 1 : -1) + stem * 1.4f).Normalized();
                    made.Tri(from, from + stem * 0.007f, from + out_ * (0.009f + 0.005f * R()), n, tone * 0.6f, tone * 0.75f, tone * (0.7f + 0.4f * R()));
                }
                var fork = foot.Lerp(top, 0.45f + 0.3f * R());
                var end = fork + new Vector3(R() - 0.5f, 0.55f, R() - 0.5f) * 0.14f;
                made.Tri(fork - s * 0.6f, fork + s * 0.6f, end, n, tone * 0.8f, tone * 0.8f, tone);
            }
        }
        return made.Mesh();
    }

    private const int Scraps = 8;

    /// <summary>What drops off lorries and out of pockets, none of it bigger than a boot.</summary>
    private static void Scrap(Kit k, int which)
    {
        Vector3 P(float x, float y, float z) => new(x, y, z);
        switch (which)
        {
            case 0:     // the end of a cable, cut and left
                k.Pipe(new[] { P(-0.42f, 0.012f, 0.05f), P(-0.15f, 0.014f, -0.12f), P(0.10f, 0.03f, 0.06f), P(0.02f, 0.014f, 0.24f), P(-0.16f, 0.014f, 0.16f), P(-0.05f, 0.026f, -0.02f), P(0.34f, 0.014f, -0.10f) }, 0.010f, Paints.Rubber, 0.08f, 5);
                k.Bar(P(0.34f, 0.014f, -0.10f), P(0.385f, 0.018f, -0.115f), 0.005f, new Finish(Stuff.Dark, new Color(0.46f, 0.33f, 0.22f), 0.5f, 0.6f), 5);
                break;
            case 1:     // a drinks can, trodden on
                k.Push(new Transform3D(new Basis(Vector3.Right, 1.45f), P(0, 0.024f, 0)));
                k.Lathe(new Vector2[] { new(0, 0), new(0.026f, 0.002f), new(0.032f, 0.012f), new(0.024f, 0.045f), new(0.031f, 0.075f), new(0.025f, 0.092f), new(0, 0.090f) }, Paints.Steel.Darker(0.9f), 9);
                k.Pop();
                break;
            case 2:     // steel strapping off a pallet
                k.Pipe(new[] { P(-0.5f, 0.006f, 0), P(-0.2f, 0.05f, 0.10f), P(0.05f, 0.006f, 0.02f), P(0.25f, 0.09f, -0.12f), P(0.46f, 0.008f, -0.02f) }, 0.005f, Paints.Iron, 0.12f, 4);
                break;
            case 3:     // splinters
                for (var i = 0; i < 4; i++) { k.Push(P(-0.12f + 0.09f * i, 0.012f, 0.05f * (i % 2)), i * 47 + 12); k.Box(Vector3.Zero, P(0.16f + 0.07f * (i % 3), 0.018f, 0.028f), new Finish(Stuff.Cast, new Color(0.46f, 0.39f, 0.30f), 0.95f), 0.003f); k.Pop(); }
                break;
            case 4:     // paper, wet and dried again
                k.Net(new[,] { { P(-0.10f, 0.012f, -0.14f), P(-0.09f, 0.03f, 0), P(-0.11f, 0.008f, 0.13f) }, { P(0.01f, 0.004f, -0.15f), P(0, 0.014f, 0.01f), P(0.01f, 0.035f, 0.14f) }, { P(0.10f, 0.03f, -0.13f), P(0.11f, 0.006f, 0.01f), P(0.09f, 0.015f, 0.15f) } }, new Finish(Stuff.Cloth, new Color(0.56f, 0.54f, 0.48f), 0.95f), P(0, -1, 0));
                break;
            case 5:     // broken concrete
                foreach (var (x, z, s, a) in new[] { (0f, 0f, 0.085f, 20f), (0.13f, 0.06f, 0.05f, 70f), (-0.09f, 0.12f, 0.04f, 130f), (0.05f, -0.13f, 0.032f, 200f) }) k.Scan("rock-" + "abcd"[(int)(a / 60) % 4], P(x, -0.01f, z), P(s * 2, s * 1.2f, s * 1.6f), a, new Color(0.62f, 0.62f, 0.62f));
                break;
            case 6:     // a bracket and its bolts
                k.Push(P(0, 0.01f, 0), 30);
                k.Box(P(0, 0, 0), P(0.20f, 0.008f, 0.05f), Paints.Iron, 0.002f);
                k.Box(P(0.10f, 0.03f, 0), P(0.008f, 0.07f, 0.05f), Paints.Iron, 0.002f);
                k.Pop();
                foreach (var (x, z) in new[] { (0.16f, 0.10f), (-0.12f, 0.14f), (0.05f, -0.12f) }) k.Bar(P(x, 0.01f, z), P(x + 0.045f, 0.01f, z + 0.02f), 0.007f, Paints.Iron, 6);
                break;
            default:    // a rag
                k.Net(new[,] { { P(-0.17f, 0.01f, -0.09f), P(-0.13f, 0.045f, 0.02f), P(-0.15f, 0.01f, 0.12f) }, { P(-0.02f, 0.05f, -0.12f), P(0.01f, 0.025f, 0), P(0.02f, 0.055f, 0.10f) }, { P(0.14f, 0.008f, -0.07f), P(0.17f, 0.04f, 0.03f), P(0.13f, 0.01f, 0.13f) } }, Paints.Blanket.Darker(0.8f), P(0, -1, 0));
                break;
        }
    }

    /// <summary>Tar poured along the joints of the slabs, thick here and gone there; where it has gone there are weeds.</summary>
    private static Shape Seams(Site site, Hexcom.Rules.Noise noise, Random rng, Beds weeds)
    {
        var made = new Shape();
        foreach (var grid in GroundPaint.Grids)
            for (var line = -8; line <= 8; line++)
                foreach (var cross in new[] { false, true })
                {
                    Vector3? was = null;
                    var half = 0f;
                    var shade = 0.23f;
                    for (var m = -32.0; m <= 32; m += 0.09)
                    {
                        var on = line * grid.Bay + 0.022 * noise.Fbm(m * 1.9, line * 3.1, 3);
                        var p = cross ? grid.At(m, on) : grid.At(on, m);
                        var fill = noise.Fbm(p.X / 1.1 + 60, p.Z / 1.1, 2);
                        if (!grid.Has(p) || site.Buildings.Any(b => Plan.Inside(b.Outline, p))) { was = null; continue; }
                        // Where the tar has gone there is a crack with earth in it, and that is where things grow.
                        var bare = fill < -0.16;
                        if (bare && rng.NextDouble() < 0.10) weeds.Add(site, p, 0.35f + 0.5f * (float)rng.NextDouble(), rng, new Color(0.36f, 0.365f, 0.26f).Lerp(new Color(0.46f, 0.41f, 0.30f), (float)rng.NextDouble()));
                        var wide = bare ? 0.0055f : 0.007f + 0.024f * (float)Math.Clamp(fill + 0.12 + 0.5 * noise.Sample(p.X * 5, p.Z * 5), 0, 0.6);
                        var at = new Vector3((float)p.X, (float)site.Ground.Height(p.X, p.Z) + 0.008f, (float)p.Z);
                        if (was is { } a)
                        {
                            var s = (at - a).Cross(Vector3.Up).Normalized();
                            made.Tri(a - s * half, at - s * wide, at + s * wide, Vector3.Up, shade, shade, shade);
                            made.Tri(a - s * half, at + s * wide, a + s * half, Vector3.Up, shade, shade, shade);
                        }
                        (was, half, shade) = (at, wide, bare ? 0.29f : 0.23f);
                    }
                }
        return made;
    }
}
