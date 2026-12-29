using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Battles;

// How something is thrown: from where, and how high. The plan, the forecast of where it may land and the flight itself all ask here.
public sealed partial class Battle
{
    /// <summary>
    /// The throw he makes at a place, over the ground as his side knows it, or null when nothing he can do gets it there. From over his own feet by
    /// whichever arc clears; only when none does, leaning. The throw turns him, so it does not matter which way he faces, nor, as with a shot, how
    /// awake he was.
    /// </summary>
    internal ThrowPlan? ThrowAt(Field field, Where thrower, Stance stance, Where at)
    {
        foreach (var (from, leans) in Releases(field, thrower, stance))
            foreach (var peak in Rules.Grenades.Peaks)
                if (Stops(field, from, at, peak) is null) return new ThrowPlan(from, peak, leans);
        return null;
    }

    /// <summary>
    /// Where something thrown into a hex would hit what stands in its way, or null if it gets there. It need not come down in the very middle: half
    /// a man who shows past the end of a wall can be thrown at past the end of that wall.
    /// </summary>
    internal static Spot? Stops(Field field, Spot from, Where at, double peak)
    {
        const double aside = 0.35;
        var to = field.Stand(at);
        if (field.LobStops(from, to, peak) is not { } first) return null;
        double dx = to.X - from.X, dz = to.Z - from.Z, flat = System.Math.Sqrt(dx * dx + dz * dz);
        if (flat < 1) return first;
        foreach (var side in new[] { aside, -aside })
            if (field.LobStops(from, new Spot(to.X - dz / flat * side, to.Y, to.Z + dx / flat * side), peak) is null) return null;
        return first;
    }

    /// <summary>Everywhere his hand may let go: standing up, and then leaning as he is or as he would standing.</summary>
    private static IEnumerable<(Spot From, bool Leans)> Releases(Field field, Where thrower, Stance stance)
    {
        yield return (Body.Eye(field.Stand(thrower), Stance.Standing), false);
        if (stance == Stance.Crouching)
            foreach (var spot in field.LeansFrom(thrower, Stance.Crouching)) yield return (spot, true);
        foreach (var spot in field.LeansFrom(thrower, Stance.Standing)) yield return (spot, true);
    }

    /// <summary>What to say when there is no throw: what the usual one from where he stands runs into.</summary>
    private string ThrowRefusal(Field field, Where thrower, Where at)
    {
        var hit = field.LobHits(Body.Eye(field.Stand(thrower), Stance.Standing), field.Stand(at), Rules.Grenades.Peaks[0]);
        return hit switch
        {
            { Id: { } id } when Site.Buildings.Any(b => b.Id == id) => "The roof is in the way",
            { Id: { } id } when Site.Decks.Any(d => d.Id == id) => "The deck is in the way",
            { Id: { } id } when Site.Walls.Any(w => w.Id == id && w.Matter == Matter.Field) => "The energy fence stops it",
            { Struck: Struck.Glass } => "Glass is in the way",
            { Struck: Struck.Wall } => "A wall is in the way",
            _ => "Something is in the way",
        };
    }
}
