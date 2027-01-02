using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

// Whether a moment is worth stopping the player for. Most are not: somebody walks past who has seen nobody, and any soldier would watch him
// go without asking. Those are settled here without a word. A hostile mind costs nothing to ask, and is asked everything.
public sealed partial class Battle
{
    private enum Danger
    {
        None,

        /// <summary>He has noticed nothing, but the way he is going he will.</summary>
        WillSee,

        /// <summary>He knows, or has just fired at him.</summary>
        Knows,
    }

    /// <summary>The best shot each was offered at each opponent this turn and did not take.</summary>
    private readonly Dictionary<(int Reactor, int Subject), double> _passedUp = new();

    /// <summary>How many times each has been startled by anybody at all.</summary>
    private readonly Dictionary<int, int> _startles = new();

    private static double BestChance(ReactionOffer offer) => offer.Options.Max(o => o.Shot?.Chance ?? 0);

    private bool WorthAsking(Running run, ReactionOffer offer)
    {
        var reactor = _everyone[offer.Reactor];
        if (reactor.Side != Side.Player || offer.Kind == ReactionKind.Ambush) return true;

        var chance = BestChance(offer);
        if (chance >= Rules.Reactions.AskChance
            && (!_passedUp.TryGetValue((offer.Reactor, offer.Subject), out var before) || chance >= before + Rules.Reactions.AskAgain)) return true;

        if (offer.Options.Any(o => o.Action == ReactionAction.Crouch) && DuckingHelps(run, reactor, DangerTo(run, reactor))) return true;
        return offer.Options.Any(o => o.Action == ReactionAction.Call) && OnlyHeKnows(reactor, run.Subject);
    }

    /// <summary>Whether the raid is still a secret, as far as a side can tell: no shot, no alarm, and nobody it can read is sure of any of them.</summary>
    private bool Quiet(Side side)
        => _firstShot is null && !_alarm && Contacts(side).All(c => c.Mind.Noticed is null or < Rung.Alerted);

    /// <summary>As far as he can read the man, the man has noticed nobody.</summary>
    private bool Unnoticed(Track of) => Contact(of).Mind.Noticed is null or < Rung.Searching;

    /// <summary>What he does unasked: turns to watch if he can, and otherwise nothing. He never fires unasked; that would give him away.</summary>
    private ReactionOption Unasked(Running run, ReactionOffer offer)
        => offer.Options.FirstOrDefault(o => o.Action == ReactionAction.Turn && FreeToTurn(_everyone[offer.Reactor], run.Subject, o.Facing!.Value))
            ?? offer.Options.First(o => o.Action == ReactionAction.Hold);

    /// <summary>Not off an arc he is holding, nor with his back to somebody else he has in view.</summary>
    private bool FreeToTurn(Soldier reactor, Soldier subject, double toward)
        => reactor.Held is null && !Opponents(reactor).Any(o => o != subject && Of(reactor, o).InView
            && Rules.Noticing.Attention(Bearing.Apart(toward, Bearing.Of(reactor.Where, o.Where) ?? toward)) <= Rules.Noticing.RearShare);

    /// <summary>What the mover is to him, as far as his side can tell.</summary>
    private Danger DangerTo(Running run, Soldier reactor)
    {
        var subject = run.Subject;
        if (Of(reactor, subject).How == LearnedBy.BeingShot) return Danger.Knows;

        var mind = ContactOf(reactor.Side, subject)?.Mind ?? MindReading.Nothing;
        if (mind.Noticed >= Rung.Searching && mind.ThinksOf == reactor.Id) return Danger.Knows;

        // The way still to go is on the bar the player is shown; what he would make of it is judged as for any guard on his toes.
        var awake = mind.Alertness ?? Alertness.Wary;
        var gain = 0.0;
        for (var i = run.At + 1; i < run.Steps.Count; i++)
            gain += Glimpse(subject, reactor, awake, run.Steps[i].Where, run.Steps[i].Facing, run.Steps[i].Tick - run.Steps[i - 1].Tick);
        gain += run.Steps.Count > 0 ? Glimpse(subject, reactor, awake, run.Steps[^1].Where, run.Steps[^1].Facing, Rules.Noticing.LeastLook) : Glimpse(subject, reactor, awake, subject.Where, subject.Facing, Rules.Noticing.LeastLook);
        return gain >= Rules.Noticing.Suspicious ? Danger.WillSee : Danger.None;
    }

    /// <summary>What the mover makes of one who lies in wait for him, from one place on his way.</summary>
    private double Glimpse(Soldier subject, Soldier reactor, Alertness awake, Where from, double facing, int ticks)
    {
        var metres = Metres(from, reactor.Where);
        var attention = Attention(from, facing, reactor.Where, awake);
        if (attention <= 0) return 0;
        return Rules.Noticing.Worth(ticks, FieldOf(reactor.Side).Exposure(from, subject.Stance, reactor.Where, reactor.Stance, Leans(awake, facing, from, reactor.Where), Leans(reactor, from)), metres, attention,
            Rules.Noticing.Of(reactor.Stance, moving: false), awake, SoldierStats.Default.Perception) * (LooksOutOfLight(from, reactor.Where, metres) ? Rules.Noticing.LitRoom : 1);
    }

    /// <summary>Low, he is harder to notice anywhere; once he is known of, only something to get down behind is any use.</summary>
    private bool DuckingHelps(Running run, Soldier reactor, Danger danger)
        => danger == Danger.WillSee || (danger == Danger.Knows && SparedByDucking(reactor, run.WhereAt(run.Tick + Rules.Reactions.SurpriseDelay), run.Subject.Stance) >= Rules.Reactions.WorthDucking);

    /// <summary>How much of the other's chance from a hex he takes away by crouching: nothing in the open, all of it if he is out of the line then.</summary>
    private double SparedByDucking(Soldier reactor, Where from, Stance theirs)
    {
        var known = FieldOf(reactor.Side);
        var leans = Leans(reactor, from);
        var weapon = UsualWeapon(reactor.Side.Other());
        double standing = Against(Stance.Standing), crouching = Against(Stance.Crouching);
        return standing <= 0 ? 0 : Math.Max(0, 1 - crouching / standing);

        double Against(Stance stance) => FirstRound(known, weapon, weapon.Mode("Standard") ?? weapon.Modes[0], 10, from, reactor.Where, stance, known.LookAt(from, theirs, reactor.Where, stance, true, leans), Metres(from, reactor.Where));
    }

    /// <summary>The first he has met, and news to all the others.</summary>
    private bool OnlyHeKnows(Soldier reactor, Soldier subject)
        => _startles.GetValueOrDefault(reactor.Id) == 1 && Friends(reactor).All(f => Of(f, subject).Certainty < Rules.Noticing.Suspicious);
}
