using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.SiteParts;

/// <summary>What a surface is made of: a square of the texture arrays. The order is make_textures.py's.</summary>
internal enum Stuff
{
    Concrete, Paint, Steel, Dark, Tread, Grille, Cloth, Rock, Dirt, Gravel,
    /// <summary>Pressed container side, box-profile sheet and old corrugated iron, all with their ribs upright.</summary>
    Container, Sheet, Iron,
    Cast, Blockwork, Asphalt, SlabWall, Rust, Straw, Peeling,
}

/// <summary>How a lit surface behaves: steady, red in an alarm, a slow blink, a flicker, or only lit in an alarm.</summary>
internal enum Lit { Steady, Strip, Blink, Flicker, AlarmOnly }

/// <summary>A paint job: what is under it, its colour, and how rough, metallic and bright it is.</summary>
internal readonly record struct Finish(Stuff Stuff, Color Tint, float Rough = 0.6f, float Metal = 0f, float Glow = 0f, Lit Lit = Lit.Steady)
{
    public Finish Darker(float by) => this with { Tint = new Color(Tint.R * by, Tint.G * by, Tint.B * by) };
}

/// <summary>
/// Builds a mesh out of bevelled boxes, prisms, turned shapes and decals, all in one of two materials, so a building of a thousand parts is
/// two draw calls. What each part is made of rides in its vertices: paint in the colour, wear in its alpha, the rest in CUSTOM0.
/// </summary>
/// <remarks>
/// Every edge worth seeing gets a bevel, because a bevel catches light where a knife edge draws nothing, and the bevel's corners carry the
/// wear mask, so paint is chipped where paint chips.
/// </remarks>
internal sealed class Kit
{
    private readonly List<Vector3> _v = new(), _n = new();
    private readonly List<float> _t = new();
    private readonly List<Color> _c = new();
    private readonly List<Vector2> _uv = new(), _uv2 = new();
    private readonly List<byte> _x = new();
    private readonly List<int> _i = new();

    private readonly List<Vector3> _dv = new(), _dn = new();
    private readonly List<Color> _dc = new();
    private readonly List<Vector2> _duv = new(), _duv2 = new();
    private readonly List<int> _di = new();

    private readonly Stack<Transform3D> _stack = new();
    private Vector2 _slide;

    /// <summary>Where the current part's own axes lie in the world.</summary>
    public Transform3D Frame { get; private set; } = Transform3D.Identity;

    /// <summary>The ground under the current part: dirt is splashed up from here.</summary>
    public float Floor { get; set; }

    /// <summary>
    /// How high above the floor the lowest of what is being made hangs, if it touches nothing below: when its wall is cut down lower than that to look into
    /// a room it goes, instead of being pressed flat with the rest. Written on top of the height, a thousand for every tenth of a metre.
    /// </summary>
    public float? Hung { get; set; }

    /// <summary>
    /// As <see cref="Hung"/>, for what is left standing at its full height when the wall round it is cut down: the frames of doors and windows, by which an
    /// opening is known for what it is.
    /// </summary>
    public const float Stays = 20f;

    private float High => _v[^1].Y - Floor + (Hung is { } foot ? 1000 * (1 + Mathf.Floor(foot * 10)) : 0);

    public bool Empty => _i.Count == 0 && _di.Count == 0;
    public int Triangles => _i.Count / 3 + _di.Count / 3;

    /// <summary>Where somebody wants to know what a thing is made of: every box, drum and plinth, in the axes of its frame.</summary>
    public List<(Transform3D Frame, Vector3 Middle, Vector3 Size)>? Solid { get; init; }

    /// <summary>Work in a part's own axes until the matching <see cref="Pop"/>.</summary>
    public void Push(Transform3D local)
    {
        _stack.Push(Frame);
        Frame *= local;
        // Slide the textures so that two crates of a kind are not twins.
        var o = Frame.Origin;
        _slide = new Vector2(Mathf.PosMod(o.X * 1.37f + o.Z * 0.71f, 7f), Mathf.PosMod(o.Z * 1.13f - o.X * 0.57f + o.Y, 7f));
    }

    public void Push(Vector3 at, float turnDegrees = 0f) => Push(new Transform3D(new Basis(Vector3.Up, -Mathf.DegToRad(turnDegrees)), at));

    public void Pop() => Frame = _stack.Pop();

    // Faces ------------------------------------------------------------------------------------------------------------------------

    private int Vertex(Vector3 p, Vector3 n, Vector3 t, Finish f, float wear)
    {
        var b = n.Cross(t);
        _v.Add(Frame * p);
        _n.Add((Frame.Basis * n).Normalized());
        var wt = (Frame.Basis * t).Normalized();
        _t.Add(wt.X); _t.Add(wt.Y); _t.Add(wt.Z); _t.Add(1f);
        _c.Add(new Color(f.Tint.R, f.Tint.G, f.Tint.B, wear));
        _uv.Add(new Vector2(p.Dot(t), -p.Dot(b)) + _slide);
        _uv2.Add(new Vector2(High, (float)f.Lit));
        _x.Add((byte)f.Stuff);
        _x.Add((byte)Mathf.Clamp(f.Rough * 255f, 0f, 255f));
        _x.Add((byte)Mathf.Clamp(f.Metal * 255f, 0f, 255f));
        _x.Add((byte)Mathf.Clamp(f.Glow * 255f / 8f, 0f, 255f));
        return _v.Count - 1;
    }

    private static Vector3 Along(Vector3 n)
        => Mathf.Abs(n.Y) > 0.8f ? (Vector3.Right - n * n.X).Normalized() : Vector3.Up.Cross(n).Normalized();

    private void Triangle(int a, int b, int c, Vector3 outward)
    {
        // Godot's front faces run clockwise. Judged on the finished vertices, so mirrored frames come out right as well.
        var turn = (_v[c] - _v[a]).Cross(_v[b] - _v[a]).Dot(Frame.Basis * outward);
        _i.Add(a);
        if (turn >= 0f) { _i.Add(b); _i.Add(c); }
        else { _i.Add(c); _i.Add(b); }
    }

    /// <summary>A flat four-sided face, corners in order either way round.</summary>
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Finish f, float wear = 0f)
    {
        var t = Along(outward);
        int i = Vertex(a, outward, t, f, wear), j = Vertex(b, outward, t, f, wear), k = Vertex(c, outward, t, f, wear), l = Vertex(d, outward, t, f, wear);
        Triangle(i, j, k, outward);
        Triangle(i, k, l, outward);
    }

    /// <summary>
    /// A flat face that grows darker from one side to the other: a and d are the one side, b and c the other. The small lamps throw no shadows and there is no pass for
    /// this, so a corner is as bright as the middle of the wall unless it is painted dark; and paint, unlike a stain laid over it, costs nothing to draw.
    /// </summary>
    public void Shaded(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Finish f, float atA, float atB)
    {
        var t = Along(outward);
        Finish one = f.Darker(Mathf.Pow(atA, 1 / 2.2f)), other = f.Darker(Mathf.Pow(atB, 1 / 2.2f));
        int i = Vertex(a, outward, t, one, 0), j = Vertex(b, outward, t, other, 0), k = Vertex(c, outward, t, other, 0), l = Vertex(d, outward, t, one, 0);
        Triangle(i, j, k, outward);
        Triangle(i, k, l, outward);
    }

    public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Finish f, float wear = 0f)
    {
        var t = Along(outward);
        Triangle(Vertex(a, outward, t, f, wear), Vertex(b, outward, t, f, wear), Vertex(c, outward, t, f, wear), outward);
    }

    // Solids -----------------------------------------------------------------------------------------------------------------------

    /// <summary>A box standing on its own y = 0, bevelled. No bottom face unless asked for.</summary>
    public void Block(Vector3 foot, Vector3 size, Finish f, float bevel = 0.03f, bool bottom = false)
        => Box(foot + Vector3.Up * size.Y / 2f, size, f, bevel, bottom);

    /// <summary>A box about its middle, bevelled on every edge.</summary>
    public void Box(Vector3 middle, Vector3 size, Finish f, float bevel = 0.03f, bool bottom = true)
    {
        Solid?.Add((Frame, middle, size));
        var h = size / 2f;
        bevel = Mathf.Min(bevel, Mathf.Min(h.X, Mathf.Min(h.Y, h.Z)) * 0.8f);
        if (bevel < 0.002f) bevel = 0f;
        var k = h - Vector3.One * bevel;

        for (var axis = 0; axis < 3; axis++)
        for (var sign = -1; sign <= 1; sign += 2)
        {
            if (axis == 1 && sign < 0 && !bottom) continue;
            Vector3 n = Unit(axis) * sign, u = Unit((axis + 1) % 3), w = Unit((axis + 2) % 3);
            float hu = k[(axis + 1) % 3], hw = k[(axis + 2) % 3];
            var c = middle + n * h[axis];
            Quad(c - u * hu - w * hw, c + u * hu - w * hw, c + u * hu + w * hw, c - u * hu + w * hw, n, f);
        }
        if (bevel == 0f) return;

        // Twelve edges: for each pair of axes, the four sign pairs.
        for (var axis = 0; axis < 3; axis++)
        for (var s = 0; s < 4; s++)
        {
            int i = (axis + 1) % 3, j = (axis + 2) % 3;
            float si = (s & 1) == 0 ? 1 : -1, sj = (s & 2) == 0 ? 1 : -1;
            if (!bottom && (i == 1 && si < 0 || j == 1 && sj < 0)) continue;
            Vector3 ni = Unit(i) * si, nj = Unit(j) * sj, along = Unit(axis) * k[axis];
            var p = middle + ni * h[i] + nj * k[j];
            var q = middle + ni * k[i] + nj * h[j];
            // Lit as if it were rounded: each side of the strip has the light of the face it meets. Lit as a flat it is the cut corner of a box, which nobody makes.
            var first = _v.Count;
            Quad(p - along, p + along, q + along, q - along, (ni + nj).Normalized(), f, 1f);
            Lit(first, Round(ni, ni + nj, bevel)); Lit(first + 1, Round(ni, ni + nj, bevel)); Lit(first + 2, Round(nj, ni + nj, bevel)); Lit(first + 3, Round(nj, ni + nj, bevel));
        }

        for (var s = 0; s < 8; s++)
        {
            float x = (s & 1) == 0 ? 1 : -1, y = (s & 2) == 0 ? 1 : -1, z = (s & 4) == 0 ? 1 : -1;
            if (!bottom && y < 0) continue;
            var n = new Vector3(x, y, z).Normalized();
            var first = _v.Count;
            Tri(middle + new Vector3(x * h.X, y * k.Y, z * k.Z), middle + new Vector3(x * k.X, y * h.Y, z * k.Z), middle + new Vector3(x * k.X, y * k.Y, z * h.Z), n, f, 1f);
            Lit(first, Round(Vector3.Right * x, n, bevel)); Lit(first + 1, Round(Vector3.Up * y, n, bevel)); Lit(first + 2, Round(Vector3.Back * z, n, bevel));
        }
    }

    /// <summary>A narrow edge is round; one as broad as a thumb was cut with a board in the mould, and is only eased. All round, a concrete collar would be a cushion.</summary>
    private static Vector3 Round(Vector3 face, Vector3 across, float bevel) => face.Lerp(across.Normalized(), Mathf.SmoothStep(0.022f, 0.050f, bevel) * 0.65f).Normalized();

    /// <summary>Gives a corner already laid another way to face the light.</summary>
    private void Lit(int vertex, Vector3 normal) => _n[vertex] = (Frame.Basis * normal).Normalized();

    private static Vector3 Unit(int axis) => axis == 0 ? Vector3.Right : axis == 1 ? Vector3.Up : Vector3.Back;

    /// <summary>A block narrower at the top than the foot: a plinth, a hood, a turret.</summary>
    public void Taper(Vector3 foot, Vector2 below, Vector2 above, float height, Finish f, float bevel = 0.03f, Vector2 lean = default)
    {
        Solid?.Add((Frame, foot + Vector3.Up * height / 2, new(Mathf.Min(below.X, above.X), height, Mathf.Min(below.Y, above.Y))));
        Vector3 Low(float x, float z) => foot + new Vector3(x * below.X / 2, 0, z * below.Y / 2);
        Vector3 High(float x, float z, float inset) => foot + new Vector3(lean.X + x * (above.X / 2 - inset), height, lean.Y + z * (above.Y / 2 - inset));
        Vector3 Shoulder(float x, float z)
        {
            var t = 1f - bevel / height;
            return foot + new Vector3(Mathf.Lerp(x * below.X / 2, lean.X + x * above.X / 2, t), height - bevel, Mathf.Lerp(z * below.Y / 2, lean.Y + z * above.Y / 2, t));
        }

        Quad(High(-1, -1, bevel), High(1, -1, bevel), High(1, 1, bevel), High(-1, 1, bevel), Vector3.Up, f);
        (float X, float Z)[] round = { (-1, -1), (1, -1), (1, 1), (-1, 1) };
        for (var i = 0; i < 4; i++)
        {
            var (ax, az) = round[i];
            var (bx, bz) = round[(i + 1) % 4];
            Vector3 a = Low(ax, az), b = Low(bx, bz), c = Shoulder(bx, bz), d = Shoulder(ax, az);
            var out1 = Facing(a, b, c, new Vector3((ax + bx) / 2, 0, (az + bz) / 2));
            Quad(a, b, c, d, out1, f);
            Vector3 e = High(bx, bz, bevel), g = High(ax, az, bevel);
            Quad(d, c, e, g, Facing(d, c, e, new Vector3((ax + bx) / 2, 0.6f, (az + bz) / 2)), f, 1f);
        }
    }

    private static Vector3 Facing(Vector3 a, Vector3 b, Vector3 c, Vector3 towards)
    {
        var n = (b - a).Cross(c - a).Normalized();
        return n.Dot(towards) < 0 ? -n : n;
    }

    /// <summary>
    /// A flat outline in x and y, pushed out along z from the middle: the side view of a hull, a barrier, a buttress. Its two end faces are
    /// bevelled; put the outline's own corners where its long edges should break.
    /// </summary>
    public void Prism(IReadOnlyList<Vector2> outline, float depth, Finish f, float bevel = 0.03f, Finish? sides = null)
    {
        var count = outline.Count;
        var area = 0f;
        for (var i = 0; i < count; i++) area += outline[i].Cross(outline[(i + 1) % count]);
        var turn = area > 0 ? 1f : -1f;

        var inner = new Vector2[count];
        for (var i = 0; i < count; i++)
        {
            Vector2 p = outline[(i + count - 1) % count], q = outline[i], r = outline[(i + 1) % count];
            Vector2 n1 = Normal(p, q), n2 = Normal(q, r), m = (n1 + n2).Normalized();
            inner[i] = q - m * (bevel / Mathf.Max(0.4f, m.Dot(n1)));
        }

        Vector2 Normal(Vector2 a, Vector2 b) => new Vector2(b.Y - a.Y, a.X - b.X).Normalized() * turn;
        static Vector3 At(Vector2 p, float z) => new(p.X, p.Y, z);

        // A narrow bevel is an edge and wears; a wide one is a facet of the shape and keeps its paint.
        var worn = bevel > 0.055f ? 0.22f : 1f;
        float half = depth / 2, body = half - bevel;
        var ends = Geometry2D.TriangulatePolygon(inner);
        for (var side = -1; side <= 1; side += 2)
        {
            var n = Vector3.Back * side;
            for (var k = 0; k + 2 < ends.Length; k += 3) Tri(At(inner[ends[k]], half * side), At(inner[ends[k + 1]], half * side), At(inner[ends[k + 2]], half * side), n, f);
            if (bevel <= 0f) continue;
            for (var i = 0; i < count; i++)
            {
                var j = (i + 1) % count;
                var m = Normal(outline[i], outline[j]);
                Quad(At(outline[i], body * side), At(outline[j], body * side), At(inner[j], half * side), At(inner[i], half * side), (new Vector3(m.X, m.Y, 0) + n).Normalized(), f, worn);
            }
        }
        for (var i = 0; i < count; i++)
        {
            var j = (i + 1) % count;
            var m = Normal(outline[i], outline[j]);
            Quad(At(outline[i], -body), At(outline[j], -body), At(outline[j], body), At(outline[i], body), new Vector3(m.X, m.Y, 0), sides ?? f);
        }
    }

    /// <summary>A shape turned about the y axis from pairs of radius and height, from the bottom up. Corners stay corners.</summary>
    public void Lathe(IReadOnlyList<Vector2> profile, Finish f, int sides = 16, Vector3 at = default, float wear = 0.25f)
    {
        Vector2 Out(int k) { Vector2 p = profile[k], q = profile[k + 1]; return new Vector2(q.Y - p.Y, p.X - q.X).Normalized(); }
        bool Short(int k) => profile[k].DistanceTo(profile[k + 1]) < 0.06f;
        // A short step between two long ones is an edge, and is lit as a round one; what is long stays as flat or as straight as it is.
        Vector2 Meets(int k, int next)
        {
            if (!Short(k) || next < 0 || next + 1 >= profile.Count || Out(k).Dot(Out(next)) < -0.1f) return Out(k);
            return Short(next) ? (Out(k) + Out(next)).Normalized() : Out(next);
        }
        for (var k = 0; k + 1 < profile.Count; k++)
        {
            Vector2 p = profile[k], q = profile[k + 1];
            if (p.DistanceTo(q) < 1e-4f) continue;
            Vector2 m = Out(k), low = Meets(k, k - 1), high = Meets(k, k + 1);
            var worn = Short(k) ? 1f : wear * 0.3f;
            for (var s = 0; s < sides; s++)
            {
                float a0 = Mathf.Tau * s / sides, a1 = Mathf.Tau * (s + 1) / sides;
                Vector3 d0 = new(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Vector3 n0 = (d0 * m.X + Vector3.Up * m.Y).Normalized(), n1 = (d1 * m.X + Vector3.Up * m.Y).Normalized();
                Vector3 t0 = new(-d0.Z, 0, d0.X), t1 = new(-d1.Z, 0, d1.X);
                var i = Vertex(at + d0 * p.X + Vector3.Up * p.Y, n0, t0, f, worn);
                var j = Vertex(at + d1 * p.X + Vector3.Up * p.Y, n1, t1, f, worn);
                var l = Vertex(at + d1 * q.X + Vector3.Up * q.Y, n1, t1, f, worn);
                var o = Vertex(at + d0 * q.X + Vector3.Up * q.Y, n0, t0, f, worn);
                // Round the shape the texture runs by arc length, not by the flat axes a face would use.
                float r = Mathf.Max(p.X, q.X);
                _uv[i] = _slide + new Vector2(a0 * r, -p.Y - p.X); _uv[j] = _slide + new Vector2(a1 * r, -p.Y - p.X);
                _uv[l] = _slide + new Vector2(a1 * r, -q.Y - q.X); _uv[o] = _slide + new Vector2(a0 * r, -q.Y - q.X);
                Lit(i, d0 * low.X + Vector3.Up * low.Y); Lit(j, d1 * low.X + Vector3.Up * low.Y);
                Lit(l, d1 * high.X + Vector3.Up * high.Y); Lit(o, d0 * high.X + Vector3.Up * high.Y);
                var outward = (n0 + n1).Normalized();
                if (p.X > 1e-4f) Triangle(i, j, l, outward);
                if (q.X > 1e-4f) Triangle(i, l, o, outward);
            }
        }
    }

    /// <summary>A drum on end with softened rims.</summary>
    public void Drum(Vector3 foot, float radius, float height, Finish f, int sides = 16, float bevel = 0.03f)
    {
        Solid?.Add((Frame, foot + Vector3.Up * height / 2, new(radius * 2, height, radius * 2)));
        Lathe(new Vector2[] { new(radius - bevel, 0), new(radius, bevel), new(radius, height - bevel), new(radius - bevel, height), new(0, height) }, f, sides, foot);
    }

    /// <summary>A round bar between two points.</summary>
    public void Bar(Vector3 a, Vector3 b, float radius, Finish f, int sides = 8, bool caps = true)
    {
        var along = b - a;
        var length = along.Length();
        if (length < 1e-3f) return;
        var y = along / length;
        var x = (Mathf.Abs(y.Y) > 0.9f ? Vector3.Right : Vector3.Up).Cross(y).Normalized();
        Push(new Transform3D(new Basis(x, y, x.Cross(y)), a));
        var profile = new List<Vector2>();
        if (caps) profile.Add(new Vector2(0, 0));
        profile.Add(new Vector2(radius, 0));
        profile.Add(new Vector2(radius, length));
        if (caps) profile.Add(new Vector2(0, length));
        Lathe(profile, f, sides, wear: 0.5f);
        Pop();
    }

    /// <summary>A pipe through some points, its corners swept round.</summary>
    public void Pipe(IReadOnlyList<Vector3> points, float radius, Finish f, float bend = 0.15f, int sides = 8)
    {
        var path = new List<Vector3> { points[0] };
        for (var i = 1; i + 1 < points.Count; i++)
        {
            Vector3 p = points[i], a = (points[i - 1] - p), b = (points[i + 1] - p);
            var cut = Mathf.Min(bend, Mathf.Min(a.Length(), b.Length()) * 0.45f);
            Vector3 from = p + a.Normalized() * cut, to = p + b.Normalized() * cut;
            for (var s = 0; s <= 4; s++)
            {
                var t = s / 4f;
                path.Add(from.Lerp(p, t).Lerp(p.Lerp(to, t), t));
            }
        }
        path.Add(points[^1]);

        // Rings carried along the path without twisting.
        var ring = new int[path.Count, sides];
        var dir = (path[1] - path[0]).Normalized();
        var side = (Mathf.Abs(dir.Y) > 0.9f ? Vector3.Right : Vector3.Up).Cross(dir).Normalized();
        var run = 0f;
        for (var i = 0; i < path.Count; i++)
        {
            var d = ((i + 1 < path.Count ? path[i + 1] - path[i] : Vector3.Zero) + (i > 0 ? path[i] - path[i - 1] : Vector3.Zero)).Normalized();
            side = (side - d * side.Dot(d)).Normalized();
            var other = d.Cross(side);
            if (i > 0) run += path[i].DistanceTo(path[i - 1]);
            for (var s = 0; s < sides; s++)
            {
                var a = Mathf.Tau * s / sides;
                var n = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                ring[i, s] = Vertex(path[i] + n * radius, n, d, f, 0.2f);
                _uv[^1] = _slide + new Vector2(run, a * radius);
            }
        }
        for (var i = 0; i + 1 < path.Count; i++)
        for (var s = 0; s < sides; s++)
        {
            int q = (s + 1) % sides;
            var mid = Mathf.Tau * (s + 0.5f) / sides;
            var outward = (_n[ring[i, s]] + _n[ring[i, q]]);
            outward = Frame.Basis.Inverse() * outward;
            Triangle(ring[i, s], ring[i, q], ring[i + 1, q], outward);
            Triangle(ring[i, s], ring[i + 1, q], ring[i + 1, s], outward);
        }
    }

    /// <summary>A sheet through a net of points, shaded smooth: a hull, a cover thrown over something. It faces away from the point it is said to be round, or, if it is long, from the line through that point along x.</summary>
    public void Net(Vector3[,] p, Finish f, Vector3 round, bool closed = false, float wear = 0f, bool longwise = false)
    {
        Vector3 Off(Vector3 q) => longwise ? (q - round) with { X = 0 } : q - round;
        int nu = p.GetLength(0), nv = p.GetLength(1);
        var first = _v.Count;
        float along = 0;
        // Which way round its squares go is the same all over a long sheet, so it is put to the vote: the side of a deep knock faces along it, and asked by itself
        // would as soon turn inwards and leave a hole.
        var votes = 0f;
        if (longwise) for (var i = 0; i + 1 < nu; i++) for (var j = 0; j + 1 < nv; j++) votes += (p[i + 1, j] - p[i, j]).Cross(p[i, j + 1] - p[i, j]).Dot(Off(p[i, j]));
        var way = votes < 0 ? -1 : 1;
        for (var i = 0; i < nu; i++)
        {
            float across = 0;
            if (i > 0) along += p[i, nv / 2].DistanceTo(p[i - 1, nv / 2]);
            for (var j = 0; j < nv; j++)
            {
                if (j > 0) across += p[i, j].DistanceTo(p[i, j - 1]);
                Vector3 du = p[Math.Min(i + 1, nu - 1), j] - p[Math.Max(i - 1, 0), j];
                var dv = closed && (j == 0 || j == nv - 1) ? p[i, 1] - p[i, nv - 2] : p[i, Math.Min(j + 1, nv - 1)] - p[i, Math.Max(j - 1, 0)];
                var n = du.Cross(dv);
                n = n.LengthSquared() < 1e-12f ? Off(p[i, j]).Normalized() : n.Normalized();
                if (longwise ? way < 0 : n.Dot(Off(p[i, j])) < 0) n = -n;
                var t = (du - n * du.Dot(n)).LengthSquared() < 1e-10f ? Along(n) : (du - n * du.Dot(n)).Normalized();
                Vertex(p[i, j], n, t, f, wear);
                _uv[^1] = _slide + new Vector2(along, across);
            }
        }
        for (var i = 0; i + 1 < nu; i++)
        for (var j = 0; j + 1 < nv; j++)
        {
            int a = first + i * nv + j, b = a + 1, c = a + nv, d = c + 1;
            var m = Off((p[i, j] + p[i + 1, j + 1]) / 2);
            Triangle(a, b, d, longwise ? (p[i + 1, j + 1] - p[i, j]).Cross(p[i, j + 1] - p[i, j]) * way : m);
            Triangle(a, d, c, longwise ? (p[i + 1, j] - p[i, j]).Cross(p[i + 1, j + 1] - p[i, j]) * way : m);
        }
    }

    /// <summary>A body lofted along x through sections: where, how high its middle, half its width, how far up and down from there, and how square (2 is an ellipse).</summary>
    public void Loft(IReadOnlyList<(float X, float Y, float Half, float Up, float Down, float Square)> sections, Finish f, int sides = 28)
    {
        var p = new Vector3[sections.Count, sides + 1];
        for (var i = 0; i < sections.Count; i++)
        for (var j = 0; j <= sides; j++)
        {
            var s = sections[i];
            float a = Mathf.Tau * j / sides, c = Mathf.Cos(a), q = Mathf.Sin(a);
            p[i, j] = new Vector3(s.X, s.Y + Mathf.Sign(q) * Mathf.Pow(Mathf.Abs(q), 2 / s.Square) * (q > 0 ? s.Up : s.Down), Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2 / s.Square) * s.Half);
        }
        var middle = sections.Aggregate(Vector3.Zero, (m, s) => m + new Vector3(s.X, s.Y, 0)) / sections.Count;
        Net(p, f, middle, true);
        // Shut at both ends: whoever stands before it would look in at one and out at the other.
        foreach (var (i, way) in new[] { (0, sections[0].X - sections[1].X), (sections.Count - 1, sections[^1].X - sections[^2].X) })
        {
            var s = sections[i];
            if (s.Half < 0.03f) continue;
            for (var j = 0; j < sides; j++) Tri(p[i, j], p[i, j + 1], new Vector3(s.X, s.Y, 0), Vector3.Right * Mathf.Sign(way), f);
        }
    }

    /// <summary>
    /// Corrugated iron as it is: waves and no edges, a hand's breadth or less from crest to crest, two faces a finger's nail apart, nailed up in sheets that overlap by a wave.
    /// From a corner, so far along, so far up, facing out.
    /// </summary>
    public void Corrugated(Vector3 corner, Vector3 along, Vector3 up, Vector3 outward, Finish f, Random rng, float pitch = 0.085f, float deep = 0.011f)
    {
        const int each = 5;
        var length = along.Length();
        var sheets = Mathf.Max(1, Mathf.RoundToInt(length / 0.85f));
        var step = along / length;
        for (var s = 0; s < sheets; s++)
        {
            float from = length * s / sheets - (s > 0 ? pitch * 0.6f : 0), to = length * (s + 1) / sheets, rise = ((float)rng.NextDouble() - 0.5f) * 0.02f, lie = s % 2 * 0.0035f;
            var n = Mathf.CeilToInt((to - from) / pitch * each);
            var tone = f.Darker(0.90f + 0.16f * (float)rng.NextDouble());
            foreach (var face in new[] { 1f, -1f })
            {
                var p = new Vector3[n + 1, 2];
                for (var i = 0; i <= n; i++)
                for (var j = 0; j < 2; j++)
                {
                    var x = Mathf.Lerp(from, to, i / (float)n);
                    p[i, j] = corner + step * x + up * j + Vector3.Up * rise + outward * (deep * Mathf.Sin(Mathf.Tau * x / pitch) + lie + face * 0.0012f);
                }
                Net(p, face > 0 ? tone : tone.Darker(0.88f), corner + along / 2 + up / 2 - outward * face * 50, wear: 0.10f);
            }
        }
    }

    /// <summary>Pressed sheet with its ribs standing: from a corner, so far along, so far up, facing out; a rib to each pitch, so deep.</summary>
    public void Ribbed(Vector3 corner, Vector3 along, Vector3 up, Vector3 outward, Finish f, float pitch = 0.28f, float deep = 0.036f)
    {
        var n = Mathf.Max(1, Mathf.RoundToInt(along.Length() / pitch));
        var step = along / n;
        (float At, float Out)[] edge = { (0f, 0f), (0.26f, 0f), (0.38f, 1f), (0.88f, 1f), (1f, 0f) };
        for (var i = 0; i < n; i++)
        for (var k = 0; k + 1 < edge.Length; k++)
        {
            Vector3 a = corner + step * (i + edge[k].At) - outward * deep * edge[k].Out, b = corner + step * (i + edge[k + 1].At) - outward * deep * edge[k + 1].Out;
            var m = up.Cross(b - a).Normalized();
            Quad(a, b, b + up, a + up, m.Dot(outward) < 0 ? -m : m, f, k == 1 || k == 3 ? 0.25f : 0f);
        }
    }

    /// <summary>
    /// A scanned thing (<see cref="Scans"/>), stretched to a size, on its own foot at a point and turned. The tint multiplies its colours: half grey leaves them alone.
    /// </summary>
    public void Scan(string id, Vector3 foot, Vector3? size, float turnDegrees = 0f, Color? tint = null)
        => Scan(id, new Transform3D(new Basis(Vector3.Up, -Mathf.DegToRad(turnDegrees)), foot), size, tint);

    public void Scan(string id, Transform3D at, Vector3? size = null, Color? tint = null)
    {
        var scan = Scans.Of(id);
        var by = (size ?? scan.Size) / scan.Size;
        var (whole, c, first) = (Frame * at, tint ?? new Color(0.5f, 0.5f, 0.5f), _v.Count);
        // A boulder is stretched to its box, and its picture must not be: the shader lays the grain on it from outside, at one size for all.
        var stone = (byte)(id.StartsWith("boulder") ? 255 : 0);
        for (var i = 0; i < scan.V.Length; i++)
        {
            _v.Add(whole * (scan.V[i] * by));
            _n.Add((whole.Basis * (scan.N[i] / by)).Normalized());
            var t = (whole.Basis * (new Vector3(scan.T[i * 4], scan.T[i * 4 + 1], scan.T[i * 4 + 2]) * by)).Normalized();
            _t.Add(t.X); _t.Add(t.Y); _t.Add(t.Z); _t.Add(scan.T[i * 4 + 3]);
            _c.Add(new Color(c.R, c.G, c.B, 0));
            _uv.Add(scan.Uv[i]);
            _uv2.Add(new Vector2(High, 0));
            _x.Add((byte)(Scans.First + scan.Layer[i])); _x.Add(stone); _x.Add(0); _x.Add(0);
        }
        foreach (var i in scan.I) _i.Add(first + i);
    }

    // Decals -----------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// A mark laid on a surface: its middle, which way it faces, which way is up on it, and its size. Tint multiplies the sheet; glow lights it.
    /// </summary>
    public void Decal(Rect2 cell, Vector3 middle, Vector3 outward, Vector3 up, float width, float height, Color? tint = null, float glow = 0f, float lift = 0.006f)
    {
        outward = outward.Normalized();
        var right = up.Cross(outward).Normalized();
        up = outward.Cross(right);
        var c = middle + outward * lift;
        Span<Vector3> p = stackalloc[]
        {
            c - right * width / 2 + up * height / 2, c + right * width / 2 + up * height / 2, c + right * width / 2 - up * height / 2, c - right * width / 2 - up * height / 2,
        };
        Span<Vector2> t = stackalloc[] { cell.Position, cell.Position + new Vector2(cell.Size.X, 0), cell.End, cell.Position + new Vector2(0, cell.Size.Y) };
        var first = _dv.Count;
        for (var i = 0; i < 4; i++)
        {
            _dv.Add(Frame * p[i]);
            _dn.Add((Frame.Basis * outward).Normalized());
            _dc.Add(tint ?? Colors.White);
            _duv.Add(t[i]);
            _duv2.Add(new Vector2(_dv[^1].Y - Floor, glow));
        }
        var turn = (_dv[first + 2] - _dv[first]).Cross(_dv[first + 1] - _dv[first]).Dot(_dn[first]);
        _di.AddRange(turn >= 0 ? new[] { first, first + 1, first + 2, first, first + 2, first + 3 } : new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
    }

    /// <summary>A soft soiling with a ragged rim: hands, leaks, soot. Part takes a piece of it, for a mark that lies across two things that move.</summary>
    public void Blot(Vector3 middle, Vector3 outward, Vector3 up, float width, float height, Color of, float lift = 0.006f, float from = 0, float to = 1)
    {
        var right = up.Cross(outward).Normalized() * width;
        up = up.Normalized() * height;
        var corner = middle - right / 2 + up / 2;
        Soil(new[] { corner + right * from, corner + right * to, corner + right * to - up, corner + right * from - up }, outward, lift, new[] { of, of, of, of }, new Vector2[] { new(from, 0), new(to, 0), new(to, 1), new(from, 1) }, -2);
    }

    private void Soil(Vector3[] p, Vector3 outward, float lift, Color[] of, Vector2[] uv, float kind)
    {
        var first = _dv.Count;
        for (var i = 0; i < 4; i++)
        {
            _dv.Add(Frame * (p[i] + outward * lift));
            _dn.Add((Frame.Basis * outward).Normalized());
            _dc.Add(of[i]);
            _duv.Add(uv[i]);
            _duv2.Add(new Vector2(_dv[^1].Y - Floor, kind));
        }
        var turn = (_dv[first + 2] - _dv[first]).Cross(_dv[first + 1] - _dv[first]).Dot(_dn[first]);
        _di.AddRange(turn >= 0 ? new[] { first, first + 1, first + 2, first, first + 2, first + 3 } : new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
    }

    // Out --------------------------------------------------------------------------------------------------------------------------

    /// <summary>The solid parts of every mesh made, by its id, until they are fetched (<see cref="SiteView.Shapes"/>): to read them back from the card would hold it up.</summary>
    public static readonly System.Collections.Concurrent.ConcurrentDictionary<ulong, (Vector3[] Points, int[] Order)> Shapes = new();

    /// <summary>The mesh: solid parts first, decals second.</summary>
    /// <param name="welded">With a bare shape of it for shadows and depth. Not for what its shader bends or cuts.</param>
    public ArrayMesh Build(Material solid, Material decals, bool welded = false)
    {
        ArrayMesh mesh = new(), shade = new();
        if (_i.Count > 0)
        {
            var a = new Godot.Collections.Array();
            a.Resize((int)Mesh.ArrayType.Max);
            var (points, order) = (_v.ToArray(), _i.ToArray());
            a[(int)Mesh.ArrayType.Vertex] = points;
            a[(int)Mesh.ArrayType.Normal] = _n.ToArray();
            a[(int)Mesh.ArrayType.Tangent] = _t.ToArray();
            a[(int)Mesh.ArrayType.Color] = _c.ToArray();
            a[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
            a[(int)Mesh.ArrayType.TexUV2] = _uv2.ToArray();
            a[(int)Mesh.ArrayType.Custom0] = _x.ToArray();
            a[(int)Mesh.ArrayType.Index] = order;
            Shapes[mesh.GetInstanceId()] = (points, order);
            var format = (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.Rgba8Unorm << (int)Mesh.ArrayFormat.FormatCustom0Shift);
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a, flags: format);
            mesh.SurfaceSetMaterial(0, solid);
            if (welded) shade.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, Welded(_v, _i));
        }
        if (_di.Count > 0)
        {
            var a = new Godot.Collections.Array();
            a.Resize((int)Mesh.ArrayType.Max);
            a[(int)Mesh.ArrayType.Vertex] = _dv.ToArray();
            a[(int)Mesh.ArrayType.Normal] = _dn.ToArray();
            a[(int)Mesh.ArrayType.Color] = _dc.ToArray();
            a[(int)Mesh.ArrayType.TexUV] = _duv.ToArray();
            a[(int)Mesh.ArrayType.TexUV2] = _duv2.ToArray();
            a[(int)Mesh.ArrayType.Index] = _di.ToArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
            mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, decals);
            if (welded) shade.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, Welded(_dv, _di));
        }
        if (welded) mesh.ShadowMesh = shade;
        return mesh;
    }

    /// <summary>The bare shape: where only depth is drawn, a corner is one point and not one for each face that meets in it.</summary>
    private static Godot.Collections.Array Welded(List<Vector3> v, List<int> i)
    {
        var (at, points, index) = (new Dictionary<Vector3, int>(v.Count), new List<Vector3>(v.Count / 2), new int[i.Count]);
        for (var k = 0; k < index.Length; k++)
        {
            var p = v[i[k]];
            if (!at.TryGetValue(p, out var n)) { at[p] = n = points.Count; points.Add(p); }
            index[k] = n;
        }
        var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        a[(int)Mesh.ArrayType.Index] = index;
        return a;
    }

    /// <summary>The same things in squares of so many metres, each a kit of its own: what the camera does not see, and what throws no shadow into its picture, is then not worked through.</summary>
    public IEnumerable<((int X, int Z) Square, Kit Kit)> Squares(float side)
    {
        var all = new Dictionary<(int, int), (Kit Kit, Dictionary<int, int> Solid, Dictionary<int, int> Marks)>();
        (Kit Kit, Dictionary<int, int> Solid, Dictionary<int, int> Marks) Of(Vector3 a, Vector3 b, Vector3 c)
        {
            var middle = (a + b + c) / 3;
            var key = (Mathf.FloorToInt(middle.X / side), Mathf.FloorToInt(middle.Z / side));
            if (!all.TryGetValue(key, out var part)) all[key] = part = (new Kit { Floor = Floor }, new(), new());
            return part;
        }
        for (var k = 0; k < _i.Count; k += 3)
        {
            var (kit, known, _) = Of(_v[_i[k]], _v[_i[k + 1]], _v[_i[k + 2]]);
            for (var j = k; j < k + 3; j++)
            {
                var from = _i[j];
                if (!known.TryGetValue(from, out var n))
                {
                    known[from] = n = kit._v.Count;
                    kit._v.Add(_v[from]); kit._n.Add(_n[from]); kit._c.Add(_c[from]); kit._uv.Add(_uv[from]); kit._uv2.Add(_uv2[from]);
                    for (var q = 0; q < 4; q++) { kit._t.Add(_t[from * 4 + q]); kit._x.Add(_x[from * 4 + q]); }
                }
                kit._i.Add(n);
            }
        }
        for (var k = 0; k < _di.Count; k += 3)
        {
            var (kit, _, known) = Of(_dv[_di[k]], _dv[_di[k + 1]], _dv[_di[k + 2]]);
            for (var j = k; j < k + 3; j++)
            {
                var from = _di[j];
                if (!known.TryGetValue(from, out var n))
                {
                    known[from] = n = kit._dv.Count;
                    kit._dv.Add(_dv[from]); kit._dn.Add(_dn[from]); kit._dc.Add(_dc[from]); kit._duv.Add(_duv[from]); kit._duv2.Add(_duv2[from]);
                }
                kit._di.Add(n);
            }
        }
        foreach (var (key, part) in all) yield return (key, part.Kit);
    }

    /// <summary>The mesh in a node of its own, or null if nothing was made.</summary>
    public MeshInstance3D? Node(string name, Material solid, Material decals, uint layers = 1, bool shadows = true, bool welded = false)
        => Empty ? null : new MeshInstance3D
        {
            Name = name,
            Mesh = Build(solid, decals, welded),
            Layers = layers,
            CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
        };
}

/// <summary>Where each mark is on site_decals.png, in shares of the sheet.</summary>
internal static class Marks
{
    private static Rect2 Cell(float x, float y, float w = 1, float h = 1) => new(x / 8f + 0.001f, y / 8f + 0.001f, w / 8f - 0.002f, h / 8f - 0.002f);

    public static readonly Rect2 Notice = Cell(0, 1), Volts = Cell(1, 1), Flame = Cell(2, 1), Map = Cell(4, 4, 2, 2);
    public static readonly Rect2 Yellow = Cell(0, 2, 4, 0.5f), White = Cell(4, 2, 4, 0.5f), Diesel = Cell(0, 2.5f, 2, 0.5f), Tail = Cell(2, 2.5f, 2, 0.5f), NoStep = Cell(4, 2.5f, 2, 0.5f), KeepClear = Cell(6, 2.5f, 2, 0.5f);
    public static readonly Rect2 RustRuns = Cell(0, 5, 2, 1), Runs = Cell(0, 6, 2, 2), Oil = Cell(2, 6, 2, 2), Scorch = Cell(4, 6, 2, 2), Cracks = Cell(6, 6, 2, 2);

    /// <summary>A freight container's number, and its table of weights.</summary>
    public static Rect2 Code(int n) => (n % 6) switch { 4 => Cell(2, 5, 2, 0.5f), 5 => Cell(2, 5.5f, 2, 0.5f), var q => Cell(q % 2 * 2, q / 2 * 0.5f, 2, 0.5f) };

    /// <summary>What hangs on the walls of a station: where the extinguishers are, the way out, who may come in, what each fuse is for; the plan for a fire, the watches, the month, and the front of a panel.</summary>
    public static readonly Rect2 FirePoint = Cell(3, 1), WayOut = Cell(4, 1), StaffOnly = Cell(6, 3), Circuits = Cell(7, 3), EscapePlan = Cell(6, 4), Watches = Cell(7, 4), Month = Cell(6, 5), PanelFace = Cell(7, 5);

    public static Rect2 Weights(int n) => Cell(4 + n % 2 * 2, n / 2 % 2 * 0.5f, 2, 0.5f);
    public static Rect2 Paper(int n) => Cell(5 + n % 3, 1);
    public static Rect2 Number(int n) => Cell(((n - 1) % 6 + 6) % 6, 3);
    public static Rect2 Screen(int n) => Cell((n % 4 + 4) % 4, 4);

}
