using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Minds;

// The last thing before a guard ends his turn: not like this, in plain sight of one of them, with nothing between them and points for something better.
public sealed partial class HostileMind
{
    /// <summary>From further off than this nobody is taken to be in plain sight, metres.</summary>
    private const double PlainMetres = 25;

    /// <summary>
    /// He fires if the shot is worth it, and close by it nearly always is. Else he gets behind something or out of the line, shuts the door on them if he can, or gets down. Else he calls. Null if there is
    /// nobody, he has what he needs, or none of it can be done.
    /// </summary>
    /// <param name="going">He is about to go somewhere: then it counts from cover as well, and getting down or calling is no answer.</param>
    private Act? NotLikeThis(SideView view, Soldier me, Head head, bool going = false)
    {
        if (me.Coughs || view.Pressing.Any(p => p.Soldier == me.Id)) return null;
        if (head.Hid == view.Round && ShutTheDoor(view, me) is { } shut) return shut;
        var seen = view.ContactsOf(me.Id).Where(c => c.InView && c.Rung >= Rung.Alerted).ToList();
        if (seen.Count == 0 || !going && !seen.Any(c => Plain(me.Hex, me.Stance, c))) return null;

        var near = seen.MinBy(c => _lay.Metres(c.Place, me.Hex))!;
        var where = _marks.Of(near.Place);
        var shot = seen.SelectMany(c => me.Weapon.Modes.Select(m => (Contact: c, Plan: view.Plan(new FireOrder(c.Subject, m.Name)))))
            .Where(x => x.Plan is { Allowed: true, Shot: { } s } && !FriendInTheWay(x.Plan) && s.Chance >= (_lay.Metres(x.Contact.Place, me.Hex) < Model.ArmsLength ? 0.05 : Model.PoorShot))
            .OrderByDescending(x => x.Plan.Shot!.DownChance).ThenByDescending(x => x.Plan.Shot!.ExpectedDamage).ThenBy(x => x.Plan.Cost).FirstOrDefault();
        if (shot.Plan is { } fire) return new Act(fire.Order, Activity.Fighting, $"firing at the one {_marks.Of(shot.Contact.Place)}", $"{fire.Shot!.Chance:P0}, rather than wait for it");

        var all = view.Contacts.Where(c => c.InView).ToList();
        if (!going && me.Stance == Stance.Standing && all.All(c => !Plain(me.Hex, Stance.Crouching, c)) && Can(view, new StanceOrder(Stance.Crouching)))
            return new Act(new StanceOrder(Stance.Crouching), Activity.TakingCover, $"getting down from the one {where}");
        foreach (var gait in new[] { Gait.Walk, Gait.Run })
        {
            var to = view.Reach(me, gait).All.Where(r => r.Hex != me.Hex && all.All(c => !Plain(r.Hex, Stance.Standing, c))).OrderBy(r => r.Cost).ThenBy(r => r.Hex.Q).ThenBy(r => r.Hex.R).Take(4)
                .FirstOrDefault(r => Can(view, new MoveOrder(r.Hex, gait)));
            if (to is not { Cost: > 0 }) continue;
            head.Hid = view.Round;
            return new Act(new MoveOrder(to.Hex, gait), Activity.TakingCover, $"getting out of sight of the one {where}");
        }

        return !going && Can(view, new CallOrder(Channel.Radio)) ? new Act(new CallOrder(Channel.Radio), Activity.CallingIn, $"calling it in: somebody {where}") : null;
    }

    /// <summary>
    /// The way would take him before the muzzle of one of them, one whom he sees or whose place he knows from this very round, and leave him no points for a shot when he is there.
    /// </summary>
    private bool RunsOntoThem(SideView view, Soldier me, MoveOrder move)
        => view.Plan(move) is { Allowed: true } plan && plan.ApAfter < me.Stats.Costs.Shot(me.Weapon.Modes.Min(m => m.Ap))
           && view.ContactsOf(me.Id).Any(c => c.Rung >= Rung.Alerted && (c.InView || c is { RoundsOld: 0, Blur: < 2 }) && Plain(move.To, move.Gait == Gait.Crouched ? Stance.Crouching : Stance.Standing, c));

    /// <summary>He shoots at whom he sees, or gets out of the line. If he sees nobody he goes only so far that he has a shot in hand, out of turn as well. If none of it can be done he goes.</summary>
    private Act ShortOfThem(SideView view, Soldier me, Head head, Act act, MoveOrder move)
    {
        if (NotLikeThis(view, me, head, going: true) is { } better) return better;
        if (view.ContactsOf(me.Id).Any(c => c.InView && c.Rung >= Rung.Alerted)) return act;
        var steps = view.Plan(move).Move!.Steps;
        for (var i = steps.Count - 2; i > 0; i--)
            if (steps[i].Tick <= me.Ap - Model.ShotKept && Can(view, move with { To = steps[i].Hex }) && !RunsOntoThem(view, me, move with { To = steps[i].Hex }))
                return act with { Order = move with { To = steps[i].Hex }, Detail = "with a shot in hand" };
        return Settle(view, me, head, Array.Empty<Threat>(), me.Facing, act.Activity, act.Reason, hold: true);
    }

    /// <summary>A good part of him shows from there, and what he stands behind is worth nothing.</summary>
    private bool Plain(Hex hex, Stance stance, Contact from)
        => _lay.Metres(hex, from.Place) <= PlainMetres && _lay.Field.Exposure(from.Place, from.Stance, hex, stance, eyeLeans: true) > 0.3
           && _lay.Field.CoverAgainst(hex, _lay.Field.Stand(from.Place).Plan, out _) < Cover.Half;

    /// <summary>He has got out of their sight, and has his hand on the door between them.</summary>
    private Act? ShutTheDoor(SideView view, Soldier me)
    {
        var about = view.Contacts.Where(c => c.Rung >= Rung.Alerted && c.RoundsOld <= 1 && _lay.Metres(c.Place, me.Hex) < 12).ToList();
        if (about.Count == 0) return null;
        foreach (var door in view.Field.Site.Doors.Where(d => view.Field.IsOpen(d.Id) && view.Field.ToTouch(d.Id, me.Hex) <= view.Rules.Mission.Reach))
            if (about.Any(c => view.Behind(door.Id, c.Place)) && view.Plan(new DoorOrder(door.Id, DoorState.Shut)) is { Allowed: true } shut) return new Act(shut.Order, Activity.TakingCover, "shutting the door on them");
        return null;
    }
}
