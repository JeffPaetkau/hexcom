using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

/// <summary>What a guard knows, each for himself.</summary>
public enum Awareness
{
    /// <summary>He expects nobody.</summary>
    Unaware,

    /// <summary>He has seen or heard something, and goes to see what it was.</summary>
    Suspicious,

    /// <summary>He has seen one of ours, was shot at, has found a body, or was told.</summary>
    Alerted,
}

/// <summary>What a guard makes of one of ours in a place.</summary>
public enum NoticeLevel
{
    Nothing,
    Suspicious,
    Alerted,
}

/// <summary>What one known guard would make of somebody of ours in a hex.</summary>
/// <param name="By">He would hear him, and not see him.</param>
/// <param name="InView">He is seen now. If not, this is if he still stands where he was last seen, looking the way he did.</param>
public sealed record Noticed(int Guard, NoticeLevel Notice, bool ByEar, bool InView)
{
    /// <summary>He would make more of him there once he has turned to where he looks next, which is known.</summary>
    public bool Next { get; init; }

    /// <summary>He would make more of him there if he turned round, and nobody knows which way he turns.</summary>
    public bool Turned { get; init; }
}

// What the guards notice. One question, Notices(where he stands, how he goes), is asked by the battle itself at every step, by the marks on the ground and by every
// forecast, so that what is marked is what happens.
public sealed partial class Battle
{
    /// <summary>A guard as somebody looked at: where he is, which way he looks, and how awake he is.</summary>
    private readonly record struct Watcher(Where At, Stance Stance, double Facing, Alertness Awake, bool Warier, bool Coughs);

    private static Watcher WatcherOf(Soldier s) => new(s.Where, s.Stance, s.Facing, s.Alertness, s.Warier || s.Alertness == Alertness.Wary, s.Coughs);

    /// <summary>A known guard as the squad has him. Null if nobody can say which way he looks.</summary>
    private Watcher? WatcherOf(Contact contact)
    {
        if (contact.Heading is not { } heading) return null;
        var mind = MindOf(contact);
        return new Watcher(contact.Place, contact.Stance, heading, mind.Alertness ?? Alertness.Relaxed, mind.Warier ?? false, contact.InView && _everyone[contact.Subject].Coughs);
    }

    /// <summary>What can be read of him, or could when he was last in sight.</summary>
    private MindReading MindOf(Contact contact)
        => contact.Mind.Alertness is null && _lastRead.TryGetValue((_everyone[contact.Observer].Side, contact.Subject), out var last) ? last.Mind : contact.Mind;

    /// <summary>What a guard sees of somebody of ours in a place, by distance, the way he looks, stance, light and a line, and by nothing else.</summary>
    private NoticeLevel Notices(Field field, Watcher guard, Where place, Stance stance)
    {
        var n = Rules.Noticing;
        var metres = Metres(guard.At, place);
        if (metres > n.FarthestMetres) return NoticeLevel.Nothing;

        // Somebody who is alerted sees as ours do. And whoever looks round a corner at somebody who expects nobody does not show himself to him by it.
        var alerted = guard.Awake == Alertness.Combat;
        var notice = NoticeLevel.Alerted;
        if (!alerted)
        {
            var share = (guard.Warier ? n.WarierBy : 1) * (guard.Coughs ? Rules.Quiet.CoughingEyes : 1) * (LooksOutOfLight(guard.At, place, metres) ? n.LitRoom : 1);
            notice = n.At(metres, Bearing.Of(guard.At, place) is { } toward ? Bearing.Apart(guard.Facing, toward) : 0, stance == Stance.Crouching && !(_powerCut && metres <= n.LampMetres && metres > n.AllRoundMetres), share);
        }

        return notice != NoticeLevel.Nothing && field.Exposure(guard.At, guard.Stance, place, stance, alerted, alerted) >= n.LeastExposure ? notice : NoticeLevel.Nothing;
    }

    /// <summary>Whether a guard hears somebody going there.</summary>
    private bool HearsSteps(Watcher guard, int id, Where place, Gait gait, Soldier goes)
    {
        var reach = Rules.Noise.Of(gait) * goes.Stats.Loudness * (guard.Awake < Alertness.Alert ? Rules.Noise.RelaxedEars : Rules.Noise.WaryEars) * _everyone[id].Stats.Perception / 10.0;
        return reach > 0 && Earshot(guard.At, place) < reach;
    }

    /// <summary>What each known guard would make of this one of ours in a hex he came to at a pace, where anybody makes anything of it.</summary>
    internal IReadOnlyList<Noticed> NoticesOf(Soldier s, Where place, Gait gait)
    {
        var noticed = new List<Noticed>();
        foreach (var contact in Contacts(s.Side))
        {
            if (WatcherOf(contact) is not { } guard) continue;
            var sees = Notices(FieldOf(s.Side), guard, place, StanceOf(gait));
            if (sees != NoticeLevel.Nothing) noticed.Add(new Noticed(contact.Subject, sees, false, SeenNow(contact)));
            else if (HearsSteps(guard, contact.Subject, place, gait, s)) noticed.Add(new Noticed(contact.Subject, NoticeLevel.Suspicious, true, SeenNow(contact)));
        }

        return noticed;
    }

    private bool SeenNow(Contact contact) => contact.InView || InViewOf(_everyone[contact.Observer].Side, _everyone[contact.Subject]);

    /// <summary>As far as the squad can know nobody is alerted: no shot has been heard, no alarm goes, and nobody they have seen was alerted when they last saw him.</summary>
    internal bool Hidden
        => _firstShot is null && !_alarm
           && _everyone.Where(g => g.Side == Side.Hostile && Known(Side.Player, g)).All(g => !(_lastRead.TryGetValue((Side.Player, g.Id), out var last) && last.Mind.Alertness == Alertness.Combat));

    // ---- forecasts of it ----

    /// <summary>A known opponent who would be alerted by a step of his way.</summary>
    private readonly record struct Spotted(Contact By, Alertness Awake, int AtStep, bool IfLooking);

    /// <summary>
    /// Known guards who would see or hear somebody going along a way, by <see cref="Notices"/> at every step of it. Those who would be alerted are also put down in
    /// <paramref name="spotted"/>.
    /// </summary>
    private IReadOnlyList<Witness> WitnessesOf(Soldier s, IReadOnlyList<PathStep> steps, Gait gait, List<Spotted> spotted)
    {
        if (s.Side != Side.Player) return Nobody;
        var witnesses = new List<Witness>();
        var (field, stance) = (FieldOf(s.Side), StanceOf(gait));
        foreach (var contact in Contacts(s.Side))
        {
            if (WatcherOf(contact) is not { Awake: < Alertness.Combat } guard) continue;
            NoticeLevel asFacing = NoticeLevel.Nothing, mayBe = NoticeLevel.Nothing;
            var (hears, dazzled) = (false, false);
            int? at = null;
            for (var i = 1; i < steps.Count; i++)
            {
                var here = steps[i].Where;
                var sees = Notices(field, guard, here, stance);
                asFacing = Max(asFacing, sees);

                // Somebody nobody has had in view for a round may have turned any way.
                if (contact.MayHaveTurned && Bearing.Of(contact.Place, here) is { } toward) sees = Max(sees, Notices(field, guard with { Facing = toward }, here, stance));
                mayBe = Max(mayBe, sees);
                if (sees == NoticeLevel.Alerted) at ??= i;
                hears |= HearsSteps(guard, contact.Subject, here, gait, s);
                dazzled |= sees != NoticeLevel.Nothing && LooksOutOfLight(contact.Place, here, Metres(contact.Place, here));
            }

            if (at is { } step) spotted.Add(new Spotted(contact, guard.Awake, step, IfLooking: asFacing < NoticeLevel.Alerted));
            Rung was = RungOf(guard.Awake), seen = RungOf(mayBe), heard = hears ? Rung.Suspicious : Rung.Unaware;
            if (seen > was || heard > was)
                witnesses.Add(new Witness(contact.Subject, seen > was, heard > was, was, seen > heard ? seen : heard, !SeenNow(contact), dazzled, seen > was && RungOf(asFacing) <= was));
        }

        return witnesses;

        static NoticeLevel Max(NoticeLevel a, NoticeLevel b) => a > b ? a : b;
    }

    private static Rung RungOf(NoticeLevel notice) => notice switch { NoticeLevel.Alerted => Rung.Alerted, NoticeLevel.Suspicious => Rung.Suspicious, _ => Rung.Unaware };

    private static Rung RungOf(Alertness awake) => awake switch { Alertness.Combat => Rung.Alerted, Alertness.Alert => Rung.Suspicious, _ => Rung.Unaware };

    /// <summary>Known guards who would hear something.</summary>
    private IReadOnlyList<Witness> Hearers(Soldier s, Where place, double radius, bool loud = false)
    {
        var witnesses = new List<Witness>();
        foreach (var contact in Contacts(s.Side))
        {
            var metres = Metres(contact.Place, place);
            if (metres >= radius) continue;
            Rung was = RungOf(MindOf(contact).Alertness ?? Alertness.Relaxed), now = loud ? RungOf(Rules.Noise.OfShot(metres).Rouses) : Rung.Suspicious;
            if (now > was) witnesses.Add(new Witness(contact.Subject, false, true, was, now, !SeenNow(contact)));
        }

        return witnesses;
    }

    /// <summary>
    /// Who would know of a shot, and how well: by hearing it, by the flash, by having the shooter plainly before him, and if it may well put the man down by seeing him fall.
    /// </summary>
    private IReadOnlyList<Witness> ShotWitnesses(Soldier s, Soldier target, Firearm weapon, ShotPlan shot)
    {
        var witnesses = new List<Witness>();
        foreach (var contact in Contacts(s.Side))
        {
            var metres = Metres(contact.Place, s.Where);
            var hears = metres < weapon.Loudness;
            var rouses = !hears ? Rung.Unaware : weapon.Silenced ? Rung.Suspicious : RungOf(Rules.Noise.OfShot(metres).Rouses);

            // A flash before him is as good as a man.
            var sees = weapon.Flash > 0 && contact.Heading is { } way && Attention(contact.Place, way, s.Where, allRound: false) > 0
                       && FieldOf(s.Side).Exposure(contact.Place, contact.Stance, s.Where, s.Stance, false, true) >= Rules.Noticing.LeastExposure
                       || WatcherOf(contact) is { } guard && Notices(FieldOf(s.Side), guard, s.Where, s.Stance) == NoticeLevel.Alerted;
            Rung was = RungOf(MindOf(contact).Alertness ?? Alertness.Relaxed), now = sees || contact.Subject == target.Id ? Rung.Alerted : rouses;
            if (now > was) witnesses.Add(new Witness(contact.Subject, sees, hears, was, now, !SeenNow(contact), IfLooking: sees && contact.MayHaveTurned));
        }

        return shot.DownChance < LikelyEnough || ContactOf(s.Side, target) is not { } him ? witnesses : WhoMissesHim(s, target, him, witnesses, weapon.Silenced);
    }

    /// <summary>A fall less likely than this is not worth a warning of who would see it.</summary>
    private const double LikelyEnough = 0.05;

    /// <summary>Adds those who would see him go down, or hear it if it is not done quietly: that alerts anybody, however well hidden the one is who did it.</summary>
    private IReadOnlyList<Witness> WhoMissesHim(Soldier s, Soldier target, Contact him, List<Witness> witnesses, bool quietly)
    {
        foreach (var contact in Contacts(s.Side).Where(c => c.Subject != target.Id))
        {
            var was = RungOf(MindOf(contact).Alertness ?? Alertness.Relaxed);
            if (was >= Rung.Alerted) continue;
            var metres = Metres(contact.Place, him.Place);
            bool Looks(double heading) => metres <= Rules.Noticing.BodyMetres && Attention(contact.Place, heading, him.Place, allRound: false) > Rules.Noticing.RearShare
                && FieldOf(s.Side).Exposure(contact.Place, contact.Stance, him.Place, Stance.Crouching) >= Rules.Noticing.LeastExposure;
            var sees = contact.Heading is { } way && Looks(way);
            var maySee = sees || contact.MayHaveTurned && Bearing.Of(contact.Place, him.Place) is { } toward && Looks(toward);
            var hears = !quietly && metres <= Rules.Noticing.FallMetres;
            if (!maySee && !hears) continue;
            var had = witnesses.FirstOrDefault(w => w.Enemy == contact.Subject);
            if (had is { After: >= Rung.Alerted, IfLooking: false }) continue;
            if (had is not null) witnesses.Remove(had);
            witnesses.Add(new Witness(contact.Subject, maySee, hears || had is { Hears: true }, was, Rung.Alerted, !SeenNow(contact), IfLooking: !sees && !hears));
        }

        return witnesses;
    }

    /// <summary>What a mover who is not alerted would make of somebody who lies in wait for him, from here to the end of his way or to a tick of it.</summary>
    private NoticeLevel WillNotice(Running run, Soldier reactor, Alertness awake, int until = int.MaxValue)
    {
        var him = WatcherOf(run.Subject) with { Awake = awake };
        var most = Notices(FieldOf(reactor.Side), him, reactor.Where, reactor.Stance);
        for (var i = run.At + 1; i < run.Steps.Count && run.Steps[i].Tick <= until; i++)
        {
            var then = Notices(FieldOf(reactor.Side), him with { At = run.Steps[i].Where, Facing = run.Steps[i].Facing }, reactor.Where, reactor.Stance);
            if (then > most) most = then;
        }

        return most;
    }
}

public sealed partial class SideView
{
    /// <summary>
    /// What each known guard would make of the chosen one of ours in a hex, coming to it at a pace: nobody who would make nothing of it is in the list. It is the battle's own
    /// question, so what it says of a guard who is in view is what happens. Of guards nobody has found it says nothing.
    /// </summary>
    public IReadOnlyList<Noticed> Notices(Hex hex, Gait gait) => Active is { } me ? _battle.NoticesOf(me, hex, gait) : Array.Empty<Noticed>();

    /// <summary>The worst of <see cref="Notices"/> for each of some hexes, where there is anything: the marks on the ground.</summary>
    public IReadOnlyDictionary<Hex, NoticeLevel> NoticeMarks(IEnumerable<Hex> hexes, Gait gait)
    {
        var marks = new Dictionary<Hex, NoticeLevel>();
        foreach (var hex in hexes)
            if (Notices(hex, gait) is { Count: > 0 } by) marks[hex] = by.Max(n => n.Notice);
        return marks;
    }

    /// <summary>Nobody is alerted, as far as the squad can know.</summary>
    public bool Hidden => _battle.Hidden;
}
