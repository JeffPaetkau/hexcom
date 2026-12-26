using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>What could be done to a man standing in each place on the ground: see <see cref="Marks.ShowRange"/>.</summary>
/// <param name="Chance">The chance of hitting him, 0 where he cannot be hit at all. In the order of the ground's places.</param>
/// <param name="Seen">Whether there is a line to him at all.</param>
public readonly record struct RangeValues(float[] Chance, bool[] Seen);

/// <summary>
/// The whole ground as the range is drawn on it: for every point of the picture which places have a say in it and how much. It depends only
/// on where people can stand and what stops a line, so it is made once and the picture for each shooter is then a few sums.
/// </summary>
public sealed class RangeGround
{
    private const float PerMetre = 4f, Kernel = 1.75f, ColumnStep = 0.8660254f;

    internal const float Deepest = 4f;      // metres either side of an edge that a picture can tell

    /// <summary>Smaller patches than this, square metres, are left out or filled: nobody plans by a hand's breadth between two crates.</summary>
    private const float Scrap = 3.2f, ScrapInSight = 7f, Narrow = 1.3f;

    private readonly int[] _starts;
    private readonly ushort[] _who;
    private readonly float[] _share;
    private readonly int[] _instead;
    private readonly int[] _under;
    private readonly float[] _open;
    private readonly int _width, _height;

    internal Rect2 Area { get; }
    internal Image Levels { get; }
    internal float Lowest { get; }
    internal float Highest { get; }

    /// <param name="places">Where the feet are in every place somebody can stand, one to a hex.</param>
    /// <param name="blinds">What a line does not get through, whatever its height.</param>
    public RangeGround(IReadOnlyList<Vector3> places, IReadOnlyList<Barrier> blinds)
    {
        var low = new Vector2(float.MaxValue, float.MaxValue);
        var high = -low;
        (Lowest, Highest) = (float.MaxValue, float.MinValue);
        foreach (var at in places)
        {
            low = low.Min(new Vector2(at.X, at.Z)); high = high.Max(new Vector2(at.X, at.Z));
            (Lowest, Highest) = (Math.Min(Lowest, at.Y), Math.Max(Highest, at.Y));
        }
        low -= Vector2.One * 0.6f; high += Vector2.One * 0.6f;
        var texel = 1f / PerMetre;
        _width = Mathf.CeilToInt((high.X - low.X) * PerMetre) + 1;
        _height = Mathf.CeilToInt((high.Y - low.Y) * PerMetre) + 1;
        Area = new Rect2(low - Vector2.One * texel / 2f, new Vector2(_width, _height) * texel);

        var walls = ReachField.Walls(blinds, low, high);
        var near = new ReachField.Buckets(walls, low, high);

        // The places in metre squares, for the few near a point to be found at once.
        int across = (int)(high.X - low.X) + 1, down = (int)(high.Y - low.Y) + 1;
        var squares = new List<ushort>[across * down];
        for (var i = 0; i < places.Count; i++) (squares[(int)(places[i].Z - low.Y) * across + (int)(places[i].X - low.X)] ??= new()).Add((ushort)i);

        var rows = new (List<ushort> Who, List<float> Share, int[] Counts)[_height];
        var levels = new float[_width * _height * 4];
        Parallel.For(0, _height, ReachField.Few, y =>
        {
            var (who, share, counts) = (new List<ushort>(_width * 12), new List<float>(_width * 12), new int[_width]);
            var reach = (int)MathF.Ceiling(Kernel);
            for (var x = 0; x < _width; x++)
            {
                var at = low + new Vector2(x, y) * texel;
                var close = near.At(at);
                float total = 0f, under = float.MaxValue, over = float.MinValue;
                var first = who.Count;
                for (var v = Math.Max(0, (int)(at.Y - low.Y) - reach); v <= Math.Min(down - 1, (int)(at.Y - low.Y) + reach); v++)
                    for (var u = Math.Max(0, (int)(at.X - low.X) - reach); u <= Math.Min(across - 1, (int)(at.X - low.X) + reach); u++)
                    {
                        if (squares[v * across + u] is not { } here) continue;
                        foreach (var i in here)
                        {
                            var place = new Vector2(places[i].X, places[i].Z);
                            var squared = (place - at).LengthSquared();
                            var t = 1f - squared / (Kernel * Kernel);
                            if (t <= 0f) continue;
                            var seen = ReachField.Seen(at, place, close);
                            if (seen <= 0.02f) continue;
                            if (squared < 1.44f) (under, over) = (Math.Min(under, places[i].Y), Math.Max(over, places[i].Y));
                            var weight = t * t * t * seen;
                            who.Add(i);
                            share.Add(weight);
                            total += weight;
                        }
                    }
                counts[x] = who.Count - first;
                for (var k = first; k < who.Count; k++) share[k] /= total;
                var l = (y * _width + x) * 4;
                (levels[l], levels[l + 1], levels[l + 2]) = (under, over, ReachField.OffWall(at, close));
            }
            rows[y] = (who, share, counts);
        });

        _starts = new int[_width * _height + 1];
        var sum = 0;
        foreach (var row in rows) sum += row.Who.Count;
        (_who, _share) = (new ushort[sum], new float[sum]);
        var next = 0;
        for (var y = 0; y < _height; y++)
        {
            rows[y].Who.CopyTo(_who, next);
            rows[y].Share.CopyTo(_share, next);
            for (var x = 0; x < _width; x++)
            {
                _starts[y * _width + x] = next;
                next += rows[y].Counts[x];
            }
        }
        _starts[^1] = next;

        // Inside a boulder or a wall nobody stands, and nothing is known: it goes with whatever is nearest, so no edge is drawn round it.
        _instead = new int[_width * _height];
        var queue = new Queue<int>();
        for (var i = 0; i < _instead.Length; i++)
        {
            _instead[i] = _starts[i + 1] > _starts[i] ? i : -1;
            if (_instead[i] >= 0) queue.Enqueue(i);
        }
        while (queue.TryDequeue(out var i))
        {
            int x = i % _width, y = i / _width;
            if (x > 0) Lend(i, i - 1);
            if (x < _width - 1) Lend(i, i + 1);
            if (y > 0) Lend(i, i - _width);
            if (y < _height - 1) Lend(i, i + _width);
        }
        void Lend(int from, int to)
        {
            if (_instead[to] >= 0) return;
            _instead[to] = _instead[from];
            queue.Enqueue(to);
        }
        for (var i = 0; i < _instead.Length; i++)
            if (levels[i * 4] == float.MaxValue)
            {
                var other = _instead[i];
                if (levels[other * 4] == float.MaxValue) (levels[other * 4], levels[other * 4 + 1]) = (Lowest, Highest);
                (levels[i * 4], levels[i * 4 + 1]) = (levels[other * 4], levels[other * 4 + 1]);
            }

        _open = new float[_width * _height];
        for (var i = 0; i < _open.Length; i++) _open[i] = Mathf.SmoothStep(0.6f, 2f, levels[i * 4 + 2]);

        Levels = Image.CreateFromData(_width, _height, false, Image.Format.Rgbaf, MemoryMarshal.AsBytes(levels.AsSpan()));
        _under = new int[places.Count];
        for (var i = 0; i < _under.Length; i++)
            _under[i] = Mathf.RoundToInt((places[i].Z - low.Y) * PerMetre) * _width + Mathf.RoundToInt((places[i].X - low.X) * PerMetre);
    }

    /// <summary>
    /// The picture for one shooter. Red, green, blue: metres inside the edge of good, of poor and of hardly any; alpha: of what he can see.
    /// Half is the edge itself and a whole step either way is <see cref="Deepest"/>.
    /// </summary>
    internal Image Draw(RangeValues values, float good, float poor)
    {
        var fields = new float[4][];
        Parallel.For(0, 4, ReachField.Few, band =>
        {
            // Each place pulls the ground round it in or out; near a limit only a little, so that the edge runs where the chance passes it.
            var pull = new float[values.Chance.Length];
            for (var i = 0; i < pull.Length; i++)
            {
                var by = band switch
                {
                    0 => (values.Chance[i] - good) / 0.06f, 1 => (values.Chance[i] - poor) / 0.06f,
                    2 => values.Chance[i] > 0f ? 1f : -1f, _ => values.Seen[i] ? 1f : -1f,
                };
                pull[i] = by >= 0f ? Math.Clamp(by, 0.08f, 1f) : Math.Clamp(by, -1f, -0.08f);
            }

            // Smoothing would put some places on the wrong side of the line: those pull harder until they are on their own.
            for (var pass = 0; pass < 2; pass++)
                for (var i = 0; i < pull.Length; i++)
                {
                    var side = pull[i] > 0f ? 1f : -1f;
                    var wrong = 0.04f - Sum(pull, _under[i]) * side;
                    if (wrong > 0f) pull[i] += side * wrong * 1.5f;
                }

            var field = new float[_width * _height];
            for (var i = 0; i < field.Length; i++)
                if (_instead[i] == i) field[i] = Sum(pull, i);
            for (var i = 0; i < field.Length; i++) field[i] = field[_instead[i]];
            var even = Even(Even(field));
            for (var i = 0; i < field.Length; i++) field[i] = Mathf.Lerp(field[i], even[i], _open[i]);
            fields[band] = Tidy(field, band < 2 ? Scrap : ScrapInSight, band < 2 ? 0f : Narrow);
        });

        // Good ground is poor ground too, and what can be hit can be seen: tidying must not have made it otherwise.
        for (var band = 2; band >= 0; band--)
            for (var i = 0; i < fields[band].Length; i++) fields[band][i] = Math.Min(fields[band][i], fields[band + 1][i]);

        var packed = new byte[_width * _height * 4];
        Parallel.For(0, 4, ReachField.Few, band =>
        {
            var distance = Outline.Distances(fields[band], _width, _height, 1f / PerMetre);
            for (var i = 0; i < distance.Length; i++) packed[i * 4 + band] = (byte)Math.Clamp(MathF.Round(127.5f + distance[i] / Deepest * 127.5f), 0f, 255f);
        });
        return Image.CreateFromData(_width, _height, false, Image.Format.Rgba8, packed);
    }

    private float Sum(float[] pull, int at)
    {
        var sum = 0f;
        for (int k = _starts[at], end = _starts[at + 1]; k < end; k++) sum += pull[_who[k]] * _share[k];
        return sum;
    }

    /// <summary>The mean of the metre and a quarter round each point: the edge of a long shadow would be a flight of steps, one to a hex. Not beside walls, where a doorway is all there is.</summary>
    private float[] Even(float[] field)
    {
        const int half = 2;
        var across = new float[field.Length];
        for (var y = 0; y < _height; y++)
            for (var x = 0; x < _width; x++)
            {
                var sum = 0f;
                for (var k = -half; k <= half; k++) sum += field[y * _width + Math.Clamp(x + k, 0, _width - 1)];
                across[y * _width + x] = sum;
            }
        var down = new float[field.Length];
        for (var y = 0; y < _height; y++)
            for (var k = -half; k <= half; k++)
            {
                var row = Math.Clamp(y + k, 0, _height - 1) * _width;
                for (var x = 0; x < _width; x++) down[y * _width + x] += across[row + x];
            }
        for (var i = 0; i < down.Length; i++) down[i] /= (2 * half + 1) * (2 * half + 1);
        return down;
    }

    /// <summary>
    /// Turn over every patch, light or dark, that is too small or too thin to mean anything: a glimpse between two fence posts, or the shadow of one,
    /// draws a line over the desert like a crack in it.
    /// </summary>
    private float[] Tidy(float[] field, float scrap, float narrow)
    {
        var least = (int)(scrap * PerMetre * PerMetre);
        var done = new bool[field.Length];
        var patch = new List<int>();
        for (var start = 0; start < field.Length; start++)
        {
            if (done[start]) continue;
            var lit = field[start] > 0f;
            var sides = 0;
            patch.Clear();
            patch.Add(start);
            done[start] = true;
            for (var k = 0; k < patch.Count; k++)
            {
                int i = patch[k], x = i % _width, y = i / _width;
                if (x > 0) Visit(i - 1);
                if (x < _width - 1) Visit(i + 1);
                if (y > 0) Visit(i - _width);
                if (y < _height - 1) Visit(i + _width);
            }
            if (patch.Count < least || patch.Count < sides * narrow * PerMetre / 2f) foreach (var i in patch) field[i] = lit ? -0.05f : 0.05f;

            void Visit(int i)
            {
                if (field[i] > 0f != lit) sides++;
                if (done[i] || field[i] > 0f != lit) return;
                done[i] = true;
                patch.Add(i);
            }
        }
        return field;
    }
}
