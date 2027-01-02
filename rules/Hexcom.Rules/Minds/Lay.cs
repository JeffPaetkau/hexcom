using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Minds;

/// <summary>
/// The lay of the land, as anybody who works there knows it: where there is something to get behind, how far it is to walk, and what can
/// be seen from where. Nothing in it depends on who is where. Worked out as asked for and kept.
/// </summary>
internal sealed class Lay
{
    private const int FloodsKept = 96;

    private readonly Dictionary<Hex, Distances> _floods = new();
    private readonly Queue<Hex> _floodOrder = new();
    private readonly Dictionary<Hex, bool> _cover = new();
    private readonly List<(Point A, Point B, double Reach)> _edges = new();

    public Lay(Field field)
    {
        Field = field;
        var site = field.Site;
        _q0 = Hex.At(Math.Min(site.SouthWest.X, site.NorthEast.X), 0).Q - 1;
        _columns = Hex.At(Math.Max(site.SouthWest.X, site.NorthEast.X), 0).Q + 2 - _q0;
        _row0 = (int)Math.Floor(Math.Min(site.SouthWest.Z, site.NorthEast.Z)) - 2;
        _rows = (int)Math.Ceiling(Math.Max(site.SouthWest.Z, site.NorthEast.Z)) + 3 - _row0;
        _links = new (int, double)[]?[_columns * _rows];
        foreach (var w in field.Site.Walls.Where(w => w.Foot < 0.5 && w.Height >= 0.85 && w.Matter is Matter.Solid or Matter.Light))
            _edges.Add((w.A, w.B, w.Thickness / 2 + 1.15));
        foreach (var p in field.Site.Props.Where(p => p.Height >= 0.85))
        {
            var c = Corners(p);
            for (var i = 0; i < 4; i++) _edges.Add((c[i], c[(i + 1) % 4], 1.15));
        }
    }

    public Field Field { get; }

    public double Metres(Hex a, Hex b) => a.Point().DistanceTo(b.Point());

    /// <summary>How much of somebody at one place an eye at another gets, 0 to 1.</summary>
    public double Exposure(Hex eye, Stance eyeStance, Hex body, Stance bodyStance) => Field.Exposure(eye, eyeStance, body, bodyStance);

    /// <summary>How much of somebody standing in a place a man would get who is awake and looks there: round the corner, if he is beside one.</summary>
    public double Peek(Hex eye, Hex place) => Field.Exposure(eye, Stance.Standing, place, Stance.Standing, eyeLeans: true);

    /// <summary>Whether there is something here to get behind, whichever side of it that is. What hides only a quarter of him is not worth going to.</summary>
    public bool HasCover(Hex hex)
    {
        if (_cover.TryGetValue(hex, out var known)) return known;
        var p = hex.Point();
        return _cover[hex] = _edges.Any(e => Away(e.A, e.B, p) <= e.Reach) && Field.CoverOf(hex).Best >= Cover.Half;
    }

    // The ground as numbers, so that a flood over ten thousand hexes is an array walk and not ten thousand look-ups.
    private readonly int _q0, _row0, _columns, _rows;
    private readonly (int To, double Price)[]?[] _links;
    private readonly PriorityQueue<int, double> _open = new();

    private int IndexOf(Hex hex)
    {
        int c = hex.Q - _q0, r = hex.R + (int)Math.Floor(hex.Q / 2.0) - _row0;
        return c < 0 || r < 0 || c >= _columns || r >= _rows ? -1 : c * _rows + r;
    }

    private Hex HexAt(int index)
    {
        var q = index / _rows + _q0;
        return new Hex(q, index % _rows + _row0 - (int)Math.Floor(q / 2.0));
    }

    private int _power;

    /// <summary>With the power off the fence is no wall any more, and every way worked out before goes round it.</summary>
    private void ForgetOldWays()
    {
        if (_power == Field.PowerCuts) return;
        _power = Field.PowerCuts;
        Array.Clear(_links);
        _floods.Clear();
        _floodOrder.Clear();
    }

    private (int To, double Price)[] LinksFrom(int index)
        => _links[index] ??= Field.StepsFrom(HexAt(index)).Select(s => (IndexOf(s.To), s.Price)).Where(s => s.Item1 >= 0).ToArray();

    /// <summary>Points of walking from every hex to a goal, over the whole map.</summary>
    public Distances Flood(Hex goal)
    {
        ForgetOldWays();
        if (_floods.TryGetValue(goal, out var known)) return known;
        var cost = new double[_links.Length];
        Array.Fill(cost, double.PositiveInfinity);
        var start = IndexOf(goal);
        if (start >= 0)
        {
            cost[start] = 0;
            _open.Clear();
            _open.Enqueue(start, 0);
            while (_open.TryDequeue(out var at, out var spent))
            {
                if (spent > cost[at]) continue;
                foreach (var (to, price) in LinksFrom(at))
                {
                    var next = spent + price;
                    if (cost[to] <= next) continue;
                    cost[to] = next;
                    _open.Enqueue(to, next);
                }
            }
        }

        if (_floodOrder.Count >= FloodsKept) _floods.Remove(_floodOrder.Dequeue());
        _floodOrder.Enqueue(goal);
        return _floods[goal] = new Distances(this, cost);
    }

    /// <summary>What it is to walk to one place from anywhere, in points.</summary>
    internal sealed class Distances
    {
        private readonly Lay _lay;
        private readonly double[] _cost;

        internal Distances(Lay lay, double[] cost) => (_lay, _cost) = (lay, cost);

        /// <summary>Infinite where there is no way.</summary>
        public double this[Hex from] => _lay.IndexOf(from) is >= 0 and var i ? _cost[i] : double.PositiveInfinity;

        internal double At(int index) => _cost[index];

        public bool Reaches(Hex from) => !double.IsInfinity(this[from]);
    }

    /// <summary>Metres of walking between two places at five points a metre, or null when there is no way.</summary>
    public double? Walk(Hex from, Hex to) => Flood(to)[from] is var ap && double.IsInfinity(ap) ? null : ap / 5.0;

    /// <summary>
    /// A way there that would rather go round than cross ground with a toll on it. Every hex in order, the start first; empty if there
    /// is none.
    /// </summary>
    public IReadOnlyList<Hex> Route(Hex from, Hex to, Func<Hex, double> toll)
    {
        // The unladen distance to the goal is a floor on what is left, so the search leans the right way and stops early.
        var left = Flood(to);
        if (!left.Reaches(from)) return Array.Empty<Hex>();

        int start = IndexOf(from), end = IndexOf(to);
        var cost = new Dictionary<int, double> { [start] = 0 };
        var back = new Dictionary<int, int>();
        var tolls = new Dictionary<int, double>();
        var closed = new HashSet<int>();
        _open.Clear();
        _open.Enqueue(start, left[from]);
        while (_open.TryDequeue(out var at, out _))
        {
            if (at == end) break;
            if (!closed.Add(at)) continue;
            var so = cost[at];
            foreach (var (next, price) in LinksFrom(at))
            {
                if (closed.Contains(next) || double.IsInfinity(left.At(next))) continue;
                if (!tolls.TryGetValue(next, out var fee)) tolls[next] = fee = toll(HexAt(next));
                var total = so + price + fee;
                if (cost.TryGetValue(next, out var old) && old <= total) continue;
                cost[next] = total;
                back[next] = at;
                _open.Enqueue(next, total + left.At(next));
            }
        }

        if (!cost.ContainsKey(end)) return Array.Empty<Hex>();
        var way = new List<Hex> { to };
        for (var i = end; i != start;) way.Add(HexAt(i = back[i]));
        way.Reverse();
        return way;
    }

    /// <summary>The nearest hex to a point that can be stood on and walked to from somewhere, looking outwards.</summary>
    public Hex? Near(Point at, int rings = 6, Func<Hex, bool>? also = null)
    {
        var centre = at.Hex();
        Hex? best = null;
        var bestAway = double.MaxValue;
        foreach (var hex in Around(centre, rings))
        {
            var away = hex.Point().DistanceTo(at);
            if (away >= bestAway || !Field.CanStand(hex) || (also is not null && !also(hex))) continue;
            best = hex;
            bestAway = away;
        }

        return best;
    }

    public static IEnumerable<Hex> Around(Hex centre, int radius)
    {
        for (var q = -radius; q <= radius; q++)
            for (var r = Math.Max(-radius, -q - radius); r <= Math.Min(radius, -q + radius); r++)
                yield return new Hex(centre.Q + q, centre.R + r);
    }

    public static double Away(Point a, Point b, Point p)
    {
        double dx = b.X - a.X, dz = b.Z - a.Z, length2 = dx * dx + dz * dz;
        var t = length2 < 1e-12 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Z - a.Z) * dz) / length2, 0, 1);
        return p.DistanceTo(new Point(a.X + dx * t, a.Z + dz * t));
    }

    private static Point[] Corners(Prop p)
    {
        var (sin, cos) = Math.SinCos(p.TurnDegrees * Math.PI / 180);
        Point At(double u, double v) => new(p.Centre.X + u * cos - v * sin, p.Centre.Z + u * sin + v * cos);
        double w = p.Width / 2, d = p.Depth / 2;
        return new[] { At(-w, -d), At(w, -d), At(w, d), At(-w, d) };
    }
}
