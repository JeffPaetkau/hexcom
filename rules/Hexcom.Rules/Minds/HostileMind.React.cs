using System;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Minds;

/// <summary>What they do with a moment out of turn: sensible, not perfect.</summary>
public sealed partial class HostileMind
{
    public ReactionOption React(SideView view, ReactionOffer offer)
    {
        Wake(view);
        Listen(view);
        _net.Who = offer.Reactor;
        var me = view.Own.First(s => s.Id == offer.Reactor);
        var head = _heads[me.Id];
        var (choice, why) = Flinch(view, me, head, offer);
        Trace.Think(view, me, head.Mood.ToString(), new DeclareOrder(me.Activity, ""), $"{offer.Kind.ToString().ToLowerInvariant()}: {why}", choice.Words);
        return choice;
    }

    private (ReactionOption, string) Flinch(SideView view, Soldier me, Head head, ReactionOffer offer)
    {
        ReactionOption? Of(ReactionAction action) => offer.Options.Where(o => o.Action == action).OrderByDescending(o => o.Worth).FirstOrDefault();
        var hold = Of(ReactionAction.Hold) ?? offer.Suggested;
        var fire = offer.Options.Where(o => o.Action == ReactionAction.Fire && o.Shot is not null)
            .OrderByDescending(o => o.Shot!.ExpectedDamage + o.Shot.DownChance * 12 - o.Cost * 0.03).FirstOrDefault();
        var crouch = Of(ReactionAction.Crouch);
        var turn = Of(ReactionAction.Turn);
        var call = Of(ReactionAction.Call);
        var chance = fire?.Shot?.Chance ?? 0;
        var luck = head.Luck.NextDouble();

        if (offer.Kind != ReactionKind.Surprise)
        {
            // He is ready for this. A man who holds an arc does not waste it on a poor chance, unless it is the last he will get.
            var bar = me.Alertness == Alertness.Combat ? Model.PoorShot : Model.PoorShot * 1.3;
            return chance >= bar ? (fire!, $"he was waiting for this, {chance:P0}") : (hold, $"lets it go, {chance:P0} is no shot");
        }

        // Taken by surprise and not in a fight yet: some freeze, most turn or shout, a few shoot.
        if (me.Alertness < Alertness.Alert && luck < Model.HesitateChance) return (hold, "stares");
        if (chance >= 0.45 || (chance >= Model.PoorShot * 1.4 && luck < 0.6)) return (fire!, $"shoots back, {chance:P0}");
        if (call is not null && !_net.Knows(me.Id) && luck < 0.75) return (call, "shouts for the others");
        var threats = view.ContactsOf(me.Id).Where(c => c.Rung >= Rung.Suspicious).Select(Threat.From).ToList();
        if (crouch is not null && me.Stance == Stance.Standing
            && _fighter.Danger(me.Hex, Stance.Standing, threats) - _fighter.Danger(me.Hex, Stance.Crouching, threats) > 1.5) return (crouch, "ducks");
        if (turn is not null && view.ContactsOf(me.Id).FirstOrDefault(c => c.Subject == offer.Subject) is { } on
            && Bearing.Apart(Bearing.Of(me.Hex, on.Place) ?? me.Facing, me.Facing) > 50) return (turn, "swings round");
        if (chance >= Model.PoorShot) return (fire!, $"snaps one off, {chance:P0}");
        return crouch is not null && me.Stance == Stance.Standing ? (crouch, "gets low") : (hold, "waits for a better moment");
    }
}
