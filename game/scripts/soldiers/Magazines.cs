using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// The magazine of a weapon as a thing of its own. The weapons are made in one piece, so it is cut out of them here: what lies below the edge of the well and
/// between its front and its back. Above the cut it goes on a little, as far as it sat in the well, and the well is dark inside.
/// </summary>
internal sealed class Magazine
{
    /// <summary>Where it is cut, in the weapon's space: the well's edge; its front and back there, and how far either goes back for every metre down.</summary>
    private readonly record struct Cut(float Top, float Front, float Back, float FrontLeans, float BackLeans, float Low, float Half);

    private static readonly Dictionary<WeaponKind, Cut> Cuts = new()
    {
        [WeaponKind.SquadRifle] = new(0.010f, 0.050f, 0.1655f, 0.42f, 0.36f, -0.060f, 0.013f),
        [WeaponKind.GuardRifle] = new(0.020f, -0.175f, -0.1015f, 0.02f, -0.09f, -0.124f, 0.013f),
        [WeaponKind.KineticRifle] = new(0.010f, -0.135f, -0.0695f, -0.17f, -0.12f, -0.165f, 0.013f),
        [WeaponKind.Smg] = new(0.025f, -0.125f, -0.0795f, 0.11f, 0.11f, -0.150f, 0.011f),
        [WeaponKind.AutoRifle] = new(0.006f, -0.195f, -0.0785f, 0, 0, -0.112f, 0.030f),
        [WeaponKind.MarksmanRifle] = new(0.0185f, -0.172f, -0.0980f, 0, 0, -0.075f, 0.014f),
    };

    private static readonly Dictionary<WeaponKind, Magazine?> Made = new();

    /// <summary>The weapon without it, and itself, both in the weapon's space.</summary>
    public required Mesh Without { get; init; }
    public required Mesh Itself { get; init; }
    /// <summary>The middle of what shows of it, half its breadth, and the way it comes out.</summary>
    public required Vector3 Middle { get; init; }
    public required float Half { get; init; }
    public required Vector3 Down { get; init; }

    /// <summary>Null for a weapon that has none to change, or that is only drawn with boxes.</summary>
    public static Magazine? Of(WeaponSpec weapon, Mesh gun)
    {
        if (Made.TryGetValue(weapon.Kind, out Magazine? made)) return made;
        return Made[weapon.Kind] = gun is ArrayMesh mesh && Cuts.TryGetValue(weapon.Kind, out Cut cut) && mesh.GetSurfaceCount() > 0 && mesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Normal].VariantType != Variant.Type.Nil ? Take(mesh, cut) : null;
    }

    private static Magazine Take(ArrayMesh gun, Cut c)
    {
        // Inside is where all three are negative.
        (Vector3 N, float D)[] planes =
        {
            (Vector3.Up, c.Top),
            (new Vector3(0, -c.FrontLeans, -1), -(c.Front + c.FrontLeans * c.Top)),
            (new Vector3(0, c.BackLeans, 1), c.Back + c.BackLeans * c.Top),
        };
        Godot.Collections.Array from = gun.SurfaceGetArrays(0);
        int count = from[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length;
        // Every corner as one row of numbers, whatever there is in the list.
        var parts = new List<(int Which, Variant.Type Kind, int Each, float[] All)>();
        for (int i = 0; i < (int)Mesh.ArrayType.Max; i++)
        {
            if (i == (int)Mesh.ArrayType.Index || from[i].VariantType == Variant.Type.Nil) continue;
            float[]? all = from[i].VariantType switch
            {
                Variant.Type.PackedVector3Array => from[i].AsVector3Array().SelectMany(v => new[] { v.X, v.Y, v.Z }).ToArray(),
                Variant.Type.PackedVector2Array => from[i].AsVector2Array().SelectMany(v => new[] { v.X, v.Y }).ToArray(),
                Variant.Type.PackedColorArray => from[i].AsColorArray().SelectMany(v => new[] { v.R, v.G, v.B, v.A }).ToArray(),
                Variant.Type.PackedFloat32Array => from[i].AsFloat32Array(),
                _ => null,
            };
            if (all != null) parts.Add((i, from[i].VariantType, all.Length / count, all));
        }

        int wide = parts.Sum(p => p.Each), place = parts.TakeWhile(p => p.Which != (int)Mesh.ArrayType.Vertex).Sum(p => p.Each);
        float[] row(int i) => parts.SelectMany(p => p.All.Skip(i * p.Each).Take(p.Each)).ToArray();
        var rows = Enumerable.Range(0, count).Select(row).ToArray();
        int[] index = from[(int)Mesh.ArrayType.Index].AsInt32Array();
        List<float[]> rest = new(), own = new();
        float off(float[] r, int plane) => planes[plane].N.Dot(new Vector3(r[place], r[place + 1], r[place + 2])) - planes[plane].D;
        for (int t = 0; t < index.Length; t += 3)
        {
            var inside = new List<float[]> { rows[index[t]], rows[index[t + 1]], rows[index[t + 2]] };
            for (int k = 0; k < planes.Length && inside.Count > 0; k++)
            {
                List<float[]> beyond = new(), within = new();
                for (int i = 0; i < inside.Count; i++)
                {
                    float[] a = inside[i], b = inside[(i + 1) % inside.Count];
                    float da = off(a, k), db = off(b, k);
                    (da > 0 ? beyond : within).Add(a);
                    if (da > 0 == db > 0) continue;
                    float share = da / (da - db);
                    var mid = new float[wide];
                    for (int j = 0; j < wide; j++) mid[j] = a[j] + (b[j] - a[j]) * share;
                    beyond.Add(mid); within.Add(mid);
                }

                Fan(beyond, rest);
                inside = within;
            }

            Fan(inside, own);
        }

        static void Fan(List<float[]> corners, List<float[]> to)
        {
            for (int i = 2; i < corners.Count; i++) { to.Add(corners[0]); to.Add(corners[i - 1]); to.Add(corners[i]); }
        }

        ArrayMesh mesh(List<float[]> corners)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            int at = 0;
            foreach ((int which, Variant.Type kind, int each, _) in parts)
            {
                int first = at;
                arrays[which] = kind switch
                {
                    Variant.Type.PackedVector3Array => corners.Select(r => new Vector3(r[first], r[first + 1], r[first + 2])).ToArray(),
                    Variant.Type.PackedVector2Array => corners.Select(r => new Vector2(r[first], r[first + 1])).ToArray(),
                    Variant.Type.PackedColorArray => corners.Select(r => new Color(r[first], r[first + 1], r[first + 2], r[first + 3])).ToArray(),
                    _ => corners.SelectMany(r => r.Skip(first).Take(each)).ToArray(),
                };
                at += each;
            }

            var made = new ArrayMesh();
            made.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null, Hands.Threads(arrays));
            made.SurfaceSetMaterial(0, gun.SurfaceGetMaterial(0));
            return made;
        }

        float low(float y, float at, float leans) => at + leans * (c.Top - y);
        // How far it really reaches, front and back, just under the edge.
        float[] near = own.Where(r => r[place + 1] > c.Top - 0.02f).Select(r => r[place + 2]).DefaultIfEmpty((c.Front + c.Back) / 2).ToArray();
        float front = near.Min(), back = near.Max(), half = (c.Top + c.Low) / 2;
        ArrayMesh left = mesh(rest), itself = mesh(own);
        var dark = new StandardMaterial3D { AlbedoColor = new Color(0.012f, 0.012f, 0.013f), Roughness = 0.9f };
        var steel = new StandardMaterial3D { AlbedoColor = new Color(0.10f, 0.10f, 0.105f), Roughness = 0.45f, Metallic = 0.6f };
        // The well, seen from below.
        Box(left, new Vector3(0, c.Top + 0.006f, (front + back) / 2), new Vector3(c.Half * 2 - 0.002f, 0.010f, back - front - 0.002f), dark);
        // What sat in it, and the uppermost round.
        Box(itself, new Vector3(0, c.Top + 0.013f, (front + back) / 2), new Vector3(c.Half * 2 - 0.005f, 0.030f, back - front - 0.007f), steel);
        Box(itself, new Vector3(0, c.Top + 0.030f, (front + back) / 2 - 0.004f), new Vector3(0.009f, 0.007f, (back - front) * 0.8f), new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.40f, 0.18f), Roughness = 0.35f, Metallic = 0.8f });
        float leans = (c.FrontLeans + c.BackLeans) / 2;
        return new Magazine
        {
            Without = left, Itself = itself, Half = c.Half, Down = new Vector3(0, -1, leans).Normalized(),
            Middle = new(0, half, (low(half, front, c.FrontLeans) + low(half, back, c.BackLeans)) / 2),
        };
    }

    private static void Box(ArrayMesh to, Vector3 at, Vector3 size, Material material)
    {
        var st = new SurfaceTool();
        st.AppendFrom(new BoxMesh { Size = size }, 0, new Transform3D(Basis.Identity, at));
        st.Commit(to);
        to.SurfaceSetMaterial(to.GetSurfaceCount() - 1, material);
    }
}

/// <summary>An empty magazine on its way to the ground, and there. The oldest are gone when there are too many.</summary>
public partial class SpentMagazine : MeshInstance3D
{
    private const int Most = 24;
    private static readonly Queue<SpentMagazine> There = new();
    private Vector3 _speed, _spin, _lies;
    private float _floor, _half;
    private bool _down;

    internal static void Fall(Soldier s, MeshInstance3D like, Magazine what, Vector3 speed)
    {
        if (s.GetParent() is not { } room || !s.IsVisibleInTree()) return;
        Transform3D at = like.GlobalTransform;
        Vector3 middle = at * what.Middle;
        var m = new SpentMagazine
        {
            Name = "SpentMagazine", Mesh = what.Itself, Layers = like.Layers, TopLevel = true,
            _speed = speed, _spin = new(3.1f, 1.7f, -5.3f), _half = what.Half, _floor = s.FloorAt(middle), _lies = what.Middle,
        };
        m.SetSurfaceOverrideMaterial(0, like.GetSurfaceOverrideMaterial(0));
        room.AddChild(m);
        m.GlobalTransform = at;
        while (There.Count >= Most) { SpentMagazine old = There.Dequeue(); if (IsInstanceValid(old)) old.QueueFree(); }
        There.Enqueue(m);
    }

    public override void _Process(double delta)
    {
        if (_down) { SetProcess(false); return; }
        float dt = Mathf.Min((float)delta, 0.05f);
        _speed.Y -= 9.81f * dt;
        Vector3 middle = GlobalTransform * _lies + _speed * dt;
        Basis turn = new Basis(Quaternion.FromEuler(_spin * dt)) * GlobalBasis;
        if (middle.Y < _floor + 0.05f)
        {
            // On one of its flat sides, and a hand's breadth further.
            Vector3 side = turn.X.Y > 0 ? turn.X : -turn.X;
            Vector3 axis = side.Cross(Vector3.Up);
            float off = side.AngleTo(Vector3.Up);
            if (axis.LengthSquared() > 1e-6f) turn = new Basis(axis.Normalized(), Mathf.Min(off, 14 * dt)) * turn;
            _speed = new(_speed.X * 0.86f, 0, _speed.Z * 0.86f); _spin *= 0.8f;
            middle.Y = Mathf.Max(_floor + Mathf.Lerp(_half, 0.045f, Mathf.Sin(Mathf.Min(off, 1.5f))), middle.Y);
            _down = off < 0.02f && _speed.LengthSquared() < 0.01f;
        }

        turn = turn.Orthonormalized();
        GlobalTransform = new Transform3D(turn, middle - turn * _lies);
    }
}
