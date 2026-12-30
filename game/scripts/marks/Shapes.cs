using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>How a thrown thing flies. The mark and the grenade share it, so the picture keeps its promise.</summary>
public static class Lob
{
    /// <summary>The usual rise, for whoever does not know better.</summary>
    public const float Usual = 3f;

    /// <param name="peak">How far it rises above the straight line between the two, in the middle.</param>
    public static Vector3 At(Vector3 from, Vector3 to, float t, float peak) => from.Lerp(to, t) + Vector3.Up * (4f * peak * t * (1f - t));

    /// <summary>Seconds in the air: as long as a thing takes that falls as things fall; and flat over a long way no longer than an arm can make it.</summary>
    public static float Seconds(Vector3 from, Vector3 to, float peak) => Mathf.Max(Mathf.Sqrt(8 * Mathf.Max(peak, 0.1f) / 9.81f), from.DistanceTo(to) / 22f);

    /// <summary>How it sets off, m/s: so the hand has to go that lets go of it.</summary>
    public static Vector3 Leaves(Vector3 from, Vector3 to, float peak) => (to - from + Vector3.Up * (4 * peak)) / Seconds(from, to, peak);
}

/// <summary>A path as a person walks it, with the length along it at every point.</summary>
internal sealed class Curve
{
    private readonly List<Vector3> _points = new();
    private readonly List<float> _along = new();

    public IReadOnlyList<Vector3> Points => _points;
    public float Length { get; private set; }

    /// <summary>Metres along at which the bank drops to a snap shot, and to nothing. Far beyond the end if it does not.</summary>
    public float SnapFrom { get; private set; } = 1000f;
    public float SpentFrom { get; private set; } = 1000f;

    public static Curve Through(IReadOnlyList<PathStop> stops)
    {
        // Pull the zigzag of the hexes straight, each stop staying near where it was, the ends exactly.
        var pulled = new Vector3[stops.Count];
        for (var i = 0; i < pulled.Length; i++) pulled[i] = stops[i].At;
        for (var pass = 0; pass < 6; pass++)
        {
            var before = (Vector3[])pulled.Clone();
            for (var i = 1; i < pulled.Length - 1; i++)
            {
                var middle = (before[i - 1] + before[i + 1]) / 2f;
                var at = before[i].Lerp(middle, 0.6f);
                var off = new Vector2(at.X - stops[i].At.X, at.Z - stops[i].At.Z);
                if (off.Length() > 0.38f) off = off.Normalized() * 0.38f;
                pulled[i] = new Vector3(stops[i].At.X + off.X, stops[i].At.Y, stops[i].At.Z + off.Y);
            }
        }

        var curve = new Curve();
        var last = ReachBand.Aimed;
        for (var i = 0; i + 1 < pulled.Length; i++)
        {
            Vector3 a = pulled[Math.Max(i - 1, 0)], b = pulled[i], c = pulled[i + 1], d = pulled[Math.Min(i + 2, pulled.Length - 1)];
            if (i == 0 && stops[0].Band > ReachBand.Aimed) curve.Note(stops[0].Band, ref last, 0f);
            for (var s = 0; s < 6; s++) curve.Put(b.CubicInterpolate(c, a, d, s / 6f));
            if (stops[i + 1].Band > last) curve.Note(stops[i + 1].Band, ref last, curve.Length + 0.08f);
        }
        curve.Put(pulled[^1]);
        return curve;
    }

    private void Put(Vector3 at)
    {
        if (_points.Count > 0) Length += new Vector2(at.X - _points[^1].X, at.Z - _points[^1].Z).Length();
        _points.Add(at);
        _along.Add(Length);
    }

    private void Note(ReachBand band, ref ReachBand last, float along)
    {
        if (band >= ReachBand.Snap && last < ReachBand.Snap) SnapFrom = along;
        if (band >= ReachBand.Spent) SpentFrom = along;
        last = band;
    }

    /// <summary>Red: metres to the side of the line, green: metres along it, blue: its height, alpha: metres from it on either side.</summary>
    public float[] Rasterise(Vector2 low, int width, int height, float texel)
    {
        const float wide = 0.85f;
        var data = new float[width * height * 4];
        var best = new float[width * height];
        for (var i = 0; i < best.Length; i++) { best[i] = 4f; data[i * 4 + 3] = 2f; }

        for (var i = 0; i + 1 < _points.Count; i++)
        {
            Vector2 a = new(_points[i].X, _points[i].Z), b = new(_points[i + 1].X, _points[i + 1].Z);
            var run = b - a;
            var length = run.Length();
            if (length < 1e-5f) continue;
            Vector2 min = (a.Min(b) - low - Vector2.One * wide) / texel, max = (a.Max(b) - low + Vector2.One * wide) / texel;
            for (var y = Math.Max(0, (int)min.Y); y <= Math.Min(height - 1, (int)max.Y + 1); y++)
                for (var x = Math.Max(0, (int)min.X); x <= Math.Min(width - 1, (int)max.X + 1); x++)
                {
                    var p = low + new Vector2(x, y) * texel - a;
                    var t = p.Dot(run) / (length * length);
                    // The ends run on past themselves so the distance along keeps counting there.
                    var held = Math.Clamp(t, i == 0 ? -10f : 0f, i + 2 == _points.Count ? 10f : 1f);
                    var d = (p - run * held).Length();
                    var o = y * width + x;
                    if (d >= best[o]) continue;
                    best[o] = d;
                    data[o * 4] = d * MathF.Sign(run.Cross(p) + 1e-9f);
                    data[o * 4 + 3] = d;
                    data[o * 4 + 1] = _along[i] + held * length;
                    data[o * 4 + 2] = Mathf.Lerp(_points[i].Y, _points[i + 1].Y, Math.Clamp(held, 0f, 1f));
                }
        }
        return data;
    }
}

/// <summary>Gathers lines in the air into one mesh for the shader that turns them to the viewer.</summary>
internal sealed class Ribbon
{
    private readonly List<Vector3> _at = new(), _run = new();
    private readonly List<Vector2> _uv = new(), _pattern = new();
    private readonly List<Color> _tint = new();
    private readonly List<int> _index = new();

    public void Line(Vector3 from, Vector3 to, Color tint, float pattern, float runs) => Line(new[] { from, to }, tint, pattern, runs);

    public void Line(IReadOnlyList<Vector3> points, Color tint, float pattern, float runs)
    {
        var along = 0f;
        for (var i = 0; i < points.Count; i++)
        {
            var run = (points[Math.Min(i + 1, points.Count - 1)] - points[Math.Max(i - 1, 0)]).Normalized();
            if (i > 0) along += points[i].DistanceTo(points[i - 1]);
            for (var side = -1; side <= 1; side += 2)
            {
                _at.Add(points[i]);
                _run.Add(run);
                _uv.Add(new Vector2(along, side));
                _pattern.Add(new Vector2(pattern, runs));
                _tint.Add(tint);
            }
            if (i == 0) continue;
            var n = _at.Count;
            _index.AddRange(new[] { n - 4, n - 3, n - 2, n - 3, n - 1, n - 2 });
        }
    }

    public void Ring(Vector3 at, float radius, Color tint)
    {
        var points = new Vector3[25];
        for (var i = 0; i < points.Length; i++)
        {
            var a = Mathf.Tau * i / (points.Length - 1);
            points[i] = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
        }
        Line(points, tint, 0f, 0f);
    }

    public void Cross(Vector3 at, float half, Color tint)
    {
        Line(at + new Vector3(-half, -half, 0f), at + new Vector3(half, half, 0f), tint, 0f, 0f);
        Line(at + new Vector3(-half, half, 0f), at + new Vector3(half, -half, 0f), tint, 0f, 0f);
        Line(at + new Vector3(0f, -half, -half), at + new Vector3(0f, half, half), tint, 0f, 0f);
        Line(at + new Vector3(0f, half, -half), at + new Vector3(0f, -half, half), tint, 0f, 0f);
    }

    public ArrayMesh Build()
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _at.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _run.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = _pattern.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _tint.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = _index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.CustomAabb = mesh.GetAabb().Grow(0.5f);
        return mesh;
    }
}

/// <summary>A plain person made of round shapes, for where no better body is given: feet at the origin, facing north.</summary>
internal static class Figure
{
    private static ArrayMesh? _standing, _crouching;

    public static ArrayMesh Standing => _standing ??= Build(false);
    public static ArrayMesh Crouching => _crouching ??= Build(true);

    private static ArrayMesh Build(bool crouched)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);

        void Limb(Vector3 from, Vector3 to, float radius)
        {
            var axis = to - from;
            var capsule = new CapsuleMesh { Radius = radius, Height = axis.Length() + radius * 2f, RadialSegments = 14, Rings = 5 };
            var up = axis.Normalized();
            var side = up.Cross(Math.Abs(up.Z) < 0.9f ? Vector3.Back : Vector3.Right).Normalized();
            tool.AppendFrom(capsule, 0, new Transform3D(new Basis(side, up, side.Cross(up)), (from + to) / 2f));
        }
        void Ball(Vector3 at, Vector3 size) => tool.AppendFrom(new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 20, Rings = 10 }, 0, new Transform3D(Basis.FromScale(size), at));

        if (crouched)
        {
            Limb(new(-0.13f, 0.08f, 0.02f), new(-0.13f, 0.46f, -0.24f), 0.075f);
            Limb(new(-0.13f, 0.48f, -0.24f), new(-0.10f, 0.44f, 0.14f), 0.095f);
            Limb(new(0.14f, 0.07f, 0.34f), new(0.13f, 0.09f, -0.02f), 0.075f);
            Limb(new(0.13f, 0.12f, -0.02f), new(0.10f, 0.44f, 0.14f), 0.095f);
            Limb(new(0f, 0.50f, 0.12f), new(0f, 0.82f, -0.02f), 0.165f);
            Limb(new(-0.21f, 0.90f, -0.02f), new(-0.17f, 0.68f, -0.24f), 0.06f);
            Limb(new(0.21f, 0.90f, -0.02f), new(0.16f, 0.72f, -0.20f), 0.06f);
            Limb(new(-0.17f, 0.68f, -0.24f), new(0.02f, 0.82f, -0.42f), 0.05f);
            Limb(new(0.12f, 0.80f, -0.02f), new(0.04f, 0.88f, -0.62f), 0.035f);
            Ball(new(0f, 1.12f, -0.07f), new(0.22f, 0.27f, 0.25f));
        }
        else
        {
            Limb(new(-0.13f, 0.07f, -0.06f), new(-0.12f, 0.50f, -0.06f), 0.07f);
            Limb(new(-0.12f, 0.50f, -0.06f), new(-0.09f, 0.90f, 0f), 0.09f);
            Limb(new(0.14f, 0.07f, 0.14f), new(0.12f, 0.50f, 0.04f), 0.07f);
            Limb(new(0.12f, 0.50f, 0.04f), new(0.09f, 0.90f, 0f), 0.09f);
            Limb(new(0f, 0.98f, 0f), new(0f, 1.32f, -0.02f), 0.165f);
            Limb(new(-0.22f, 1.42f, -0.02f), new(-0.21f, 1.15f, -0.18f), 0.06f);
            Limb(new(0.22f, 1.42f, -0.02f), new(0.20f, 1.14f, -0.12f), 0.06f);
            Limb(new(-0.21f, 1.15f, -0.18f), new(0.02f, 1.28f, -0.40f), 0.05f);
            Limb(new(0.12f, 1.24f, 0f), new(0.02f, 1.32f, -0.62f), 0.035f);
            Ball(new(0f, 1.66f, -0.03f), new(0.22f, 0.28f, 0.25f));
        }

        return tool.Commit();
    }
}
