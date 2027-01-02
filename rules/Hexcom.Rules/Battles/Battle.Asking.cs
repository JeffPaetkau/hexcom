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


    private static double BestChance(ReactionOffer offer) => offer.Options.Max(o => o.Shot?.Chance ?? 0);

    private bool WorthAsking(Running run, ReactionOffer offer)
    {
        var reactor = _everyone[offer.Reactor];
        if (reactor.Side != Side.Player || offer.Kind == ReactionKind.Ambush) return true;

        // While nobody knows of the squad a guard who walks past is what it is waiting for, and no question of a shot: whoever should fire at one has been told to watch for
        // him, and a guard who sees one of them after all is an interruption, asked about as such. Only getting down before somebody who is about to see him is still asked.
        var chance = BestChance(offer);
        if (!(offer.Kind == ReactionKind.Surprise && Hidden) && chance >= Rules.Reactions.AskChance
            && (!_passedUp.TryGetValue((offer.Reactor, offer.Subject), out var before) || chance >= before + Rules.Reactions.AskAgain)) return true;

        return offer.Options.Any(o => o.Action == ReactionAction.Crouch) && DuckingHelps(run, reactor, DangerTo(run, reactor));
    }

    /// <summary>As far as he can read the man, the man is not alerted.</summary>
    private bool Unnoticed(Track of) => Contact(of).Mind.Alertness is null or < Alertness.Combat;

    /// <summary>What he does unasked: nothing. He never fires unasked; that would give him away.</summary>
    private static ReactionOption Unasked(ReactionOffer offer) => offer.Options.First(o => o.Action == ReactionAction.Hold);

    /// <summary>What the mover is to him, as far as his side can tell.</summary>
    private Danger DangerTo(Running run, Soldier reactor)
    {
        var subject = run.Subject;
        if (Of(reactor, subject).How == LearnedBy.BeingShot) return Danger.Knows;

        var awake = ContactOf(reactor.Side, subject) is { } him ? MindOf(him).Alertness ?? Alertness.Relaxed : Alertness.Relaxed;
        if (awake == Alertness.Combat) return Danger.Knows;

        // The way still to go is on the bar the player is shown; what he would make of it is judged as for any guard.
        return WillNotice(run, reactor, awake) != NoticeLevel.Nothing ? Danger.WillSee : Danger.None;
    }

    /// <summary>Low, he is harder to notice anywhere; once he is known of, only something to get down behind is any use.</summary>
    private bool DuckingHelps(Running run, Soldier reactor, Danger danger)
        => danger == Danger.WillSee || (danger == Danger.Knows && SparedByDucking(reactor, run.WhereAt(run.Tick + Rules.Reactions.SurpriseDelay), run.Subject.Stance) >= Rules.Reactions.WorthDucking);

    /// <summary>How much of the other's chance from a hex he takes away by crouching: nothing in the open, all of it if he is out of the line then.</summary>
    private double SparedByDucking(Soldier reactor, Where from, Stance theirs)
    {
        var known = FieldOf(reactor.Side);
        var leans = Leans(reactor);
        var weapon = UsualWeapon(reactor.Side.Other());
        double standing = Against(Stance.Standing), crouching = Against(Stance.Crouching);
        return standing <= 0 ? 0 : Math.Max(0, 1 - crouching / standing);

        double Against(Stance stance) => FirstRound(known, weapon, weapon.Mode("Standard") ?? weapon.Modes[0], 10, from, reactor.Where, stance, known.LookAt(from, theirs, reactor.Where, stance, true, leans), Metres(from, reactor.Where));
    }


}
