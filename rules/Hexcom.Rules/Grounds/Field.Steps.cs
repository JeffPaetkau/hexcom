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
    /// <param name="At">Where that hex is in the field's arrays: a search over the whole site asks it a hundred thousand times.</param>
    private readonly record struct Link(Hex To, int At, double Price, StepKind Kind, Box? Door, Hex SqueezeA, Hex SqueezeB, bool Diagonal);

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
    /// <param name="friends">Who can be squeezed past where there is no way round worth the walk, and in whose hexes nobody stops.</param>
    /// <param name="fallen">Who can be stepped over in the same way.</param>
    /// <param name="feet">Where those opponents stand, if one of them stands off his hex's own place.</param>
    internal Ways Explore(Hex from, double budget, Walker walker, IReadOnlyCollection<Hex> closed, IReadOnlyCollection<Occupant>? friends = null, IReadOnlyCollection<Occupant>? fallen = null)
    {
        var taken = new Dictionary<Hex, int>();
        foreach (var friend in friends ?? Array.Empty<Occupant>()) taken[friend.Hex] = friend.Id;
        var lying = new Dictionary<Hex, int>();
        foreach (var body in fallen ?? Array.Empty<Occupant>()) lying[body.Hex] = body.Id;
        var standing = taken.Select(t => (t.Key, Man: (At: Stand(t.Key), Id: t.Value))).ToArray();
        var down = lying.Select(t => (t.Key, Man: (At: Stand(t.Key), Id: t.Value))).ToArray();
        List<(Spot At, int Id)> near = new(), low = new();
        var ways = new Ways(this, from, _links.Length) { Friends = standing.DistinctBy(s => s.Man.Id).ToDictionary(s => s.Man.Id, s => s.Man.At) };
        var bodies = closed.Select(h => Stand(h)).ToArray();
        var frontier = new PriorityQueue<int, double>();
        ways.Put(IndexOf(from), from, new Way(0, 0, from, StepKind.Walk, null, null, null));
        if (IndexOf(from) is >= 0 and var first) frontier.Enqueue(first, 0);

        while (frontier.TryDequeue(out var at, out var soFar))
        {
            var (spent, least) = ways.At(at);
            if (soFar > least + 1e-9) continue;

            var here = HexAt(at);
            near.Clear();
            foreach (var (hex, man) in standing)
                if (hex.DistanceTo(here) <= 3) near.Add(man);
            low.Clear();
            foreach (var (hex, man) in down)
                if (hex.DistanceTo(here) <= 3) low.Add(man);

            foreach (ref readonly var link in LinksFrom(at, here).AsSpan())
            {
                var price = PriceOf(link, walker);
                if (price is not { } step) continue;

                // What he pays and what he goes by are two things: getting past a friend costs him little, and he goes a good way round to avoid it.
                int? past = near.Count > 0 ? Past(here, link.To, near, Prices.Shoulders) : null, over = low.Count > 0 && !lying.ContainsKey(here) ? Past(here, link.To, low, Prices.OverFallen) : null;
                if (past is null && taken.Count > 0 && taken.TryGetValue(link.To, out var there)) past = there;
                double more = 0, dearer = over is null ? 0 : Prices.RoundFallen;
                if (past is not null && !taken.ContainsKey(here)) (more, dearer) = (Prices.PastFriend, dearer + Prices.RoundFriend);

                var total = spent + step + more;
                if (Math.Round(total, MidpointRounding.AwayFromZero) > budget) continue;
                var weight = soFar + step + dearer;
                if (ways.At(link.At).Weight <= weight + 1e-9) continue;
                if (closed.Contains(link.To) || Brushes(Stand(here), Stand(link.To), bodies)) continue;

                // Between two soldiers standing shoulder to shoulder there is no way through.
                if (link.Diagonal && Full(link.SqueezeA) && Full(link.SqueezeB)) continue;

                ways.Put(link.At, link.To, new Way(total, weight, here, link.Kind, link.Door is { Gone: false } ? link.Door.Id : null, past, over));
                frontier.Enqueue(link.At, weight);
            }
        }

        foreach (var hex in ways.Hexes.ToList())
            if (hex != from && (taken.ContainsKey(hex) || lying.ContainsKey(hex))) ways.Bar(hex);

        return ways;

        bool Full(Hex hex) => closed.Contains(hex) || taken.ContainsKey(hex);
    }

    /// <summary>The one a step would come closest to, if that is too close.</summary>
    private int? Past(Hex from, Hex to, List<(Spot At, int Id)> near, double within)
    {
        int? past = null;
        var least = within;
        Spot a = Stand(from), b = Stand(to);
        foreach (var (at, id) in near)
        {
            var away = Plan.DistanceTo(a.Plan, b.Plan, at.Plan);
            if (away < least && Touches(a, b, at)) (past, least) = (id, away);
        }

        return past;
    }

    /// <summary>
    /// On which side of a man there is most room for somebody going from one place to another: the side he does not stand on, if the way goes beside
    /// him, and otherwise the one where the nearest wall or thing is further off.
    /// </summary>
    internal Hand RoomBeside(Spot a, Spot b, Spot man)
    {
        double dx = b.X - a.X, dz = b.Z - a.Z, metres = Math.Max(1e-6, Math.Sqrt(dx * dx + dz * dz));
        double rx = -dz / metres, rz = dx / metres;
        var off = (man.X - a.X) * rx + (man.Z - a.Z) * rz;
        if (Math.Abs(off) > 0.15) return off > 0 ? Hand.Left : Hand.Right;
        return Free(-1) > Free(1) ? Hand.Left : Hand.Right;

        double Free(int side)
        {
            var free = 0.0;
            for (var metre = 0.2; metre < 1.3; metre += 0.2)
            {
                if (new[] { 0.5, 1.2 }.Any(up => !Sees(man with { Y = man.Y + up }, new Spot(man.X + rx * side * metre, man.Y + up, man.Z + rz * side * metre)))) break;
                free = metre;
            }

            return free;
        }
    }

    /// <summary>Whether a step would shoulder past one of some bodies: in a passage one man wide nobody slips by.</summary>
    internal bool Brushes(Spot a, Spot b, params Spot[] bodies)
    {
        foreach (var body in bodies)
            if (Plan.DistanceTo(a.Plan, b.Plan, body.Plan) < 0.6 && Touches(a, b, body)) return true;
        return false;
    }

    /// <summary>Whether somebody on his way so near a man is on the same floor and the same side of a partition.</summary>
    private bool Touches(Spot a, Spot b, Spot body)
    {
        return Math.Abs(body.Y - b.Y) < 1.5 && (Sees(Up(a), Up(body)) || Sees(Up(b), Up(body)));

        static Spot Up(Spot feet) => feet with { Y = feet.Y + 1.2 };
    }

    private static double? PriceOf(in Link link, Walker walker)
    {
        var price = link.Price * walker.Rate;
        if (link.Door is not { Gone: false } door) return price;
        if (door.Locked && !walker.Keys) return null;
        return price + walker.DoorPrice;
    }

    private Link[] LinksFrom(Hex hex) => LinksFrom(IndexOf(hex), hex);

    private Link[] LinksFrom(int index, Hex hex) => index < 0 ? Array.Empty<Link>() : _links[index] ??= FindLinks(hex);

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
        return new Link(to, IndexOf(to), metre * metres + extra, kind, door, default, default, diagonal);
    }

    /// <summary>The step from a hex through a window once its pane is out, and the price of it before a soldier's own rates; null if he does not stand before it.</summary>
    internal NextStep? ThroughPane(Hex from, string paneId)
    {
        var pane = _openings[paneId];
        if (pane.Gone || !CanStand(from)) return null;
        NextStep? best = null;
        pane.Gone = true;
        foreach (var (to, metres, diagonal) in Hex.Directions.Select(d => (Add(from, d), 1.0, false)).Concat(Diagonals.Select(d => (Add(from, d.Step), Math.Sqrt(3), true))))
            if (Step(from, to, metres, diagonal) is { } link && (best is not { } had || link.Price < had.Price)
                && pane.Crosses(Stand(from).X, Stand(from).Z, Stand(to).X, Stand(to).Z, 0, out _, out _)) best = new NextStep(to, link.Price, link.Kind);
        pane.Gone = false;
        return best;
    }

    /// <summary>What lies across the straight way between two places, for a man who keeps so far from it.</summary>
    internal IEnumerable<Box> Between(Spot a, Spot b, double room)
    {
        var level = Math.Min(a.Y, b.Y);
        var (x0, x1, z0, z1) = (CellX(Math.Min(a.X, b.X) - room), CellX(Math.Max(a.X, b.X) + room), CellZ(Math.Min(a.Z, b.Z) - room), CellZ(Math.Max(a.Z, b.Z) + room));
        return Enumerable.Range(x0, x1 - x0 + 1).SelectMany(i => Enumerable.Range(z0, z1 - z0 + 1).SelectMany(j => _cells[i + j * _cellsX] ?? Enumerable.Empty<Box>())).Distinct().Where(box =>
        {
            if (box.Gone && box.Kind != BoxKind.Door) return false;
            var bottom = BaseOf(box, box.Kind == BoxKind.Prop ? box.Centre.X : (a.X + b.X) / 2, (a.Z + b.Z) / 2) - level;
            return bottom + box.Height > Prices.StepOver && bottom < 1.7 && box.Crosses(a.X, a.Z, b.X, b.Z, room, out _, out _);
        });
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

            Way(foot).Add(new Link(head, IndexOf(head), up, kind, null, default, default, false));
            Way(head).Add(new Link(foot, IndexOf(foot), down, kind, null, default, default, false));
        }

        return climbs;

        List<Link> Way(Hex hex) => climbs.TryGetValue(hex, out var list) ? list : climbs[hex] = new List<Link>();
    }
}

/// <summary>How a hex is best got to: the step into it, and what it comes to from the start.</summary>
/// <param name="Weight">The price, and more for every friend squeezed past: the best way is the one with least of this.</param>
internal readonly record struct Way(double Price, double Weight, Hex Via, StepKind Kind, string? Door, int? Past, int? Over);

/// <summary>The tree of best ways from one hex.</summary>
internal sealed class Ways
{
    // In pieces, so that a search over the whole site leaves nothing big behind it: big pieces of memory wait for a full collection.
    private const int Piece = 256;

    private readonly Field _field;
    private readonly List<(Hex Hex, Way Way)[]> _ways = new();
    private readonly HashSet<Hex> _barred = new();

    /// <summary>For every hex of the field the place of its way among the ways, counted from one, or 0 if it has not been got to.</summary>
    private readonly ushort[] _places;

    private int _count;

    public Ways(Field field, Hex start, int hexes)
    {
        _field = field;
        Start = start;
        _places = new ushort[hexes];
    }

    /// <summary>Where those stand who may be squeezed past.</summary>
    public required IReadOnlyDictionary<int, Spot> Friends { private get; init; }

    public Hex Start { get; }

    /// <summary>Everywhere he may stop, in the order it was first got to.</summary>
    public IEnumerable<Hex> Hexes
    {
        get
        {
            for (var i = 0; i < _count; i++)
                if (_ways[i / Piece][i % Piece].Hex is var hex && !_barred.Contains(hex)) yield return hex;
        }
    }

    /// <summary>Whether he may stop there.</summary>
    public bool Has(Hex hex) => Known(hex) is not null && !_barred.Contains(hex);

    /// <param name="index">Where the field keeps that hex; less than 0 only for a start outside of it, from which nobody gets anywhere.</param>
    public void Put(int index, Hex hex, Way way)
    {
        var place = index < 0 ? 0 : _places[index];
        if (place == 0)
        {
            if (_count % Piece == 0) _ways.Add(new (Hex, Way)[Piece]);
            place = ++_count;
            if (index >= 0) _places[index] = checked((ushort)place);
        }

        _ways[(place - 1) / Piece][(place - 1) % Piece] = (hex, way);
    }

    public void Bar(Hex hex) => _barred.Add(hex);

    /// <summary>What it costs to get to a place of the field, and what it weighs; without end where he has not got to.</summary>
    public (double Price, double Weight) At(int index)
    {
        var place = _places[index] - 1;
        if (place < 0) return (double.PositiveInfinity, double.PositiveInfinity);
        ref readonly var way = ref _ways[place / Piece][place % Piece].Way;
        return (way.Price, way.Weight);
    }

    private Way? Known(Hex hex)
        => _field.IndexOf(hex) is >= 0 and var index ? _places[index] is > 0 and var place ? _ways[(place - 1) / Piece][(place - 1) % Piece].Way : null
            : hex == Start ? _ways[0][0].Way : null;

    public double PriceOf(Hex hex) => Known(hex)?.Price ?? double.PositiveInfinity;

    public int CostOf(Hex hex) => (int)Math.Round(PriceOf(hex), MidpointRounding.AwayFromZero);

    /// <summary>The way to a hex, beginning with the start at tick <paramref name="from"/>.</summary>
    public IReadOnlyList<PathStep> PathTo(Hex hex, double facing, int from = 0)
    {
        var back = new List<Hex>();
        for (var at = hex; at != Start; at = Known(at)!.Value.Via) back.Add(at);
        back.Reverse();

        var path = new List<PathStep> { new(Start, _field.Stand(Start), from, facing, StepKind.Walk) };
        foreach (var next in back)
        {
            var last = path[^1];
            var way = Known(next)!.Value;
            facing = Bearing.Of(last.Hex, next) ?? facing;
            var spot = _field.Stand(next);
            path.Add(new PathStep(next, spot, from + CostOf(next), facing, way.Kind, way.Door)
            {
                Squeezes = way.Past, Room = way.Past is { } friend ? _field.RoomBeside(last.Spot, spot, Friends[friend]) : default, Over = way.Over,
            });
        }

        return path;
    }
}
