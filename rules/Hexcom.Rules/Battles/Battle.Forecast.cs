using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

// What an order leaves him with: the shots he would have from where he ends, and those who already know of him and could shoot him there or on
// the way. All of it is worked out from what his side knows, and quickly, since it is asked again for every hex the pointer crosses.
public sealed partial class Battle
{
    /// <summary>Who last fired at whom, and in which round.</summary>
    private readonly Dictionary<(int Shooter, int Target), int> _firedAt = new();

    /// <summary>What an order would cost and come to, and what it exposes him to. It changes nothing.</summary>
    public OrderPlan Plan(Order order)
    {
        var plan = Planned(order);
        return plan.Allowed && Active is { } s ? plan with { Threats = ThreatsTo(s, plan) } : plan;
    }

    /// <summary>The best few shots at known opponents from a hex, with so many points left for them.</summary>
    private IReadOnlyList<ShotAfter> ShotsFrom(Soldier s, Hex hex, Stance stance, double facing, int points)
    {
        var field = FieldOf(s.Side);
        var shots = new List<(ShotAfter Shot, double Worth)>();
        foreach (var contact in Contacts(s.Side))
        {
            if (contact.Rung < Rung.Searching) continue;
            var look = field.LookAt(hex, stance, contact.Place, contact.Stance);
            if (look.Eyes < Rules.Noticing.LeastExposure) continue;

            var target = _everyone[contact.Subject];
            var modes = s.Weapon.Modes.Where(m => s.Stats.Costs.Shot(m.Ap) <= points).ToList();
            var affordable = modes.Count > 0;
            if (!affordable) modes.Add(s.Weapon.Modes.MinBy(m => m.Ap)!);
            var best = modes.Select(m => Shot(field, s, hex, stance, target, contact.Place, contact.Stance, m)).MaxBy(p => p.ExpectedDamage)!;

            var toward = Bearing.Of(hex, contact.Place) ?? facing;
            shots.Add((new ShotAfter(contact.Subject, best.Mode, best.Chance, best.DownChance, affordable, s.Stats.Costs.Turn(Rules.Prices.TurnPerSixth * Bearing.Apart(facing, toward) / 60),
                best.StoppedBy, contact.RoundsOld, WeaponRefusal(s, best.Mode)), best.ExpectedDamage));
        }

        return shots.OrderByDescending(x => x.Worth).ThenBy(x => x.Shot.Enemy).Take(Rules.Shooting.ShotsForecast).Select(x => x.Shot).ToList();
    }

    /// <summary>Those certain of him, as far as his side can tell, who could shoot him where the order leaves him or on his way there.</summary>
    private IReadOnlyList<Threat> ThreatsTo(Soldier s, OrderPlan plan)
    {
        var steps = plan.Move?.Steps;
        var hex = steps is { Count: > 0 } ? steps[^1].Hex : s.Hex;
        var stance = plan.Move is { } move ? StanceOf(move.Gait) : plan.Order is StanceOrder change ? change.Stance : s.Stance;

        List<Threat>? threats = null;
        foreach (var contact in Contacts(s.Side))
        {
            if (contact.Rung < Rung.Searching || !CertainOf(contact, s)) continue;

            var (there, stopper, sees) = HisShot(contact, hex, stance, moving: false);
            var onTheWay = stance == s.Stance || steps is not null ? 0.0 : HisShot(contact, hex, s.Stance, moving: false).Chance;
            for (var i = 1; steps is not null && i < steps.Count; i++) onTheWay = Math.Max(onTheWay, HisShot(contact, steps[i].Hex, stance, moving: true).Chance);
            if (there <= 0 && onTheWay <= 0 && !sees) continue;
            (threats ??= new()).Add(new Threat(contact.Subject, there, onTheWay, stopper, contact.InView, contact.RoundsOld));
        }

        return threats is null ? Array.Empty<Threat>() : threats.OrderByDescending(t => Math.Max(t.Chance, t.OnTheWay)).ThenBy(t => t.Enemy).ToList();
    }

    /// <summary>How likely an opponent is to be about where he was last known to be, as far as a grenade is concerned.</summary>
    private double StillThere(Contact contact)
    {
        if (contact.InView) return 1;

        // A man with a post keeps to it, until something draws him off.
        var g = Rules.Grenades;
        var side = _everyone[contact.Observer].Side;
        var awake = contact.Mind.Alertness ?? (_lastRead.TryGetValue((side, contact.Subject), out var last) ? last.Mind.Alertness : null) ?? Alertness.Wary;
        var stays = KeepsAPost(_everyone[contact.Subject]) && Known(side, _everyone[contact.Subject]) && awake < Alertness.Alert && !_alarm;
        return (stays ? g.PostUnseen : g.Unseen) * Math.Pow(stays ? g.PostEachRound : g.EachRound, contact.RoundsOld) * g.Radius * g.Radius / (g.Radius * g.Radius + contact.Blur * contact.Blur);
    }

    /// <summary>He has been read as being after this one, or has just fired at him.</summary>
    private bool CertainOf(Contact contact, Soldier of)
    {
        if (_firedAt.TryGetValue((contact.Subject, of.Id), out var round) && Round - round <= Rules.Noticing.CombatCools) return true;
        var mind = contact.Mind;
        if (mind.Alertness is null && _lastRead.TryGetValue((of.Side, contact.Subject), out var last) && Round - last.Round <= Rules.Noticing.CombatCools) mind = last.Mind;
        return mind.Noticed >= Rung.Alerted && mind.ThinksOf == of.Id;
    }

    /// <summary>About what a standard shot of a known opponent's would have at somebody in a hex, and what stops it.</summary>
    internal (double Chance, Stopper StoppedBy, bool Sees) HisShot(Contact contact, Hex hex, Stance stance, bool moving)
    {
        // Until he has been recognised he is taken to carry what most of them carry.
        var weapon = contact.Identified ? _everyone[contact.Subject].Weapon : Armoury.GuardRifle;
        var field = FieldOf(_everyone[contact.Observer].Side);
        var look = field.LookAt(contact.Place, contact.Stance, hex, stance);
        var chance = HitChance(weapon, Metres(contact.Place, hex), look.For(weapon.Family), weapon.Mode("Standard") ?? weapon.Modes[0], 10, contact.Stance, 1, moving);
        return (chance, look.StoppedBy(weapon.Family), look.Eyes >= Rules.Noticing.LeastExposure);
    }
}
