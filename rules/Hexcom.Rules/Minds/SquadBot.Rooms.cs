using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Minds;

/// <summary>
/// How a decent player goes into a room that is held, or may well be: with something thrown in first, or, with nothing left to throw, together and with
/// somebody watching the door. He knows no more than a player: whom they have seen or heard, and from the briefing that there is a guard by the core.
/// </summary>
public sealed partial class SquadBot
{
    /// <summary>When something was last thrown in, and since when they have been waiting outside, by the place it was meant for.</summary>
    private readonly Dictionary<Hex, int> _thrownIn = new(), _outside = new();

    /// <summary>Where that was gas.</summary>
    private readonly HashSet<Hex> _gassed = new();

    private bool _seenByTheCore;

    /// <summary>Nearer than this to where a frag goes off, or in the same air as gas, he would be caught himself.</summary>
    private const double Blast = 4.7;

    /// <summary>Whatever he was going to do, unless it takes him into such a room: then first what has to come before.</summary>
    private (Order, string) IntoRooms(SideView view, Soldier me, (Order Order, string Why) next)
    {
        if (_rash || me.CarriesCore || next.Order is not MoveOrder go || view.Plan(go) is not { Allowed: true, Move: { } way }) return next;
        foreach (var spot in Held(view))
        {
            // At the open door he sees it already: then going in is going nearer.
            var steps = way.Steps;
            var now = Sees(me.Hex, spot) ? _lay!.Metres(me.Hex, spot) - 0.5 : 99;
            var into = Enumerable.Range(1, steps.Count - 1).FirstOrDefault(i => Sees(steps[i].Hex, spot) && _lay!.Metres(steps[i].Hex, spot) < now, -1);
            if (into < 0 || Ready(view, me, spot)) continue;
            return Before(view, me, spot, steps.Take(into + 1).ToList());
        }

        return next;
    }

    private bool Sees(Hex from, Hex spot) => _lay!.Metres(from, spot) < 9 && _lay.Field.Exposure(from, Stance.Standing, spot, Stance.Standing) > 0.2;

    /// <summary>Places indoors where one of them is, was, or by the briefing ought to be.</summary>
    private IEnumerable<Hex> Held(SideView view)
    {
        var known = view.Contacts.Where(c => c.Rung >= Rung.Searching && c.RoundsOld <= 6).Concat(view.Remembered).Select(c => c.Place).Where(p => view.Field.BuildingAt(p) is not null).ToList();
        if (view.Mission is { Core: CoreState.InPlace, CoreAt: { } core } && !_seenByTheCore)
        {
            var stand = _lay!.Near(core.Point(), 3) ?? core;
            _seenByTheCore = view.Own.Any(o => o.InPlay && Sees(o.Hex, stand) && _lay.Metres(o.Hex, stand) < 3.5);
            if (!_seenByTheCore && known.All(k => _lay.Metres(k, stand) > 6)) known.Add(stand);
        }

        return known.OrderBy(k => k.Q).ThenBy(k => k.R);
    }

    /// <summary>Something has gone in within the last round, or gas that has done its work and is gone; or there is nothing to throw, two of them are at the door and somebody has watched it for a round.</summary>
    private bool Ready(SideView view, Soldier me, Hex spot)
    {
        // Nobody goes in to gas, and nobody lets it out.
        if (view.Gas.Any(g => g.Cloud.Covers.Contains(spot))) return false;
        if (_thrownIn.Any(t => view.Round - t.Value <= (_gassed.Contains(t.Key) ? 5 : 1) && _lay!.Metres(t.Key, spot) < 4)) return true;
        if (!_outside.TryGetValue(spot, out var since)) return false;
        var near = view.Own.Where(o => o.InPlay && o.Id != me.Id && _lay!.Metres(o.Hex, me.Hex) < 9).ToList();
        var waited = view.Round - since;
        return waited > 4 || (waited >= 1 && near.Any(o => o.Held is not null) && !near.Append(me).Any(HasSome));
    }

    private static bool HasSome(Soldier s) => s.Grenades + s.Smokes + s.Gases > 0;

    private (Order, string) Before(SideView view, Soldier me, Hex spot, IReadOnlyList<PathStep> way)
    {
        _outside.TryAdd(spot, view.Round);
        var filled = view.Gas.Any(g => g.Cloud.Covers.Contains(spot));

        // Unnoticed, the one with the gas goes first, if he is about.
        var leaves = !_loud && me.Gases == 0 && view.Round - _outside[spot] < 3 && view.Own.Any(o => o.InPlay && o.Gases > 0 && _lay!.Metres(o.Hex, me.Hex) < 15);
        if (HasSome(me) && !filled && !leaves)
        {
            var door = way.Select(s => s.Door).LastOrDefault(d => d is not null);
            if (door is not null && AtTheDoor(view, me, spot, door) is { } shutIn) return shutIn;
            if (ThrowIn(view, me, spot) is { } thrown) return thrown;
            if (door is not null && !view.Field.IsOpen(door))
            {
                if (ToTheDoor(view, me, spot, door) is { } near) return near;
            }
            else
            {
                // It stands open: from anywhere with a line to it.
                var least = me.Stats.Costs.Handle(me.Grenades > 0 ? view.Rules.Grenades.Ap : view.Rules.Smoke.Ap);
                var place = view.Reach(me, Gait.Walk).All
                    .Where(r => r.Hex != me.Hex && r.ApAfter >= least && _lay!.Metres(r.Hex, spot) is < 12 and var off && off >= (me.Grenades > 0 ? Blast : 0) && _lay.Field.Exposure(r.Hex, Stance.Standing, spot, Stance.Standing) > 0.2)
                    .OrderBy(r => r.Cost).FirstOrDefault();
                if (place is { Cost: > 0 } && Can(view, new MoveOrder(place.Hex))) return (new MoveOrder(place.Hex), "to where he can throw something in");
            }
        }

        // Up to it with the others, but not in.
        var stop = way.TakeWhile(s => s.Door is null || view.Field.IsOpen(s.Door)).LastOrDefault(s => !Sees(s.Hex, spot));
        if (stop is not null && stop.Hex != me.Hex && way.Any(s => s.Hex == stop.Hex) && Can(view, new MoveOrder(stop.Hex))) return (new MoveOrder(stop.Hex), "up to the door");
        var toward = Bearing.Of(me.Hex, way[^1].Hex) ?? me.Facing;
        return Can(view, new OverwatchOrder(toward, 60)) ? (new OverwatchOrder(toward, 60), "watches the door") : (new EndTurnOrder(), "waits by the door");
    }

    private static Point Middle(SideView view, string door)
    {
        var d = view.Field.Site.Doors.First(d => d.Id == door);
        return new Point((d.A.X + d.B.X) / 2, (d.A.Z + d.B.Z) / 2);
    }

    /// <summary>What to throw, the likeliest to help first: gas while nobody has noticed them, otherwise a frag; smoke if there is nothing else.</summary>
    private IEnumerable<GrenadeKind> Kinds(Soldier me)
        => (_loud ? new[] { GrenadeKind.Frag, GrenadeKind.Gas, GrenadeKind.Smoke } : new[] { GrenadeKind.Gas, GrenadeKind.Frag, GrenadeKind.Smoke })
            .Where(k => (k switch { GrenadeKind.Frag => me.Grenades, GrenadeKind.Gas => me.Gases, _ => me.Smokes }) > 0);

    private static bool Spares(SideView view, OrderPlan plan)
    {
        bool Ours(int id) => view.Own.Any(o => o.Id == id);
        return !(plan.Blast is { } blast && blast.Victims.Any(v => Ours(v.Soldier) && v.ExpectedDamage > 1)) && !(plan.Gas is { } gas && (gas.Thin || gas.Inside.Any(v => Ours(v.Soldier) && v.Chance > 0.05)));
    }

    /// <summary>From where he stands at a door: in with it, and the door shut on it.</summary>
    private (Order, string)? AtTheDoor(SideView view, Soldier me, Hex spot, string door)
    {
        if (view.Field.ToDoor(door, view.Field.Stand(me.Hex).Plan) > view.Rules.Mission.Reach) return null;
        foreach (var kind in Kinds(me))
        {
            // Gas takes the whole room, wherever it comes down in it.
            var plan = Lay.Around(spot, 2).Where(h => _lay!.Field.CanStand(h)).OrderBy(h => _lay!.Metres(h, spot)).Select(h => view.Plan(new ThrowInOrder(door, h, kind))).FirstOrDefault(p => p.Allowed && Spares(view, p));
            if (plan is null && kind == GrenadeKind.Gas) plan = view.BestThrowIn(door, kind) is { Allowed: true, Gas: { } gas } best && gas.Cloud.Covers.Contains(spot) && Spares(view, best) ? best : null;
            if (plan is null) continue;
            _thrownIn[spot] = view.Round;
            if (kind == GrenadeKind.Gas) _gassed.Add(spot);
            else _gassed.Remove(spot);
            return (plan.Order, $"{kind.ToString().ToLowerInvariant()} in at the door, and shuts it");
        }

        return null;
    }

    /// <summary>To where he can do that from: within reach of the door, with a line through it to where it has to go.</summary>
    private (Order, string)? ToTheDoor(SideView view, Soldier me, Hex spot, string door)
    {
        bool Good(Hex h) => view.Field.ToDoor(door, view.Field.Stand(h).Plan) is > 0.4 and var away && away < view.Rules.Mission.Reach - 0.05 && !Sees(h, spot)
            && Lay.Around(spot, 2).Any(to => _lay!.Field.CanStand(to) && _lay.Field.LookThrough(door, h, Stance.Standing, to, Stance.Standing).Eyes > 0.2);
        if (Good(me.Hex))
        {
            // Too little left for it: he keeps an eye on the door and does it first thing in his next turn.
            var toward = Bearing.Of(me.Hex.Point(), Middle(view, door)) ?? me.Facing;
            return Can(view, new OverwatchOrder(toward, 60)) ? (new OverwatchOrder(toward, 60), "at the door, something in his hand") : (new EndTurnOrder(), "at the door, something in his hand");
        }

        var place = view.Reach(me, Gait.Walk).All.Where(r => r.Hex != me.Hex && r.Hex.Point().DistanceTo(Middle(view, door)) < 3 && Good(r.Hex)).OrderBy(r => r.Cost).FirstOrDefault();
        return place is { Cost: > 0 } && Can(view, new MoveOrder(place.Hex)) ? (new MoveOrder(place.Hex), "to the door, to throw something in") : null;
    }

    /// <summary>And nothing that would catch one of his own.</summary>
    private (Order, string)? ThrowIn(SideView view, Soldier me, Hex spot)
    {
        foreach (var kind in Kinds(me))
        {
            foreach (var at in Lay.Around(spot, 2).Where(h => _lay!.Field.CanStand(h)).OrderBy(h => _lay!.Metres(h, spot)))
            {
                var plan = view.Plan(new ThrowOrder(at, kind));
                if (!plan.Allowed || !Spares(view, plan)) continue;
                _thrownIn[spot] = view.Round;
                return (plan.Order, $"{kind.ToString().ToLowerInvariant()} in before they go in");
            }
        }

        return null;
    }
}
