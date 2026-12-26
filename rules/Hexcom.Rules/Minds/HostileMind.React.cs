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
        Trace.Think(view, me, head.Mood.ToString(), new DeclareOrder(me.Activity, ""), $"{offer.Kind.ToString().ToLowerInvariant()}: {why}",
            $"{choice.Words}; {(view.ContactsOf(me.Id).FirstOrDefault(c => c.Subject == offer.Subject) is { } near ? $"{_lay.Metres(me.Hex, near.Place):0} m, " : "")}{me.Bank} points, best shot {offer.Options.Max(o => o.Shot?.Chance ?? 0):P0}");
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
        // One of his own on the line is reason enough to wait: nobody is that sure of his aim.
        var at = 99.0;
        var no = "has no shot";
        if (fire is not null && view.ContactsOf(me.Id).FirstOrDefault(c => c.Subject == offer.Subject) is { } aim)
        {
            at = _lay.Metres(me.Hex, aim.Place);
            if (MateOnTheLine(view, me, aim.Place)) (fire, no) = (null, "one of his own is in the way");
        }

        var close = at < Model.ArmsLength;
        var chance = fire?.Shot?.Chance ?? 0;
        var luck = head.Luck.NextDouble();

        if (offer.Kind != ReactionKind.Surprise)
        {
            // He is ready for this. A man who holds an arc does not waste it on a poor chance, unless it is the last he will get.
            // Nobody lets a man run past his muzzle because he might miss.
            var bar = close ? 0.05 : me.Alertness == Alertness.Combat ? Model.PoorShot : Model.PoorShot * 1.3;
            if (fire is null) return (hold, no);
            return chance >= bar ? (fire!, $"he was waiting for this, {chance:P0}") : (hold, $"lets it go, {chance:P0} is no shot");
        }

        // Taken by surprise and not in a fight yet: some freeze, most turn or shout, a few shoot.
        if (me.Alertness < Alertness.Alert && luck < Model.HesitateChance) return (hold, "stares");
        // Somebody who is already fighting does not think about it when one of them runs past his nose.
        if (me.Alertness == Alertness.Combat && chance >= (close ? 0.05 : Model.PoorShot * 0.7)) return (fire!, $"shoots at once, {chance:P0}");
        if (chance >= 0.45 || (chance >= Model.PoorShot * 1.4 && luck < 0.6)) return (fire!, $"shoots back, {chance:P0}");
        if (call is not null && !_net.Knows(me.Id) && luck < 0.75) return (call, "shouts for the others");
        var threats = view.ContactsOf(me.Id).Where(c => c.Rung >= Rung.Suspicious).Select(Threat.From).ToList();
        if (crouch is not null && me.Stance == Stance.Standing
            && _fighter.Danger(me.Hex, Stance.Standing, threats) - _fighter.Danger(me.Hex, Stance.Crouching, threats) > 1.5) return (crouch, "ducks");
        if (turn is not null && view.ContactsOf(me.Id).FirstOrDefault(c => c.Subject == offer.Subject) is { } on
            && Bearing.Apart(Bearing.Of(me.Hex, on.Place) ?? me.Facing, me.Facing) > 50) return (turn, "swings round");
        if (chance >= Model.PoorShot) return (fire!, $"snaps one off, {chance:P0}");
        return crouch is not null && me.Stance == Stance.Standing ? (crouch, "gets low") : (hold, fire is null ? no : $"waits for a better moment than {chance:P0}");
    }

    /// <summary>Whether one of his own is between him and somebody, or as good as.</summary>
    private static bool MateOnTheLine(SideView view, Soldier me, Hex at)
    {
        var (a, b) = (me.Hex.Point(), at.Point());
        var (dx, dz) = (b.X - a.X, b.Z - a.Z);
        var length = Math.Sqrt(dx * dx + dz * dz);
        if (length < 1.8) return false;
        foreach (var m in view.Own)
        {
            if (!m.InPlay || m.Id == me.Id) continue;
            var p = m.Hex.Point();
            var along = ((p.X - a.X) * dx + (p.Z - a.Z) * dz) / length;
            if (along <= 0.5 || along > length + 3) continue;
            var off = Math.Abs((p.X - a.X) * dz - (p.Z - a.Z) * dx) / length;
            // Rounds spread the farther they go.
            if (off < 0.7 + along * 0.06) return true;
        }

        return false;
    }
}
