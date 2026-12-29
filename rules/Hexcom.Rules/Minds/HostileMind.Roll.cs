using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Minds;

/// <summary>
/// How a man is missed who went down without a sound. Nobody feels it: the officer calls round every so often, somebody does not answer, and after a while one
/// of them goes to see. That is the clock a quiet raid goes by, and it stops with the officer: nobody else does it.
/// </summary>
public sealed partial class HostileMind
{
    /// <summary>The officer, on a night when as far as he knows nothing is the matter.</summary>
    private Act? CallRound(SideView view, Soldier me, Head head)
    {
        if (Model.CallRoundEvery <= 0 || !view.Rules.Quiet.RollCall || view.Mission.AlarmRaised) return null;
        if (SendSomebody(view, me, head) is { } send) return send;

        // About every so often, and not to the round: he has other things to do.
        if (head.CallAt < 0) head.CallAt = view.Round + 1 + head.Luck.Next(Model.CallRoundEvery);
        if (view.Round < head.CallAt) return null;
        var call = new CallOrder(Channel.Radio, Topic: Topic.RollCall);
        if (!Can(view, call)) return null;
        head.CallAt = view.Round + Model.CallRoundEvery + head.Luck.Next(-1, 2);
        return new Act(call, me.Activity, "calling round the posts");
    }

    /// <summary>Who answered him, and who did not.</summary>
    private void CountThem(SideView view, WordPassed word)
    {
        if (!_heads.TryGetValue(word.Caller, out var head)) return;
        head.Answered.Clear();
        head.Answered.UnionWith(word.Reached);
        foreach (var man in view.Own.Where(s => s.Id != word.Caller && !s.Waiting))
        {
            if (word.Reached.Contains(man.Id))
            {
                head.Missed.Remove(man.Id);
                head.SentFor.Remove(man.Id);
            }
            else if (!_net.KnowsDown(word.Caller, man.Id)) head.Missed[man.Id] = head.Missed.GetValueOrDefault(man.Id) + 1;
        }
    }

    /// <summary>
    /// Somebody has not answered often enough: the nearest who is free goes to see. Not one from the core, and one off a post only if nobody else is to be had.
    /// If he does not answer either, another goes.
    /// </summary>
    private Act? SendSomebody(SideView view, Soldier me, Head head)
    {
        var enough = me.Alertness >= Alertness.Wary ? 1 : Model.Unanswered;
        foreach (var (id, times) in head.Missed.OrderByDescending(m => m.Value).ThenBy(m => m.Key).ToList())
        {
            if (times < enough || _net.KnowsDown(me.Id, id) || head.SentFor.TryGetValue(id, out var before) && head.Answered.Contains(before)) continue;
            var man = view.Own.First(s => s.Id == id);
            var places = PlacesOf(id);
            var free = Mates(view, me).Where(m => head.Answered.Contains(m.Id) && !head.SentFor.ContainsValue(m.Id) && _heads[m.Id].Mood is Mood.Routine or Mood.Guarding
                    && _heads[m.Id].Duty is Role.Trooper or Role.Patrolman or Role.Sentry && !(_heads[m.Id].Duty == Role.Sentry && _net.AtCore(_heads[m.Id].Home)))
                .SelectMany(m => places.Select(p => (Man: m, Place: p, Walk: _lay.Walk(m.Hex, p))))
                .Where(x => x.Walk is not null).OrderBy(x => _heads[x.Man.Id].Duty == Role.Sentry).ThenBy(x => x.Walk).ThenBy(x => x.Man.Id).FirstOrDefault();
            if (free.Man is null) continue;
            var order = new CallOrder(Channel.Radio, id, Topic.GoAndSee, free.Place) { Sent = free.Man.Id };
            if (!Can(view, order)) return null;
            head.SentFor[id] = free.Man.Id;
            return new Act(order, me.Activity, $"{man.Name} does not answer: sending {free.Man.Name} to look");
        }

        return null;
    }

    /// <summary>Where somebody ought to be: at his post, or somewhere on his round. Where he really is nobody knows.</summary>
    private List<Hex> PlacesOf(int id)
    {
        var head = _heads[id];
        return head.Route.Count == 0 ? new List<Hex> { head.Home } : head.Route.Select(p => _lay.Near(p.At)).OfType<Hex>().Distinct().ToList();
    }

    private void SetOut(SideView view, WordPassed word)
    {
        foreach (var id in word.Reached.Where(_heads.ContainsKey))
        {
            // Round the beat from the stop he was told to begin at.
            var places = PlacesOf(word.About);
            var first = places.IndexOf(word.Place);
            _heads[id].Seek = (word.About, first < 0 ? new List<Hex> { word.Place } : places.Skip(first).Concat(places.Take(first)).ToList(), view.Round);
            _heads[id].SeekThere = -1;
        }
    }

    /// <summary>He goes and looks. If he finds him he knows what to do; if not he has a look round, and goes back to what he was doing with his eyes open.</summary>
    private Act? GoAndSee(SideView view, Soldier me, Head head)
    {
        if (head.Seek is not { } seek) return null;
        var man = view.Own.First(s => s.Id == seek.Man);
        if (_net.KnowsDown(me.Id, man.Id) || seek.Places.Count == 0 || view.Round - seek.Since > Model.LooksFor)
        {
            head.Seek = null;
            return null;
        }

        var place = seek.Places[0];
        var words = $"{man.Name} does not answer: going to see {_marks.Of(place)}";
        if (head.KitLeft > 0)
        {
            head.KitLeft = 0;
            return End(Activity.Looking, $"{man.Name} does not answer: getting his boots on");
        }

        if (_lay.Metres(me.Hex, place) > 2.5)
        {
            if (head.Moves++ < 2 && _mover.Straight(view, me, place, Model.StrollAp + 15 - (head.StartAp - me.Ap)) is { } leg) return new Act(new MoveOrder(leg, _mover.Pace), Activity.Looking, words);
            return End(Activity.Looking, words);
        }

        // On a round he has only to come by; at a post somebody ought to be standing there.
        if (head.SeekThere < 0) head.SeekThere = view.Round;
        if (seek.Places.Count > 1 || view.Round - head.SeekThere >= Model.LooksAtPost)
        {
            seek.Places.RemoveAt(0);
            head.SeekThere = -1;
            return End(Activity.Looking, $"looking for {man.Name}");
        }

        if (head.Pottered) return End(Activity.Looking, $"looking for {man.Name}");
        head.Pottered = true;
        return Face(view, me, Bearing.Wrap(me.Facing + 120), Activity.Looking, $"looking for {man.Name}");
    }
}
