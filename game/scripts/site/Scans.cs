using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Godot;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// Scanned things (all CC0, from Poly Haven), boiled down to what a commander can see: a few hundred to a few thousand triangles each, and one square
/// of a texture array for each material. A <see cref="Kit"/> takes them in like any other part, so a yard full of them is still one draw call.
/// </summary>
/// <remarks>
/// <c>SiteDemo -- --pack folder</c> makes the three files from the folder of models. They are committed; the originals, thirty times the size, are not.
/// The shapes are kept in the assembly and read without the engine: they are asked for on another thread, and one start died there while the engine was reading them.
/// The game has to be built again to have new ones.
/// </remarks>
internal static class Scans
{
    private const string Name = "site.scans";

    /// <summary>What Stuff values above this mean: a square of the scans' own arrays.</summary>
    public const int First = 100;

    /// <summary>One scanned thing: standing on y = 0, middle at the origin, as large as life.</summary>
    public sealed record Scan(Vector3[] V, Vector3[] N, float[] T, Vector2[] Uv, byte[] Layer, int[] I, Vector3 Size);

    private static readonly Lazy<Dictionary<string, Scan>> All = new(Load);

    public static Scan Of(string id) => All.Value[id];

    private static Dictionary<string, Scan> Load()
    {
        using var file = typeof(Scans).Assembly.GetManifestResourceStream(Name) ?? throw new InvalidOperationException("The scans are not in the assembly.");
        using var whole = new MemoryStream();
        using (var packed = new BrotliStream(file, CompressionMode.Decompress)) packed.CopyTo(whole);
        whole.Position = 0;
        using var from = new BinaryReader(whole);
        T[] Many<T>() where T : struct
        {
            var many = new T[from.ReadInt32()];
            whole.ReadExactly(MemoryMarshal.AsBytes(many.AsSpan()));
            return many;
        }
        var all = new Dictionary<string, Scan>();
        for (var left = from.ReadInt32(); left > 0; left--)
            all[from.ReadString()] = new Scan(Many<Vector3>(), Many<Vector3>(), Many<float>(), Many<Vector2>(), Many<byte>(), Many<int>(), new Vector3(from.ReadSingle(), from.ReadSingle(), from.ReadSingle()));
        return all;
    }

    private static void Save(IReadOnlyDictionary<string, Scan> all, string path)
    {
        using var to = new BinaryWriter(new BrotliStream(File.Create(path), CompressionLevel.SmallestSize));
        void Many<T>(T[] many) where T : struct
        {
            to.Write(many.Length);
            to.Write(MemoryMarshal.AsBytes(many.AsSpan()));
        }
        to.Write(all.Count);
        foreach (var (id, s) in all)
        {
            to.Write(id);
            Many(s.V); Many(s.N); Many(s.T); Many(s.Uv); Many(s.Layer); Many(s.I);
            to.Write(s.Size.X); to.Write(s.Size.Y); to.Write(s.Size.Z);
        }
    }

    // Making them --------------------------------------------------------------------------------------------------------------------------

    /// <summary>A scan to take: its name here, the model, which of its nodes (by how they begin or end, all if none), and how many triangles it is worth.</summary>
    private sealed record Wanted(string Id, string Model, int Triangles, Func<string, bool>? Nodes = null);

    private static readonly Wanted[] List =
    {
        new("boulder-a", "namaqualand_boulder_02", 5000), new("boulder-b", "namaqualand_boulder_03", 5000), new("boulder-c", "namaqualand_boulder_04", 5000),
        new("boulder-d", "namaqualand_boulder_05", 5000), new("boulder-e", "namaqualand_boulder_06", 5000), new("boulder-f", "boulder_01", 5000),
        new("rock-a", "namaqualand_rocks_01", 220, n => n.EndsWith("_a")), new("rock-b", "namaqualand_rocks_01", 220, n => n.EndsWith("_b")),
        new("rock-c", "namaqualand_rocks_01", 220, n => n.EndsWith("_c")), new("rock-d", "namaqualand_rocks_01", 220, n => n.EndsWith("_d")),
        new("barrier", "concrete_road_barrier", 1100), new("barrier-tall", "concrete_road_barrier_02", 1000),
        new("crate-wood", "wooden_military_crate", 700), new("crate-old", "old_military_crate", 700, n => n.EndsWith("_a")), new("crate-tote", "plastic_crate_02", 600),
        new("ammo", "ammo_box", 500), new("jerrycan", "metal_jerrycan_green", 700), new("barrel-a", "Barrel_01", 700), new("barrel-b", "barrel_03", 700),
        new("propane", "propane_tank", 700), new("lpg", "small_lpg_tank", 900), new("generator", "portable_generator", 2500), new("compressor", "old_military_compressor", 4500),
        new("aircon", "exterior_aircon_unit", 1500, n => !n.EndsWith("rusted")), new("aircon-old", "exterior_aircon_unit", 1500, n => n.EndsWith("rusted")),
        new("power-box", "power_box_01", 900), new("utility-box", "utility_box_01", 700), new("flood", "flood_lights", 700, n => n.EndsWith("wall_light") || n.EndsWith("wall_base")),
        new("camera", "security_camera_01", 900), new("tyre", "old_tyre", 700), new("hand-truck", "hand_truck", 1600), new("tool-cart", "tool_cart", 2500),
        new("desk", "metal_office_desk", 1600), new("shelves", "steel_frame_shelves_01", 1600), new("rack", "worn_metal_rack", 1600), new("tool-chest", "metal_tool_chest", 1200),
        new("shrub-a", "shrub_02", 2600, n => n.EndsWith("_a")), new("shrub-b", "shrub_02", 2600, n => n.EndsWith("_b")), new("shrub-c", "shrub_02", 2600, n => n.EndsWith("_c")),
        new("branches", "dry_branches_medium_01", 900, n => n.EndsWith("_c")),
        new("pebble-a", "namaqualand_stones_01", 44, n => n.EndsWith("_a")), new("pebble-b", "namaqualand_stones_01", 44, n => n.EndsWith("_b")), new("pebble-c", "namaqualand_stones_01", 44, n => n.EndsWith("_c")),
        new("pebble-d", "namaqualand_stones_01", 44, n => n.EndsWith("_d")), new("pebble-e", "namaqualand_stones_01", 44, n => n.EndsWith("_e")),
    };

    /// <summary>How much of its own colour a model keeps. A red desert's stone has to lie in this soil, and stores paint has to have been out in this weather.</summary>
    private static float Keep(string model) => model switch
    {
        "wooden_military_crate" => 0.50f, "concrete_road_barrier" => 0.55f, "Barrel_01" or "barrel_03" => 0.62f, "propane_tank" or "small_lpg_tank" => 0.7f,
        _ => model.StartsWith("namaqualand") ? 1f : 0.85f,
    };

    private const int Across = 8, Side = 512;

    public static void Pack(string models, string into)
    {
        var layers = new List<(string Model, string Material)>();
        var all = new Dictionary<string, Scan>();
        foreach (var want in List)
        {
            var folder = $"{models}/{want.Model}";
            var state = new GltfState();
            var error = new GltfDocument().AppendFromFile($"{folder}/{want.Model}_2k.gltf", state);
            if (error != Error.Ok) { GD.PrintErr($"{want.Id}: {error}"); continue; }
            var nodes = state.GetNodes();
            Transform3D Whole(int k) { var t = nodes[k].Xform; for (var p = nodes[k].Parent; p >= 0; p = nodes[p].Parent) t = nodes[p].Xform * t; return t; }

            var parts = new Dictionary<string, (List<Vector3> V, List<Vector3> N, List<float> T, List<Vector2> Uv, List<int> I)>();
            for (var k = 0; k < nodes.Count; k++)
            {
                if (nodes[k].Mesh < 0) continue;
                var name = nodes[k].OriginalName.Length > 0 ? nodes[k].OriginalName : nodes[k].ResourceName;
                if (name.EndsWith("_LOD0")) name = name[..^5];
                if (want.Nodes is not null && !want.Nodes(name)) continue;
                var mesh = state.GetMeshes()[nodes[k].Mesh].Mesh;
                var at = Whole(k);
                for (var s = 0; s < mesh.GetSurfaceCount(); s++)
                {
                    var a = mesh.GetSurfaceArrays(s);
                    var material = mesh.GetSurfaceMaterial(s)?.ResourceName ?? "";
                    if (!parts.TryGetValue(material, out var part)) parts[material] = part = (new(), new(), new(), new(), new());
                    var first = part.V.Count;
                    foreach (var v in a[(int)Mesh.ArrayType.Vertex].AsVector3Array()) part.V.Add(at * v);
                    foreach (var n in a[(int)Mesh.ArrayType.Normal].AsVector3Array()) part.N.Add((at.Basis * n).Normalized());
                    var t = a[(int)Mesh.ArrayType.Tangent].AsFloat32Array();
                    for (var i = 0; i < t.Length; i += 4) { var d = (at.Basis * new Vector3(t[i], t[i + 1], t[i + 2])).Normalized(); part.T.AddRange(new[] { d.X, d.Y, d.Z, t[i + 3] }); }
                    part.Uv.AddRange(a[(int)Mesh.ArrayType.TexUV].AsVector2Array());
                    part.I.AddRange(a[(int)Mesh.ArrayType.Index].AsInt32Array().Select(i => i + first));
                }
            }
            if (parts.Count == 0) { GD.PrintErr($"{want.Id}: nothing by that name among {string.Join(", ", nodes.Select(n => n.OriginalName))}"); continue; }

            var (ov, on, ot, ouv, ol, oi) = (new List<Vector3>(), new List<Vector3>(), new List<float>(), new List<Vector2>(), new List<byte>(), new List<int>());
            var most = parts.Values.Sum(p => p.I.Count / 3);
            foreach (var (material, p) in parts)
            {
                var layer = layers.IndexOf((want.Model, material));
                if (layer < 0) { layer = layers.Count; layers.Add((want.Model, material)); }
                var index = Fewer(p.V, p.N, p.T, p.Uv, p.I, (int)((long)want.Triangles * (p.I.Count / 3) / most));
                var at = new Dictionary<int, int>();
                foreach (var i in index)
                {
                    if (!at.TryGetValue(i, out var o))
                    {
                        at[i] = o = ov.Count;
                        ov.Add(p.V[i]);
                        on.Add(p.N[i]);
                        ouv.Add(p.Uv[i]);
                        ol.Add((byte)layer);
                        for (var q = 0; q < 4; q++) ot.Add(p.T.Count > 0 ? p.T[i * 4 + q] : q == 0 ? 1 : 0);
                    }
                    oi.Add(o);
                }
            }
            Vector3 lo = ov[0], hi = ov[0];
            foreach (var v in ov) (lo, hi) = (lo.Min(v), hi.Max(v));
            var move = new Vector3((lo.X + hi.X) / 2, lo.Y, (lo.Z + hi.Z) / 2);
            all[want.Id] = new Scan(ov.Select(v => v - move).ToArray(), on.ToArray(), ot.ToArray(), ouv.ToArray(), ol.ToArray(), oi.ToArray(), hi - lo);
            state.Dispose();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GD.Print($"{want.Id}: {most} triangles to {oi.Count / 3}, {hi - lo}");
        }
        Save(all, into + "/scans.bin");

        // One square of each sheet for a material: colour with its own shade in it; then slope, roughness, metal.
        var rows = (layers.Count + Across - 1) / Across;
        var colour = Image.CreateEmpty(Across * Side, rows * Side, false, Image.Format.Rgba8);
        var surface = Image.CreateEmpty(Across * Side, rows * Side, false, Image.Format.Rgba8);
        for (var k = 0; k < layers.Count; k++)
        {
            var (model, material) = layers[k];
            using var json = JsonDocument.Parse(System.IO.File.ReadAllText($"{models}/{model}/{model}_2k.gltf"));
            var root = json.RootElement;
            var m = root.GetProperty("materials").EnumerateArray().First(e => e.GetProperty("name").GetString() == material);
            Image? Of(JsonElement from, string name)
            {
                if (!from.TryGetProperty(name, out var t)) return null;
                var uri = root.GetProperty("images")[root.GetProperty("textures")[t.GetProperty("index").GetInt32()].GetProperty("source").GetInt32()].GetProperty("uri").GetString()!;
                var i = Image.LoadFromFile($"{models}/{model}/{uri}");
                i.Convert(Image.Format.Rgba8);
                i.GenerateMipmaps();
                i.Resize(Side, Side, Image.Interpolation.Trilinear);
                return i;
            }
            var pbr = m.GetProperty("pbrMetallicRoughness");
            var c = Of(pbr, "baseColorTexture");
            var arm = Of(pbr, "metallicRoughnessTexture");
            var nor = Of(m, "normalTexture");
            GD.Print($"layer {k}: {model} {material}{(c is null ? " no colour" : "")}{(arm is null ? " no arm" : "")}{(nor is null ? " no slope" : "")}");
            var keep = Keep(model);
            int x0 = k % Across * Side, y0 = k / Across * Side;
            // One valley, one stone: every boulder is brought to the same mean before anything else is done to it.
            var stone = 0f;
            if (c is not null && (model.StartsWith("namaqualand") || model == "boulder_01"))
            {
                Vector3 sum = default;
                for (var y = 0; y < Side; y += 4) for (var x = 0; x < Side; x += 4) { var q = c.GetPixel(x, y); sum += new Vector3(q.R, q.G, q.B); }
                sum /= Side * Side / 16f;
                stone = 0.375f / (0.30f * sum.X + 0.55f * sum.Y + 0.15f * sum.Z);
            }
            for (var y = 0; y < Side; y++)
            for (var x = 0; x < Side; x++)
            {
                var q = c?.GetPixel(x, y) ?? new Color(0.3f, 0.3f, 0.3f);
                if (stone > 0)
                {
                    var l = (0.30f * q.R + 0.55f * q.G + 0.15f * q.B) * stone;
                    q = new Color(l * 1.075f * 0.8f + q.R * stone * 0.2f, l * 0.8f + q.G * stone * 0.2f, l * 0.895f * 0.8f + q.B * stone * 0.2f, q.A);
                }
                var r = arm?.GetPixel(x, y) ?? new Color(1, 0.6f, 0);
                var n = nor?.GetPixel(x, y) ?? new Color(0.5f, 0.5f, 1);
                var shade = 0.35f + 0.65f * r.R;
                var grey = 0.30f * q.R + 0.55f * q.G + 0.15f * q.B;
                q = new Color(grey + (q.R - grey) * keep, grey + (q.G - grey) * keep, grey + (q.B - grey) * keep, q.A);
                colour.SetPixel(x0 + x, y0 + y, new Color(q.R * shade, q.G * shade, q.B * shade, q.A));
                surface.SetPixel(x0 + x, y0 + y, new Color(n.R, n.G, r.G, r.B));
            }
            c?.Dispose();
            arm?.Dispose();
            nor?.Dispose();
            GC.Collect();
        }
        colour.SaveWebp(into + "/scans_colour.webp", true, 0.92f);
        surface.SaveWebp(into + "/scans_surface.webp", true, 0.94f);
        GD.Print($"{layers.Count} layers, {Across} by {rows}");
    }

    /// <summary>The same surface in about so many triangles, by the engine's own simplifier.</summary>
    private static int[] Fewer(List<Vector3> v, List<Vector3> n, List<float> t, List<Vector2> uv, List<int> i, int want)
    {
        if (i.Count / 3 <= want) return i.ToArray();
        var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = v.ToArray();
        a[(int)Mesh.ArrayType.Normal] = n.ToArray();
        if (t.Count > 0) a[(int)Mesh.ArrayType.Tangent] = t.ToArray();
        a[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        a[(int)Mesh.ArrayType.Index] = i.ToArray();
        var mesh = new ImporterMesh();
        mesh.AddSurface(Mesh.PrimitiveType.Triangles, a);
        mesh.GenerateLods(60, 60, new Godot.Collections.Array());
        var best = i.ToArray();
        for (var k = 0; k < mesh.GetSurfaceLodCount(0); k++)
        {
            var less = mesh.GetSurfaceLodIndices(0, k);
            if (Math.Abs(Math.Log((double)less.Length / 3 / want)) < Math.Abs(Math.Log((double)best.Length / 3 / want))) best = less;
        }
        return best;
    }
}
