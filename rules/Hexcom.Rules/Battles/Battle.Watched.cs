using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

// What the squad gets from watching a guard through his turn: what he has spent of it before their eyes, and how his beat goes.
public sealed partial class Battle
{
    /// <summary>Points each guard has been seen to spend in his last turn. Nothing for somebody who has not had one yet.</summary>
    private readonly Dictionary<int, int> _seenSpent = new();

    /// <summary>Whom somebody had in view at the start of his last turn, at its end, and whenever he did something in between.</summary>
    private readonly HashSet<int> _watchedThrough = new();

    private void HisTurnBegins(Soldier guard)
    {
        if (guard.Side != Side.Hostile) return;
        _seenSpent[guard.Id] = 0;
        if (InViewOf(Side.Player, guard)) _watchedThrough.Add(guard.Id);
        else _watchedThrough.Remove(guard.Id);
    }

    private void HisTurnEnds(Soldier guard)
    {
        if (guard.Side == Side.Hostile && !InViewOf(Side.Player, guard)) _watchedThrough.Remove(guard.Id);
    }

    /// <summary>Puts down what a guard does in his own turn, if anybody sees him do it.</summary>
    private void CountWhatHeSpends(BattleEvent e, Sides knownTo)
    {
        if (Turn != Side.Hostile || Active is not { Side: Side.Hostile } guard || !_seenSpent.ContainsKey(guard.Id)) return;
        if (e is SeenCalling { Calmly: false } calls && calls.Caller == guard.Id)
        {
            _seenSpent[guard.Id] += (int)(calls.Channel == Channel.Radio ? Rules.Prices.Radio : Rules.Prices.Shout);
            return;
        }

        if (!knownTo.HasFlag(Sides.Hostile)) return;
        var (doer, points) = e switch
        {
            Stepped x => (x.Soldier, x.Ticks),
            Turned x => (x.Soldier, x.Ticks),
            StanceChanged x => (x.Soldier, x.Ticks),
            WeaponReadied x => (x.Soldier, x.Ticks),
            Stared x => (x.Soldier, x.Ticks),
            GrenadeThrown x => (x.Soldier, x.Ticks),
            ShotFired { Round: 1 } x => (x.Shooter, guard.Weapon.Modes.FirstOrDefault(m => m.Name == x.Mode)?.Ap ?? 0),
            _ => (-1, 0),
        };
        if (doer != guard.Id) return;
        if (e is Stepped step ? step.ToView : knownTo.HasFlag(Sides.Player)) _seenSpent[guard.Id] += points;
        else _watchedThrough.Remove(guard.Id);
    }

    /// <summary>The most he can have saved for acting out of turn, by what ours have seen him spend.</summary>
    private int SavedAtMost(int guard) => _seenSpent.TryGetValue(guard, out var spent) ? Kept(Math.Max(0, Soldier.FullTurn - spent)) : Rules.Turns.OpeningBank;

    /// <summary>
    /// Whether a guard could fire out of turn, as far as the squad can know. No: he has been seen to, or has spent so much before their eyes that no shot is left, or has no idea of anybody. Yes: somebody had him in
    /// view all through his turn, and he has. Perhaps: nobody did. Null for somebody of whom nobody knows where he is.
    /// </summary>
    internal FiresBack? MayFireBack(int enemy)
        => ContactOf(Side.Player, _everyone[enemy]) is { Rung: >= Rung.Searching } contact && NotAlerted(contact) ? FiresBack.No : CouldFireBack(enemy);

    /// <summary>When last anybody could read him he was not alerted, and there has been no alarm since. He does not fire before he has noticed somebody.</summary>
    private bool NotAlerted(Contact contact)
        => !_alarm && MindOf(contact).Alertness is < Alertness.Combat && !_firedAt.Any(f => f.Key.Item1 == contact.Subject && Round - f.Value <= Rules.Noticing.CombatCools);

    /// <summary>The same by his points alone, for when an order gives somebody away to him.</summary>
    private FiresBack? CouldFireBack(int enemy)
    {
        if (ContactOf(Side.Player, _everyone[enemy]) is not { Rung: >= Rung.Searching } contact) return null;
        if (_seenToFireBack.Contains(enemy) && ShotOut(_everyone[enemy])) return FiresBack.No;
        var weapon = contact.Identified ? _everyone[enemy].Main : UsualWeapon(Side.Hostile);
        if (SavedAtMost(enemy) < weapon.Modes.Min(m => m.Ap)) return FiresBack.No;
        return _watchedThrough.Contains(enemy) ? FiresBack.Yes : FiresBack.Perhaps;
    }

    // ---- his beat ----

    /// <summary>He expects nobody, and so far as the squad can tell still does not.</summary>
    private bool AtHisEase(Contact contact) => MindOf(contact) is { Awareness: null or Awareness.Unaware } mind && mind.Alertness is null or < Alertness.Alert;

    /// <summary>Which way a guard will look at the end of his next turn, if nothing disturbs him: for whoever has watched him through a turn of it. Null if that is not known.</summary>
    internal double? LooksNext(int enemy)
        => Turn == Side.Player && _everyone[enemy] is { InPlay: true, Side: Side.Hostile } guard && _watchedThrough.Contains(enemy) && ContactOf(Side.Player, guard) is { InView: true } contact && MindOf(contact).Alertness is not Alertness.Combat
            ? guard.LooksNext : null;

    /// <summary>A guard who expects nobody, and who will look about him in his next turn in a way that nobody has watched.</summary>
    internal bool MayTurnRound(int enemy)
        => _everyone[enemy] is { InPlay: true, Side: Side.Hostile } guard && ContactOf(Side.Player, guard) is { Heading: not null } contact && AtHisEase(contact) && LooksNext(enemy) is null;

    /// <summary>What guards would make of one of ours in a hex once they have had their next turn, where that is more than they make of it as they look now.</summary>
    internal IReadOnlyList<Noticed> NoticesAhead(Soldier s, Where place, Gait gait)
    {
        var noticed = NoticesOf(s, place, gait).ToList();
        foreach (var contact in Contacts(s.Side))
        {
            if (WatcherOf(contact) is not { } guard) continue;
            var now = noticed.FindIndex(n => n.Guard == contact.Subject);
            var had = now < 0 ? NoticeLevel.Nothing : noticed[now].Notice;
            bool More(double facing) => Notices(FieldOf(s.Side), guard with { Facing = facing }, place, StanceOf(gait)) > had;
            var next = LooksNext(contact.Subject) is { } way && More(way);
            var turned = !next && MayTurnRound(contact.Subject) && Bearing.Of(contact.Place, place) is { } toward && More(toward);
            if (!next && !turned) continue;
            var with = (now < 0 ? new Noticed(contact.Subject, NoticeLevel.Nothing, false, SeenNow(contact)) : noticed[now]) with { Next = next, Turned = turned };
            if (now < 0) noticed.Add(with);
            else noticed[now] = with;
        }

        return noticed;
    }
}

public sealed partial class SideView
{
    /// <summary>Whether a guard could still fire out of turn before his own comes, as far as the squad can know. Null where nobody knows where he is.</summary>
    public FiresBack? MayFireBack(int enemy) => Side == Side.Player ? _battle.MayFireBack(enemy) : null;

    /// <summary>
    /// Which way a guard will look at the end of his next turn, if nothing disturbs him: known of one in view whom somebody of ours has watched all through his last turn. Null for everybody
    /// else, for those who walk a round, and for those who have something else on their minds.
    /// </summary>
    public double? LooksNext(int enemy) => Side == Side.Player ? _battle.LooksNext(enemy) : null;

    /// <summary>A guard who expects nobody, of whom it is not known which way he will look next: he may turn round.</summary>
    public bool MayTurnRound(int enemy) => Side == Side.Player && _battle.MayTurnRound(enemy);

    /// <summary>
    /// <see cref="Notices"/>, and with it what the guards would make of him there after their next turn: <see cref="Noticed.Next"/> and <see cref="Noticed.Turned"/>. Somebody who makes nothing
    /// of him as he looks now, and would then, is in this list with <see cref="NoticeLevel.Nothing"/>.
    /// </summary>
    public IReadOnlyList<Noticed> NoticesAhead(Hex hex, Gait gait) => Active is { } me && Side == Side.Player ? _battle.NoticesAhead(me, hex, gait) : Array.Empty<Noticed>();
}
