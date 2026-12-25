using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Minds;

/// <summary>Smoke, as somebody thinks of it who has one grenade of it and somewhere to get to.</summary>
internal static class Screen
{
    /// <summary>
    /// Where to throw it so that most of those who can see him now would not. Null when he has none, nobody is looking, or it would not help:
    /// he has only the one, and it is as good a wall for them as for him.
    /// </summary>
    public static ThrowOrder? Between(SideView view, Lay lay, Soldier me, IEnumerable<Threat> threats)
    {
        if (me.Smokes == 0) return null;
        var watching = threats.Where(t => t.Id >= 0 && t.Fresh && t.Blur < 4 && lay.Metres(t.At, me.Hex) is > 9 and < 50 && lay.Exposure(t.At, t.Stance, me.Hex, Stance.Standing) > 0.3)
            .OrderBy(t => lay.Metres(t.At, me.Hex)).Take(3).ToList();
        if (watching.Count == 0) return null;
        ThrowOrder? best = null;
        var most = 0.0;
        var from = me.Hex.Point();
        foreach (var t in watching)
            foreach (var metres in new[] { 5.0, 8 })
            {
                var to = t.At.Point();
                var share = metres / from.DistanceTo(to);
                if (share > 0.75 || lay.Near(new Point(from.X + (to.X - from.X) * share, from.Z + (to.Z - from.Z) * share), 2) is not { } at) continue;
                var order = new ThrowOrder(at, GrenadeKind.Smoke);
                var plan = view.Plan(order);
                if (!plan.Allowed || plan.Smoke is not { } smoke) continue;
                var mine = smoke.Cuts.Where(c => c.Own == me.Id).ToList();
                var hidden = mine.Count(c => c.Hidden && c.Before > 0.2);
                if (hidden * 2 <= watching.Count) continue;
                var worth = mine.Sum(c => c.Before - c.After) + 0.3 * smoke.Cuts.Where(c => c.Own != me.Id).Sum(c => c.Before - c.After);
                if (worth > most) (most, best) = (worth, order);
            }

        return best;
    }

    /// <summary>
    /// The way to look at a cloud that is between him and what he is watching: past one side of it, because that is where somebody comes out.
    /// Two men side by side take a side each. Null when there is none in the way.
    /// </summary>
    public static double? Edge(Field field, Soldier me, double bearing)
    {
        var from = me.Hex.Point();
        foreach (var cloud in field.Clouds)
        {
            var centre = new Point(cloud.Centre.X, cloud.Centre.Z);
            var away = from.DistanceTo(centre);
            if (away <= cloud.Radius + 0.5 || away > 45 || Bearing.Of(from, centre) is not { } to) continue;
            var half = Math.Asin(Math.Min(1, cloud.Radius / away)) * 180 / Math.PI;
            if (Bearing.Apart(to, bearing) > half) continue;
            return Bearing.Wrap(to + (half + 8) * (me.Id % 2 == 0 ? 1 : -1));
        }

        return null;
    }
}
