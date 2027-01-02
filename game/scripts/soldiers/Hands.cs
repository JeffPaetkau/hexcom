using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// Fingers: how they close round the rifle, lie loose, and pull a trigger. The skeleton of <see cref="Rig"/> has one bone for all four; fifteen more to a hand are
/// added behind its own, and the glove, made as it was closed round something, is hung on them when a man is loaded. The poses are fitted to the rifles' own
/// surfaces and are kept in <c>hand.json</c>.
/// </summary>
internal sealed class Hands
{
    public const int PerHand = 15;

    /// <summary>How the fingers lie on one weapon, against the wrist, thumb to little finger and root to tip.</summary>
    private sealed record Hold(Quaternion[] Left, Quaternion[] Right, Quaternion[] Press);

    private sealed record Table(Vector3[][] Joints, Quaternion[][] Baked, Quaternion[][] Loose, Dictionary<string, Hold> Holds, (Vector3 At, (int Bone, float Part)[] On)[] Glove);

    private static readonly Lazy<Table> Known = new(Read);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Mesh, Mesh> Fitted = new();

    private readonly Hold _hold;
    private readonly float[] _open = { -1, -1 };
    private float _press = -1;
    private bool _round;

    public Hands(WeaponSpec weapon) => _hold = Data.Holds.GetValueOrDefault(weapon.Fingers) ?? Data.Holds["service_rifle"];

    private static Table Data => Known.Value;

    /// <summary>His right hand is round something like a ball: the forefinger lies on it as its neighbour does, and not on a trigger.</summary>
    public bool Round { get; set; }

    /// <summary>One finger bone against the wrist. Open is 0 on the weapon, half is a hand that hangs, 1 is flat.</summary>
    public Quaternion Turn(int side, int bone, float open, float press)
    {
        if (side == 1 && Round && bone is >= 3 and < 6) bone += 3;
        if (side == 1 && Round && bone >= 12) bone -= 3;
        Quaternion on = (side == 0 ? _hold.Left : _hold.Right)[bone];
        if (side == 1 && press > 0) on = on.Slerp(_hold.Press[bone], press);
        open = Mathf.Clamp(open, 0, 1);
        return open < 0.5f ? on.Slerp(Data.Loose[side][bone], open * 2) : Data.Loose[side][bone].Slerp(Quaternion.Identity, open * 2 - 1);
    }

    /// <summary>Fifteen bones on each hand of a skeleton that has <see cref="Rig"/>'s.</summary>
    public static void Grow(Skeleton3D skeleton, Skin skin)
    {
        for (int side = 0; side < 2; side++)
        for (int i = 0; i < PerHand; i++)
        {
            int bone = Bone(side, i), hand = side == 0 ? Rig.HandL : Rig.HandR, up = i % 3 == 0 ? hand : bone - 1;
            Vector3 at = Data.Joints[side][i], off = at - (i % 3 == 0 ? Rig.Rest[hand] : Data.Joints[side][i - 1]);
            skeleton.AddBone($"Finger{i / 3 + 1}_{i % 3 + 1}_{(side == 0 ? 'L' : 'R')}");
            skeleton.SetBoneParent(bone, up);
            skeleton.SetBoneRest(bone, new Transform3D(Basis.Identity, off));
            skeleton.SetBonePosePosition(bone, off);
            // The glove was made closed, so that is where these bones have done nothing to it yet.
            skin.AddBind(bone, new Transform3D(new Basis(Data.Baked[side][i]), Closed(side)[i]).AffineInverse());
        }
    }

    public void Write(Skeleton3D skeleton, float left, float right, float press)
    {
        for (int side = 0; side < 2; side++)
        {
            float open = side == 0 ? left : right;
            if (side == 1 && Round != _round) { _round = Round; _open[1] = -1; }
            if (Mathf.Abs(open - _open[side]) < 0.002f && (side == 0 || Mathf.Abs(press - _press) < 0.002f)) continue;
            _open[side] = open;
            if (side == 1) _press = press;
            for (int i = 0; i < PerHand; i += 3)
            {
                Quaternion a = Turn(side, i, open, press), b = Turn(side, i + 1, open, press), c = Turn(side, i + 2, open, press);
                skeleton.SetBonePoseRotation(Bone(side, i), a);
                skeleton.SetBonePoseRotation(Bone(side, i + 1), (a.Inverse() * b).Normalized());
                skeleton.SetBonePoseRotation(Bone(side, i + 2), (b.Inverse() * c).Normalized());
            }
        }
    }

    private static int Bone(int side, int i) => Rig.Count + side * PerHand + i;

    /// <summary>For checks: the joints of the right hand's fingers when it is open so far, thumb to little finger and root to tip, the tips after each, from the middle of the palm.</summary>
    internal Vector3[] Fingers(float open)
    {
        var at = new Vector3[20];
        Transform3D palm = Rig.PalmR.AffineInverse();
        for (int f = 0; f < 5; f++)
        {
            Vector3 p = Data.Joints[1][f * 3];
            for (int k = 0; k < 4; k++)
            {
                at[f * 4 + k] = palm * p;
                if (k == 3) break;
                int i = f * 3 + k;
                p += Turn(1, i, open, 0) * (k < 2 ? Data.Joints[1][i + 1] - Data.Joints[1][i] : (Data.Joints[1][i] - Data.Joints[1][i - 1]) * 0.85f);
            }
        }

        return at;
    }

    private static readonly Vector3[]?[] ClosedAt = new Vector3[2][];

    /// <summary>Where the joints are in the hand the glove was made on.</summary>
    private static Vector3[] Closed(int side)
    {
        if (ClosedAt[side] is { } known) return known;
        var at = new Vector3[PerHand];
        for (int i = 0; i < PerHand; i++) at[i] = i % 3 == 0 ? Data.Joints[side][i] : at[i - 1] + Data.Baked[side][i - 1] * (Data.Joints[side][i] - Data.Joints[side][i - 1]);
        return ClosedAt[side] = at;
    }

    /// <summary>The same man with his gloves hung on his fingers. Nothing about him moves by it.</summary>
    public static Mesh Hang(Mesh man)
    {
        if (Fitted.TryGetValue(man, out Mesh? done)) return done;
        if (man is not ArrayMesh from) return man;
        var places = new Vector3[2][];
        for (int side = 0; side < 2; side++)
        {
            Vector3[] closed = Closed(side);
            places[side] = Data.Glove.Select(g =>
            {
                Vector3 at = side == 0 ? g.At with { X = -g.At.X } : g.At, sum = at * (1 - g.On.Sum(o => o.Part));
                foreach ((int b, float part) in g.On) sum += part * (closed[b] + Data.Baked[side][b] * (at - Data.Joints[side][b]));
                return sum;
            }).ToArray();
        }

        var made = new ArrayMesh();
        for (int s = 0; s < from.GetSurfaceCount(); s++)
        {
            Godot.Collections.Array arrays = from.SurfaceGetArrays(s);
            Vector3[] v = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            int[] bones = arrays[(int)Mesh.ArrayType.Bones].AsInt32Array();
            float[] weights = arrays[(int)Mesh.ArrayType.Weights].AsFloat32Array();
            int each = v.Length == 0 ? 4 : bones.Length / v.Length;
            // Each corner is hung by itself, and the hands' are dear: a few thousand of them against every place of the glove.
            if (each > 0) System.Threading.Tasks.Parallel.For(0, v.Length, i => Hang(v[i], bones.AsSpan(i * each, each), weights.AsSpan(i * each, each), places));
            arrays[(int)Mesh.ArrayType.Bones] = bones;
            arrays[(int)Mesh.ArrayType.Weights] = weights;
            made.AddSurfaceFromArrays(from.SurfaceGetPrimitiveType(s), arrays, null, Lods(from, s, v.Length), (each == 8 ? Mesh.ArrayFormat.FlagUse8BoneWeights : 0) | Threads(arrays));
            made.SurfaceSetMaterial(s, from.SurfaceGetMaterial(s));
        }

        return Fitted[man] = made;
    }

    private static void Hang(Vector3 at, Span<int> bones, Span<float> weights, Vector3[][] places)
    {
        Span<(int Bone, float Part)> now = stackalloc (int, float)[24];
        int n = 0;
        float mine = 0;
        int side = -1;
        for (int k = 0; k < bones.Length; k++)
        {
            if (weights[k] <= 0) continue;
            if (bones[k] is Rig.HandL or Rig.FingersL or Rig.HandR or Rig.FingersR) { mine += weights[k]; side = bones[k] is Rig.HandL or Rig.FingersL ? 0 : 1; }
            else now[n++] = (bones[k], weights[k]);
        }

        if (side < 0) return;
        // As the three nearest places of the glove do, the nearer the more.
        Vector3[] glove = places[side];
        Span<int> best = stackalloc int[] { -1, -1, -1 };
        Span<float> far = stackalloc float[] { 9, 9, 9 };
        for (int g = 0; g < glove.Length; g++)
        {
            float d = glove[g].DistanceSquaredTo(at);
            for (int k = 0; k < 3; k++)
            {
                if (d >= far[k]) continue;
                for (int j = 2; j > k; j--) { far[j] = far[j - 1]; best[j] = best[j - 1]; }
                far[k] = d; best[k] = g;
                break;
            }
        }

        Span<float> part = stackalloc float[PerHand];
        part.Clear();
        float all = 0, given = 0;
        for (int k = 0; k < 3; k++) all += 1 / (far[k] + 1e-6f);
        for (int k = 0; k < 3; k++) foreach ((int b, float p) in Data.Glove[best[k]].On) part[b] += p / (far[k] + 1e-6f) / all;
        for (int b = 0; b < PerHand; b++) if (part[b] > 0.02f) { now[n++] = (Bone(side, b), part[b] * mine); given += part[b]; }
        now[n++] = (side == 0 ? Rig.HandL : Rig.HandR, Mathf.Max(0, 1 - given) * mine);
        now[..n].Sort((a, b) => b.Part.CompareTo(a.Part));
        n = Math.Min(n, bones.Length);
        float sum = 0;
        for (int k = 0; k < n; k++) sum += now[k].Part;
        for (int k = 0; k < bones.Length; k++) (bones[k], weights[k]) = k < n ? (now[k].Bone, now[k].Part / sum) : (0, 0);
    }

    /// <summary>How the threads of his cloth lie (wear.py, pattern) is a list of its own in the mesh, and has to be named again when the mesh is made anew.</summary>
    internal static Mesh.ArrayFormat Threads(Godot.Collections.Array arrays) =>
        arrays[(int)Mesh.ArrayType.Custom0].VariantType == Variant.Type.Nil ? 0 : (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);

    /// <summary>The coarser versions of a surface, for far off, which the engine does not give with the rest.</summary>
    internal static Godot.Collections.Dictionary Lods(ArrayMesh mesh, int surface, int vertices)
    {
        var lods = new Godot.Collections.Dictionary();
        Godot.Collections.Dictionary raw = RenderingServer.MeshGetSurface(mesh.GetRid(), surface);
        if (!raw.TryGetValue("lods", out Variant list)) return lods;
        foreach (Godot.Collections.Dictionary lod in list.AsGodotArray<Godot.Collections.Dictionary>())
        {
            byte[] data = lod["index_data"].AsByteArray();
            bool small = vertices <= 65536;
            var index = new int[data.Length / (small ? 2 : 4)];
            for (int i = 0; i < index.Length; i++) index[i] = small ? BitConverter.ToUInt16(data, i * 2) : BitConverter.ToInt32(data, i * 4);
            lods[lod["edge_length"]] = index;
        }

        return lods;
    }

    private static string? _told;

    /// <summary>On the main thread, before anybody is dressed on another: there the numbers are only worked through, and the engine's file is not opened.</summary>
    public static void Fetch() => _told ??= FileAccess.GetFileAsString("res://assets/soldiers/hand.json");

    private static Table Read()
    {
        Fetch();
        using JsonDocument file = JsonDocument.Parse(_told!);
        JsonElement r = file.RootElement;
        Vector3 V(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
        Quaternion[] Q(JsonElement e) => e.EnumerateArray().Select(q => new Quaternion(q[0].GetSingle(), q[1].GetSingle(), q[2].GetSingle(), q[3].GetSingle()).Normalized()).ToArray();
        Quaternion[][] Both(string name) => new[] { Q(r.GetProperty(name).GetProperty("L")), Q(r.GetProperty(name).GetProperty("R")) };
        Hold On(string name) => new(Both(name)[0], Both(name)[1], Q(r.GetProperty(name).GetProperty("press")));
        Vector3[] right = r.GetProperty("joints").EnumerateArray().Select(V).ToArray(), left = right.Select(j => j with { X = -j.X }).ToArray();
        var glove = r.GetProperty("glove").EnumerateArray().Select(e =>
        {
            float[] n = e.EnumerateArray().Select(x => x.GetSingle()).ToArray();
            return (new Vector3(n[0], n[1], n[2]), Enumerable.Range(0, (n.Length - 3) / 2).Select(i => ((int)n[3 + i * 2], n[4 + i * 2])).ToArray());
        }).ToArray();
        return new Table(new[] { left, right }, Both("baked"), Both("loose"), r.EnumerateObject().Where(o => o.Value.ValueKind == JsonValueKind.Object && o.Value.TryGetProperty("press", out _)).ToDictionary(o => o.Name, o => On(o.Name)), glove);
    }
}
