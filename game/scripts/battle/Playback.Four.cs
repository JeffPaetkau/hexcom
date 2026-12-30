using System;
using System.Linq;
using Godot;
using Hexcom.Rules;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// While others act and all four are seen: who looks where, and how long a turn takes that nobody of ours notices.
public sealed partial class Playback
{
    /// <summary>A turn nobody of ours sees or hears anything of takes so long on the screen, seconds, whatever was done in it.</summary>
    public const double UnseenTurn = 1.2;

    public FourViews? Four { get; set; }

    /// <summary>The unseen turn that is going by: seconds of it gone, and where the clock stood when it began.</summary>
    private double? _gone;
    private double _from;
    private bool _known;

    /// <summary>For tests: how long each of them took.</summary>
    public System.Collections.Generic.List<double> UnseenTook { get; } = new();

    /// <summary>
    /// A turn of theirs begins or is over. Its length is counted from the moment it begins, also while it is still being worked out, so that neither how long
    /// he thought nor how much he did can be told from it. False while it has to be waited for.
    /// </summary>
    private bool Pass()
    {
        if (_waiting[0] is TurnOfTheirs { Over: true })
        {
            if (_gone is not null && !Spent()) return false;
            _waiting.RemoveAt(0);
            return true;
        }
        if (Four is not { Works: true }) { _waiting.RemoveAt(0); return true; }
        _gone ??= Start();
        // Nothing of ours has to end first: all that is told in it is that time goes by.
        var end = _waiting.FindIndex(1, w => w is TurnOfTheirs { Over: true } or TurnBegan);
        if (_waiting.FindIndex(1, Tells) is > 0 and var told && (end < 0 || told < end)) (_gone, _known) = (null, false);
        else if (end < 0) return false;
        else _known = true;
        _waiting.RemoveAt(0);
        return true;

        double Start() { _from = _clock; return 0; }
    }

    /// <summary>It has had its time.</summary>
    private bool Spent()
    {
        if (_gone < UnseenTurn) return false;
        UnseenTook.Add(_gone!.Value);
        (_gone, _known) = (null, false);
        return true;
    }

    /// <summary>The clock in an unseen turn: evenly from where it began to where it ends.</summary>
    private bool PassTo(double at)
    {
        var last = _waiting.FindIndex(w => w is TurnOfTheirs { Over: true } or TurnBegan) is >= 0 and var end ? _waiting.Take(end + 1).Select(When).Max() : at;
        _clock = Math.Max(_clock, Mathf.Lerp(_from, Math.Max(last, _from), Math.Min(1, _gone!.Value / UnseenTurn)));
        return at <= _clock + 1e-6;
    }

    private double When(object item) => item switch { Snapshot s => s.Clock, BattleEvent e => e.At, _ => 0 };

    /// <summary>There is something to see or to hear in it.</summary>
    private bool Tells(object item) => item switch
    {
        Snapshot or TurnOfTheirs or RoundBegan or TurnBegan or TurnEnded or HealthSeen or LeftTheOrder => false,
        ContactChanged c => Cast.Drawn(c.Contact) || c.WasInView,
        NoiseHeard n => !_stage.Explained(n),
        _ => true,
    };

    /// <summary>Nobody leaves his picture: whoever sees or hears something turns his head to it. True when the event should wait for that.</summary>
    private bool AttendFour(BattleEvent e, FourViews four)
    {
        switch (e)
        {
            case Stepped s when !_stage.IsOurs(s.Soldier):
                Watch(s.Soldier, s.ToSpot.ToVector());
                return false;
            case ShotFired { Round: <= 1 } s:
                var end = Drawn(s.Aimed)?.Feet ?? s.End.ToVector();
                if (_stage.IsOurs(s.Shooter)) four.Look(s.Shooter, end, true);
                else Watch(s.Shooter, s.Muzzle.ToVector());
                four.Stir(end);
                break;
            case ShotGlimpsed s:
                if (s.StruckSoldier is { } struck && _stage.IsOurs(struck)) four.Look(struck, s.From.ToVector());
                else if (_stage.Own.Where(o => o.InPlay).MinBy(o => At(o).DistanceTo(s.End.ToVector())) is { } near && At(near).DistanceTo(s.End.ToVector()) < 8f) four.Look(near.Id, s.From.ToVector());
                four.Stir(s.End.ToVector());
                break;
            case GrenadeThrown g:
                if (_stage.IsOurs(g.Soldier)) four.Look(g.Soldier, g.To.ToVector(), true);
                else Watch(g.Soldier, g.From.ToVector());
                foreach (var o in _stage.Own.Where(o => o.InPlay && At(o).DistanceTo(g.To.ToVector()) < 14f)) four.Look(o.Id, g.To.ToVector());
                break;
            case GrenadeBurst b:
                four.Stir(b.Centre.ToVector());
                return false;
            case WentDown d when _cast.Of(d.Soldier) is { } lost && !_stage.IsOurs(d.Soldier):
                Watch(d.Soldier, lost.Feet);
                break;
            case ContactChanged c when Cast.Drawn(c.Contact) && !c.WasInView:
                four.Look(c.Observer, At(c.Contact.Place));
                if (OnFoot) return false;
                break;
            case NoiseHeard n when !_stage.Explained(n):
                foreach (var who in n.Listeners) four.Look(who, At(n.Place));
                return false;
            default:
                return false;
        }
        if (four.Looking) return false;
        HoldUntil(() => four.Looking, 0.8 * Rate);
        return true;

        void Watch(int enemy, Vector3 at)
        {
            foreach (var o in _stage.Own.Where(o => o.InPlay && _stage.ContactOf(o.Id, enemy) is { InView: true })) four.Look(o.Id, at);
        }
    }
}
