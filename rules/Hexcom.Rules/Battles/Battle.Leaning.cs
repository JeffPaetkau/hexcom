using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

// Who leans. The field knows where a head can be put past a corner or over a low wall; whether somebody does it is settled here, and nowhere else:
// he is awake, and it is the way he is looking. Everything that asks who sees whom goes through this, forecasts and shots alike.
public sealed partial class Battle
{
    /// <summary>Those who have been alerted since views were last settled, and see all round from now on.</summary>
    private readonly HashSet<int> _unsettled = new();

    /// <summary>Ours and the alerted do, whichever way they look: who stands at a corner can see and shoot past it, and be seen and shot there.</summary>
    private static bool Leans(Soldier soldier) => SeesAllRound(soldier);

    /// <summary>Whether a known opponent does, as he was when last seen. Of one only heard nobody can say, and it is taken that he does not.</summary>
    internal static bool Leans(Contact contact) => contact.Leans;

    /// <summary>Whether a known opponent would once he is alerted.</summary>
    internal static bool WouldLean(Contact contact) => contact.Leans || contact.Heading is null;

    /// <summary>
    /// What one soldier gets of another as things are. A guard who expects nobody sees a man at a corner only if his body shows there: looking past it gives nobody away to him.
    /// </summary>
    private Look LookBetween(Soldier observer, Soldier subject)
        => Field.LookAt(observer.Where, observer.Stance, subject.Where, subject.Stance, Leans(observer), Leans(subject) && SeesAllRound(observer));

    /// <summary>How much he would see of somebody who stood in a place and did not look back at him.</summary>
    private double Sees(Field field, Soldier observer, Where place, Stance stance)
        => field.Exposure(observer.Where, observer.Stance, place, stance, Leans(observer));

    /// <summary>Wherever his eyes can be to look at a place: over his own feet first.</summary>
    private IEnumerable<Spot> EyesToward(Soldier observer, Where place)
    {
        var own = Body.Eye(Field.Stand(observer.Where), observer.Stance);
        if (observer.Lean is { } eyes) return new[] { eyes };
        return Leans(observer) ? Field.LeansFrom(observer.Where, observer.Stance).Prepend(own) : new[] { own };
    }

    private void SettleTheWoken()
    {
        while (_unsettled.Count > 0)
        {
            var woken = _unsettled.Min();
            _unsettled.Remove(woken);
            SettleAll(_everyone[woken]);
        }
    }
}
