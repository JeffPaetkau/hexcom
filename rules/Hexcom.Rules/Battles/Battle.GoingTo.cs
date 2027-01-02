using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Battles;

// Hands on things: what is near enough to be touched, and going to what is not, all in one order.
public sealed partial class Battle
{
    /// <summary>Whether a soldier's hand gets to a door or a pane from a hex.</summary>
    private bool Touches(Soldier s, string openingId, Hex from) => FieldOf(s.Side).ToTouch(openingId, from) <= Rules.Mission.Reach;

    /// <summary>The same for a switch, a panel or the core.</summary>
    private bool Touches(Soldier s, Point thing, Hex from) => FieldOf(s.Side).ToTouch(thing, from) <= Rules.Mission.Reach;

    /// <summary>
    /// The way to where he can do it from, and then that. Of the places within an arm's length he takes the one that costs him fewest points to get to, and of two that cost the same the one beside
    /// the frame. What comes of it there is planned as if he stood there already, with what he has left then.
    /// </summary>
    private OrderPlan PlanGoTo(Soldier s, GoToOrder order)
    {
        var (id, thing) = Handled(order.Then);
        var leaves = order.Then is LeaveOrder;
        if (id is null && thing is null && !leaves) return No(order, "Nothing to go to");
        if (order.Gait == Gait.Run && s.CarriesCore && !Rules.Moving.CarrierRuns) return No(order, "Cannot run with the core");
        if (leaves && order.To is { } from && ExitAt(from) is null) return No(order, "No way out there");
        if (order.Then is ThrowInOrder or DoorOrder && Site.Doors.All(d => d.Id != id)) return No(order, "No such door");
        var here = Plan(order.Then);
        if (here.Allowed && (!leaves || order.To is null || order.To == s.Hex)) return here;
        if (leaves && (s.Side != Side.Player || _exits.Count == 0)) return here with { Order = order };

        var field = FieldOf(s.Side);
        var places = leaves ? (order.To is { } pointed ? new List<Hex> { pointed } : Leavable().ToList()).Where(h => h != s.Hex && field.CanStand(h)).ToList()
            : Around(id is null ? thing!.Value : Field.MiddleOf(id)).Where(h => h != s.Hex && field.CanStand(h) && (id is null ? Touches(s, thing!.Value, h) : Touches(s, id, h))).ToList();
        OrderPlan? best = null;
        foreach (var budget in new[] { s.Ap, WholeGround })
        {
            var ways = WaysOf(s, order.Gait, budget);
            foreach (var to in places.Where(ways.Has).OrderBy(ways.PriceOf).Take(20).Select(h => (Hex: h, Beside: id is not null && field.BesideFrame(id, h), Steps: ways.PathTo(h, s.Facing, StanceCost(s, order.Gait))))
                         .OrderBy(t => t.Steps[^1].Tick).ThenBy(t => t.Beside ? 0 : 1).ThenBy(t => t.Hex.Q).ThenBy(t => t.Hex.R))
            {
                // Not through the very door he is sent to.
                if (id is not null && to.Steps.Any(p => p.Door == id)) continue;
                var plan = Joined(s, order, to.Steps, to.Beside, whole: budget == WholeGround);
                if (plan.Allowed) return plan;
                if (best is null || best.Short == 0 && plan.Short > 0) best = plan;
            }

            if (best is { Short: > 0 }) return best;
        }

        if (best is not null) return best;
        if (places.Select(Standing).OfType<Soldier>().FirstOrDefault(o => o.Side == s.Side) is { } there) return No(order, $"{there.Name} stands where he would have to");
        return here.Refusal is null or "Too far away" or "Nothing to use here" ? No(order, "He cannot get to it") : here with { Order = order };
    }

    private static IEnumerable<Hex> Around(Point middle)
    {
        var at = middle.Hex();
        for (var q = -5; q <= 5; q++)
            for (var r = -5; r <= 5; r++) yield return new Hex(at.Q + q, at.R + r);
    }

    /// <summary>What his hand has to get to for an order: a door or a pane, or the place of a thing.</summary>
    private (string? Opening, Point? Thing) Handled(Order order) => order switch
    {
        DoorOrder door => (door.DoorId, null),
        ThrowInOrder toss => (toss.DoorId, null),
        WindowOrder window when Site.Walls.Any(w => w.Id == window.PaneId && w.Matter == Matter.Glass) => (window.PaneId, null),
        UseOrder { PlaceId: { } use } when use == _objective?.Id && _core == CoreState.Dropped => (null, Field.Stand(_coreAt!.Value).Plan),
        UseOrder { PlaceId: { } use } when Site.Places.FirstOrDefault(p => p.Id == use && p.Kind is PlaceKind.Objective or PlaceKind.Alarm or PlaceKind.Power) is { } place => (null, place.At),
        UseOrder { PlaceId: null } when _core == CoreState.Dropped => (null, Field.Stand(_coreAt!.Value).Plan),
        _ => (null, null),
    };

    private OrderPlan Joined(Soldier s, GoToOrder order, IReadOnlyList<PathStep> steps, bool beside, bool whole)
    {
        var (cost, end) = (steps[^1].Tick, steps[^1]);
        var going = Going(s, order, new MoveOrder(end.Hex, order.Gait), steps);
        var then = AsIfThere(s, end, StanceOf(order.Gait), whole ? s.Ap : s.Ap - cost, () => Plan(order.Then));
        if (!then.Allowed && then.Short == 0) return No(order, then.Refusal!);

        var all = cost + then.Cost;
        var way = then.Move is { } on
            ? going.Move! with { Steps = steps.Concat(on.Steps.Skip(1).Select(p => p with { Tick = p.Tick + cost })).ToList(), Shots = on.Shots, EndFacing = on.EndFacing }
            : going.Move! with { Shots = Array.Empty<ShotAfter>(), EndFacing = then.TurnsTo ?? end.Facing };
        return then with
        {
            Order = order, Cost = all, ApAfter = s.Ap - all, BankAfter = all > s.Ap ? 0 : then.BankAfter, Move = way, First = new GoFirst(end.Hex, cost, steps.Count, beside),
            Refusal = all > s.Ap ? $"Too far by {Points(all - s.Ap)}" : null,
            Far = cost > s.Ap ? new FarMove(cost, cost - s.Ap, Length(steps), null, null, steps) : null,
            Witnesses = going.Witnesses.Concat(then.Witnesses).GroupBy(w => w.Enemy).Select(g => g.OrderByDescending(w => w.After).First()).ToList(),
            Back = going.Back.Concat(then.Back).GroupBy(b => b.Enemy).Select(g => Ordered(g.ToList())[0]).ToList() is { Count: > 1 } several ? Ordered(several) : going.Back.Concat(then.Back).Take(1).ToList(),
            CouldFire = going.CouldFire, Running = going.Running, IntoGas = going.IntoGas || then.IntoGas, Door = then.Door ?? going.Door,
            Warning = (going.Warning, then.Warning) is ({ } a, { } b) ? $"{a}. {b}" : going.Warning ?? then.Warning,
        };
    }

    /// <summary>Asked as if he stood somewhere else with so many points left. Nothing of it stays.</summary>
    private static T AsIfThere<T>(Soldier s, PathStep at, Stance stance, int points, Func<T> ask)
    {
        var (where, facing, stood, ap, peeks) = (s.Where, s.Facing, s.Stance, s.Ap, s.PeeksAt);
        try
        {
            (s.Where, s.Facing, s.Stance, s.Ap, s.PeeksAt) = (at.Where, at.Facing, stance, points, null);
            return ask();
        }
        finally
        {
            (s.Where, s.Facing, s.Stance, s.Ap, s.PeeksAt) = (where, facing, stood, ap, peeks);
        }
    }

    /// <summary>He goes, and does it when he is there, unless there is something new to think about.</summary>
    private void GoTo(Soldier s, GoToOrder order, OrderPlan plan)
    {
        var (move, first) = (plan.Move!, plan.First!);
        if (move.StanceCost > 0) TakeStance(s, StanceOf(move.Gait), move.StanceCost);
        if (move.Gait == Gait.Run) s.Ran = true;
        Run(new Running(s, Clock, move.Steps.Take(first.Steps).ToList())
        {
            // What it is to be is settled now: if the door is open when he gets there he does not shut it.
            Gait = move.Gait, Then = order.Then is DoorOrder { To: null } door ? door with { To = Wanted(s, door) } : order.Then, Saw = InSight(s.Side), Whole = s.HitPoints,
        });
    }

    private HashSet<int> InSight(Side side) => _everyone.Where(o => o.Side != side && o.InPlay && InViewOf(side, o)).Select(o => o.Id).ToHashSet();

    /// <summary>He is there. Somebody who has come into sight meanwhile, or a shot at him, and he waits for another word with the points he has left.</summary>
    private void DoesIt(Running run)
    {
        var s = run.Subject;
        if (run.Then is not { } then || Phase == Phase.Over || Active != s || !s.InPlay || run.Stopped || run.At + 1 < run.Steps.Count) return;
        int? fresh = InSight(s.Side).Where(id => !run.Saw!.Contains(id)).OrderBy(id => id).Cast<int?>().FirstOrDefault();
        if (fresh is not null || s.HitPoints < run.Whole || !Commit(then).Allowed) Note(new StoppedBefore(s.Id, then, fresh), s.Side.Flag());
    }
}
