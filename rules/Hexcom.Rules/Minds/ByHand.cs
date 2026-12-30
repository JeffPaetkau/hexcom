using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Minds;

/// <summary>
/// Another mind's squad, walked as a player walks it with the key held down: where that mind sends somebody a whole way at once, he goes it a little at a time
/// by <see cref="StrideOrder"/>, or, to compare that with, a hex at a time. It decides nothing itself, and like a man sent a whole way he goes to the end of it.
/// </summary>
public sealed class ByHand : IMind
{
    private readonly IMind _mind;
    private readonly bool _hexes;
    private readonly double _piece;
    private Queue<PathStep> _way = new();
    private MoveOrder _go = new(default);
    private int _who = -1, _round;
    private Spot? _was;

    /// <param name="hexes">From hex to hex, each an order of its own, instead of freely.</param>
    /// <param name="piece">Metres of each order when he walks freely.</param>
    public ByHand(IMind mind, bool hexes = false, double piece = 0.5) => (_mind, _hexes, _piece) = (mind, hexes, piece);

    public Order Decide(SideView view, Soldier me)
    {
        if (_who != me.Id || _round != view.Round) _way.Clear();
        (_who, _round) = (me.Id, view.Round);
        if (Next(view, me) is { } on) return on;

        // The end of that way: what comes next is another, about which they are asked anew.
        _way.Clear();
        if (view.Plan(new HaltOrder()).Allowed) return new HaltOrder();
        var order = _mind.Decide(view, me);
        if (order is not MoveOrder go || view.Plan(go) is not { Allowed: true, Move: { } move }) return order;
        (_go, _way) = (go, new Queue<PathStep>(move.Steps.Skip(1)));
        _was = null;
        return Next(view, me) ?? order;
    }

    public ReactionOption React(SideView view, ReactionOffer offer) => _mind.React(view, offer);

    private Order? Next(SideView view, Soldier me)
    {
        while (_way.TryPeek(out var step))
        {
            var feet = view.Field.Stand(me.Where);

            // Where a friend stands he cannot stop: on to the next place, and past him on the way.
            if (!_hexes && _way.Count > 1 && step.Squeezes is not null && view.Own.Any(o => o.InPlay && o.Id != me.Id && view.Field.Stand(o.Where).DistanceTo(step.Spot) < 0.6))
            {
                _way.Dequeue();
                continue;
            }

            if (feet.Plan.DistanceTo(step.Spot.Plan) < 0.06 && Math.Abs(feet.Y - step.Spot.Y) < 0.5)
            {
                _way.Dequeue();
                continue;
            }

            // Whoever got nowhere by the last order was stopped, and thinks again.
            if (feet == _was) return null;
            _was = feet;
            Order on = _hexes || step.Kind != StepKind.Walk || step.Over is not null
                ? new MoveOrder(step.Hex, _go.Gait, _go.KeepFacing, ByHand: true)
                : new StrideOrder(Bearing.Of(feet.Plan, step.Spot.Plan)!.Value, Math.Min(_piece, feet.Plan.DistanceTo(step.Spot.Plan)), _go.Gait, _go.KeepFacing);
            if (view.Plan(on).Allowed) return on;

            // The last points may be gone by a rounding: he stops where he is.
            return on is StrideOrder && view.Plan(new MoveOrder(step.Hex, _go.Gait, _go.KeepFacing, ByHand: true)) is { Allowed: true, Order: var by } ? by : null;
        }

        return null;
    }
}
