using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules;

namespace Hexcom.Game.Fx;

/// <summary>A piece of the hex grid as a picture, one dot a hex: column q, row r + floor(q / 2), so that it lies square on the map.</summary>
internal readonly record struct HexWindow(int Column, int Row, int Columns, int Rows)
{
    public static HexWindow Round(IEnumerable<Hex> hexes, int more)
    {
        int q0 = int.MaxValue, q1 = int.MinValue, r0 = int.MaxValue, r1 = int.MinValue;
        foreach (var hex in hexes)
        {
            var row = RowOf(hex);
            (q0, q1, r0, r1) = (Math.Min(q0, hex.Q), Math.Max(q1, hex.Q), Math.Min(r0, row), Math.Max(r1, row));
        }
        return new HexWindow(q0 - more, r0 - more, q1 - q0 + 1 + 2 * more, r1 - r0 + 1 + 2 * more);
    }

    public static int RowOf(Hex hex) => hex.R + (hex.Q >> 1);

    public int At(Hex hex) => (RowOf(hex) - Row) * Columns + hex.Q - Column;

    public Vector4I Shape => new(Column, Row, Columns, Rows);
}

/// <summary>
/// What the grid's shader reads: a dot for every hex, and round each border a picture of how far it is to it. Worked out on another thread.
/// </summary>
/// <remarks>
/// A border between hexes goes up and down with every one of them. Here it is a string laid through the middles of the sides it runs along and
/// pulled tight, and no side lets it slip further than a quarter of a metre. So it is straight where the edge is straight in any direction, and every
/// centre is still on the side where it belongs.
/// </remarks>
internal sealed class GridField
{
    private const float Slip = 0.26f;

    // Further from a border than this nobody asks how far it is.
    private const float Near = 0.8f;

    // Hexes the lines take to fade out beyond the reach.
    public const int Fade = 4;

    public required HexWindow Window { get; init; }

    /// <summary>Red: height. Green: 1 to fire from, 0.8 only to reach, less and less beyond, 0 not free. Blue: 1 suspicious, 2 alerted, and 4 more if he can still leave from there. Alpha: 1 if the ground is open all round.</summary>
    public required Drawing Hexes { get; init; }

    /// <summary>Metres inside four borders: to fire from, to reach, to be noticed, to be alerted.</summary>
    public required Drawing Inside { get; init; }

    /// <summary>For each of those, how much its nearest piece is a border to free ground and not along something that stops everybody.</summary>
    public required Drawing Open { get; init; }

    public required Rect2 Area { get; init; }
    public required float Lowest { get; init; }
    public required float Highest { get; init; }

    public static GridField? Build(GridReach? reach, IReadOnlyList<NoticedHex> zones, IReadOnlyList<GridHex> leaves)
    {
        var within = reach?.Hexes ?? [];
        var beyond = reach?.Beyond ?? [];
        if (within.Count == 0 && zones.Count == 0) return null;

        var places = within.Select(h => h.Place).Concat(beyond).Concat(zones.Select(z => z.Place)).Concat(leaves).ToList();
        var window = HexWindow.Round(places.Select(p => p.Hex), 1);
        var dots = new float[window.Columns * window.Rows * 4];
        foreach (var p in places) { dots[window.At(p.Hex) * 4] = p.Y; }

        var fires = within.Where(h => h.Class == ReachClass.Fires).Select(h => h.Place.Hex).ToHashSet();
        var all = within.Select(h => h.Place.Hex).ToHashSet();
        var free = all.Concat(beyond.Select(b => b.Hex)).ToHashSet();
        var alerted = zones.Where(z => z.Level == NoticeLevel.Alerted).Select(z => z.Place.Hex).ToHashSet();
        var noticed = zones.Select(z => z.Place.Hex).ToHashSet();

        foreach (var hex in all) dots[window.At(hex) * 4 + 1] = fires.Contains(hex) ? 1f : 0.8f;
        foreach (var hex in noticed) dots[window.At(hex) * 4 + 2] = alerted.Contains(hex) ? 2f : 1f;
        foreach (var place in leaves) dots[window.At(place.Hex) * 4 + 2] += 4f;
        var ring = all.ToList();
        var outside = free.Except(all).ToHashSet();
        for (var step = 0; step < Fade && outside.Count > 0; step++)
        {
            ring = ring.SelectMany(h => Hex.Directions.Select((_, i) => h.Neighbour(i))).Where(outside.Remove).ToList();
            foreach (var hex in ring) dots[window.At(hex) * 4 + 1] = 0.55f * (1f - step / (float)Fade);
        }
        var known = places.Select(p => p.Hex).ToHashSet();
        foreach (var hex in known) dots[window.At(hex) * 4 + 3] = Enumerable.Range(0, 6).All(i => known.Contains(hex.Neighbour(i))) ? 1f : 0f;

        // Half a metre of hex and the width of a line beyond the last.
        var low = new Vector2(float.MaxValue, float.MaxValue);
        var high = -low;
        foreach (var p in places) { var at = new Vector2(p.At.X, p.At.Z); low = low.Min(at); high = high.Max(at); }
        low -= Vector2.One; high += Vector2.One;
        var size = high - low;
        var texel = Math.Max(0.125f, Math.Max(size.X, size.Y) / 720f);
        int width = Mathf.CeilToInt(size.X / texel) + 1, height = Mathf.CeilToInt(size.Y / texel) + 1;

        var inside = new Half[width * height * 4];
        var open = new byte[width * height * 4];
        var borders = new[] { fires, all, noticed, alerted };
        System.Threading.Tasks.Parallel.For(0, borders.Length, b => Border(borders[b], free, all, b, low, texel, width, height, inside, open));

        return new GridField
        {
            Window = window,
            Hexes = Drawing.Of(window.Columns, window.Rows, dots),
            Inside = new Drawing(width, height, Image.Format.Rgbah, System.Runtime.InteropServices.MemoryMarshal.AsBytes(inside.AsSpan()).ToArray()),
            Open = new Drawing(width, height, Image.Format.Rgba8, open),
            Area = new Rect2(low - Vector2.One * texel / 2f, new Vector2(width, height) * texel),
            Lowest = places.Min(p => p.Y),
            Highest = places.Max(p => p.Y),
        };
    }

    /// <summary>
    /// A piece of ground by its hexes, with the same border as those of the grid: what lies within is these hexes and no part of another by more than that border slips.
    /// </summary>
    /// <param name="free">Where anybody can stand: a rock in the middle has no border of its own.</param>
    public static SmokeShape Ground(HashSet<Hex> hexes, HashSet<Hex> free)
    {
        var low = new Vector2(float.MaxValue, float.MaxValue);
        var high = -low;
        foreach (var hex in hexes) { var (x, z) = hex.Centre; var at = new Vector2((float)x, (float)z); low = low.Min(at); high = high.Max(at); }
        low -= Vector2.One * 1.5f; high += Vector2.One * 1.5f;
        var large = Math.Max(high.X - low.X, high.Y - low.Y);
        var side = Math.Clamp(Mathf.CeilToInt(large / 0.15f), 8, 420);
        var texel = large / side;
        var (inside, open) = (new Half[side * side * 4], new byte[side * side * 4]);
        // Measured at the middle of a dot, as its picture is read.
        Border(hexes, free, free, 0, low + Vector2.One * texel / 2f, texel, side, side, inside, open);
        var far = new float[side * side];
        for (var i = 0; i < far.Length; i++) far[i] = (float)inside[i * 4];
        return new SmokeShape(far, side, new Rect2(low, Vector2.One * large));
    }

    /// <param name="reach">Everything he reaches, whichever border it is.</param>
    private static void Border(HashSet<Hex> set, HashSet<Hex> free, HashSet<Hex> reach, int channel, Vector2 low, float texel, int width, int height, Half[] inside, byte[] open)
    {
        for (var i = channel; i < inside.Length; i += 4) { inside[i] = (Half)(-Near); open[i] = 255; }
        if (set.Count == 0) return;

        var loops = Loops(set, free, reach, channel > 1);
        var nearest = new float[width * height];
        Array.Fill(nearest, Near * Near);
        foreach (var (points, openness) in loops)
            for (var i = 0; i < points.Length; i++)
            {
                var (a, b) = (points[i], points[(i + 1) % points.Length]);
                float rx = b.X - a.X, ry = b.Y - a.Y, ax = low.X - a.X, ay = low.Y - a.Y;
                var length = Math.Max(rx * rx + ry * ry, 1e-9f);
                var (from, to) = (openness[i], openness[(i + 1) % points.Length]);
                Vector2 min = (a.Min(b) - low - Vector2.One * Near) / texel, max = (a.Max(b) - low + Vector2.One * Near) / texel;
                for (var y = Math.Max(0, (int)min.Y); y <= Math.Min(height - 1, (int)max.Y + 1); y++)
                    for (var x = Math.Max(0, (int)min.X); x <= Math.Min(width - 1, (int)max.X + 1); x++)
                    {
                        float px = ax + x * texel, py = ay + y * texel;
                        var t = Math.Clamp((px * rx + py * ry) / length, 0f, 1f);
                        float dx = px - rx * t, dy = py - ry * t, d = dx * dx + dy * dy;
                        var o = y * width + x;
                        if (d >= nearest[o]) continue;
                        nearest[o] = d;
                        open[o * 4 + channel] = (byte)(255f * (from + (to - from) * t));
                    }
            }

        // Which side a dot is on: count the borders crossed along its row.
        var crossings = new List<float>[height];
        foreach (var (points, _) in loops)
            for (var i = 0; i < points.Length; i++)
            {
                Vector2 a = (points[i] - low) / texel, b = (points[(i + 1) % points.Length] - low) / texel;
                if (a.Y > b.Y) (a, b) = (b, a);
                for (var y = Math.Max(0, Mathf.CeilToInt(a.Y)); y < b.Y && y < height; y++)
                    (crossings[y] ??= new()).Add(a.X + (b.X - a.X) * (y - a.Y) / (b.Y - a.Y));
            }
        for (var y = 0; y < height; y++)
        {
            var row = crossings[y];
            row?.Sort();
            var passed = 0;
            for (var x = 0; x < width; x++)
            {
                while (row is not null && passed < row.Count && row[passed] <= x) passed++;
                var d = MathF.Sqrt(nearest[y * width + x]);
                inside[(y * width + x) * 4 + channel] = (Half)(passed % 2 == 1 ? d : -d);
            }
        }
    }

    /// <summary>The borders of a set of hexes as closed curves.</summary>
    private static List<(Vector2[] Points, float[] Open)> Loops(HashSet<Hex> set, HashSet<Hex> free, HashSet<Hex> reach, bool zone)
    {
        var loops = new List<(Vector2[], float[])>();
        var left = new HashSet<(Hex Hex, int Side)>();
        foreach (var hex in set)
            for (var i = 0; i < 6; i++) if (!set.Contains(hex.Neighbour(i))) left.Add((hex, i));

        while (left.Count > 0)
        {
            var start = left.First();
            var at = start;
            List<Vector2> middle = new(), outwards = new();
            List<float> openness = new();
            var (turned, goes, stands) = (0f, false, false);
            do
            {
                left.Remove(at);
                var (x, z) = at.Hex.Centre;
                var (ox, oz) = at.Hex.Neighbour(at.Side).Centre;
                var out_ = new Vector2((float)(ox - x), (float)(oz - z));
                middle.Add(new Vector2((float)x, (float)z) + out_ / 2f);
                outwards.Add(out_);
                openness.Add(free.Contains(at.Hex.Neighbour(at.Side)) ? 1f : 0f);
                goes |= reach.Contains(at.Hex.Neighbour(at.Side));
                stands |= free.Contains(at.Hex.Neighbour(at.Side));
                if (middle.Count > 1) turned += middle[^2].Cross(middle[^1]);

                // At the corner: round the same hex, or over into the one that comes in from the side.
                var turn = at.Hex.Neighbour((at.Side + 1) % 6);
                at = set.Contains(turn) ? (turn, (at.Side + 5) % 6) : (at.Hex, (at.Side + 1) % 6);
            }
            while (at != start);

            // A hole of a hex or two that is only taken or blocked has no border of its own: that there are no lines in it says enough, and a ring there would lie round somebody's boots.
            // A zone is open for a place where somebody could stand, if it is more than the one somebody stands in.
            if (!goes && middle.Count <= (zone && stands ? 6 : 10) && turned + middle[^1].Cross(middle[0]) < 0f) continue;

            var n = middle.Count;
            var slip = new float[n];
            var string_ = middle.ToArray();
            for (var pass = 0; pass < 80; pass++)
                for (var i = 0; i < n; i++)
                {
                    var between = (string_[(i + n - 1) % n] + string_[(i + 1) % n]) / 2f;
                    slip[i] = Math.Clamp((between - middle[i]).Dot(outwards[i]), -Slip, Slip);
                    string_[i] = middle[i] + outwards[i] * slip[i];
                }

            var even = openness.ToArray();
            for (var pass = 0; pass < 2; pass++)
            {
                var was = (float[])even.Clone();
                for (var i = 0; i < n; i++) even[i] = (was[(i + n - 1) % n] + 2f * was[i] + was[(i + 1) % n]) / 4f;
            }

            // Corners cut twice, which makes a polygon a curve.
            for (var pass = 0; pass < 2; pass++)
            {
                var cut = new Vector2[string_.Length * 2];
                var and = new float[cut.Length];
                for (var i = 0; i < string_.Length; i++)
                {
                    var j = (i + 1) % string_.Length;
                    (cut[2 * i], cut[2 * i + 1]) = (string_[i].Lerp(string_[j], 0.25f), string_[i].Lerp(string_[j], 0.75f));
                    (and[2 * i], and[2 * i + 1]) = (Mathf.Lerp(even[i], even[j], 0.25f), Mathf.Lerp(even[i], even[j], 0.75f));
                }
                (string_, even) = (cut, and);
            }
            loops.Add((string_, even));
        }
        return loops;
    }
}
