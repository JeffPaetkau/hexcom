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

    /// <summary>The nearest he can get to a place this turn for so many points. Null when he is as near as he will get.</summary>
    public Hex? Straight(SideView view, Soldier me, Hex goal, int budget, Gait gait = Gait.Walk, Func<Hex, bool>? allowed = null)
    {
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
        double fear = 1.2, Gait gait = Gait.Walk, Func<Hex, double>? also = null)
    {
        // A route is a broad choice: the worst few of them, looked at from every other hex, settle it at a fraction of the work.
        var worst = threats.OrderByDescending(t => t.Credence).Take(3).ToList();
        var seen = new Dictionary<Hex, double>();
        double Toll(Hex h)
        {
            var toll = also?.Invoke(h) ?? 0;
            var near = new Hex(h.Q & ~1, h.R & ~1);
            if (!view.Field.CanStand(near)) near = h;
            if (!seen.TryGetValue(near, out var danger)) seen[near] = danger = fear * _fighter.Danger(near, Stance.Standing, worst);
            toll += danger;
            foreach (var m in mates)
                if (_lay.Metres(h, m.Hex) < 2.5) toll += 3;
            return toll;
        }

        var way = _lay.Route(me.Hex, goal, Toll);
        if (way.Count < 2) return Straight(view, me, goal, budget, gait);

        var reach = view.Reach(me, gait, Math.Min(budget, me.Ap));
        Hex? best = null;
        var bestScore = double.MinValue;
        var along = 0.0;
        var rate = me.Stats.Costs.Movement * (gait == Gait.Crouched ? view.Field.Prices.Crouched : 1);
        for (var i = 1; i < way.Count; i++)
        {
            along += _lay.Metres(way[i - 1], way[i]) * 5 * rate;
            if (reach.At(way[i]) is not { } r) continue;
            // The order goes by the cheapest way, not by this one: stop before the two part company.
            if (r.Cost < along * 0.75 - 6) break;
            var score = i + (_lay.HasCover(way[i]) ? 3.5 : 0) - 0.35 * _fighter.Danger(way[i], Stance.Crouching, threats);
            if (score <= bestScore) continue;
            bestScore = score;
            best = way[i];
        }

        return best ?? Straight(view, me, goal, budget, gait);
    }
}
