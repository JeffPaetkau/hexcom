using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

// Who leans. The field knows where a head can be put past a corner or over a low wall; whether somebody does it is settled here, and nowhere else:
// he is awake, and it is the way he is looking. Everything that asks who sees whom goes through this, forecasts and shots alike.
public sealed partial class Battle
{
    /// <summary>Those who have woken up or gone off their guard beside a corner since views were last settled.</summary>
    private readonly HashSet<int> _unsettled = new();

    private bool Leans(Alertness awake, double facing, Hex from, Hex toward)
        => awake >= Alertness.Alert && (Bearing.Of(from, toward) is not { } bearing || Rules.Noticing.Attention(Bearing.Apart(facing, bearing)) >= 1);

    private bool Leans(Soldier soldier, Hex toward) => Leans(soldier.Alertness, soldier.Facing, soldier.Hex, toward);

    /// <summary>Whether a known opponent does, as he was when last seen. Of one only heard nobody can say, and it is taken that he does not.</summary>
    internal bool Leans(Contact contact, Hex toward) => contact is { Leans: true, Heading: { } heading } && Leans(Alertness.Alert, heading, contact.Place, toward);

    /// <summary>Whether a known opponent would once he looks that way. Of one only heard it is taken that he would.</summary>
    internal static bool WouldLean(Contact contact) => contact.Leans || contact.Heading is null;

    /// <summary>What one soldier gets of another as things are.</summary>
    private Look LookBetween(Soldier observer, Soldier subject)
        => Field.LookAt(observer.Hex, observer.Stance, subject.Hex, subject.Stance, Leans(observer, subject.Hex), Leans(subject, observer.Hex));

    /// <summary>How much he would see of somebody who stood in a place and did not look back at him.</summary>
    private double Sees(Field field, Soldier observer, Hex place, Stance stance)
        => field.Exposure(observer.Hex, observer.Stance, place, stance, Leans(observer, place));

    /// <summary>Wherever his eyes can be to look at a place: over his own feet first.</summary>
    private IEnumerable<Spot> EyesToward(Soldier observer, Hex place)
    {
        var own = Body.Eye(Field.Stand(observer.Hex), observer.Stance);
        return Leans(observer, place) ? Field.LeansFrom(observer.Hex, observer.Stance).Prepend(own) : new[] { own };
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
