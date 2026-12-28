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

        if (head.Pottered) return End(Activity.Guarding, doing);
        head.Pottered = true;

        var restless = Wary(head) ? 0.95 : Model.Restless;
        if (head.Luck.NextDouble() > restless)
        {
            // He drifts back to looking where he is supposed to.
            return Bearing.Apart(me.Facing, head.HomeFacing) > 20 && head.Luck.NextDouble() < 0.7
                ? Face(view, me, head.HomeFacing, Activity.Guarding, doing)
                : End(Activity.Guarding, doing);
        }

        if (Company(view, me, head) is { } mate && head.Luck.NextDouble() < 0.35)
            return Face(view, me, Towards(me, mate.Hex), Activity.Idle, $"passing the time with {mate.Name}");

        if (head.Luck.NextDouble() < 0.3)
        {
            var spots = view.Reach(me, _mover.Pace, Model.PotterAp).All.Where(r => r.Hex != me.Hex && _lay.Metres(r.Hex, head.Home) <= Model.PostRoom).ToList();
            if (spots.Count > 0) return new Act(new MoveOrder(spots[head.Luck.Next(spots.Count)].Hex), Activity.Guarding, doing);
        }

        var swing = (head.Luck.NextDouble() * 2 - 1) * Model.HeadSwing;
        return Face(view, me, Bearing.Wrap(head.HomeFacing + swing), Activity.Guarding, doing);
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

    /// <summary>He stops, faces it and looks. A step or two if he cannot see the place; a word to whoever is beside him.</summary>
    private Act LookAt(SideView view, Soldier me, Head head, List<Contact> contacts)
    {
        var (subject, place, _, _) = head.Trail!.Value;
        var c = contacts.FirstOrDefault(x => x.Subject == subject);
        var heard = c is { How: LearnedBy.Sound };
        var words = $"{(heard ? "checking a noise" : "looking at something")} {_marks.Of(place)}";
        var bearing = Towards(me, place);
        if (Bearing.Apart(me.Facing, bearing) > 15 && Can(view, new TurnOrder(bearing))) return Face(view, me, bearing, Activity.Looking, words);

        var mate = Company(view, me, head);
        if (!head.WordToMate && mate is not null && c is { Certainty: >= 34 } && view.Round == head.MoodSince)
        {
            head.WordToMate = true;
            var tell = new CallOrder(Channel.Shout, subject);
            if (Can(view, tell)) return new Act(tell, Activity.Looking, $"asking {mate.Name} if he saw that");
        }

        var here = _lay.Exposure(me.Hex, Stance.Standing, place, Stance.Standing);
        if (here < 0.25 && head.Moves == 0 && view.Round > head.MoodSince)
        {
            head.Moves++;
            var step = view.Reach(me, _mover.Pace, Math.Min(me.Ap, 30)).All
                .Where(r => _lay.Metres(r.Hex, head.Home) <= 6 || head.Route.Count > 0)
                .Select(r => (r.Hex, Sees: _lay.Exposure(r.Hex, Stance.Standing, place, Stance.Standing) + (_lay.HasCover(r.Hex) ? 0.15 : 0) - r.Cost * 0.006))
                .OrderByDescending(x => x.Sees).FirstOrDefault();
            if (step.Hex != me.Hex && step.Sees > here + 0.2) return new Act(new MoveOrder(step.Hex, _mover.Pace), Activity.Looking, words);
        }

        if (view.Round - head.MoodSince >= Model.LookRounds && (c is null || c.Certainty < Model.GoAndLookAt))
        {
            head.Dismissed[subject] = (c?.Certainty ?? 0, place, view.Round);
            head.Mood = Mood.Guarding;
            head.MoodSince = view.Round;
            return End(Activity.Guarding, "thinks it was nothing");
        }

        return End(Activity.Looking, words);
    }
}
