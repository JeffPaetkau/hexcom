using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Minds;

/// <summary>What people do at their posts while something is going on a long way off, and how posts change hands.</summary>
public sealed partial class HostileMind
{
    /// <summary>All he knows is that there is shooting, over that way, and far. He gets ready, asks, and stays where he is.</summary>
    private Act FarOff(SideView view, Soldier me, Head head, Hex noise)
    {
        if (head.KitLeft > 0)
        {
            head.KitLeft--;
            head.Orders = 99;
            return Settle(view, me, head, Array.Empty<Threat>(), Towards(me, noise), Activity.Resting, "shooting outside: grabbing his boots and his rifle", hold: false);
        }

        var post = head.Route.Count > 0 || head.Duty == Role.Trooper ? me.Hex : head.Home;
        return MindHisPost(view, me, head, noise, $"shooting, far off {Compass(me, noise)}", post, Array.Empty<Threat>());
    }

    private static string Compass(Soldier me, Hex noise) => Bearing.Of(me.Hex, noise) is { } b ? $"to the {Words[(int)Math.Round(b / 45) % 8]}" : "somewhere";

    private static readonly string[] Words = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };

    /// <summary>
    /// One thing a round, not the same one twice: get behind something, ask what it is, have a look round the side it is coming from, and
    /// never forget that they may be coming his way next.
    /// </summary>
    private Act MindHisPost(SideView view, Soldier me, Head head, Hex noise, string task, Hex post, IReadOnlyList<Threat> believed)
    {
        var there = Towards(me, noise);
        var front = head.Duty == Role.Trooper && _net.Core is { } core ? Bearing.Wrap(Towards(me, core) + 180) : head.HomeFacing;
        if (head.DidRound != view.Round)
        {
            head.DidRound = view.Round;
            head.Did = Pick(me, head, noise);
            head.Told = _net.About(me.Id) is not null;
            if (_lay.Metres(me.Hex, post) > 6 && head.Moves < 2 && _mover.Covered(view, me, post, me.Ap - 25, _net.Eyes(view.Round, believed, me.Id), Mates(view, me)) is { } back)
            {
                head.Moves++;
                head.DidRound = -1;
                return Again(head, new MoveOrder(back, _mover.Pace), Activity.Guarding, task);
            }

            var eyes = new List<Threat> { new(-1, noise, 6, Stance.Standing, 1, true, false, 50, null) };
            if (head.Did is Trick.Cover or Trick.NearSide)
            {
                var cover = head.Did == Trick.Cover;
                var spots = view.Reach(me, _mover.Pace, Math.Min(me.Ap, 45)).All
                    .Where(r => r.Hex != me.Hex && _lay.Metres(r.Hex, post) <= 6 && _lay.HasCover(r.Hex) && Mates(view, me).All(m => m.Hex != r.Hex))
                    .Select(r => (r.Hex, Worth: (cover ? Shelter(r.Hex, there) : Outlook(r.Hex, there)) - r.Cost * 0.008))
                    .OrderByDescending(x => x.Worth).ToList();
                var now = cover ? Shelter(me.Hex, there) : Outlook(me.Hex, there);
                if (spots.Count > 0 && spots[0].Worth > now + 0.1)
                {
                    head.Moves++;
                    return Again(head, new MoveOrder(spots[0].Hex, _mover.Pace), Activity.Guarding, Say(head, task, noise));
                }
            }

            if (head.Did == Trick.Ask)
            {
                head.Asked = true;
                if (Can(view, new CallOrder(Channel.Radio))) return Again(head, new CallOrder(Channel.Radio), Activity.CallingIn, Say(head, task, noise));
            }
        }

        var bearing = head.Did switch
        {
            Trick.OwnFront => front,
            Trick.AllRound => Bearing.Wrap(front + (view.Round % 2 == 0 ? 110 : -110)),
            _ => there,
        };
        return Settle(view, me, head, believed, bearing, head.Did == Trick.Ask ? Activity.CallingIn : Activity.Guarding, Say(head, task, noise), hold: true, width: 120,
            stance: head.Did is Trick.Cover or Trick.Listen ? Stance.Crouching : null);
    }

    private Trick Pick(Soldier me, Head head, Hex noise)
    {
        // The first thing anybody does is get behind something. The next is to ask.
        if (head.Did == Trick.None) return Trick.Cover;
        if (!head.Asked && head.Luck.NextDouble() < 0.7) return Trick.Ask;
        var tricks = new[] { (Trick.OwnFront, 3.0), (Trick.NearSide, 2.0), (Trick.Listen, 1.2), (Trick.AllRound, 1.0), (Trick.Cover, 0.5), (Trick.Ask, 0.4) }.Where(t => t.Item1 != head.Did).ToList();
        var dart = head.Luck.NextDouble() * tricks.Sum(t => t.Item2);
        foreach (var (trick, share) in tricks)
            if ((dart -= share) <= 0) return trick;
        return Trick.OwnFront;
    }

    private static string Say(Head head, string task, Hex noise) => head.Did switch
    {
        Trick.Cover => $"{task}; getting behind something",
        Trick.Ask => $"{task}; asking on the radio {(head.Told ? "where they are now" : "what it is")}",
        Trick.NearSide => $"{task}; checking the side nearest the shooting",
        Trick.OwnFront => $"{task}; keeping an eye on his own front",
        Trick.Listen => $"{task}; keeping low and listening",
        Trick.AllRound => $"{task}; making sure of his back",
        _ => task,
    };

    /// <summary>How well a place hides him from a direction, 0 to 1.</summary>
    private double Shelter(Hex at, double bearing) => 1 - Outlook(at, bearing, Stance.Crouching);

    /// <summary>How far he can see from there in a direction, 0 to 1.</summary>
    private double Outlook(Hex at, double bearing, Stance stance = Stance.Standing)
    {
        var from = at.Point();
        double sum = 0, n = 0;
        foreach (var turn in new[] { -20, 0, 20 })
            foreach (var metres in new[] { 9.0, 18, 28 })
            {
                var (x, z) = Bearing.Vector(Bearing.Wrap(bearing + turn));
                var to = new Point(from.X + x * metres, from.Z + z * metres).Hex();
                if (!_lay.Field.CanStand(to)) continue;
                n++;
                sum += _lay.Exposure(to, Stance.Standing, at, stance);
            }

        return n == 0 ? 0 : sum / n;
    }

    // ---- changing the guard ----

    private (int Fresh, int Post)? _change;
    private int _changeSince;
    private int _changedAt;

    /// <summary>
    /// Every so often on a quiet night somebody comes out of the barracks and takes over a post, and the one who had it goes in to get
    /// warm. The two then really have changed places: what follows is as good for one as for the other.
    /// </summary>
    private void Relieve(SideView view, Soldier me, Head head)
    {
        if (view.Mission.AlarmRaised || _net.Reports.Any(r => view.Round - r.Round < 5 && r.KnownBy.Contains(me.Id)))
        {
            _change = null;
            return;
        }

        if (_change is { } c)
        {
            var (a, b) = (view.Own.First(s => s.Id == c.Fresh), view.Own.First(s => s.Id == c.Post));
            // It is off once he who thinks of it knows that one of them is down, or when it has taken too long. The one at the post may be lying there.
            if (!UpForAllHeKnows(me, a) || !UpForAllHeKnows(me, b) || _heads[a.Id].Mood is not (Mood.Routine or Mood.Guarding) || view.Round - _changeSince > 15)
            {
                _change = null;
                return;
            }

            if (_lay.Metres(a.Hex, b.Hex) > 3.2 || !a.InPlay || !b.InPlay) return;
            var (x, y) = (_heads[a.Id], _heads[b.Id]);
            (x.Home, y.Home) = (y.Home, x.Home);
            (x.HomeFacing, y.HomeFacing) = (y.HomeFacing, x.HomeFacing);
            (x.Duty, y.Duty) = (y.Duty, x.Duty);
            y.KitLeft = Model.KitRounds;
            y.Said = null;
            Trace.Settle(view, $"{a.Name} has relieved {b.Name} {_marks.Of(x.Home)}");
            _change = null;
            _changedAt = view.Round;
            return;
        }

        if (head.Duty != Role.Trooper || me.Weapon.Modes.Any(m => m.Rounds > 1) || head.Mood != Mood.Routine || view.Round - _changedAt < Model.WatchRounds + (_seed & 3)) return;
        var post = view.Own.Where(m => m.Id != me.Id && UpForAllHeKnows(me, m)).Where(m => _heads[m.Id].Duty == Role.Sentry && _heads[m.Id].Mood == Mood.Routine && _lay.Metres(_heads[m.Id].Home, m.Hex) < 4 && (_lay.Walk(me.Hex, m.Hex) ?? 999) < 60)
            .OrderBy(m => _lay.Walk(me.Hex, m.Hex)).FirstOrDefault();
        if (post is not null) (_change, _changeSince) = ((me.Id, post.Id), view.Round);
    }

    private Act? Relieving(SideView view, Soldier me, Head head)
    {
        if (_change is not { } c || c.Fresh != me.Id) return null;
        var man = view.Own.First(s => s.Id == c.Post);
        var words = $"going out to relieve {man.Name}";
        head.KitLeft = 0;
        if (head.Moves++ < 1 && _mover.Straight(view, me, man.Hex, Model.StrollAp + 10, allowed: h => _lay.Metres(h, man.Hex) >= 1.5) is { } leg) return new Act(new MoveOrder(leg, _mover.Pace), Activity.Guarding, words);
        return End(Activity.Guarding, words);
    }
}
