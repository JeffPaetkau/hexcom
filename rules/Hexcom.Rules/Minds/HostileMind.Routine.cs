using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Minds;

/// <summary>The night as it goes when nothing happens, and the first moments when something might have.</summary>
public sealed partial class HostileMind
{
    private Act Routine(SideView view, Soldier me, Head head)
    {
        if (Relieving(view, me, head) is { } change) return change;
        if (head.Route.Count > 0) return Patrol(view, me, head);
        return _heads[me.Id].Duty switch
        {
            Role.Trooper => OffDuty(view, me, head),
            Role.Officer => Rounds(view, me, head),
            _ => Post(view, me, head),
        };
    }

    private bool Wary(Head head) => head.Mood == Mood.Guarding;

    /// <summary>Somebody near enough to talk to who is also doing nothing much.</summary>
    private Soldier? Company(SideView view, Soldier me, Head head)
        => Wary(head) ? null : Mates(view, me).Where(m => _lay.Metres(m.Hex, me.Hex) <= Model.ChatDistance && m.Alertness == Alertness.Relaxed
                                                          && _lay.Exposure(me.Hex, Stance.Standing, m.Hex, Stance.Standing) > 0.3)
            .OrderBy(m => _lay.Metres(m.Hex, me.Hex)).FirstOrDefault();

    /// <summary>A sentry: mostly he looks where he should. He turns his head, shifts his feet, and now and then he talks.</summary>
    private Act Post(SideView view, Soldier me, Head head)
    {
        var doing = Wary(head) ? "watching his post, and wide awake" : $"on guard {_marks.Of(head.Home)}";
        var away = _lay.Walk(me.Hex, head.Home) ?? 0;
        if (away > Model.PostRoom + 1)
        {
            if (_mover.Straight(view, me, head.Home, Model.StrollAp - (head.StartAp - me.Ap)) is { } back && head.Moves++ < 2)
                return new Act(new MoveOrder(back, _mover.Pace), Activity.Guarding, "walking back to his post");
            return End(Activity.Guarding, "walking back to his post");
        }

        if (me.Stance == Stance.Crouching && !Wary(head) && Can(view, new StanceOrder(Stance.Standing)))
            return new Act(new StanceOrder(Stance.Standing), Activity.Guarding, doing);

        if (head.Pottered) return End(Activity.Guarding, doing) with { Looks = head.Looks?.Way };
        if (head.Looks is not { } looks || looks.Round != view.Round) looks = (NextLook(view, me, head, me.Facing, view.Round), view.Round);

        // Now and then he shifts his feet first.
        if (head.Shifted != view.Round && head.Luck.NextDouble() < (Wary(head) ? 0.95 : Model.Restless) * 0.25)
        {
            head.Shifted = view.Round;
            head.Looks = looks;
            var spots = view.Reach(me, _mover.Pace, Model.PotterAp).All.Where(r => r.Hex != me.Hex && _lay.Metres(r.Hex, head.Home) <= Model.PostRoom).ToList();
            if (spots.Count > 0) return new Act(new MoveOrder(spots[head.Luck.Next(spots.Count)].Hex), Activity.Guarding, doing);
        }

        // He knows by now where he will look after that, and so may whoever has watched him.
        head.Pottered = true;
        var next = NextLook(view, me, head, looks.Way, view.Round + 1);
        head.Looks = (next, view.Round + 1);
        var chats = Company(view, me, head) is { } mate && Bearing.Apart(looks.Way, Towards(me, mate.Hex)) < 1 ? mate : null;
        return Face(view, me, looks.Way, chats is null ? Activity.Guarding : Activity.Idle, chats is null ? doing : $"passing the time with {chats.Name}") with { Looks = next };
    }

    /// <summary>
    /// Which way he looks in a round, from the way he looked in the one before. Nobody looks the same way all night: after a round or two of it he has a look to the one side, and the next time
    /// to the other, and whoever waits for that waits no longer. Between that he swings about his front, or has a word with somebody.
    /// </summary>
    private double NextLook(SideView view, Soldier me, Head head, double from, int round)
    {
        if (Bearing.Apart(from, head.LooksTo) > 25) (head.LooksTo, head.LooksSince) = (from, round);
        if (round - head.LooksSince >= Model.SameWayFor)
        {
            head.OtherSide = !head.OtherSide;
            return Bearing.Wrap(head.HomeFacing + (head.OtherSide ? 1 : -1) * Model.HeadSwing * (0.8 + 0.5 * head.Luck.NextDouble()));
        }

        // He drifts back to looking where he is supposed to.
        if (head.Luck.NextDouble() > (Wary(head) ? 0.95 : Model.Restless)) return Bearing.Apart(from, head.HomeFacing) > 20 && head.Luck.NextDouble() < 0.7 ? head.HomeFacing : from;
        if (Company(view, me, head) is { } mate && head.Luck.NextDouble() < 0.35) return Towards(me, mate.Hex);
        return Bearing.Wrap(head.HomeFacing + (head.Luck.NextDouble() * 2 - 1) * Model.HeadSwing);
    }

    /// <summary>Round the stops with a pause at each. A pair goes together: the first leads, and waits for the other.</summary>
    private Act Patrol(SideView view, Soldier me, Head head)
    {
        var pair = view.Own.Where(s => UpForAllHeKnows(me, s) && s.Assignment.Route == me.Assignment.Route).OrderBy(s => s.Id).ToList();
        var lead = pair[0];
        var words = Wary(head) ? "walking the fence, looking hard" : "walking the fence";
        if (head.Pottered) return End(Activity.Patrolling, words);
        head.Pottered = true;

        if (me.Stance == Stance.Crouching && Can(view, new StanceOrder(Stance.Standing)))
        {
            head.Pottered = false;
            return new Act(new StanceOrder(Stance.Standing), Activity.Patrolling, words);
        }

        if (lead.Id != me.Id)
        {
            words = $"walking the fence with {lead.Name}";
            head.Stop = _heads[lead.Id].Stop;
            if (_lay.Metres(me.Hex, lead.Hex) > 2.6 && _mover.Straight(view, me, lead.Hex, Model.StrollAp + 15, allowed: h => _lay.Metres(h, lead.Hex) >= 1.5) is { } near)
                return new Act(new MoveOrder(near, _mover.Pace), Activity.Patrolling, words);

            // Standing about with him: one looks one way and one the other.
            var side = _heads[lead.Id].Pause > 0 && !Wary(head) && head.Luck.NextDouble() < 0.4
                ? Towards(me, lead.Hex)
                : Bearing.Wrap(lead.Facing + (head.Luck.Next(2) == 0 ? -70 : 70));
            return Face(view, me, side, Activity.Patrolling, words);
        }

        if (head.Pause > 0)
        {
            head.Pause--;
            var at = head.Route[(head.Stop + head.Route.Count - 1) % head.Route.Count];
            return Face(view, me, Bearing.Wrap(at.FacingDegrees + (head.Luck.NextDouble() * 2 - 1) * Model.HeadSwing), Activity.Patrolling, "stopped for a look round");
        }

        // He does not walk off without the other one.
        if (pair.Count > 1 && pair.Skip(1).All(p => _lay.Metres(p.Hex, me.Hex) > 7))
        {
            // But he does not wait for ever: when nobody comes he goes back to see what is keeping him.
            if (++head.Waited > 2 && _mover.Straight(view, me, pair[1].Hex, Model.StrollAp + 15, allowed: h => _lay.Metres(h, pair[1].Hex) >= 1.5) is { } back)
                return new Act(new MoveOrder(back, _mover.Pace), Activity.Patrolling, $"going back for {pair[1].Name}");
            return End(Activity.Patrolling, $"waiting for {pair[1].Name}");
        }

        head.Waited = 0;

        for (var tries = 0; tries < head.Route.Count; tries++)
        {
            var stop = _lay.Near(head.Route[head.Stop].At);
            if (stop is null || _lay.Metres(stop.Value, me.Hex) < 1.6)
            {
                head.Stop = (head.Stop + 1) % head.Route.Count;
                continue;
            }

            if (_mover.Straight(view, me, stop.Value, Model.StrollAp) is not { } leg) break;
            if (_lay.Metres(leg, stop.Value) < 1.6)
            {
                head.Stop = (head.Stop + 1) % head.Route.Count;
                head.Pause = head.Luck.NextDouble() < 0.7 ? 1 : 0;
            }

            return new Act(new MoveOrder(leg, _mover.Pace), Activity.Patrolling, words);
        }

        return End(Activity.Patrolling, words);
    }

    /// <summary>In the barracks: at the table, on a bunk, over to the lockers and back.</summary>
    private Act OffDuty(SideView view, Soldier me, Head head)
    {
        var words = head.Said is { } said && said.Item1 == Activity.Resting ? said.Item2 : "off duty";
        if (head.Pottered) return End(Activity.Resting, words);
        head.Pottered = true;
        // Somebody who has just come off his post has the walk in first.
        if (view.Field.BuildingAt(me.Hex) is null && _mover.Straight(view, me, head.Home, Model.StrollAp) is { } inside) return new Act(new MoveOrder(inside, _mover.Pace), Activity.Resting, "off watch, going in to get warm");
        if (head.Pause > 0) head.Pause--;
        else if (head.Luck.NextDouble() < 0.45)
        {
            var spots = view.Field.Site.Places.Where(p => p.Kind == PlaceKind.Rest).OrderBy(_ => head.Luck.Next()).ToList();
            foreach (var p in spots)
            {
                if (_lay.Near(p.At, 2, h => Mates(view, me).All(m => m.Hex != h)) is not { } spot || _lay.Metres(spot, me.Hex) < 1.5) continue;
                if (_mover.Straight(view, me, spot, 60) is not { } leg) continue;
                head.Pause = 1 + head.Luck.Next(3);
                return new Act(new MoveOrder(leg, _mover.Pace), Activity.Resting, "stretching his legs in the barracks");
            }
        }

        if (Company(view, me, head) is { } mate)
            return Face(view, me, Towards(me, mate.Hex), Activity.Resting, $"off duty, talking to {mate.Name}");
        return End(Activity.Resting, "off duty, half asleep");
    }

    /// <summary>The officer: at his desk, then out to see that everybody is where he should be, then back.</summary>
    private Act Rounds(SideView view, Soldier me, Head head)
    {
        if (CallRound(view, me, head) is { } call) return call;
        if (head.Pottered) return End(me.Activity, me.Reason);
        head.Pottered = true;
        if (head.Partner < 0)
        {
            if (_lay.Metres(me.Hex, head.Home) > 2)
            {
                if (_mover.Straight(view, me, head.Home, Model.StrollAp) is { } back) return new Act(new MoveOrder(back, _mover.Pace), Activity.Patrolling, "going back to his desk");
            }

            if (head.Pause-- > 0) return Face(view, me, Bearing.Wrap(head.HomeFacing + head.Luck.Next(-50, 50)), Activity.Idle, "at his desk");

            // Off to look in on one of the posts, the far ones as likely as the near: nobody is to know by the third raid where to wait for him.
            var visit = view.Own.Where(m => m.Id != me.Id && UpForAllHeKnows(me, m)).Where(m => _heads[m.Id].Duty is Role.Sentry && _lay.Walk(me.Hex, _heads[m.Id].Home) is not null).OrderBy(_ => head.Luck.Next()).FirstOrDefault();
            if (visit is null) return End(Activity.Idle, "at his desk");
            head.Partner = visit.Id;
        }

        var man = view.Own.FirstOrDefault(s => s.Id == head.Partner);
        if (man is null || !UpForAllHeKnows(me, man))
        {
            head.Partner = -1;
            return End(Activity.Patrolling, "going round the posts");
        }

        if (_lay.Metres(me.Hex, man.Hex) <= 3)
        {
            head.Partner = -1;
            head.Pause = 2 + head.Luck.Next(3);
            return Face(view, me, Towards(me, man.Hex), Activity.Patrolling, $"having a word with {man.Name}");
        }

        return _mover.Straight(view, me, man.Hex, Model.StrollAp, allowed: h => _lay.Metres(h, man.Hex) >= 1.5) is { } on
            ? new Act(new MoveOrder(on, _mover.Pace), Activity.Patrolling, $"going round the posts, to {man.Name}")
            : End(Activity.Patrolling, "going round the posts");
    }

    // ---- something was not right ----

    /// <summary>
    /// He is suspicious: he stops, looks that way, and then goes to see, no further from his post than he may. He tells nobody before he has found something. Once he has
    /// found nothing for two turns the rules have him give it up.
    /// </summary>
    private Act LookAt(SideView view, Soldier me, Head head, List<Contact> contacts)
    {
        var (subject, place, _, _) = head.Trail!.Value;
        var heard = contacts.FirstOrDefault(x => x.Subject == subject) is { How: LearnedBy.Sound };
        var words = $"{(heard ? "checking a noise" : "looking at something")} {_marks.Of(place)}";
        var bearing = Towards(me, place);
        if (_lay.Metres(me.Hex, place) > 1.5 && Bearing.Apart(me.Facing, bearing) > 15 && Can(view, new TurnOrder(bearing))) return Face(view, me, bearing, Activity.Looking, words);

        // With one of theirs down whoever has a post keeps to it, and nobody walks straight up to anything.
        var posted = head.Route.Count == 0 && head.Duty != Role.Trooper;
        var leash = IsLastAtCore(view, me) ? 4 : !posted ? 999 : me.Shaken ? Model.PostRoom + 2 : Model.GoesToSee;
        var left = Model.LooksAp - (head.StartAp - me.Ap);
        bool Allowed(Hex h) => _lay.Metres(h, head.Home) <= leash;
        if (head.Moves < 2 && left > 12 && _lay.Metres(me.Hex, place) > 2)
        {
            var leg = me.Shaken ? _mover.Covered(view, me, place, left, contacts.Select(Threat.From).ToList(), Mates(view, me), 0.8) : _mover.Straight(view, me, place, left, Gait.Walk, Allowed);
            if (leg is { } to && to != me.Hex && Allowed(to) && _lay.Metres(to, place) < _lay.Metres(me.Hex, place) - 0.5 && Can(view, new MoveOrder(to)))
            {
                head.Moves++;
                return new Act(new MoveOrder(to), Activity.Looking, $"going to see {(heard ? "what he heard" : "what moved")} {_marks.Of(place)}");
            }
        }

        // No nearer than this can he get. He gives it one good look and no more.
        if (head.Moves == 0 && _lay.Metres(me.Hex, place) > 2)
        {
            if (head.Stared is { } before && before.Round < view.Round && view.Round - before.Round <= 2 && _lay.Metres(before.At, place) < 8) return GiveUp(view, me, head, subject, place);
            head.Stared = (place, view.Round);
        }

        // He is there, and looks about him.
        if (!head.Pottered && _lay.Metres(me.Hex, place) <= 2)
        {
            head.Pottered = true;
            var round = Bearing.Wrap(me.Facing + (head.Luck.Next(2) == 0 ? 110 : -110));
            if (Can(view, new TurnOrder(round))) return new Act(new TurnOrder(round), Activity.Looking, $"nothing {_marks.Of(place)}? looking round");
        }

        return End(Activity.Looking, words);
    }
}
