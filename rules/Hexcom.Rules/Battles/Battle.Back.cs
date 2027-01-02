using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

// Who could answer an order with a shot before his own turn comes. Most of the squad's losses are shots back, so an order says beforehand whom it gives one to.
public sealed partial class Battle
{
    /// <summary>Guards the squad has watched fire out of turn since their own last turn.</summary>
    private readonly HashSet<int> _seenToFireBack = new();

    /// <summary>Who was alerted when the order being carried out was given. Nobody else has his wits about him enough to take aim before it is over.</summary>
    private readonly HashSet<int> _alertedBefore = new();

    /// <summary>Who has been shot at since then.</summary>
    private readonly HashSet<int> _shotAtNow = new();

    private void MarkTheAlerted()
    {
        _shotAtNow.Clear();
        _alertedBefore.Clear();
        _alertedBefore.UnionWith(_everyone.Where(s => s.Alertness == Alertness.Combat).Select(s => s.Id));
    }

    /// <summary>The ways of firing open to somebody out of turn: whoever this very order has alerted fires from the hip or not at all.</summary>
    private IEnumerable<FireMode> AtOnce(Soldier reactor)
        => reactor.Side == Side.Player || _alertedBefore.Contains(reactor.Id) ? reactor.Weapon.Modes : new[] { reactor.Weapon.Modes.MinBy(m => m.Ap)! };

    /// <summary>Whether a guard still has his shot out of turn, as far as the squad can know. Null for somebody it knows nothing of.</summary>
    internal bool? MayFireBack(int enemy)
        => ContactOf(Side.Player, _everyone[enemy]) is not { Rung: >= Rung.Searching } ? null : !(_seenToFireBack.Contains(enemy) && ShotOut(_everyone[enemy]));

    /// <summary>Known guards who could fire at him out of turn for doing something where he stands.</summary>
    private IReadOnlyList<ShotBack> BackFrom(Soldier s, OrderPlan plan)
    {
        if (s.Side != Side.Player) return Array.Empty<ShotBack>();
        var opened = plan.Door?.DoorId;
        var back = new List<ShotBack>();
        foreach (var contact in Contacts(s.Side))
        {
            var witness = plan.Witnesses.FirstOrDefault(w => w.Enemy == contact.Subject);
            if (Answers(contact, s, witness is { After: >= Rung.Alerted }) is not { } aims) continue;

            // Somebody the order all but surely puts down answers nothing.
            var falls = plan.Order is FireOrder fire && fire.Target == contact.Subject ? plan.Shot?.DownChance ?? 0 : plan.Order is KnifeOrder knife && knife.Target == contact.Subject ? plan.Knife?.Chance ?? 0 : 0;
            if (falls > 0.995) continue;
            var field = FieldOf(s.Side);
            ShotBack? Now() => HisAnswer(contact, s, s.Where, s.Stance, goes: null, aims, witness?.IfLooking ?? false);
            if ((opened is null ? Now() : field.Suppose(opened, true, Now) ?? Now()) is { } shot) back.Add(shot);
        }

        return Ordered(back);
    }

    /// <summary>The same for a way: where on it would be the worst of each.</summary>
    private IReadOnlyList<ShotBack> BackOnTheWay(Soldier s, IReadOnlyList<PathStep> steps, Gait gait, Stance stance, List<Spotted> spotted)
    {
        if (s.Side != Side.Player) return Array.Empty<ShotBack>();
        var back = new List<ShotBack>();
        foreach (var contact in Contacts(s.Side))
        {
            var seen = spotted.Where(x => x.By.Subject == contact.Subject).Select(x => (Spotted?)x).FirstOrDefault();
            if (Answers(contact, s, seen is not null) is not { } aims) continue;
            var (worst, at) = (0.0, 0);
            for (var i = seen?.AtStep ?? 1; i < steps.Count; i++)
            {
                var chance = HisShot(contact, steps[i].Where, stance, i + 1 < steps.Count ? gait : null, Leans(s)).Chance;
                if (chance > worst) (worst, at) = (chance, i);
            }

            if (at > 0 && HisAnswer(contact, s, steps[at].Where, stance, at + 1 < steps.Count ? gait : null, aims, seen?.IfLooking ?? false) is { } shot) back.Add(shot with { At = steps[at].Hex });
        }

        return Ordered(back);
    }

    private static IReadOnlyList<ShotBack> Ordered(List<ShotBack> back)
        => back.Count == 0 ? Array.Empty<ShotBack>() : back.OrderByDescending(b => b.DownChance).ThenByDescending(b => b.Chance).ThenBy(b => b.Enemy).ToList();

    /// <summary>Whether he could take aim at him for it, or only snap off a round because it is this that alerts him. Null if he would do neither.</summary>
    private bool? Answers(Contact contact, Soldier of, bool alertedByIt)
        => contact.Rung < Rung.Searching || MayFireBack(contact.Subject) != true ? null : Threatens(contact, of) ? true : alertedByIt ? false : null;

    private ShotBack? HisAnswer(Contact contact, Soldier s, Where at, Stance stance, Gait? goes, bool aims, bool ifLooking)
    {
        var weapon = contact.Identified ? _everyone[contact.Subject].Main : UsualWeapon(Side.Hostile);
        var metres = Metres(contact.Place, at);
        if (metres > Rules.Noticing.FarthestMetres) return null;
        var field = FieldOf(s.Side);
        var look = field.LookAt(contact.Place, contact.Stance, at, stance, eyeLeans: true, Leans(s));
        if (WhollyBehind(weapon, look)) weapon = weapon with { Damage = Math.Max(1, (int)Math.Round(weapon.Damage * Rules.Shooting.ThroughLight)) };
        ShotBack? worst = null;
        foreach (var mode in aims ? weapon.Modes : new[] { weapon.Modes.MinBy(m => m.Ap)! })
        {
            var first = FirstRound(field, weapon, mode, 10, contact.Place, at, stance, look, metres, goes: goes);
            if (first <= 0) continue;
            var rounds = Enumerable.Range(0, mode.Rounds - (look.Glass && mode.Rounds > 1 ? 1 : 0)).Select(i => Math.Max(Rules.Shooting.Least, first - i * Rules.Shooting.PerFurtherRound)).ToList();
            var downs = Downs(weapon, s.HitPoints, rounds);
            if (worst is null || (downs, first).CompareTo((worst.DownChance, worst.Chance)) > 0)
                worst = new ShotBack(contact.Subject, first, downs, SeenNow(contact), ifLooking) { Mode = mode, Damage = weapon.Damage };
        }

        return worst;
    }
}
