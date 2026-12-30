using System.Linq;
using Godot;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// Walked by hand toward a friend: the rules say on which side he will get by, and the picture is told a good metre before. Left to guess, the two gave way to one side
// and were then taken past each other on the other, through each other.
public sealed partial class Intent
{
    private const float Meets = 1.55f, Behind = 1.15f;

    /// <summary>He is coming to a friend with no room for two: that one movement cannot be broken off, so that ordered early it takes him no further than ordered late.</summary>
    private bool _squeezes, _tight;

    private void Foresees(Soldier me, StrideOrder next)
    {
        if (_cast.Of(me.Id) is not { } man) return;
        var from = _field.Stand(me.Where).ToVector();
        var way = Bearings.Ahead((float)next.Bearing);
        float On(Vector3 at) => ((at - from) with { Y = 0 }).Dot(way);
        float Beside(Vector3 at) => ((at - from) with { Y = 0 }).Dot(way.Cross(Vector3.Up));

        if (man.Meets is { } met && (_cast.Of(met.Who) is not { } him || On(him.Feet) < -Behind || On(him.Feet) > Meets + 0.3f || On(him.Feet) > 0.5f && Mathf.Abs(Beside(him.Feet)) > 0.85f)) man.Meets = null;
        if (man.Meets is not { } still) _squeezes = false;
        else
        {
            _squeezes = _tight && _cast.Of(still.Who) is { } ahead && On(ahead.Feet) is > 0.1f and < 1.2f;
            return;
        }
        var friend = _cast.All.Where(a => a.Id != me.Id && !a.Down && _stage.IsOurs(a.Id) && Mathf.Abs(a.Feet.Y - from.Y) < 1 && On(a.Feet) is > 0.1f and < Meets && Mathf.Abs(Beside(a.Feet)) < 0.75f).MinBy(a => On(a.Feet));
        if (friend is null) return;
        var plan = _survey.Plan(next with { Metres = 1 });
        if (plan is not { Allowed: true, Move: { } move }) return;
        // Beside him, or as near to that as this metre goes: on which hand of him is he?
        var near = move.Steps.Skip(1).Select(s => _field.Stand(s.Where).ToVector()).MinBy(p => Mathf.Abs(On(p) - On(friend.Feet)));
        var off = Beside(near) - Beside(friend.Feet);
        if (Mathf.Abs(off) > 0.1f && On(friend.Feet) - On(near) < 0.35f) (man.Meets, _tight) = ((friend.Id, off > 0), move.Room.Any(m => m.Soldier == friend.Id));
    }
}
