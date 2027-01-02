using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Tests;

/// <summary>A guard whose turn is over with one of ours in plain sight, nothing between them, and points for something better.</summary>
/// <param name="Shot">The best chance he had with what he had left. 0 if he had none to fire.</param>
/// <param name="Cover">He could have got behind something, or out of the line.</param>
/// <param name="Call">He could have called it in, and had not.</param>
public sealed record Idle(int Round, string Name, string Saw, double Metres, int Left, double Shot, bool Cover, bool Call, string Reason);

/// <summary>Looks on at a match and finds every such turn. It asks what the guard could do just before he ends his turn, and uses nothing but what anybody may ask of a battle.</summary>
public sealed class IdleGuards
{
    public List<Idle> Found { get; } = new();

    /// <summary>Turns that guards ended with one of ours in plain sight, whatever they had left.</summary>
    public int InSight { get; private set; }

    /// <summary>Guards who went before one of ours without a point left for a shot, and could have fired at somebody before they went. Not those on their way to the alarm.</summary>
    public List<Idle> Ran { get; } = new();

    private double _could;
    private Hex _from;

    private readonly Battle _battle;
    private Idle? _now;
    private int _who = -1, _read;

    public IdleGuards(Battle battle) => _battle = battle;

    public void Look()
    {
        for (; _read < _battle.Log.Count; _read++)
        {
            if (_battle.Log[_read] is ShotFired shot && shot.Shooter == _who) _could = 0;
            if (_battle.Log[_read] is TurnBegan) _could = 0;
            if (_battle.Log[_read] is TurnEnded ended && ended.Soldier == _who && _now is { } was && _battle.Everyone[_who].InPlay)
            {
                InSight++;
                if (_could >= 0.17 && was.Shot <= 0 && _battle.Everyone[_who] is { Activity: not Activity.CallingIn } ran && ran.Hex != _from) Ran.Add(was with { Shot = _could, Reason = ran.Reason });
                if (was.Shot > 0 || was.Cover || was.Call) Found.Add(was with { Reason = _battle.Everyone[_who].Reason });
                _now = null;
            }
        }

        if (_battle.Phase is Phase.Over or Phase.Reaction || _battle.Active is not { Side: Side.Hostile, InPlay: true, Coughs: false } guard) return;
        _who = guard.Id;
        _now = Of(guard);
        if (Best(guard) is >= 0.17 and var chance) (_could, _from) = (chance, guard.Hex);
    }

    private Idle? Of(Soldier guard)
    {
        var view = _battle.View(Side.Hostile);
        if (view.Pressing.Any(p => p.Soldier == guard.Id)) return null;
        var seen = view.ContactsOf(guard.Id).Where(c => c.InView && c.Rung >= Rung.Alerted).Select(c => _battle.Everyone[c.Subject]).Where(o => o.InPlay && Plain(guard.Hex, guard.Stance, o)).ToList();
        if (seen.Count == 0) return null;
        var near = seen.MinBy(o => Far(guard.Hex, o))!;
        var best = Best(guard);
        var everybody = view.Contacts.Where(c => c.InView).Select(c => _battle.Everyone[c.Subject]).ToList();
        var hides = view.Reach(guard, Gait.Walk).All.Any(r => r.Hex != guard.Hex && everybody.All(o => !Plain(r.Hex, Stance.Standing, o)))
                    || guard.Stance == Stance.Standing && view.Plan(new StanceOrder(Stance.Crouching)).Allowed && everybody.All(o => !Plain(guard.Hex, Stance.Crouching, o));
        return new Idle(_battle.Round, guard.Name, near.Name, Far(guard.Hex, near), guard.Ap, best, hides, view.Plan(new CallOrder(Channel.Radio)).Allowed, "");
    }

    /// <summary>The best chance he has at anybody he sees, 0 for none.</summary>
    private double Best(Soldier guard)
    {
        var view = _battle.View(Side.Hostile);
        return view.ContactsOf(guard.Id).Where(c => c.InView && c.Rung >= Rung.Alerted).SelectMany(c => guard.Weapon.Modes.Select(m => view.Plan(new FireOrder(c.Subject, m.Name))))
            .Where(p => p is { Allowed: true, Shot: not null } && p.Shot.Risk <= _battle.Rules.Reactions.FriendRisk).Select(p => p.Shot!.Chance).DefaultIfEmpty(0).Max();
    }

    private double Far(Hex a, Soldier b) => _battle.Field.Stand(a).Plan.DistanceTo(_battle.Field.Stand(b.Hex).Plan);

    /// <summary>A good part of him shows from there, and no cover counts for him.</summary>
    private bool Plain(Hex hex, Stance stance, Soldier from)
        => Far(hex, from) <= 25 && _battle.Field.Exposure(from.Hex, from.Stance, hex, stance, eyeLeans: true) > 0.3
           && _battle.Field.CoverAgainst(hex, _battle.Field.Stand(from.Hex).Plan, out _) < Cover.Half;
}
