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

    private readonly Dictionary<Hex, Dictionary<Hex, double>> _floods = new();
    private readonly Queue<Hex> _floodOrder = new();
    private readonly Dictionary<Hex, bool> _cover = new();
    private readonly List<(Point A, Point B, double Reach)> _edges = new();

    public Lay(Field field)
    {
        Field = field;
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

    /// <summary>Whether there is something here to get behind, whichever side of it that is.</summary>
    public bool HasCover(Hex hex)
    {
        if (_cover.TryGetValue(hex, out var known)) return known;
        var p = hex.Point();
        return _cover[hex] = _edges.Any(e => Away(e.A, e.B, p) <= e.Reach);
    }

    /// <summary>Points of walking from every hex to a goal, over the whole map.</summary>
    public IReadOnlyDictionary<Hex, double> Flood(Hex goal)
    {
        if (_floods.TryGetValue(goal, out var known)) return known;
        var cost = new Dictionary<Hex, double> { [goal] = 0 };
        var open = new PriorityQueue<Hex, double>();
        open.Enqueue(goal, 0);
        while (open.TryDequeue(out var at, out var spent))
        {
            if (spent > cost[at]) continue;
            foreach (var step in Field.StepsFrom(at))
            {
                var next = spent + step.Price;
                if (cost.TryGetValue(step.To, out var old) && old <= next) continue;
                cost[step.To] = next;
                open.Enqueue(step.To, next);
            }
        }

        if (_floodOrder.Count >= FloodsKept) _floods.Remove(_floodOrder.Dequeue());
        _floodOrder.Enqueue(goal);
        return _floods[goal] = cost;
    }

    /// <summary>Metres of walking between two places at five points a metre, or null when there is no way.</summary>
    public double? Walk(Hex from, Hex to) => Flood(to).TryGetValue(from, out var ap) ? ap / 5.0 : null;

    /// <summary>
    /// A way there that would rather go round than cross ground with a toll on it. Every hex in order, the start first; empty if there
    /// is none.
    /// </summary>
    public IReadOnlyList<Hex> Route(Hex from, Hex to, Func<Hex, double> toll)
    {
        // The unladen distance to the goal is a floor on what is left, so the search leans the right way and stops early.
        var left = Flood(to);
        if (!left.ContainsKey(from)) return Array.Empty<Hex>();

        var cost = new Dictionary<Hex, double> { [from] = 0 };
        var back = new Dictionary<Hex, Hex>();
        var open = new PriorityQueue<Hex, double>();
        var closed = new HashSet<Hex>();
        open.Enqueue(from, left[from]);
        while (open.TryDequeue(out var at, out _))
        {
            if (at == to) break;
            if (!closed.Add(at)) continue;
            foreach (var step in Field.StepsFrom(at))
            {
                if (closed.Contains(step.To) || !left.TryGetValue(step.To, out var rest)) continue;
                var next = cost[at] + step.Price + toll(step.To);
                if (cost.TryGetValue(step.To, out var old) && old <= next) continue;
                cost[step.To] = next;
                back[step.To] = at;
                open.Enqueue(step.To, next + rest);
            }
        }

        if (!cost.ContainsKey(to)) return Array.Empty<Hex>();
        var way = new List<Hex> { to };
        while (way[^1] != from) way.Add(back[way[^1]]);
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
