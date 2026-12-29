using System.Linq;
using Godot;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// Through whom one sees while things happen. On his own turn it is him. On anybody else's it stays with whoever was up last, or goes to whoever of ours has
// the best view of what is done; for what none of them sees or hears it does not stir. It is never one of theirs.
public sealed partial class Playback
{
    /// <summary>It stays with one of ours for so long at the least, seconds, unless a shot is fired or one of ours is hit.</summary>
    private const float Stays = 1.6f;

    /// <summary>And after a cut one sees who it is for so long before anything moves, seconds.</summary>
    private const float Stands = 0.5f;

    /// <summary>The same as going to look where an event is about to happen. True when the event should wait for it.</summary>
    private bool AttendBehind(BattleEvent e, HeadCamera eye)
    {
        switch (e)
        {
            case TurnBegan t when _stage.IsOurs(t.Soldier):
                eye.Follow(_cast.Of(t.Soldier));
                eye.Look(null);
                return false;
            case Stepped s when _stage.IsOurs(s.Soldier):
                if (eye.Whom == s.Soldier) eye.Look(null);
                if (_stage.Active != s.Soldier || eye.Whom != s.Soldier || eye.Since >= Stands) return false;
                break;
            case Stepped s:
                if (!Witness(s.Soldier, s.FromSpot.ToVector(), false)) return false;
                break;
            case ShotFired { Round: <= 1 } s:
                var end = Drawn(s.Aimed)?.Feet ?? s.End.ToVector();
                if (_stage.IsOurs(s.Shooter)) Stand(s.Shooter, end, true, true);
                else if (!Witness(s.Shooter, s.Muzzle.ToVector(), true) && _stage.IsOurs(s.Aimed)) Stand(s.Aimed, s.Muzzle.ToVector(), true);
                break;
            case ShotGlimpsed s:
                if (s.StruckSoldier is { } struck && _stage.IsOurs(struck)) Stand(struck, s.From.ToVector(), true);
                else if (Closest(s.End.ToVector(), 8f) is { } near) Stand(near, s.From.ToVector(), true);
                else return false;
                break;
            case GrenadeThrown g:
                if (_stage.IsOurs(g.Soldier)) Stand(g.Soldier, g.To.ToVector(), true, true);
                else if (!Witness(g.Soldier, g.From.ToVector(), true) && Closest(g.To.ToVector(), 14f) is { } by) Stand(by, g.To.ToVector(), true);
                break;
            case Knifed k when _stage.IsOurs(k.By) && Drawn(k.Soldier) is { } prey:
                Stand(k.By, prey.Feet, true);
                break;
            case WentDown d when _cast.Of(d.Soldier) is { } lost && !_stage.IsOurs(d.Soldier):
                if (!Witness(d.Soldier, lost.Feet, false)) return false;
                break;
            case ContactChanged c when Cast.Drawn(c.Contact) && !_announced.Contains(c.Subject) && _stage.Active is null:
                if (_stage.OwnOf(eye.Whom) is { } him && _stage.ContactOf(him.Id, c.Subject) is { InView: true }) eye.Look(At(c.Contact.Place));
                else Stand(c.Observer, At(c.Contact.Place), false);
                break;
            case NoiseHeard n when _stage.Active is null && !_stage.Explained(n) && n.Listeners.Contains(eye.Whom ?? -1):
                eye.Look(At(n.Place));
                return false;
            default:
                return false;
        }
        if (eye.Ready && eye.Since >= Stands) return false;
        HoldUntil(() => eye.Ready && eye.Since >= Stands, 1.2 * Rate);
        return true;

        void Stand(int own, Vector3 at, bool now, bool aims = false)
        {
            if (own != eye.Whom)
            {
                // On his turn one sees with him: what others of ours do meanwhile is seen from where he is.
                if (_stage.OwnOf(_stage.Active) is { InPlay: true } || !now && eye.Since < Stays) return;
                eye.Follow(_cast.Of(own));
            }
            eye.Look(at, aims);
        }

        // Whoever one sees with, if he sees that one, or else the nearest who does.
        bool Witness(int enemy, Vector3 at, bool now)
        {
            var sees = _stage.Own.Where(o => o.InPlay && _stage.ContactOf(o.Id, enemy) is { InView: true }).ToList();
            var one = sees.FirstOrDefault(o => o.Id == eye.Whom) ?? (_stage.Active is null ? sees.MinBy(o => At(o.Hex).DistanceTo(at)) : null);
            if (one is null) return false;
            Stand(one.Id, at, now);
            return eye.Whom == one.Id;
        }

        int? Closest(Vector3 at, float within)
        {
            var near = _stage.Own.Where(o => o.InPlay).MinBy(o => At(o.Hex).DistanceTo(at));
            return near is not null && At(near.Hex).DistanceTo(at) <= within ? near.Id : null;
        }
    }
}
