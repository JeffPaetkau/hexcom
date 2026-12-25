using System.Linq;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Soldier = Hexcom.Rules.Battles.Soldier;

namespace Hexcom.Game.Play;

/// <summary>Plays either side simply enough to keep a match moving: shoots what it sees, otherwise walks to where it is wanted.</summary>
public sealed class StandInMind : IMind
{
    public Order Decide(SideView view, Soldier me)
    {
        var target = view.ContactsOf(me.Id).Where(c => c.InView && c.Rung >= Rung.Alerted)
            .Select(c => (Order: new FireOrder(c.Subject), Plan: view.Plan(new FireOrder(c.Subject))))
            .Where(t => t.Plan.Allowed && t.Plan.Shot is { Chance: > 0.2 })
            .OrderByDescending(t => t.Plan.Shot!.Chance).FirstOrDefault();
        if (target.Order is not null) return target.Order;
        if (view.Plan(new LeaveOrder()).Allowed && (me.CarriesCore || view.Mission.Core == CoreState.Out)) return new LeaveOrder();
        if (view.Plan(new UseOrder()).Allowed && view.Mission.Core is CoreState.InPlace or CoreState.Dropped) return new UseOrder();
        if (me.Side == Side.Hostile || me.Ap < 35) return new EndTurnOrder();

        var goal = view.Mission.Core is CoreState.InPlace or CoreState.Dropped && view.Mission.CoreAt is { } core ? core : view.Mission.Exits.First(e => e.Kind == PlaceKind.Exit).At.Hex();
        var reach = view.Reach(me, Gait.Walk, me.Ap - 30);
        var best = reach.All.OrderBy(r => r.Hex.DistanceTo(goal)).ThenBy(r => r.Cost).FirstOrDefault();
        return best.Cost == 0 || best.Hex == me.Hex || best.Hex.DistanceTo(goal) >= me.Hex.DistanceTo(goal) ? new EndTurnOrder() : new MoveOrder(best.Hex);
    }
}
