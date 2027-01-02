using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

// When a place somebody was last known at counts as empty. A figure stays where the squad last saw it until one of them has seen that nobody is there, and a plan
// reckons with it until then.
public sealed partial class Battle
{
    private static bool KeepsAPost(Soldier soldier) => soldier.Role is Role.Sentry or Role.Watchman or Role.Officer;

    /// <summary>
    /// Whether one of a side has a place plainly before his eyes now, and most of what is about it, so that a crouched man there would show. What a noise from there is
    /// worth on a map ends with that. It is not asked whether anybody is there: whoever is has been made a contact by the same look.
    /// </summary>
    internal bool HasBeforeHim(Side side, Hex place, double blur)
    {
        var field = FieldOf(side);
        var about = Enumerable.Range(0, 6).Select(place.Neighbour).Where(h => blur > 1 && field.CanStand(h)).ToList();
        return _everyone.Any(o => o.Side == side && o.InPlay && SeesEmpty(o, place) && about.Count(h => SeesEmpty(o, h)) * 3 >= about.Count * 2);
    }

    /// <summary>Whether he would see a crouched man there.</summary>
    private bool SeesEmpty(Soldier o, Hex h)
        => o.Hex == h || Metres(o.Where, h) <= Rules.Noticing.FarthestMetres && Attention(o, h) > 0 && Sees(FieldOf(o.Side), o, h, Stance.Crouching) >= Rules.Noticing.LeastExposure;
}
