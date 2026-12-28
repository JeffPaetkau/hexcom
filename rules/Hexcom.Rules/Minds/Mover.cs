using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Minds;

/// <summary>Getting somewhere that is further than one turn: straight there, or by a way that keeps something between him and trouble.</summary>
internal sealed class Mover
{
    private readonly Lay _lay;
    private readonly Fighter _fighter;

    public Mover(Lay lay, Fighter fighter)
    {
        _lay = lay;
        _fighter = fighter;
    }

    /// <summary>How whoever is deciding goes where nothing else is said: at a walk, or at a run when there is a reason.</summary>
    public Gait Pace { get; set; }

    /// <summary>The nearest he can get to a place this turn for so many points. Null when he is as near as he will get.</summary>
    public Hex? Straight(SideView view, Soldier me, Hex goal, int budget, Gait? pace = null, Func<Hex, bool>? allowed = null)
    {
        var gait = pace ?? Pace;
        var flood = _lay.Flood(goal);
        if (!flood.Reaches(me.Hex)) return null;
        var now = flood[me.Hex];
        var best = (Hex: (Hex?)null, Left: now - 1);
        foreach (var r in view.Reach(me, gait, Math.Min(budget, me.Ap)).All)
        {
            var left = flood[r.Hex];
            if (r.Hex == me.Hex || left >= best.Left) continue;
            if (allowed is not null && !allowed(r.Hex)) continue;
            best = (r.Hex, left);
        }

        return best.Hex;
    }

    /// <summary>
    /// The next leg of a way that goes round ground the threats can see, stopping if it can behind something. <paramref name="fear"/> is how
    /// many points of walking a hit point of danger is worth going round for.
    /// </summary>
    public Hex? Covered(SideView view, Soldier me, Hex goal, int budget, IReadOnlyList<Threat> threats, IReadOnlyList<Soldier> mates,
        double fear = 1.2, Gait? pace = null, Func<Hex, double>? also = null, double openly = 0.8)
    {
        var gait = pace ?? Pace;
        // A route is a broad choice: the worst few of them, looked at from every other hex, settle it at a fraction of the work.
        var worst = threats.OrderByDescending(t => t.Credence).Take(3).ToList();
        var seen = new Dictionary<Hex, double>();
        double Toll(Hex h)
        {
            var toll = also?.Invoke(h) ?? 0;
            var near = new Hex(h.Q & ~1, h.R & ~1);
            if (!view.Field.CanStand(near)) near = h;
            if (!seen.TryGetValue(near, out var danger)) seen[near] = danger = fear * _fighter.Danger(near, Stance.Standing, worst);
            toll += danger + Dread(h);
            foreach (var m in mates)
                if (_lay.Metres(h, m.Hex) < 2.5) toll += 3;
            return toll;
        }

        var way = _lay.Route(me.Hex, goal, Toll);
        if (way.Count < 2) return Straight(view, me, goal, budget, gait) is { } straight && !_fighter.Deadly(Way(view, straight, gait)) ? straight : null;

        var reach = view.Reach(me, gait, Math.Min(budget, me.Ap));
        var legs = new List<(Hex Hex, double Score)>();
        var along = 0.0;
        var rate = me.Stats.Costs.Movement * view.Field.Prices.At(gait);
        for (var i = 1; i < way.Count; i++)
        {
            along += _lay.Metres(way[i - 1], way[i]) * 5 * rate;
            if (reach.At(way[i]) is not { } r) continue;
            // The order goes by the cheapest way, not by this one: stop before the two part company.
            if (r.Cost < along * 0.75 - 6) break;
            legs.Add((way[i], i + (_lay.HasCover(way[i]) ? 3.5 : 0) - 0.35 * _fighter.Danger(way[i], Stance.Crouching, threats)));
        }

        // The order takes its own way there: of the likely ends, the one whose way shows him least.
        Hex? best = null;
        var most = double.MinValue;
        var refused = false;
        foreach (var (hex, score) in legs.OrderByDescending(l => l.Score).Take(7))
        {
            var walked = Way(view, hex, gait);
            if (_fighter.Deadly(walked))
            {
                refused = true;
                continue;
            }

            var net = score - openly * Open(walked, worst);
            if (net > most) (most, best) = (net, hex);
        }

        // Better to stay put than to go where the last one was shot.
        if (best is not null || refused) return best;
        return Straight(view, me, goal, budget, gait) is { } on && !_fighter.Deadly(Way(view, on, gait)) ? on : null;
    }

    /// <summary>What it costs to cross a hex for what has happened there lately, in points.</summary>
    public Func<Hex, double> Dread { get; set; } = _ => 0;

    /// <summary>The hexes an order to go there would really cross.</summary>
    public static IReadOnlyList<Hex> Way(SideView view, Hex to, Gait gait)
        => view.Plan(new MoveOrder(to, gait)) is { Allowed: true, Move: { } move } ? move.Steps.Select(s => s.Hex).ToList() : Array.Empty<Hex>();

    /// <summary>Metres of a way on which one of them could draw a bead on somebody walking it.</summary>
    public double Open(IReadOnlyList<Hex> way, IReadOnlyList<Threat> eyes)
    {
        var open = 0.0;
        for (var i = 1; i < way.Count; i++)
            if (eyes.Any(e => e.Credence > 0.25 && _lay.Metres(e.At, way[i]) < 70 && _lay.Exposure(e.At, Stance.Standing, way[i], Stance.Standing) > 0.3)) open += _lay.Metres(way[i - 1], way[i]);
        return open;
    }

    /// <summary>The whole of the way there that shows him least, and how much of it is open.</summary>
    public (double Metres, double Open) Best(Hex from, Hex to, IReadOnlyList<Threat> eyes, double fear)
    {
        var seen = new Dictionary<Hex, double>();
        double Toll(Hex h)
        {
            var near = new Hex(h.Q & ~1, h.R & ~1);
            if (!_lay.Field.CanStand(near)) near = h;
            if (!seen.TryGetValue(near, out var danger)) seen[near] = danger = fear * _fighter.Danger(near, Stance.Standing, eyes);
            return danger + Dread(h);
        }

        var way = _lay.Route(from, to, Toll);
        var metres = 0.0;
        for (var i = 1; i < way.Count; i++) metres += _lay.Metres(way[i - 1], way[i]);
        return way.Count == 0 ? (999, 999) : (metres, Open(way, eyes));
    }
}
