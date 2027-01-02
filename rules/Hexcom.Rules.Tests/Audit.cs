using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Tests;

/// <summary>
/// Follows a battle order by order and complains when anything is so that cannot be, or is known to somebody who had no means of knowing it.
/// What could be known it works out for itself from where people have been, not from what the battle says.
/// </summary>
public sealed class Audit
{
    private readonly Battle _battle;
    private readonly List<Contact>[] _held;
    private readonly HashSet<Where>[] _been;
    private readonly HashSet<double>[] _faced;
    private readonly HashSet<Stance>[] _stood;
    private readonly Field _was;
    private readonly Dictionary<int, int> _fell = new();

    /// <summary>Doors that were opened since the last time and are shut again, as when something is thrown in: what was seen through them was seen.</summary>
    private readonly List<string> _openedBetween = new();
    private int _read;

    public Audit(Battle battle)
    {
        _battle = battle;
        _was = new Field(battle.Site);
        _held = battle.Everyone.Select(_ => new List<Contact>()).ToArray();
        _been = battle.Everyone.Select(_ => new HashSet<Where>()).ToArray();
        _faced = battle.Everyone.Select(_ => new HashSet<double>()).ToArray();
        _stood = battle.Everyone.Select(_ => new HashSet<Stance>()).ToArray();
        Remember();
        _read = battle.Log.Count;
    }

    public int Events => _read;

    private void Remember()
    {
        foreach (var id in _battle.Field.Openings.Where(id => !_was.Agrees(_battle.Field, id))) _was.SetOpening(id, _battle.Field.IsOpen(id), _battle.Field.HasLock(id));
        if (_battle.Mission.PowerCut) _was.CutPower();
        foreach (var gone in _was.Clouds.Where(c => _battle.Field.Clouds.All(o => o.Id != c.Id)).ToList()) _was.ClearCloud(gone.Id);
        foreach (var cloud in _battle.Field.Clouds.Where(c => !_was.Clouds.Contains(c)).ToList()) _was.SetCloud(cloud);

        foreach (var s in _battle.Everyone)
        {
            _been[s.Id].Clear();
            _faced[s.Id].Clear();
            _stood[s.Id].Clear();
            _been[s.Id].Add(s.Where);
            _faced[s.Id].Add(s.Facing);
            _stood[s.Id].Add(s.Stance);
            _held[s.Id] = _battle.View(s.Side).ContactsOf(s.Id).ToList();
        }
    }

    /// <summary>Check everything since the last time. <paramref name="what"/> is said in any complaint.</summary>
    public void Check(string what)
    {
        var fresh = _battle.Log.Skip(_read).ToList();
        foreach (var e in fresh)
        {
            if (e is Stepped s) _been[s.Soldier].UnionWith(new[] { (Where)s.From, s.To });
            if (e is Stepped t) _faced[t.Soldier].Add(t.Facing);
            if (e is Turned u) _faced[u.Soldier].Add(u.To);
            if (e is StanceChanged c) _stood[c.Soldier].Add(c.Stance);
            if (e is WentDown { FoundSo: false } w) _fell.TryAdd(w.Soldier, w.At);
        }

        _openedBetween.Clear();
        _openedBetween.AddRange(fresh.OfType<DoorMoved>().Where(d => d.Open && !_battle.Field.IsOpen(d.DoorId) && !_was.IsOpen(d.DoorId)).Select(d => d.DoorId).Distinct());

        foreach (var s in _battle.Everyone)
        {
            _been[s.Id].Add(s.Where);
            _faced[s.Id].Add(s.Facing);
        }

        foreach (var step in fresh.OfType<Stepped>()) Clear(step, what);
        People(what);
        foreach (var side in new[] { Side.Player, Side.Hostile })
            That(_battle.View(side).Field.Clouds.All(c => _battle.Field.Clouds.Contains(c)), what, $"{side} reckons with smoke that is not there");
        foreach (var e in fresh) Entitled(e, fresh, what);
        foreach (var s in _battle.Everyone.Where(s => s.InPlay)) Holds(s, fresh, what);
        for (var i = Math.Max(1, _read); i < _battle.Log.Count; i++) That(_battle.Log[i].At >= _battle.Log[i - 1].At, what, $"out of order: {_battle.Log[i]}\n   straight after {_battle.Log[i - 1]}");

        // Who is down does nothing more.
        foreach (var e in fresh)
            if (Doer(e) is { } doer && _fell.TryGetValue(doer, out var fell)) That(e.At <= fell, what, $"{_battle.Everyone[doer]} went down at {fell}, and then {e}");

        _read = _battle.Log.Count;
        Remember();
    }

    private static int? Doer(BattleEvent e) => e switch
    {
        DoorMoved x => x.By, ShotFired x => x.Shooter, Stepped x => x.Soldier, GrenadeThrown x => x.Soldier, StanceChanged x => x.Soldier, AlarmRaised x => x.By, WordPassed x => x.Caller, Reacted x => x.Soldier, _ => null,
    };

    private static void That(bool so, string what, string complaint)
    {
        if (!so) throw new InvalidOperationException($"{complaint}\n   after {what}");
    }

    /// <summary>Nobody walks through anybody: nearer than half a metre to a living man he squeezes past, and says so.</summary>
    private void Clear(Stepped step, string what)
    {
        if (!step.KnownTo.Includes(_battle.Everyone[step.Soldier].Side)) return;
        foreach (var other in _battle.Everyone.Where(o => o.InPlay && o.Id != step.Soldier))
        {
            var there = _battle.Field.Stand(other.Where);
            if (Math.Abs(there.Y - step.ToSpot.Y) > 1.5 || Plan.DistanceTo(step.FromSpot.Plan, step.ToSpot.Plan, there.Plan) >= 0.5) continue;
            That(step.Squeezes is not null, what, $"{step} goes through {other} at {there}");
        }
    }

    private void People(string what)
    {
        var here = _battle.Everyone.Where(s => s.InPlay).ToList();
        foreach (var s in here)
        {
            That(_battle.Field.CanStand(s.Hex), what, $"{s} stands where nobody can");
            That(s.Ap is >= 0 and <= 100 && s.Bank is >= 0 and <= 100, what, $"{s} has {s.Ap} and {s.Bank} banked");
            That(s.Loaded >= 0 && (s.Weapon.HeatLimit == 0 || s.Heat <= s.Weapon.HeatLimit) && s.Grenades >= 0 && s.Smokes >= 0 && s.Gases >= 0 && s.SidearmMagazines >= 0, what, $"{s}: {s.Loaded} loaded, heat {s.Heat}");
            That(!s.Coughs || s.Bank == 0 && s.Held is null, what, $"{s} coughs with {s.Bank} banked, holding {s.Held}");
            That(here.Count(o => o.Hex == s.Hex) == 1 || _battle.Phase == Phase.Reaction, what, $"{s} shares his hex");
        }
    }

    // ---- what somebody could have seen ----

    /// <summary>Whether anybody of a side could, from anywhere he has been, have had a line to any place a soldier has been.</summary>
    private bool Glimpsed(Side side, int subject) => _battle.Everyone.Any(o => o.Side == side && Glimpsed(o, subject));

    private bool Glimpsed(Soldier o, int subject)
        => _been[o.Id].Any(from => _been[subject].Any(to => Line(o, from, to, _stood[subject])));

    /// <summary>Ours and the alerted see all round, to forty metres; everybody else what is before him, or right beside him.</summary>
    private bool Line(Soldier o, Where from, Where to, IEnumerable<Stance> stances)
        => Away(from, to) <= 40.5
           && (o.Side == Side.Player || o.Alertness == Alertness.Combat || Away(from, to) <= 4 || _faced[o.Id].Any(f => Bearing.Of(from, to) is not { } b || Bearing.Apart(b, f) <= 60.1))
           && _stood[o.Id].Any(a => stances.Any(b => _battle.Field.Exposure(from, a, to, b, true, true) >= 0.05 || _was.Exposure(from, a, to, b, true, true) >= 0.05
                                                         || _openedBetween.Any(id => new[] { _was, _battle.Field }.Any(f => f.Suppose(id, true, () => f.Exposure(from, a, to, b, true, true)) >= 0.05))));

    private bool NearOrInSight(Side side, Point place, double ears)
        => _battle.Everyone.Any(o => o.Side == side && _been[o.Id].Any(h =>
            _battle.Field.Stand(h).Plan.DistanceTo(place) <= ears || _stood[o.Id].Any(a => Around(place).Any(p => _battle.Field.LeansFrom(h, a).Append(Body.Eye(_battle.Field.Stand(h), a)).Any(eye => _battle.Field.Sees(eye, p) || _was.Sees(eye, p))))));

    /// <summary>Points beside a door or a window, for it hides its own middle.</summary>
    private IEnumerable<Spot> Around(Point place)
    {
        foreach (var r in new[] { 0.15, 0.3, 0.45, 0.6, 0.7, 1.6, 2.4, 3.2 })
        for (var a = 0; a < 48; a++)
        foreach (var up in new[] { 0.6, 1.27, 1.44, 1.66 })
        {
            double x = place.X + r * Math.Cos(a * Math.PI / 24), z = place.Z + r * Math.Sin(a * Math.PI / 24);
            yield return new Spot(x, _battle.Field.GroundAt(x, z) + up, z);
        }
    }

    private void Entitled(BattleEvent e, List<BattleEvent> fresh, string what)
    {
        foreach (var side in new[] { Side.Player, Side.Hostile })
        {
            if (!e.KnownTo.Includes(side)) continue;

            // Things that are a side's own business.
            int? own = e switch
            {
                TurnEnded x => x.Soldier,
                ArcHeld x => x.Soldier,
                ArcDropped x => x.Soldier,
                AlertnessChanged x => x.Soldier,
                ActivityDeclared x => x.Soldier,
                WordPassed x => x.Caller,
                ContactChanged x => x.Observer,
                NoiseHeard x => x.Listener,
                RadioTalk x => x.Listener,
                _ => null,
            };
            if (own is { } id) That(_battle.Everyone[id].Side == side, what, $"{side} is told {e}");

            var body = e switch { ShotFired x => x.Struck == Struck.Soldier && x.StruckSoldier is null, ShotGlimpsed x => x.Struck == Struck.Soldier && x.StruckSoldier is null, _ => false };
            That(!body, what, $"{side} is told that somebody it does not know of was hit: {e}");

            // Things seen done.
            foreach (var who in Named(e))
                if (_battle.Everyone[who].Side != side) That(Glimpsed(side, who), what, $"{side} could not have seen {_battle.Everyone[who]} do {e}");

            // Smoke: thrown by one of his own, or in sight or hearing.
            if (e is SmokeGrew grew && !fresh.Any(f => f is GrenadeThrown { Kind: GrenadeKind.Smoke } t && _battle.Everyone[t.Soldier].Side == side))
                That(CloudNoticed(side, grew.Cloud), what, $"{side} could not have known {e}");
            if (e is SmokeThinned or SmokeGone)
                That(_battle.View(side).EventsFrom(0).OfType<SmokeGrew>().Any(s => s.Cloud.Id == (e is SmokeThinned th ? th.Cloud : ((SmokeGone)e).Cloud)), what, $"{side} is told of smoke it never knew: {e}");

            // Gas: let off by one of his own, breathed, or in sight.
            if (e is GasGrew seen && !fresh.Any(f => f is GrenadeThrown { Kind: GrenadeKind.Gas } t && _battle.Everyone[t.Soldier].Side == side))
                That(CloudNoticed(side, seen.Cloud) || _battle.View(side).EventsFrom(0).OfType<GasGrew>().Any(g => g.Cloud.Id == seen.Cloud.Id && g != seen), what, $"{side} could not have known {e}");
            if (e is GasGone past) That(_battle.View(side).EventsFrom(0).OfType<GasGrew>().Any(g => g.Cloud.Id == past.Cloud), what, $"{side} is told of gas it never knew: {e}");

            // Doors and panes: his own doing, or in sight or hearing.
            var opening = e switch { DoorMoved d => d.DoorId, GlassBroken g => g.WallId, _ => null };
            if (opening is not null && !Did(side, opening, fresh))
                That(NearOrInSight(side, Middle(opening), 13), what, $"{side} could not have known {e}");
        }
    }

    private bool CloudNoticed(Side side, Cloud cloud)
        => _battle.Everyone.Any(o => o.Side == side && _been[o.Id].Any(h => _battle.Field.Stand(h).DistanceTo(cloud.Centre) <= 15.1 || _stood[o.Id].Any(a =>
        {
            var eyes = _battle.Field.LeansFrom(h, a).Append(Body.Eye(_battle.Field.Stand(h), a)).ToList();
            return Around(cloud.Centre.Plan).Any(p => eyes.Any(eye => _battle.Field.SeesInClearAir(eye, p with { Y = cloud.Centre.Y + 1.3 }) || _battle.Field.SeesInClearAir(eye, p with { Y = cloud.Centre.Y + 2.4 })));
        })));

    private static IEnumerable<int> Named(BattleEvent e)
    {
        int?[] named = e switch
        {
            TurnBegan x => new int?[] { x.Soldier },
            Stepped x => new int?[] { x.Soldier },
            MoveEnded x => new int?[] { x.Soldier },
            Turned x => new int?[] { x.Soldier },
            StanceChanged x => new int?[] { x.Soldier },
            ShotFired x => new[] { x.Shooter, x.StruckSoldier },
            ShotGlimpsed x => new[] { x.StruckSoldier },
            SeenCalling x => new int?[] { x.Caller },
            Hurt x => new[] { x.Soldier, x.By },
            WentDown x => new[] { x.Soldier, x.By },
            Suppressed x => new int?[] { x.Soldier },
            WeaponReadied x => new int?[] { x.Soldier },
            WeaponDrawn x => new int?[] { x.Soldier },
            Knifed x => new int?[] { x.By },
            Coughing x => new int?[] { x.Soldier },
            Recovered x => new int?[] { x.Soldier },
            Stared x => new int?[] { x.Soldier },
            CallCutShort x => new int?[] { x.Caller },
            GrenadeThrown x => new int?[] { x.Soldier },
            Reacted x => new int?[] { x.Soldier },
            DoorMoved x => new[] { x.By },
            AlarmRaised x => new[] { x.By },
            PowerCut x => new[] { x.By },
            _ => Array.Empty<int?>(),
        };
        return named.OfType<int>();
    }

    private bool Did(Side side, string opening, List<BattleEvent> fresh)
        => fresh.Any(e => e is DoorMoved { By: { } by } d && d.DoorId == opening && _battle.Everyone[by].Side == side)
           || fresh.Any(e => e is ShotFired s && s.StruckId == opening && _battle.Everyone[s.Shooter].Side == side);

    private Point Middle(string id)
    {
        if (_battle.Site.Doors.FirstOrDefault(d => d.Id == id) is { } door) return new Point((door.A.X + door.B.X) / 2, (door.A.Z + door.B.Z) / 2);
        var wall = _battle.Site.Walls.First(w => w.Id == id);
        return new Point((wall.A.X + wall.B.X) / 2, (wall.A.Z + wall.B.Z) / 2);
    }

    // ---- what somebody holds ----

    private void Holds(Soldier s, List<BattleEvent> fresh, string what)
    {
        foreach (var c in _battle.View(s.Side).ContactsOf(s.Id))
        {
            var subject = _battle.Everyone[c.Subject];
            if (c.InView)
            {
                That(subject.InPlay && c.Place == subject.Hex, what, $"{s} has {subject} in view at {c.Place}");
                That(Glimpsed(s, c.Subject), what, $"{s} has {subject} in view with no line to him");
                continue;
            }

            // Whoever one of the squad sees, all of them see.
            if (s.Side == Side.Player && _battle.View(Side.Player).ContactOn(c.Subject) is { InView: true })
            {
                That(c.Place == subject.Hex && c.RoundsOld == 0, what, $"{s} has {subject} at {c.Place}, and a mate sees him");
                continue;
            }

            That(c.Mind.Noticed is null && c.Mind.Activity is null, what, $"{s} reads the mind of {subject}, whom he cannot see");

            That(c is not { How: LearnedBy.Sight, Identified: false } || (c.Heading is null && !c.StanceKnown), what, $"{s} only had a glimpse of {subject} and knows how he stands");

            // A place he did not hold before must have come from somewhere.
            if (_held[s.Id].FirstOrDefault(h => h.Subject == c.Subject) is { } before && before.Place == c.Place) continue;

            // Of one who stands off his hex's own place it is the hex that is held.
            var near = _been[c.Subject].Min(h => h.Hex == c.Place ? 0 : Away(h, c.Place));
            var came = c.How switch
            {
                // Two who bump into each other round a corner need not have had a line before they touched.
                // Whoever goes out of sight is seen to go, and is put down where he went.
                LearnedBy.Sight => near < c.Blur + 1.1 && ((s.Side == Side.Player ? Glimpsed(Side.Player, c.Subject) : Glimpsed(s, c.Subject)) || _been[s.Id].Any(h => Away(h, c.Place) < 2.2)),
                LearnedBy.Sound => near <= c.Blur + 1.5,
                LearnedBy.Flash => fresh.Any(e => e is ShotFired f && f.Shooter == c.Subject) && near <= c.Blur + 1.5,
                LearnedBy.BeingShot => fresh.Any(e => e is ShotFired f && f.Shooter == c.Subject && (f.Aimed == s.Id || s.Side == Side.Player && _battle.Everyone[f.Aimed].Side == Side.Player)) && near <= c.Blur + 1.5,
                LearnedBy.Told => _battle.Everyone.Any(f => f.Side == s.Side && f != s && (_held[f.Id].Any(h => h.Subject == c.Subject && h.Place == c.Place)
                                      || _battle.View(s.Side).ContactsOf(f.Id).Any(h => h.Subject == c.Subject && (h.Place == c.Place || h.InView))))
                                  || fresh.OfType<ContactChanged>().Any(e => e.Subject == c.Subject && e.Observer != s.Id && e.Contact.Place == c.Place)
                                  || fresh.OfType<WordPassed>().Any(e => e.About == c.Subject && e.Place == c.Place),
                LearnedBy.Body => _battle.Everyone.Any(f => f.Side == s.Side && f.Down && Away(f.Hex, c.Place) < 1.5),
                LearnedBy.Sign => c.Blur > 0 || _battle.Site.Doors.Any(d => Middle(d.Id).DistanceTo(_battle.Field.Stand(c.Place).Plan) < 2) || _battle.Mission.PowerCut
                                  || _battle.Site.Walls.Any(w => w.Matter == Matter.Glass && Middle(w.Id).DistanceTo(_battle.Field.Stand(c.Place).Plan) < 2),
                _ => false,
            };
            // What he only left behind him moves nobody's idea of where he is.
            // Somebody who in the meantime has found the place empty where he was thought to be has no idea left, and then a trace is one. But not of what was before he was last seen.
            bool Emptied(Soldier f) => fresh.OfType<ContactChanged>().Any(e => e.Subject == c.Subject && e.Contact.Rung == Rung.Unaware && (e.Observer == f.Id || f.Side == Side.Player && _battle.Everyone[e.Observer].Side == Side.Player));
            var since = c.How == LearnedBy.Body ? _battle.Everyone.Where(f => f.Side == s.Side && f.Down && Away(f.Hex, c.Place) < 1.5).Select(f => _fell.GetValueOrDefault(f.Id)).DefaultIfEmpty(0).Max() : int.MaxValue;
            var known = _battle.Everyone.Any(f => f.Side == s.Side && f.InPlay && _held[f.Id].Any(h => h.Subject == c.Subject && h.Rung >= Rung.Searching && (!Emptied(f) || h.At >= since)));
            if (c.How is LearnedBy.Sign or LearnedBy.Body && known) That(fresh.Any(e => e is PowerCut), what, $"{s} takes {subject} to be at {c.Place} by {c.How}, though his side knew better");

            That(came, what, $"{s} holds {subject} at {c.Place} by {c.How}, blur {c.Blur:F1}, and could not");
        }
    }

    private double Away(Where a, Where b) => _battle.Field.Stand(a).Plan.DistanceTo(_battle.Field.Stand(b).Plan);
}
