using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Minds;

/// <summary>
/// The player who does not fight: everybody runs upright to the core by the shortest way, whoever gets there first takes it, and then they all run for
/// the nearest way out. On their own turns they never fire. It is a yardstick: a raid run through like this should be won much less often than one fought.
/// </summary>
public sealed class Runner : IMind
{
    public Order Decide(SideView view, Soldier me)
    {
        var mission = view.Mission;
        var got = mission.Core is CoreState.Carried or CoreState.Out;
        if (got && view.Plan(new LeaveOrder()).Allowed) return new LeaveOrder();
        if (!got)
        {
            var take = new UseOrder(mission.Core == CoreState.InPlace ? view.Field.Site.Places.First(p => p.Kind == PlaceKind.Objective).Id : null);
            if (view.Plan(take).Allowed) return take;
        }

        // Not where a mate stands, nor on one who has fallen.
        var mates = view.Own.Where(o => (o.InPlay || o.Down) && o.Id != me.Id).Select(o => o.Hex).ToHashSet();
        var goals = got ? view.Field.Site.Places.Where(p => p.Kind == PlaceKind.Exit).Select(p => p.At) : new[] { mission.CoreAt!.Value.Point() };
        var ways = goals.Select(g => view.Field.Nearest(g, mates.Contains)).OfType<Hex>().Where(h => h != me.Hex).Select(h => Way(view, h, view.CanRun(me) ? Gait.Run : Gait.Walk)).Where(w => w.Count > 1).ToList();
        if (ways.Count == 0) return new EndTurnOrder();

        // No further than to where he can leave from, with the points to do it.
        var way = ways.MinBy(w => w[^1].Tick)!;
        for (var i = way.Count - 1; i > 0; i--)
        {
            if (way[i].Tick > me.Ap || (got && i > 1 && view.ExitAt(way[i - 1].Hex) is not null)) continue;
            var go = new MoveOrder(way[i].Hex, view.CanRun(me) ? Gait.Run : Gait.Walk);
            if (view.Plan(go).Allowed) return go;
        }

        return new EndTurnOrder();
    }

    private static IReadOnlyList<PathStep> Way(SideView view, Hex to, Gait gait)
    {
        var plan = view.Plan(new MoveOrder(to, gait));
        return plan.Move?.Steps ?? plan.Far?.Steps ?? System.Array.Empty<PathStep>();
    }
}
