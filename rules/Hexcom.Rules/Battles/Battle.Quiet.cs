using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

// Doing away with somebody quietly, by hand: the knife and the silenced pistol. Gas is in Battle.Gas.cs, and what a man does who has just seen one
// of them, and how long it takes him, in Battle.Moment.cs.
public sealed partial class Battle
{
    /// <summary>Those who went down without a cry: only somebody who saw it, or has found them, knows of it.</summary>
    private readonly HashSet<int> _fellQuietly = new();

    // ---- who suspects nothing ----

    /// <summary>He has no idea of this one, and is not looking out for anybody else either.</summary>
    private bool NoIdeaOf(Soldier him, Soldier attacker)
        => him.Alertness < Alertness.Alert && Of(him, attacker).Certainty < Rules.Noticing.Suspicious;

    /// <summary>The same as far as the attacker's side can read him, now or when he was last plain to see. False if they cannot tell.</summary>
    internal bool SeemsToHaveNoIdeaOf(Contact him, Soldier attacker) => SeemsNotToHaveNoticed(him, attacker, Rung.Suspicious);

    private bool SeemsNotToHaveNoticed(Contact him, Soldier attacker, Rung rung)
    {
        var mind = him.Mind;
        if (mind.Alertness is null && _lastRead.TryGetValue((attacker.Side, him.Subject), out var last) && Round - last.Round <= 1) mind = last.Mind;
        return mind.Alertness < Alertness.Alert && !(mind.Noticed >= rung && mind.ThinksOf == attacker.Id);
    }

    // ---- the silenced pistol ----

    /// <summary>How little a man is ready for what is coming.</summary>
    internal enum OffGuard
    {
        No,

        /// <summary>He has only just come face to face with one of them, or has heard a door and not yet made anybody out.</summary>
        Unready,
        Unsuspecting,
    }

    /// <summary>What a shot costs beyond the shot itself, because the weapon is not in his hands.</summary>
    private int Drawing(Soldier s, bool? sidearm) => s.Sidearm is null || sidearm is null || sidearm == s.Drawn ? 0 : s.Stats.Costs.Handle(Rules.Quiet.Draw);

    internal static Firearm Chosen(Soldier s, bool? sidearm) => sidearm switch { true => s.Sidearm!, false => s.Main, _ => s.Weapon };

    private void TakeInHand(Soldier s, bool sidearm, int ticks, int at)
    {
        if (s.Sidearm is null || s.Drawn == sidearm) return;
        s.Drawn = sidearm;
        Note(new WeaponDrawn(s.Id, s.Weapon.Name, ticks), Audience(s), at);
    }

    /// <summary>What a round of this does to a man: far more if it is a silenced one, taken with care, at somebody near who suspects nothing.</summary>
    internal Firearm AsItHits(Firearm weapon, FireMode mode, double metres, OffGuard off)
        => Deadly(weapon, mode, metres, off) ? weapon with { Damage = (int)Math.Round(weapon.Damage * Rules.Quiet.Unsuspecting) } : weapon;

    private bool Deadly(Firearm weapon, FireMode mode, double metres, OffGuard off)
        => weapon.Silenced && off switch
        {
            OffGuard.Unsuspecting => metres <= Rules.Quiet.DeadlyMetres && mode == weapon.Modes[^1],
            OffGuard.Unready => metres <= Rules.Quiet.UnreadyMetres,
            _ => false,
        };

    /// <summary>How far off his guard he is, as far as the attacker's side can tell, and still will be when so much time has gone by.</summary>
    internal OffGuard OffHisGuard(Contact him, Soldier attacker, int after)
        => SeemsToHaveNoIdeaOf(him, attacker) ? OffGuard.Unsuspecting : SeemsNotToHaveNoticed(him, attacker, Rung.Alerted) || him.InView && Startled(_everyone[him.Subject], after) ? OffGuard.Unready : OffGuard.No;

    /// <summary>
    /// The same for a shot out of turn at somebody on his way, at the moment it would land: by then he may have seen enough of the one who waits for him to be
    /// on his guard, and what would have put him down is a scratch.
    /// </summary>
    private OffGuard OffHisGuard(Running run, Soldier reactor, int lands)
    {
        // Only for a silenced weapon does it matter.
        if (!reactor.Weapon.Silenced || ContactOf(reactor.Side, run.Subject) is not { } him) return OffGuard.No;
        var off = OffHisGuard(him, reactor, lands - run.Tick);
        if (off == OffGuard.No || Startled(run.Subject, lands - run.Tick)) return off;

        // What he has seen of him since he set out counts as well, and once he is wary he looks harder.
        var (awake, sure, n) = (him.Mind.Alertness ?? Alertness.Wary, off == OffGuard.Unready ? Rules.Noticing.Suspicious : 0.0, Rules.Noticing);
        for (var i = 1; i < run.Steps.Count && run.Steps[i].Tick <= lands; i++)
        {
            sure += Glimpse(run.Subject, reactor, awake, run.Steps[i].Where, run.Steps[i].Facing, run.Steps[i].Tick - run.Steps[i - 1].Tick);
            if (sure >= n.Searching) return OffGuard.No;
            if (sure >= n.Suspicious && awake < Alertness.Wary) awake = Alertness.Wary;
        }

        return sure >= n.Suspicious ? OffGuard.Unready : off;
    }

    /// <summary>The same as it is.</summary>
    private OffGuard OffHisGuard(Soldier him, Soldier attacker)
        => NoIdeaOf(him, attacker) ? OffGuard.Unsuspecting
            : him.Alertness < Alertness.Alert && Of(him, attacker).Certainty < Rules.Noticing.Alerted || Startled(him, 0) ? OffGuard.Unready : OffGuard.No;

    // ---- the knife ----

    private OrderPlan PlanKnife(Soldier s, KnifeOrder knife)
    {
        if (!Rules.Quiet.Knife) return No(knife, "Nobody has a knife");
        if (Someone(knife.Target) is not { } target || target.Side == s.Side || !Known(s.Side, target)) return No(knife, "No such enemy");

        // The last step goes with the stroke: whoever stops for a moment right behind a man has been heard.
        PathStep? step = null;
        if (KnifeRefusal(s, s.Where, target) is { } why)
        {
            step = StepIn(s, target);
            if (step is null) return No(knife, why);
        }

        var contact = Contact(Of(s, target));
        var stroke = Stroke(step?.Where ?? s.Where, contact.Place, contact.Heading, contact.Mind.Alertness ?? Alertness.Alert, SeemsToHaveNoIdeaOf(contact, s), Stares(target));
        if (stroke is not { } told) return No(knife, "He is looking straight at him");
        return Priced(s, knife, s.Stats.Costs.Handle(Rules.Quiet.KnifeAp) + (step?.Tick ?? 0), Hearers(s, contact.Place, Rules.Quiet.Fall).Where(w => w.Enemy != target.Id).ToList()) with
        {
            Knife = new KnifePlan(s.Id, target.Id, told.Chance, told.From) { StepsTo = step?.Hex },
            TurnsTo = Bearing.Of(s.Where, contact.Place),
            Warning = told.Chance < 1 ? "If it fails he cries out and is in the fight" : null,
        };
    }

    /// <summary>Why he cannot get at him, whatever the other is doing.</summary>
    private string? KnifeRefusal(Soldier s, Soldier target) => KnifeRefusal(s, s.Where, target);

    private string? KnifeRefusal(Soldier s, Where from, Soldier target)
    {
        var track = Of(s, target);
        if (!track.InView) return "He cannot see him";
        if (from.Plan.DistanceTo(track.Place.Point()) > Rules.Quiet.KnifeReach || Math.Abs(Field.Stand(from).Y - Field.Stand(track.Place).Y) > Rules.Quiet.KnifeStep) return "He has to be right beside him";
        var look = FieldOf(s.Side).LookAt(from, Stance.Standing, track.Place, Stance.Standing, eyeLeans: false, bodyLeans: false);
        return look.Glass || look.For(WeaponFamily.Kinetic) < 0.4 ? "Something is in the way" : null;
    }

    /// <summary>The one step that brings him beside a man who is no further than that, as far from under his eyes as may be. Null if there is none.</summary>
    private PathStep? StepIn(Soldier s, Soldier target)
    {
        var track = Of(s, target);
        if (!track.InView || s.Where.Plan.DistanceTo(track.Place.Point()) > Rules.Quiet.KnifeStepIn) return null;
        var gait = s.Stance == Stance.Standing ? Gait.Walk : Gait.Crouched;
        var front = Contact(track).Heading ?? 0;
        return Enumerable.Range(0, 6).Select(track.Place.Neighbour).Where(h => h != s.Hex && KnifeRefusal(s, h, target) is null && Standing(h) is null && Fallen(h) is null)
            .Select(h => StepsTo(s, h, gait, s.Ap)).Where(way => way.Count == 2 && way[1] is { Door: null, Kind: StepKind.Walk })
            .Select(way => way[1]).OrderBy(p => p.Tick).ThenByDescending(p => Bearing.Apart(front, Bearing.Of(track.Place, p.Where) ?? 0)).FirstOrDefault();
    }

    private void Close(Soldier s, Hex to, int ticks, int at)
    {
        Spot from = Field.Stand(s.Where), there = Field.Stand(to);
        var facing = Bearing.Of(s.Where, to) ?? s.Facing;
        var step = new Stepped(s.Id, s.Hex, to, from, there, StepKind.Walk, s.Stance, facing, ticks, InViewOf(s.Side.Other(), s));
        (s.Hex, s.Facing) = (to, facing);
        Note(step, s.Side.Flag() | (step.ToView ? s.Side.Other().Flag() : Sides.None), at);
    }

    /// <summary>How it stands to go for a man in the next hex. Null when he looks at his attacker and is ready for him.</summary>
    private (double Chance, KnifeFrom From)? Stroke(Where from, Where at, double? facing, Alertness awake, bool noIdea, bool stares)
    {
        var q = Rules.Quiet;
        if (noIdea) return (1, KnifeFrom.Unawares);
        var off = facing is { } way && Bearing.Of(at, from) is { } toward ? Bearing.Apart(way, toward) : 0;
        if (Rules.Noticing.Beyond(off, awake)) return (q.FromBehind, KnifeFrom.Behind);
        if (off > Rules.Noticing.FrontArc / 2) return (q.FromTheSide, KnifeFrom.TheSide);
        return stares ? (q.WhileHeStares, KnifeFrom.InFront) : null;
    }

    private void Stab(Soldier s, Soldier target, int began, int at)
    {
        var known = Stroke(s.Where, target.Where, target.Facing, target.Alertness, NoIdeaOf(target, s), Stares(target));

        // He had looked round in the meantime, or was not as far away in his thoughts as he seemed.
        var (chance, from) = known ?? (Rules.Quiet.WhileHeStares / 2, KnifeFrom.InFront);
        var down = chance >= 1 || _dice.NextDouble() < chance;
        s.Facing = Bearing.Of(s.Where, target.Where) ?? s.Facing;

        // Whoever is left alive has seen who it was. If nobody is, his side finds a body.
        var witnessed = InViewOf(target.Side, s) || !down;
        Note(new Knifed(s.Id, target.Id, from != KnifeFrom.Unawares, down, at - began), s.Side.Flag() | (witnessed ? target.Side.Flag() : Sides.None), began);
        CutShort(target, at);
        if (from != KnifeFrom.Unawares) Sound(s, s.Where, NoiseKind.Struggle, Rules.Quiet.Struggle, Rules.Noise.SmallGain);
        if (down)
        {
            Injure(target, target.HitPoints, s, at, quietly: true);
            Thud(target, s, target.Hex, NoiseKind.Fall, Rules.Quiet.Fall);
            SettleAll(s);
            return;
        }

        Raise(Of(target, s), Rules.Noticing.Engaged, LearnedBy.Sight, s.Hex, 0);
        Rouse(target, Alertness.Combat);
        Settle(Of(target, s));
        Tell(target, Channel.Shout, new[] { Of(target, s) });
        SettleAll(s);
    }

    /// <summary>
    /// Those who put him out of it hear him go down if none of them can see it, and no more than that: whether he lies there or has dropped something they do not
    /// know. As the crow flies, since what they listen at is a door.
    /// </summary>
    private void HearHimFall(Soldier victim, Soldier by, Sides seen, int at)
    {
        if (!Rules.Quiet.TellsOfFalls || victim.Side == by.Side || seen.Includes(by.Side)) return;
        var heard = Opponents(victim).Where(o => Metres(o.Where, victim.Where) <= Rules.Quiet.Fall).OrderBy(o => Metres(o.Where, victim.Where)).ThenBy(o => o.Id).ToList();
        if (heard.Count == 0) return;
        var blur = Rules.Noise.BlurPerMetre * Metres(heard[0].Where, victim.Where);
        Note(new NoiseHeard(NoiseKind.Fall, Smear(victim.Hex, blur, _echoes), blur, heard[0].Id, heard.Select(o => o.Id).ToArray(), false) { Behind = DoorBetween(heard[0], victim.Where) }, by.Side.Flag(), at);
    }

    /// <summary>The door that stands shut, as far as his side knows, between somebody and what he hears.</summary>
    private string? DoorBetween(Soldier listener, Where place)
    {
        Sites.Point from = Field.Stand(listener.Where).Plan, to = Field.Stand(place).Plan;
        return Site.Doors.Where(d => !FieldOf(listener.Side).IsOpen(d.Id) && Sites.Plan.DistanceTo(from, to, Field.MiddleOf(d.Id)) < 1.5)
            .OrderBy(d => Field.MiddleOf(d.Id).DistanceTo(to)).Select(d => d.Id).FirstOrDefault();
    }

    /// <summary>
    /// Something goes bump near a man's friends. They do not know what it was, and it says nothing of who did it; it is enough to make them go and look. The
    /// doer's side hears of it only if the doer is theirs to hear, which he is.
    /// </summary>
    private void Thud(Soldier? victim, Soldier by, Hex place, NoiseKind kind, double metres)
    {
        var heard = Opponents(by).Where(o => o != victim && !o.Coughs && Earshot(o, place) < metres * Ears(o))
            .OrderBy(o => Earshot(o, place)).ThenBy(o => o.Id).ToList();
        if (heard.Count == 0) return;
        Note(new NoiseHeard(kind, place, Rules.Noise.BlurPerMetre * Earshot(heard[0], place), heard[0].Id, heard.Select(h => h.Id).ToArray(), false), by.Side.Other().Flag());
        foreach (var o in heard)
        {
            Rouse(o, Alertness.Wary);
            Suspect(o, by, Rules.Noticing.SignWorth, place, 2);
        }
    }
}
