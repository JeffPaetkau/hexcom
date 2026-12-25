using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Grounds;

/// <summary>Who is going: what the ground costs him and what he may walk through.</summary>
/// <param name="Rate">His multiplier on every stride, gait included.</param>
/// <param name="DoorPrice">What opening a door on the way costs him.</param>
/// <param name="Keys">Whether locked doors open for him.</param>
public readonly record struct Walker(double Rate, double DoorPrice, bool Keys);

/// <summary>A step that could be taken from a hex.</summary>
public readonly record struct NextStep(Hex To, double Price, StepKind Kind);

public sealed partial class Field
{
    /// <summary>One way out of a hex.</summary>
    private readonly record struct Link(Hex To, double Price, StepKind Kind, Box? Door, Hex SqueezeA, Hex SqueezeB, bool Diagonal);

    // The twelve directions: the six neighbours, then the six between them, each with the two it squeezes past.
    private static readonly (Hex Step, Hex A, Hex B)[] Diagonals = Enumerable.Range(0, 6).Select(i =>
    {
        Hex a = Hex.Directions[i], b = Hex.Directions[(i + 1) % 6];
        return (new Hex(a.Q + b.Q, a.R + b.R), a, b);
    }).ToArray();

    private readonly Link[]?[] _links;
    private readonly Dictionary<Hex, List<Link>> _climbs;

    /// <summary>
    /// The ways out of one hex: where to, the price of a plain walk before any soldier's own rates, and how. Doors that are shut count as
    /// passable, locked or not, without the price of opening them. For minds that weigh routes for themselves.
    /// </summary>
    public IReadOnlyList<NextStep> StepsFrom(Hex hex)
    {
        var index = IndexOf(hex);
        if (index < 0) return Array.Empty<NextStep>();
        return _steps[index] ??= LinksFrom(hex).Select(l => new NextStep(l.To, l.Price, l.Kind)).ToArray();
    }

    /// <summary>The shut door between two hexes a step apart, if there is one.</summary>
    internal string? ShutBetween(Hex from, Hex to)
    {
        foreach (var link in LinksFrom(from))
            if (link.To == to) return link.Door is { Gone: false } door ? door.Id : null;
        return null;
    }

    /// <summary>The doors that a step out of a hex goes through.</summary>
    internal IEnumerable<string> Doors(Hex hex) => LinksFrom(hex).Where(l => l.Door is not null).Select(l => l.Door!.Id);

    private readonly NextStep[]?[] _steps;

    /// <summary>
    /// Everywhere within a budget of a hex by the cheapest way. The sum along a way is kept exact and only totals are rounded, so a
    /// long path never drifts from its length.
    /// </summary>
    /// <param name="closed">Hexes that cannot be entered: opponents known to be there.</param>
    /// <param name="taken">Hexes that can be passed through and not stopped in: friends.</param>
    internal Ways Explore(Hex from, double budget, Walker walker, IReadOnlyCollection<Hex> closed, IReadOnlyCollection<Hex> taken)
    {
        var ways = new Ways(this, from, walker);
        var bodies = closed.Select(Stand).ToArray();
        var frontier = new PriorityQueue<Hex, double>();
        ways.Put(from, 0, from, default);
        frontier.Enqueue(from, 0);

        while (frontier.TryDequeue(out var here, out var soFar))
        {
            if (soFar > ways.PriceOf(here) + 1e-9) continue;

            foreach (var link in LinksFrom(here))
            {
                var price = PriceOf(link, walker);
                if (price is not { } step) continue;

                var total = soFar + step;
                if (Math.Round(total, MidpointRounding.AwayFromZero) > budget) continue;
                if (ways.PriceOf(link.To) <= total + 1e-9) continue;
                if (closed.Contains(link.To) || Brushes(Stand(here), Stand(link.To), bodies)) continue;

                // Between two soldiers standing shoulder to shoulder there is no way through.
                if (link.Diagonal && Full(link.SqueezeA) && Full(link.SqueezeB)) continue;

                ways.Put(link.To, total, here, (link.Kind, link.Door is { Gone: false } ? link.Door.Id : null));
                frontier.Enqueue(link.To, total);
            }
        }

        foreach (var hex in ways.Hexes.ToList())
            if (hex != from && taken.Contains(hex)) ways.Bar(hex);

        return ways;

        bool Full(Hex hex) => closed.Contains(hex) || taken.Contains(hex);
    }

    /// <summary>Whether a step would shoulder past one of some bodies: in a passage one man wide nobody slips by.</summary>
    internal bool Brushes(Spot a, Spot b, params Spot[] bodies)
    {
        foreach (var body in bodies)
            if (Math.Abs(body.Y - b.Y) < 1.5 && Plan.DistanceTo(a.Plan, b.Plan, body.Plan) < 0.6 && (Sees(Up(a), Up(body)) || Sees(Up(b), Up(body)))) return true;
        return false;

        // Through a partition they do not touch.
        static Spot Up(Spot feet) => feet with { Y = feet.Y + 1.2 };
    }

    private static double? PriceOf(Link link, Walker walker)
    {
        var price = link.Price * walker.Rate;
        if (link.Door is not { Gone: false } door) return price;
        if (door.Locked && !walker.Keys) return null;
        return price + walker.DoorPrice;
    }

    private IEnumerable<Link> LinksFrom(Hex hex)
    {
        var index = IndexOf(hex);
        if (index < 0) return Array.Empty<Link>();
        return _links[index] ??= FindLinks(hex);
    }

    private Link[] FindLinks(Hex hex)
    {
        if (!CanStand(hex)) return Array.Empty<Link>();

        var links = new List<Link>(12);
        foreach (var d in Hex.Directions)
            if (Step(hex, Add(hex, d), 1, false) is { } link) links.Add(link);
        foreach (var (step, a, b) in Diagonals)
            if (Step(hex, Add(hex, step), Math.Sqrt(3), true) is { } link) links.Add(link with { SqueezeA = Add(hex, a), SqueezeB = Add(hex, b) });
        if (_climbs.TryGetValue(hex, out var climbs)) links.AddRange(climbs);
        return links.ToArray();
    }

    private static Hex Add(Hex a, Hex b) => new(a.Q + b.Q, a.R + b.R);

    /// <summary>The step from one hex to another near it, or null if something forbids it.</summary>
    private Link? Step(Hex from, Hex to, double metres, bool diagonal)
    {
        if (!CanStand(to)) return null;

        Spot a = Stand(from), b = Stand(to);
        var rise = b.Y - a.Y;
        double extra = 0;
        var kind = StepKind.Walk;

        if (OnDeck(from) != OnDeck(to) || (OnDeck(from) && Math.Abs(rise) > 0.01))
        {
            // Onto or off a raised floor: a kerb, a scramble, or not at all.
            if (Math.Abs(rise) > Prices.VaultHeight) return null;
            if (Math.Abs(rise) > Prices.StepOver)
            {
                kind = StepKind.Vault;
                extra = Prices.Vault + Prices.VaultPerMetre * Math.Abs(rise);
            }
        }
        else
        {
            if (Math.Abs(rise) / metres > Prices.MaxGrade) return null;
            extra = rise > 0 ? Prices.Up * rise : Prices.Down * -rise;
        }

        Box? door = null;
        double vault = 0;
        _stamp++;
        for (var i = CellX(Math.Min(a.X, b.X)); i <= CellX(Math.Max(a.X, b.X)); i++)
        for (var j = CellZ(Math.Min(a.Z, b.Z)); j <= CellZ(Math.Max(a.Z, b.Z)); j++)
        foreach (var box in _cells[i + j * _cellsX] ?? Enumerable.Empty<Box>())
        {
            if (box.Stamp == _stamp) continue;
            box.Stamp = _stamp;
            if (box.Gone && box.Kind != BoxKind.Door) continue;

            var level = Math.Min(a.Y, b.Y);
            var bottom = BaseOf(box, box.Kind == BoxKind.Prop ? box.Centre.X : (a.X + b.X) / 2, (a.Z + b.Z) / 2) - level;
            var top = bottom + box.Height;
            if (top <= Prices.StepOver || bottom >= 1.7) continue;

            // Going straight between neighbours he only has to miss it; cutting between two hexes he wants room for his shoulders.
            var low = top <= Prices.VaultHeight && bottom < 0.5 && box.Kind != BoxKind.Door;
            var margin = diagonal && !low && box.Kind != BoxKind.Door ? Prices.Squeeze : 0;
            if (!box.Crosses(a.X, a.Z, b.X, b.Z, margin, out _, out _)) continue;

            if (box.Kind == BoxKind.Door) door = box;
            else if (low && box.Matter != Matter.Field) vault = Math.Max(vault, top);
            else return null;
        }

        if (vault > 0)
        {
            if (door is not null) return null;
            kind = StepKind.Vault;
            extra += Prices.Vault + Prices.VaultPerMetre * vault;
        }

        if (door is not null) kind = StepKind.Doorway;
        var metre = !OnDeck(to) && Site.Ground.SurfaceAt(b.X, b.Z) == Surface.Paved ? Prices.PavedMetre : Prices.Metre;
        return new Link(to, metre * metres + extra, kind, door, default, default, diagonal);
    }

    private Dictionary<Hex, List<Link>> Climbs()
    {
        var climbs = new Dictionary<Hex, List<Link>>();
        foreach (var climb in Site.Climbs)
        {
            // The head is on whichever of the two is the deck, whatever order they were written in.
            if (Nearest(climb.Foot, onDeck: false, within: 2.5) is not { } foot || Nearest(climb.Head, onDeck: true, within: 2.5) is not { } head) continue;

            Spot a = Stand(foot), b = Stand(head);
            var rise = Math.Abs(b.Y - a.Y);
            var flat = a.Plan.DistanceTo(b.Plan);
            var up = climb.Ladder ? Prices.LadderMetre * rise + Prices.Metre * Math.Min(flat, 1) : Prices.Metre * flat + Prices.Up * rise;
            var down = climb.Ladder ? up : Prices.Metre * flat + Prices.Down * rise;
            var kind = climb.Ladder ? StepKind.Ladder : StepKind.Stairs;

            Way(foot).Add(new Link(head, up, kind, null, default, default, false));
            Way(head).Add(new Link(foot, down, kind, null, default, default, false));
        }

        return climbs;

        List<Link> Way(Hex hex) => climbs.TryGetValue(hex, out var list) ? list : climbs[hex] = new List<Link>();
    }
}

/// <summary>The tree of cheapest ways from one hex.</summary>
internal sealed class Ways
{
    private readonly Field _field;
    private readonly Walker _walker;
    private readonly Dictionary<Hex, (double Price, Hex Via, StepKind Kind, string? Door)> _ways = new();
    private readonly HashSet<Hex> _barred = new();

    public Ways(Field field, Hex start, Walker walker)
    {
        _field = field;
        _walker = walker;
        Start = start;
    }

    public Hex Start { get; }

    public IEnumerable<Hex> Hexes => _ways.Keys.Where(h => !_barred.Contains(h));

    public void Put(Hex hex, double price, Hex via, (StepKind Kind, string? Door) how) => _ways[hex] = (price, via, how.Kind, how.Door);

    public void Bar(Hex hex) => _barred.Add(hex);

    public double PriceOf(Hex hex) => _ways.TryGetValue(hex, out var w) ? w.Price : double.PositiveInfinity;

    public int CostOf(Hex hex) => (int)Math.Round(PriceOf(hex), MidpointRounding.AwayFromZero);

    /// <summary>The way to a hex, beginning with the start at tick <paramref name="from"/>.</summary>
    public IReadOnlyList<PathStep> PathTo(Hex hex, double facing, int from = 0)
    {
        var back = new List<Hex>();
        for (var at = hex; at != Start; at = _ways[at].Via) back.Add(at);
        back.Reverse();

        var path = new List<PathStep> { new(Start, _field.Stand(Start), from, facing, StepKind.Walk) };
        foreach (var next in back)
        {
            var last = path[^1];
            var way = _ways[next];
            facing = Bearing.Of(last.Hex, next) ?? facing;
            path.Add(new PathStep(next, _field.Stand(next), from + CostOf(next), facing, way.Kind, way.Door));
        }

        return path;
    }
}
