using System;
using System.Linq;
using Godot;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// Whose shoulder the camera looks over while things happen. On his own turn it is his. On anybody else's it stays with whoever of ours has the best
// view of what is done, and does not stir for what none of them sees or hears.
public sealed partial class Playback
{
    /// <summary>The same as going to look where an event is about to happen. True when the event should wait for it.</summary>
    private bool AttendBehind(BattleEvent e, Shoulder eye)
    {
        switch (e)
        {
            case TurnBegan t when _stage.IsOurs(t.Soldier):
                eye.Follow(_cast.Of(t.Soldier));
                eye.Watch = null;
                return false;
            case Stepped s when _stage.IsOurs(s.Soldier):
                if (eye.Whom == s.Soldier) eye.Watch = null;
                return false;
            case Stepped s:
                if (!Witness(s.Soldier, s.FromSpot.ToVector())) return false;
                break;
            case ShotFired { Round: <= 1 } s:
                var end = Drawn(s.Aimed)?.Feet ?? s.End.ToVector();
                if (_stage.IsOurs(s.Shooter)) Stand(s.Shooter, end);
                else if (!Witness(s.Shooter, s.Muzzle.ToVector()) && _stage.IsOurs(s.Aimed)) Stand(s.Aimed, s.Muzzle.ToVector());
                break;
            case ShotGlimpsed s:
                if (s.StruckSoldier is { } struck && _stage.IsOurs(struck)) Stand(struck, s.From.ToVector());
                else if (Closest(s.End.ToVector(), 8f) is { } near) Stand(near, s.From.ToVector());
                else return false;
                break;
            case GrenadeThrown g:
                if (_stage.IsOurs(g.Soldier)) Stand(g.Soldier, g.To.ToVector());
                else if (!Witness(g.Soldier, g.From.ToVector()) && Closest(g.To.ToVector(), 14f) is { } by) Stand(by, g.To.ToVector());
                break;
            case WentDown d when _cast.Of(d.Soldier) is { } lost:
                if (_stage.IsOurs(d.Soldier)) Stand(d.Soldier, null);
                else if (!Witness(d.Soldier, lost.Feet)) return false;
                break;
            case ContactChanged c when Cast.Drawn(c.Contact) && !_announced.Contains(c.Subject) && _stage.Active is null:
                if (_stage.OwnOf(eye.Whom) is not { } him || _stage.ContactOf(him.Id, c.Subject) is not { InView: true }) Stand(c.Observer, At(c.Contact.Place));
                else eye.Watch = At(c.Contact.Place);
                break;
            case NoiseHeard n when _stage.Active is null && !_stage.Explained(n):
                // Whoever it hangs behind hears it too, more often than not.
                if (n.Listener != eye.Whom && (eye.Watch is not null || n.Listeners.Contains(eye.Whom ?? -1))) return false;
                Stand(n.Listener, At(n.Place));
                break;
            default:
                return false;
        }
        if (eye.Ready) return false;
        HoldUntil(() => eye.Ready, 1.6 * Rate);
        return true;

        void Stand(int own, Vector3? at)
        {
            // On his turn it is his camera: what others of ours do meanwhile is seen from where he is.
            if (_stage.Active is { } active && active != own)
            {
                if (_stage.OwnOf(active) is { InPlay: true }) return;
            }
            eye.Follow(_cast.Of(own));
            eye.Watch = at;
        }

        // Whoever it hangs behind if he sees that one, or else the nearest who does.
        bool Witness(int enemy, Vector3 at)
        {
            var sees = _stage.Own.Where(o => o.InPlay && _stage.ContactOf(o.Id, enemy) is { InView: true }).ToList();
            if (sees.Count == 0) return false;
            var one = sees.FirstOrDefault(o => o.Id == eye.Whom) ?? (_stage.Active is null ? sees.MinBy(o => At(o.Hex).DistanceTo(at)) : null);
            if (one is null) return false;
            Stand(one.Id, at);
            return true;
        }

        int? Closest(Vector3 at, float within)
        {
            var near = _stage.Own.Where(o => o.InPlay).MinBy(o => At(o.Hex).DistanceTo(at));
            return near is not null && At(near.Hex).DistanceTo(at) <= within ? near.Id : null;
        }
    }
}
