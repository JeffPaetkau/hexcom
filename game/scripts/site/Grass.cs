using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// Dead grass by the tuft: bent blades that droop by their own weight, each wearing one of eight photographed ones (<c>site_blades.png</c>).
/// The shape is all in the mesh, so nothing is cut out by a mask, and a field of it costs no more than its triangles.
/// </summary>
internal static class Grass
{
    /// <summary>Up to here every blade is drawn as it is bent, metres; a little short of it the simple ones begin.</summary>
    public const float Near = 16f;

    /// <param name="cuts">Pieces a blade is bent in: six where a soldier kneels in it, two from afar.</param>
    /// <param name="spread">How far from the middle the outermost blades are rooted.</param>
    /// <param name="flop">How soon they give way: nothing stands like a comb, a wide mat lies almost flat.</param>
    /// <param name="shade">How far the dark reaches that a tuft stands in, for those too far off for the ground to be painted with it.</param>
    public static ArrayMesh Tuft(int seed, int blades, int cuts, float tall, float spread, float wide, float flop, float shade = 0)
    {
        var rng = new Random(seed);
        float R() => (float)rng.NextDouble();
        List<Vector3> v = new(), n = new();
        List<Vector2> uv = new(), uv2 = new();
        var index = new List<int>();
        for (var i = 0; i < blades; i++)
        {
            float a = R() * Mathf.Tau, off = spread * Mathf.Sqrt(R()), column = rng.Next(8), length = tall * (0.40f + 0.85f * R() * R() + 0.15f * R());
            // Those at the rim lean out; every one of them bows over further the longer it is.
            Vector3 root = new(Mathf.Cos(a) * off, 0, Mathf.Sin(a) * off);
            var way = a + (R() - 0.5f) * 1.9f;
            float lean = 0.10f + 0.55f * flop * off / spread + 0.25f * R(), bow = flop * (0.35f + 1.5f * R()) * (0.6f + 0.7f * length / tall), twist = (R() - 0.5f) * 1.6f, tone = 0.72f + 0.45f * R(), snapped = R() < 0.18f && cuts > 1 ? 0.55f + 0.3f * R() : 1f;
            var at = root;
            var first = v.Count;
            for (var c = 0; c <= cuts; c++)
            {
                var t = (float)c / cuts;
                var turn = way + twist * t;
                Vector3 d = new(Mathf.Cos(way), 0, Mathf.Sin(way)), side = new(-Mathf.Sin(turn), 0, Mathf.Cos(turn));
                var half = c == cuts && snapped == 1 ? 0.0002f : wide * 0.5f * (0.62f + 0.75f * t) * Mathf.Pow(1.02f - t * snapped, 0.55f);
                var up = (Vector3.Up + d * 0.45f * t).Normalized();
                foreach (var s in new[] { -1f, 1f })
                {
                    v.Add(at + side * half * s);
                    n.Add((up + side * s * 0.35f).Normalized());
                    uv.Add(new Vector2((column + 0.5f + 0.40f * s) / 8, 0.02f + 0.96f * t * snapped));
                    uv2.Add(new Vector2(tone, t));
                }
                var angle = Math.Min(lean + bow * Mathf.Pow(t + 0.5f / cuts, 1.4f), 2.1f);
                at += (Vector3.Up * Mathf.Cos(angle) + d * Mathf.Sin(angle)) * length * snapped / cuts;
                at.Y = Math.Max(at.Y, 0.004f);
                if (c == cuts) break;
                var k = first + c * 2;
                // The last piece ends in a point, and one triangle does for it.
                index.AddRange(c == cuts - 1 && snapped == 1 ? new[] { k, k + 1, k + 2 } : new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 });
            }
        }
        if (shade > 0)
        {
            const int corners = 4;
            // Two on the second: this is no blade. Dark in the middle, at the rim no different from the ground.
            v.Add(new Vector3(0, 0.03f, 0));
            n.Add(Vector3.Up);
            uv.Add(new Vector2(0.06f, 0.5f));
            uv2.Add(new Vector2(1, -2));
            var middle = v.Count - 1;
            for (var k = 0; k < corners; k++)
            {
                var a = Mathf.Tau * k / corners;
                v.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * shade * (0.7f + 0.5f * R()) + Vector3.Up * 0.012f);
                n.Add(Vector3.Up);
                uv.Add(new Vector2(0.06f, 0.5f));
                uv2.Add(new Vector2(1, -1));
                index.AddRange(new[] { middle, middle + 1 + k, middle + 1 + (k + 1) % corners });
            }
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = v.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = n.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = uv2.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
