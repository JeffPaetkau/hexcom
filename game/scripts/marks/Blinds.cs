using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>A picture as numbers. It is worked out on another thread, and nothing of the engine's is made there: <see cref="Picture"/> is for the main thread.</summary>
internal sealed record Drawing(int Width, int Height, Image.Format Format, byte[] Data)
{
    public static Drawing Of(int width, int height, float[] four) => new(width, height, Image.Format.Rgbaf, MemoryMarshal.AsBytes(four.AsSpan()).ToArray());

    public Image Picture() => Image.CreateFromData(Width, Height, false, Format, Data);
}

/// <summary>What stands in the way of a look over the ground, and how far the nearest of it is: for the range, whose picture is smooth and stops at walls.</summary>
internal static class Blinds
{
    private const float WallGap = 0.12f;            // light left between a wall's face and the edge of a mark
    private const float Within = 2.2f;              // a wall further off than this is not looked at, metres

    private const float FreeEnd = 0.45f;            // over how much of a loose wall end the shadow behind it softens

    internal readonly record struct Wall(Vector2 A, Vector2 B, float Half, bool FreeA, bool FreeB, float Length);

    // Other builders share this machine: a few threads are plenty.
    internal static readonly ParallelOptions Few = new() { MaxDegreeOfParallelism = 4 };

    internal static Wall[] Walls(IReadOnlyList<Barrier> barriers, Vector2 low, Vector2 high)
    {
        var area = new Rect2(low, high - low).Grow(1f);
        var kept = new List<Barrier>();
        foreach (var b in barriers)
        {
            var box = new Rect2(b.A.Min(b.B), (b.A - b.B).Abs()).Grow(0.01f);
            if (area.Intersects(box)) kept.Add(b);
        }

        // An end that touches another barrier is a corner and lets nothing round it; a loose end casts a soft-edged shadow.
        bool Loose(Vector2 end, int self)
        {
            for (var i = 0; i < kept.Count; i++)
                if (i != self && Geometry.Distance(end, kept[i].A, kept[i].B) < 0.3f + kept[i].Thickness / 2f) return false;
            return true;
        }

        var walls = new Wall[kept.Count];
        for (var i = 0; i < walls.Length; i++)
        {
            var b = kept[i];
            walls[i] = new Wall(b.A, b.B, b.Thickness / 2f, Loose(b.A, i), Loose(b.B, i), b.A.DistanceTo(b.B));
        }
        return walls;
    }

    /// <summary>How much of a hex's pull gets from it to here: nothing through a wall, some past its loose end.</summary>
    internal static float Seen(Vector2 from, Vector2 to, Wall[] close)
    {
        var seen = 1f;
        var d = to - from;
        foreach (var wall in close)
        {
            var e = wall.B - wall.A;
            var cross = d.X * e.Y - d.Y * e.X;
            if (Math.Abs(cross) < 1e-7f) continue;
            var f = wall.A - from;
            var t = (f.X * e.Y - f.Y * e.X) / cross;
            var s = (f.X * d.Y - f.Y * d.X) / cross;
            if (t < 0f || t > 1f || s < 0f || s > 1f) continue;

            var inside = float.MaxValue;
            if (wall.FreeA) inside = Math.Min(inside, s * wall.Length);
            if (wall.FreeB) inside = Math.Min(inside, (1f - s) * wall.Length);
            if (inside >= FreeEnd) return 0f;
            seen *= 1f - inside / FreeEnd;
        }
        return seen;
    }

    internal static float OffWall(Vector2 at, Wall[] close)
    {
        var nearest = 5f;
        foreach (var wall in close) nearest = Math.Min(nearest, Geometry.Distance(at, wall.A, wall.B) - wall.Half - WallGap);
        return nearest;
    }

    /// <summary>Walls sorted into two-metre squares of the plan, each holding those near enough to matter there.</summary>
    internal sealed class Buckets
    {
        private const float Side = 2f;
        private readonly Wall[][] _cells;
        private readonly Vector2 _low;
        private readonly int _across, _down;

        public Buckets(Wall[] walls, Vector2 low, Vector2 high)
        {
            _low = low - Vector2.One * 4f;
            _across = (int)((high.X - low.X + 8f) / Side) + 1;
            _down = (int)((high.Y - low.Y + 8f) / Side) + 1;
            _cells = new Wall[_across * _down][];
            var found = new List<Wall>();
            for (var y = 0; y < _down; y++)
                for (var x = 0; x < _across; x++)
                {
                    found.Clear();
                    var centre = _low + new Vector2(x + 0.5f, y + 0.5f) * Side;
                    foreach (var wall in walls)
                        if (Geometry.Distance(centre, wall.A, wall.B) < Within + wall.Half + Side * 0.75f) found.Add(wall);
                    _cells[y * _across + x] = found.Count == 0 ? Array.Empty<Wall>() : found.ToArray();
                }
        }

        public Wall[] At(Vector2 at)
        {
            var x = Math.Clamp((int)((at.X - _low.X) / Side), 0, _across - 1);
            var y = Math.Clamp((int)((at.Y - _low.Y) / Side), 0, _down - 1);
            return _cells[y * _across + x];
        }
    }
}

/// <summary>Plan geometry the marks share.</summary>
internal static class Geometry
{
    public static float Distance(Vector2 p, Vector2 a, Vector2 b) => MathF.Sqrt(DistanceSquared(p, a, b));

    public static float DistanceSquared(Vector2 p, Vector2 a, Vector2 b)
    {
        float ex = b.X - a.X, ey = b.Y - a.Y, px = p.X - a.X, py = p.Y - a.Y;
        var length = ex * ex + ey * ey;
        var t = length > 1e-12f ? Math.Clamp((px * ex + py * ey) / length, 0f, 1f) : 0f;
        px -= ex * t; py -= ey * t;
        return px * px + py * py;
    }
}

/// <summary>Finds the line where a field crosses zero and measures the distance to it everywhere, positive where the field is.</summary>
internal static class Outline
{
    public static float[] Distances(float[] field, int width, int height, float texel)
    {
        // Marching squares: the crossing in each square of four texels, as short straight pieces in texel units.
        var pieces = new List<(Vector2 A, Vector2 B)>();
        var nearest = new int[width * height];
        Array.Fill(nearest, -1);
        var best = new float[width * height];
        Array.Fill(best, float.MaxValue);

        void Offer(int x, int y, int piece)
        {
            var i = y * width + x;
            var d = Geometry.DistanceSquared(new Vector2(x, y), pieces[piece].A, pieces[piece].B);
            if (d < best[i]) { best[i] = d; nearest[i] = piece; }
        }

        Span<Vector2> cuts = stackalloc Vector2[4];
        for (var y = 0; y < height - 1; y++)
            for (var x = 0; x < width - 1; x++)
            {
                var i = y * width + x;
                float a = field[i], b = field[i + 1], c = field[i + width + 1], d = field[i + width];
                if (a > 0 == b > 0 && b > 0 == c > 0 && c > 0 == d > 0) continue;

                var n = 0;
                if (a > 0 != b > 0) cuts[n++] = new Vector2(x + a / (a - b), y);
                if (b > 0 != c > 0) cuts[n++] = new Vector2(x + 1, y + b / (b - c));
                if (c > 0 != d > 0) cuts[n++] = new Vector2(x + d / (d - c), y + 1);
                if (d > 0 != a > 0) cuts[n++] = new Vector2(x, y + a / (a - d));

                for (var p = 0; p + 1 < n; p += 2)
                {
                    var (from, to) = n == 4 && a + b + c + d > 0 != a > 0 ? (cuts[p == 0 ? 0 : 1], cuts[p == 0 ? 3 : 2]) : (cuts[p], cuts[p + 1]);
                    pieces.Add((from, to));
                    var piece = pieces.Count - 1;
                    Offer(x, y, piece); Offer(x + 1, y, piece); Offer(x, y + 1, piece); Offer(x + 1, y + 1, piece);
                }
            }

        // Each texel asks its neighbours which piece is nearest to them: twice over is as good as exact.
        if (pieces.Count > 0)
            for (var round = 0; round < 2; round++)
            {
                for (var y = 0; y < height; y++)
                {
                    for (var x = 0; x < width; x++)
                    {
                        var i = y * width + x;
                        if (x > 0) Ask(x, y, i - 1);
                        if (y > 0) Ask(x, y, i - width);
                        if (x > 0 && y > 0) Ask(x, y, i - width - 1);
                        if (x < width - 1 && y > 0) Ask(x, y, i - width + 1);
                    }
                    for (var x = width - 2; x >= 0; x--) Ask(x, y, y * width + x + 1);
                }
                for (var y = height - 1; y >= 0; y--)
                {
                    for (var x = width - 1; x >= 0; x--)
                    {
                        var i = y * width + x;
                        if (x < width - 1) Ask(x, y, i + 1);
                        if (y < height - 1) Ask(x, y, i + width);
                        if (x > 0 && y < height - 1) Ask(x, y, i + width - 1);
                        if (x < width - 1 && y < height - 1) Ask(x, y, i + width + 1);
                    }
                    for (var x = 1; x < width; x++) Ask(x, y, y * width + x - 1);
                }
            }

        var result = new float[width * height];
        for (var i = 0; i < result.Length; i++)
        {
            var d = nearest[i] < 0 ? 50f : MathF.Sqrt(best[i]) * texel;
            result[i] = field[i] > 0 ? d : -d;
        }
        return result;

        void Ask(int x, int y, int neighbour)
        {
            if (nearest[neighbour] >= 0) Offer(x, y, nearest[neighbour]);
        }
    }

    /// <summary>The same for a closed outline on the plan, for shapes that arrive as polygons.</summary>
    public static float[] FromPolygon(IReadOnlyList<Vector2> outline, Vector2 low, int width, int height, float texel)
    {
        var inside = new bool[width * height];
        var crossings = new List<float>();
        for (var y = 0; y < height; y++)
        {
            var z = low.Y + y * texel;
            crossings.Clear();
            for (var i = 0; i < outline.Count; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % outline.Count];
                if (a.Y > z == b.Y > z) continue;
                crossings.Add(a.X + (z - a.Y) / (b.Y - a.Y) * (b.X - a.X));
            }
            crossings.Sort();
            for (var c = 0; c + 1 < crossings.Count; c += 2)
            {
                var from = Math.Max(0, (int)MathF.Ceiling((crossings[c] - low.X) / texel));
                var to = Math.Min(width - 1, (int)MathF.Floor((crossings[c + 1] - low.X) / texel));
                for (var x = from; x <= to; x++) inside[y * width + x] = true;
            }
        }

        const float band = 1.5f;
        var best = new float[width * height];
        Array.Fill(best, band * band);
        for (var i = 0; i < outline.Count; i++)
        {
            Vector2 a = outline[i], b = outline[(i + 1) % outline.Count];
            var steps = Math.Max(1, (int)(a.DistanceTo(b) / 2f));
            for (var s = 0; s < steps; s++)
            {
                Vector2 p = a.Lerp(b, s / (float)steps), q = a.Lerp(b, (s + 1f) / steps);
                Vector2 min = (p.Min(q) - low - Vector2.One * band) / texel, max = (p.Max(q) - low + Vector2.One * band) / texel;
                for (var y = Math.Max(0, (int)min.Y); y <= Math.Min(height - 1, (int)max.Y + 1); y++)
                    for (var x = Math.Max(0, (int)min.X); x <= Math.Min(width - 1, (int)max.X + 1); x++)
                    {
                        var d = Geometry.DistanceSquared(low + new Vector2(x, y) * texel, p, q);
                        ref var held = ref best[y * width + x];
                        if (d < held) held = d;
                    }
            }
        }

        var result = new float[width * height];
        for (var i = 0; i < result.Length; i++) result[i] = inside[i] ? MathF.Sqrt(best[i]) : -MathF.Sqrt(best[i]);
        return result;
    }
}
