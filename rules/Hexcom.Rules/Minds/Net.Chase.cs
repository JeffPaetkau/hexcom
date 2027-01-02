using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Minds;

// The core is out and the relay is silent. They know that it is gone, and not who has it or where: whoever leads goes by what he heard last, and sends people to the ways out.
internal sealed partial class Net
{
    private sealed class Chase
    {
        /// <summary>Who gave the word. Nobody, for those who think of it by themselves.</summary>
        public int By = -1;
        public int Since;

        /// <summary>Where he takes them to be: what he heard last, or the room it was in.</summary>
        public Hex From;
        public readonly HashSet<int> Told = new();
        public readonly Dictionary<int, (Leaving Way, Hex Spot)> Posts = new();

        /// <summary>Those who go after them by the way they most likely took.</summary>
        public readonly HashSet<int> Trail = new();
    }

    private Chase? _chase;

    /// <summary>These have come up the road since, and were told of it on the way.</summary>
    private readonly HashSet<int> _roadside = new();

    /// <summary>Somebody who leads knows that the core is out, and has not sent anybody yet, or has heard since that they are elsewhere.</summary>
    private Hex? ChaseDue(Soldier me, int round)
    {
        if (!KnowsCoreGone(me.Id) || InCharge != me.Id) return null;
        var heard = _reports.Values.Where(r => r.KnownBy.Contains(me.Id) && r.Subject >= 0).OrderByDescending(r => r.Round).FirstOrDefault();
        if (_chase is null || _chase.By != me.Id) return heard?.Place ?? LastTrouble(me.Id) ?? Core;
        return heard is { } r && r.Round >= round - 1 && r.Round > _chase.Since && _lay.Metres(r.Place, _chase.From) > _model.ChaseTurnsAfter ? r.Place : null;
    }

    private void StartChase(int caller, Hex place, int round, IEnumerable<int> reached)
    {
        if (!KnowsCoreGone(caller)) return;
        var before = _chase;
        _chase = new Chase { By = caller, Since = round, From = _lay.Near(place.Point(), 6) ?? place };
        _chase.Told.UnionWith(reached.Append(caller));
        if (before is null) return;

        // Who is on somebody's heels stays there, and who has a way out to keep does not run to another with every word of them.
        _chase.Trail.UnionWith(before.Trail);
        foreach (var (id, post) in before.Posts) _chase.Posts[id] = post;
    }

    /// <summary>
    /// One or two follow by the way they most likely took from there; the others go to the ways out, one to each before there are two at any, and lie down where it is narrow. Whoever has
    /// one of them before him, or has just been told where one is and is after him, has better to do.
    /// </summary>
    private void SendToTheWaysOut(SideView view, IReadOnlyCollection<Soldier> men, Action<Soldier, Errand> give)
    {
        if (Core is not { } core || WaysOut.Count == 0) return;
        var round = view.Round;
        var own = men.Where(m => KnowsCoreGone(m.Id) && DutyOf(m.Id) is not (Role.Officer or Role.Watchman)).ToList();
        var goes = own.Where(m => _chase?.Told.Contains(m.Id) == true || _roadside.Contains(m.Id) || OnHisOwn(m.Id, round)).OrderBy(m => m.Id).ToList();
        if (goes.Count == 0) return;
        var chase = _chase ??= new Chase { Since = round, From = core };
        bool Fresh(Soldier m) => _known[m.Id].Any(f => f.Age <= 1);

        foreach (var id in chase.Posts.Keys.Concat(chase.Trail).Where(id => goes.All(m => m.Id != id)).ToList())
        {
            chase.Posts.Remove(id);
            chase.Trail.Remove(id);
        }

        var ways = WaysOut.Where(w => w.Spots.Count > 0).OrderBy(w => w.ToOut[chase.From] - (_cameBy.TryGetValue(chase.By, out var came) && WaysOut.MinBy(x => x.ToOut[came]) == w ? 60 : 0)).ToList();
        if (ways.Count == 0) return;
        var free = goes.Where(m => !chase.Posts.ContainsKey(m.Id) && !chase.Trail.Contains(m.Id)).ToList();

        // Those who have come up the road go to the way out that is nearest to it.
        foreach (var m in free.Where(m => _roadside.Contains(m.Id)).ToList())
        {
            Post(m, ways.MinBy(w => w.ToOut[m.Hex])!);
            free.Remove(m);
        }

        var trail = Math.Min(_model.OnTheTrail, goes.Count / 3);
        foreach (var m in free.Where(m => DutyOf(m.Id) is Role.Trooper or Role.Patrolman).OrderBy(m => _lay.Walk(m.Hex, chase.From) ?? 999).Take(Math.Max(0, trail - chase.Trail.Count)).ToList())
        {
            chase.Trail.Add(m.Id);
            free.Remove(m);
        }

        // The likeliest is never left open: if there is nobody free somebody comes over from another.
        if (free.Count == 0 && chase.Posts.Count > 0 && chase.Posts.Values.All(p => p.Way != ways[0]))
        {
            var over = goes.Where(m => chase.Posts.ContainsKey(m.Id)).OrderBy(m => ways[0].ToOut[m.Hex]).ThenBy(m => m.Id).First();
            chase.Posts.Remove(over.Id);
            free.Add(over);
        }

        while (free.Count > 0)
        {
            var least = ways.Min(w => chase.Posts.Values.Count(p => p.Way == w));
            var way = ways.First(w => chase.Posts.Values.Count(p => p.Way == w) == least);
            var man = free.OrderBy(m => way.ToOut[m.Hex]).ThenBy(m => m.Id).First();
            Post(man, way);
            free.Remove(man);
        }

        foreach (var m in goes)
        {
            var seen = Nearest(_known[m.Id], m.Hex);
            if (chase.Posts.TryGetValue(m.Id, out var post)) give(m, new Errand(Job.CutOff, post.Spot, seen ?? post.Way.Narrow, null, $"the core is gone: to the way out {_marks.Of(post.Spot)}"));
            else if (!Fresh(m))
            {
                var at = Along(ways[0], chase.From, 12 + _model.FugitiveSpeed * 2 * (round - chase.Since));
                give(m, new Errand(Job.CutOff, at, seen ?? at, null, $"after whoever has the core, {_marks.Of(at)}"));
            }
        }

        void Post(Soldier m, Leaving way)
        {
            var walk = _lay.Flood(m.Hex);
            var taken = chase.Posts.Values.Select(p => p.Spot).ToList();
            var spot = way.Spots.OrderBy(h => walk[h] / 5 * 0.3 + Math.Abs(_lay.Metres(h, way.Narrow) - 9) + (taken.Any(t => _lay.Metres(t, h) < 4) ? 20 : 0)).First();
            chase.Posts[m.Id] = (way, spot);
        }
    }

    /// <summary>So many metres on from a place by the shortest way out.</summary>
    private Hex Along(Leaving way, Hex from, double metres)
    {
        var at = from;
        for (var gone = 0.0; gone < metres; gone++)
        {
            if (Lay.Around(at, 1).Where(h => way.ToOut.Reaches(h)).OrderBy(h => way.ToOut[h]).Select(h => (Hex?)h).FirstOrDefault() is not { } next || next == at) break;
            at = next;
        }

        return at;
    }
}
