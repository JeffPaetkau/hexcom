using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Minds;

/// <summary>What a decent player does with a knife, a silenced pistol and a canister of gas as long as nobody knows that he is there.</summary>
public sealed partial class SquadBot
{
    /// <summary>
    /// Somebody has just seen one of us, or is on his radio, or has his hand on the alarm: whoever can stop him in time does. Before that, anybody who
    /// suspects nothing and can be had without a sound. Null when there is nothing of the kind to do.
    /// </summary>
    private (Order, string)? Quietly(SideView view, Soldier me, List<Soldier> mates, ref (int Round, int Moves, int Orders, HashSet<int> Futile) turn)
    {
        if (view.Mission.AlarmRaised || me.Coughs) return null;
        foreach (var p in view.Pressing.Where(p => view.ContactOn(p.Soldier) is not null))
            if (Stop(view, p.Soldier) is { } stops) return stops;
        if (_loud) return null;

        var seen = view.ContactsOf(me.Id).Where(c => c.InView && c.Mind.Alertness < Alertness.Alert).OrderBy(c => _lay!.Metres(c.Place, me.Hex)).ToList();
        foreach (var c in seen)
        {
            if (view.Plan(new KnifeOrder(c.Subject)) is { Allowed: true, Knife.Sure: true } stab) return (stab.Order, "the knife");
            if (view.Plan(new FireOrder(c.Subject, "Aimed", true)) is { Allowed: true, Shot: { Unsuspecting: true, DownChance: > 0.6 } } shot && Alone(view, me.Hex, c)) return (shot.Order, $"the pistol, {shot.Shot!.DownChance:P0} to put him down");
        }

        if (Gas(view, me) is { } gas) return gas;
        if (turn.Moves > 0) return null;
        foreach (var c in seen.Take(2))
            if (Near(view, me, c) is { } order)
            {
                turn.Moves++;
                return (order, "up to him, quietly");
            }

        return null;
    }

    internal static (Order, string)? Stop(SideView view, int him)
    {
        var ways = new List<(OrderPlan Plan, double Chance)>();
        if (view.Plan(new KnifeOrder(him)) is { Allowed: true, InTime: not false } stab) ways.Add((stab, stab.Knife!.Chance));
        foreach (var sidearm in new[] { true, false })
        foreach (var mode in new[] { "Snap", "Standard", "Aimed" })
            if (view.Plan(new FireOrder(him, mode, sidearm)) is { Allowed: true, InTime: not false, Shot: { } shot } fire && !HostileMind.FriendInTheWay(fire)) ways.Add((fire, Math.Max(shot.DownChance, 0.6 * shot.Chance) - (sidearm ? 0 : 0.25)));
        var best = ways.OrderByDescending(w => w.Chance).FirstOrDefault();
        return best.Chance >= 0.3 ? (best.Plan.Order, $"stops him, {best.Chance:P0}") : null;
    }

    /// <summary>Nobody else of theirs is known to be near enough to hear it, or to see the man go down.</summary>
    private bool Alone(SideView view, Hex from, Contact him)
        => view.Contacts.Concat(view.Remembered).All(o => o.Subject == him.Subject || _lay!.Metres(o.Place, from) > 14 && _lay.Metres(o.Place, him.Place) > 6 && (_lay.Metres(o.Place, him.Place) > 35 || _lay.Exposure(o.Place, Stance.Standing, him.Place, him.Stance) < 0.2));

    /// <summary>A place this turn from which he has him with the knife, or with one aimed shot, and to which he gets without the man noticing.</summary>
    private Order? Near(SideView view, Soldier me, Contact him)
    {
        if (_lay!.Metres(him.Place, me.Hex) > 24 || !Alone(view, him.Place, him)) return null;
        var pistol = me.Sidearm?.Modes[^1];
        var from = new List<(Hex Hex, double Worth)>();
        foreach (var r in view.Reach(me, Gait.Crouched).All)
        {
            var metres = _lay.Metres(r.Hex, him.Place);
            if (r.Hex == me.Hex || metres > 12) continue;
            if (metres < 1.2 && r.ApAfter >= 25) from.Add((r.Hex, 2 - r.Cost * 0.002));
            else if (pistol is not null && r.ApAfter >= me.Stats.Costs.Shot(pistol.Ap) + 6 && _lay.HasCover(r.Hex) && view.ShotFrom(me, r.Hex, Stance.Crouching, him.Subject, pistol, true) is { DownChance: > 0.7 } shot) from.Add((r.Hex, shot.DownChance - r.Cost * 0.002));
        }

        foreach (var (hex, _) in from.OrderByDescending(f => f.Worth).Take(5))
            if (view.Plan(new MoveOrder(hex, Gait.Crouched)) is { Allowed: true, Warning: null } go && go.Witnesses.All(w => w.After < Rung.Suspicious)) return go.Order;
        return null;
    }

    /// <summary>Two of them in a room, or one there is no other way to get at: nobody comes out of it.</summary>
    private (Order, string)? Gas(SideView view, Soldier me)
    {
        if (me.Gases == 0) return null;
        foreach (var c in view.Contacts.Where(c => c.Rung >= Rung.Searching).Concat(view.Remembered).Where(c => view.Field.BuildingAt(c.Place) is not null && _lay!.Metres(c.Place, me.Hex) < 20))
        {
            if (view.Gas.Any(g => g.Cloud.Covers.Contains(c.Place))) continue;
            var plan = view.Plan(new ThrowOrder(c.Place, GrenadeKind.Gas));
            if (!plan.Allowed || plan.Gas is not { Thin: false } gas || gas.Inside.Any(v => view.Own.Any(o => o.Id == v.Soldier) && v.Chance > 0.05)) continue;
            if (gas.Inside.Sum(v => v.OutCold) > 0.75) return (plan.Order, $"gas, {gas.Inside.Count} in there");
        }

        return null;
    }

    /// <summary>Out of the gas by the shortest way.</summary>
    internal static Order? OutOfGas(SideView view, Soldier me)
    {
        if (!view.Gas.Any(g => g.Cloud.Covers.Contains(me.Hex))) return null;
        var clear = view.Reach(me, Gait.Run).All.Where(r => r.Hex != me.Hex && !view.Gas.Any(g => g.Cloud.Covers.Contains(r.Hex))).OrderBy(r => r.Cost).Take(1).ToList();
        return clear.Count > 0 && view.Plan(new MoveOrder(clear[0].Hex, Gait.Run)).Allowed ? new MoveOrder(clear[0].Hex, Gait.Run) : null;
    }
}
