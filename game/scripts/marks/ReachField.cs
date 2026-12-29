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

/// <summary>
/// Turns a set of reachable hexes into smooth shapes: for each band a distance to its edge, plus a smooth cost and the range of heights
/// people stand at. The shader draws from these, so an edge is crisp at any zoom and nothing of the hexes is left in it.
/// </summary>
/// <remarks>
/// <para>
/// Each hex pulls its surroundings towards "in" or "out" with a soft kernel two metres wide, which rounds the staircase of hex sides
/// away. The pulls are then adjusted until every hex centre is on the honest side of the line, so a smooth shape still tells the truth
/// about each place. Hexes behind a barrier pull nothing on this side of it, and the edge is held off the barrier's face.
/// </para>
/// <para>Assumes the game's grid: 1 m between centres, one neighbour due north.</para>
/// </remarks>
internal sealed class ReachField
{
    public const int Bands = 3;

    private const float ColumnStep = 0.8660254f;    // metres east per column
    private const float Kernel = 2.2f;             // how far a hex pulls, metres
    private const float WallGap = 0.12f;            // light left between a wall's face and the edge
    private const float Margin = 0.06f;             // how clearly each centre is kept on its side, metres
    private const float FreeEnd = 0.45f;            // over how much of a loose wall end the shadow behind it softens
    private const int MostTexels = 420;
    private const float Beside = 0.55f;             // hexes this near a barrier are shut by it, not by their price

    /// <summary>Red, green, blue: metres inside the edge of each band, negative outside. Alpha: cost as a share of the dearest.</summary>
    public required Drawing Distances { get; init; }

    /// <summary>Red and green: the lowest and highest ground people stand on near here. Blue: metres to the nearest barrier. Alpha: metres inside the outermost edge alone, as if nothing stood in the way within it.</summary>
    public required Drawing Heights { get; init; }

    /// <summary>The corner of the picture on the plan and its size, metres.</summary>
    public required Rect2 Area { get; init; }
    public required float Lowest { get; init; }
    public required float Highest { get; init; }
    public required float DearestCost { get; init; }

    private struct Cell { public Vector2 At; public float Y, Cost; public sbyte Band; public bool Known; }

    internal readonly record struct Wall(Vector2 A, Vector2 B, float Half, bool FreeA, bool FreeB, float Length);

    public static ReachField? Build(IReadOnlyList<ReachCell> cells, IReadOnlyList<Barrier> barriers, Vector3 from)
    {
        if (cells.Count == 0) return null;

        // The lattice, with room round it for the hexes just out of reach.
        var origin = new Vector2(cells[0].At.X, cells[0].At.Z);
        int qLow = int.MaxValue, qHigh = int.MinValue, rLow = int.MaxValue, rHigh = int.MinValue;
        void Widen(Vector3 at)
        {
            var (q, r) = Index(new Vector2(at.X, at.Z) - origin);
            qLow = Math.Min(qLow, q); qHigh = Math.Max(qHigh, q); rLow = Math.Min(rLow, r); rHigh = Math.Max(rHigh, r);
        }
        foreach (var cell in cells) Widen(cell.At);
        Widen(from);
        qLow -= 3; rLow -= 3; qHigh += 3; rHigh += 3;

        var columns = qHigh - qLow + 1;
        var rows = rHigh - rLow + 1;
        var grid = new Cell[columns * rows];
        for (var q = 0; q < columns; q++)
            for (var r = 0; r < rows; r++)
                grid[q * rows + r] = new Cell { At = origin + new Vector2((q + qLow) * ColumnStep, r + rLow + (q + qLow) / 2f), Band = Bands };

        float dearest = 0.001f, lowest = from.Y, highest = from.Y;
        void Put(Vector3 at, float cost, int band)
        {
            var (q, r) = Index(new Vector2(at.X, at.Z) - origin);
            ref var cell = ref grid[(q - qLow) * rows + r - rLow];
            if (cell.Known) return;
            cell.Known = true; cell.Y = at.Y; cell.Cost = cost; cell.Band = (sbyte)band;
            dearest = Math.Max(dearest, cost);
            lowest = Math.Min(lowest, at.Y); highest = Math.Max(highest, at.Y);
        }
        foreach (var cell in cells) Put(cell.At, cell.Cost, (int)cell.Band);
        Put(from, 0f, 0);

        var low = new Vector2(float.MaxValue, float.MaxValue);
        var high = -low;
        foreach (var cell in grid)
        {
            if (!cell.Known) continue;
            low = low.Min(cell.At); high = high.Max(cell.At);
        }
        low -= Vector2.One * 1.6f; high += Vector2.One * 1.6f;

        var size = high - low;
        var perMetre = Math.Min(6f, MostTexels / Math.Max(size.X, size.Y));
        int width = Mathf.CeilToInt(size.X * perMetre) + 1, height = Mathf.CeilToInt(size.Y * perMetre) + 1;
        var texel = 1f / perMetre;

        var walls = Walls(barriers, low, high);
        var near = new Buckets(walls, low, high);

        // Which neighbours each hex hears, and how much, then the pulls that keep every centre honest.
        var reach = (int)Math.Ceiling(Kernel / ColumnStep);
        var offsets = new List<(int Dq, int Dr, float Weight)>();
        for (var dq = -reach; dq <= reach; dq++)
            for (var dr = -reach - 1; dr <= reach + 1; dr++)
            {
                var weight = Weight(new Vector2(dq * ColumnStep, dr + dq / 2f).LengthSquared());
                if (weight > 0f) offsets.Add((dq, dr, weight));
            }

        var weights = new float[grid.Length * offsets.Count];
        Parallel.For(0, columns, Few, q =>
        {
            for (var r = 0; r < rows; r++)
            {
                var at = grid[q * rows + r].At;
                var close = near.At(at);
                for (var o = 0; o < offsets.Count; o++)
                {
                    var (dq, dr, weight) = offsets[o];
                    int nq = q + dq, nr = r + dr;
                    if (nq < 0 || nq >= columns || nr < 0 || nr >= rows) continue;
                    weights[(q * rows + r) * offsets.Count + o] = weight * Seen(at, grid[nq * rows + nr].At, close);
                }
            }
        });

        // Near an edge the price itself is the smoothest guide to where the edge runs, so each hex pulls by how many metres' walk it is
        // inside or outside the band. What was not reached is priced from its neighbours.
        var rate = Rate(grid, from);
        var prices = new float[grid.Length];
        var counts = new bool[grid.Length];
        for (var q = 0; q < columns; q++)
            for (var r = 0; r < rows; r++)
            {
                var i = q * rows + r;
                counts[i] = true;
                prices[i] = grid[i].Cost;
                if (grid[i].Known) continue;
                counts[i] = OffWall(grid[i].At, near.At(grid[i].At)) > Beside - WallGap;
                var best = float.MaxValue;
                for (var o = 0; o < offsets.Count; o++)
                {
                    if (weights[i * offsets.Count + o] <= 0f) continue;
                    ref var other = ref grid[(q + offsets[o].Dq) * rows + r + offsets[o].Dr];
                    if (other.Known) best = Math.Min(best, other.Cost + rate * other.At.DistanceTo(grid[i].At));
                }
                prices[i] = best;

                // One hex left out with the rest all round it is somebody standing there, and a hole in the light round his boots says nothing.
                var around = 0;
                foreach (var (dq, dr) in Beside6)
                    if (q + dq >= 0 && q + dq < columns && r + dr >= 0 && r + dr < rows && grid[(q + dq) * rows + r + dr].Known) around++;
                if (around >= 5) counts[i] = false;
            }
        for (var i = 0; i < grid.Length; i++)
            for (var o = 0; o < offsets.Count; o++)
            {
                if (weights[i * offsets.Count + o] <= 0f) continue;
                if (!counts[i + offsets[o].Dq * rows + offsets[o].Dr]) weights[i * offsets.Count + o] = 0f;
            }

        var pulls = new float[Bands][];
        for (var band = 0; band < Bands; band++)
        {
            float within = 0f, beyond = float.MaxValue;
            for (var i = 0; i < grid.Length; i++)
            {
                if (grid[i].Band <= band) within = Math.Max(within, grid[i].Cost);
                else if (grid[i].Known) beyond = Math.Min(beyond, grid[i].Cost);
            }
            var limit = beyond == float.MaxValue ? within + rate * 0.5f : (within + Math.Max(within, beyond)) / 2f;

            var pull = new float[grid.Length];
            for (var i = 0; i < grid.Length; i++)
            {
                if (!counts[i]) continue;
                var metres = prices[i] == float.MaxValue ? -1.5f : (limit - prices[i]) / rate;
                pull[i] = grid[i].Band <= band ? Math.Clamp(metres, 0.1f, 1.5f) : !grid[i].Known && metres > -0.2f ? -0.6f : Math.Clamp(metres, -1.5f, -0.1f);
            }

            var now = new float[grid.Length];
            for (var pass = 0; pass < 14; pass++)
            {
                for (var q = 0; q < columns; q++)
                    for (var r = 0; r < rows; r++)
                    {
                        var i = q * rows + r;
                        float sum = 0f, total = 0f;
                        for (var o = 0; o < offsets.Count; o++)
                        {
                            var w = weights[i * offsets.Count + o];
                            if (w <= 0f) continue;
                            sum += w * pull[(q + offsets[o].Dq) * rows + r + offsets[o].Dr];
                            total += w;
                        }
                        now[i] = total > 0f ? sum / total : -1f;
                    }

                for (var i = 0; i < grid.Length; i++)
                {
                    if (!counts[i]) continue;
                    var side = grid[i].Band <= band ? 1f : -1f;
                    var short_ = Margin - now[i] * side;
                    if (short_ > 0f) pull[i] += side * short_ * 1.5f;
                }
            }
            pulls[band] = pull;
        }

        // The same sums at every texel.
        var fields = new float[Bands][];
        for (var band = 0; band < Bands; band++) fields[band] = new float[width * height];
        var cost01 = new float[width * height];
        var levels = new float[width * height * 4];

        Parallel.For(0, height, Few, y =>
        {
            Span<float> sums = stackalloc float[Bands];
            for (var x = 0; x < width; x++)
            {
                var at = low + new Vector2(x, y) * texel;
                var close = near.At(at);
                var (cq, cr) = Index(at - origin);
                cq -= qLow; cr -= rLow;

                sums.Clear();
                float total = 0f, costs = 0f, known = 0f, under = float.MaxValue, over = float.MinValue;
                for (var dq = -reach; dq <= reach; dq++)
                    for (var dr = -reach - 1; dr <= reach + 1; dr++)
                    {
                        int q = cq + dq, r = cr + dr;
                        if (q < 0 || q >= columns || r < 0 || r >= rows) continue;
                        ref var cell = ref grid[q * rows + r];
                        var apart = (cell.At - at).LengthSquared();
                        var weight = Weight(apart);
                        if (weight <= 0f) continue;
                        var seen = Seen(at, cell.At, close);
                        if (cell.Known && apart < 1.44f && seen > 0.3f) { under = Math.Min(under, cell.Y); over = Math.Max(over, cell.Y); }
                        weight *= seen;
                        if (weight <= 1e-5f || !counts[q * rows + r]) continue;
                        total += weight;
                        for (var band = 0; band < Bands; band++) sums[band] += weight * pulls[band][q * rows + r];
                        if (cell.Known) { costs += weight * cell.Cost; known += weight; }
                    }

                var i = y * width + x;
                var wall = OffWall(at, close);
                for (var band = 0; band < Bands; band++)
                    fields[band][i] = Math.Min(total > 1e-4f ? sums[band] / total : -1f, wall);
                cost01[i] = known > 1e-4f ? costs / known / dearest : 1f;
                levels[i * 4 + 2] = wall;
                levels[i * 4] = under == float.MaxValue ? from.Y : under;
                levels[i * 4 + 1] = over == float.MinValue ? from.Y : over;
            }
        });

        DropScraps(fields, width, height, grid, low, perMetre, new Vector2(from.X, from.Z));

        var whole = Outline.Distances(Soften(WithoutHoles(fields[Bands - 1], width, height), width, height), width, height, texel);
        for (var i = 0; i < whole.Length; i++) levels[i * 4 + 3] = whole[i];

        var packed = new float[width * height * 4];
        Parallel.For(0, Bands, Few, band =>
        {
            var distance = Outline.Distances(Soften(fields[band], width, height), width, height, texel);
            for (var i = 0; i < distance.Length; i++) packed[i * 4 + band] = distance[i];
        });
        for (var i = 0; i < cost01.Length; i++) packed[i * 4 + 3] = cost01[i];

        return new ReachField
        {
            Distances = Drawing.Of(width, height, packed),
            Heights = Drawing.Of(width, height, levels),
            Area = new Rect2(low - Vector2.One * texel / 2f, new Vector2(width, height) * texel),
            Lowest = lowest,
            Highest = highest,
            DearestCost = dearest,
        };
    }

    /// <summary>The points a metre costs on easy ground, from the prices themselves.</summary>
    private static float Rate(Cell[] grid, Vector3 from)
    {
        var plan = new Vector2(from.X, from.Z);
        var rate = float.MaxValue;
        foreach (var cell in grid)
        {
            if (!cell.Known || cell.Cost <= 0f) continue;
            var far = cell.At.DistanceTo(plan);
            if (far > 0.5f) rate = Math.Min(rate, cell.Cost / far);
        }
        return rate == float.MaxValue ? 5f : Math.Max(rate, 0.01f);
    }

    // Other builders share this machine: a few threads are plenty.
    internal static readonly ParallelOptions Few = new() { MaxDegreeOfParallelism = 4 };

    private static (int Q, int R) Index(Vector2 offset)
    {
        // Nearest centre, by rounding in cube coordinates.
        float q = offset.X / ColumnStep, r = offset.Y - q / 2f, s = -q - r;
        float rq = MathF.Round(q), rr = MathF.Round(r), rs = MathF.Round(s);
        float eq = Math.Abs(rq - q), er = Math.Abs(rr - r), es = Math.Abs(rs - s);
        if (eq > er && eq > es) rq = -rr - rs;
        else if (er > es) rr = -rq - rs;
        return ((int)rq, (int)rr);
    }

    private static float Weight(float squared)
    {
        var t = 1f - squared / (Kernel * Kernel);
        return t <= 0f ? 0f : t * t * t;
    }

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

    private static readonly (int, int)[] Beside6 = { (1, 0), (0, 1), (-1, 1), (-1, 0), (0, -1), (1, -1) };

    /// <summary>The same shape with everything it surrounds filled in, so its outermost edge can be told from the edges round obstacles.</summary>
    private static float[] WithoutHoles(float[] field, int width, int height)
    {
        var outside = new bool[field.Length];
        var stack = new Stack<int>();
        for (var x = 0; x < width; x++) { Visit(x); Visit((height - 1) * width + x); }
        for (var y = 0; y < height; y++) { Visit(y * width); Visit(y * width + width - 1); }
        while (stack.TryPop(out var i))
        {
            int x = i % width, y = i / width;
            if (x > 0) Visit(i - 1);
            if (x < width - 1) Visit(i + 1);
            if (y > 0) Visit(i - width);
            if (y < height - 1) Visit(i + width);
        }

        var filled = new float[field.Length];
        for (var i = 0; i < filled.Length; i++) filled[i] = field[i] > 0f || outside[i] ? field[i] : 0.3f;
        return filled;

        void Visit(int i)
        {
            if (outside[i] || field[i] > 0f) return;
            outside[i] = true;
            stack.Push(i);
        }
    }

    /// <summary>
    /// Take out patches that hold only a hex or three and do not join the rest: a place whose centre lies just inside the outline of a
    /// boulder or a table, which would show as a ring of light under it.
    /// </summary>
    private static void DropScraps(float[][] fields, int width, int height, Cell[] grid, Vector2 low, float perMetre, Vector2 from)
    {
        var outer = fields[Bands - 1];
        var patch = new int[outer.Length];
        var count = 0;
        var stack = new Stack<int>();
        for (var start = 0; start < outer.Length; start++)
        {
            if (outer[start] <= 0f || patch[start] != 0) continue;
            patch[start] = ++count;
            stack.Push(start);
            while (stack.TryPop(out var i))
            {
                int x = i % width, y = i / width;
                if (x > 0) Visit(i - 1);
                if (x < width - 1) Visit(i + 1);
                if (y > 0) Visit(i - width);
                if (y < height - 1) Visit(i + width);
            }
        }

        int PatchAt(Vector2 at)
        {
            var p = (at - low) * perMetre;
            return patch[Math.Clamp(Mathf.RoundToInt(p.Y), 0, height - 1) * width + Math.Clamp(Mathf.RoundToInt(p.X), 0, width - 1)];
        }

        var holds = new int[count + 1];
        foreach (var cell in grid) if (cell.Known) holds[PatchAt(cell.At)]++;
        holds[PatchAt(from)] = int.MaxValue;
        for (var i = 0; i < patch.Length; i++)
        {
            if (patch[i] == 0 || holds[patch[i]] > 3) continue;
            foreach (var field in fields) field[i] = -Math.Max(0.05f, Math.Abs(field[i]));
        }

        void Visit(int i)
        {
            if (outer[i] <= 0f || patch[i] != 0) return;
            patch[i] = count;
            stack.Push(i);
        }
    }

    private static float[] Soften(float[] field, int width, int height)
    {
        var across = new float[field.Length];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var i = y * width + x;
                across[i] = field[i] * 0.5f + field[x > 0 ? i - 1 : i] * 0.25f + field[x < width - 1 ? i + 1 : i] * 0.25f;
            }
        var down = new float[field.Length];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var i = y * width + x;
                down[i] = across[i] * 0.5f + across[y > 0 ? i - width : i] * 0.25f + across[y < height - 1 ? i + width : i] * 0.25f;
            }
        return down;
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
                        if (Geometry.Distance(centre, wall.A, wall.B) < Kernel + wall.Half + Side * 0.75f) found.Add(wall);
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
