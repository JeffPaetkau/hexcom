using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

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

    /// <summary>
    /// The best few shots at known opponents he would have from the end of a way, with the points he would have left. Those he could really take
    /// come first, and of those the ones at somebody who is certainly there: what the others see is no use to him until he has made the man out with his own eyes.
    /// </summary>
    private IReadOnlyList<ShotAfter> ShotsAfter(Soldier s, IReadOnlyList<PathStep> steps, Stance stance)
    {
        var field = FieldOf(s.Side);
        var (hex, points) = (steps[^1].Hex, s.Ap - steps[^1].Tick);
        var contacts = Contacts(s.Side).Where(c => c.Rung >= Rung.Searching).OrderBy(c => c.Subject).ToList();
        if (contacts.All(c => field.LookAt(hex, stance, c.Place, c.Stance).Eyes < Rules.Noticing.LeastExposure)) return Array.Empty<ShotAfter>();

        var shots = new List<(ShotAfter Shot, double Worth)>();
        foreach (var (contact, find, turn) in MadeOut(s, steps, stance, contacts))
        {
            var look = field.LookAt(hex, stance, contact.Place, contact.Stance);
            if (look.Eyes < Rules.Noticing.LeastExposure) continue;

            var target = _everyone[contact.Subject];
            var modes = s.Weapon.Modes.Where(m => s.Stats.Costs.Shot(m.Ap) <= points - find).ToList();
            var affordable = modes.Count > 0;
            if (!affordable) modes.Add(s.Weapon.Modes.MinBy(m => m.Ap)!);
            var best = modes.Select(m => Shot(field, s, hex, stance, target, contact.Place, contact.Stance, m)).MaxBy(p => p.ExpectedDamage)!;

            var refusal = ShotRefusal(s, best) ?? (find > 0 ? "He will not have picked him out yet" : WeaponRefusal(s, best.Mode));
            shots.Add((new ShotAfter(contact.Subject, best.Mode, best.Chance, best.DownChance, affordable, turn, best.StoppedBy, contact.RoundsOld, refusal, find, contact.InView), best.ExpectedDamage));
        }

        return shots.OrderByDescending(x => x.Shot.Refusal is null && x.Shot.Affordable).ThenByDescending(x => x.Shot.InView).ThenByDescending(x => x.Worth).ThenBy(x => x.Shot.Enemy)
            .Take(Rules.Shooting.ShotsForecast).Select(x => x.Shot).ToList();
    }

    /// <summary>Why a shot cannot get there, whoever sees him.</summary>
    private static string? ShotRefusal(Soldier s, ShotPlan shot)
        => shot.Range > s.Weapon.Range ? "Out of range"
            : shot.Exposure > 0 ? null
            : shot.StoppedBy == Stopper.EnergyFence ? "The energy fence stops it" : "Something is in the way";

    /// <summary>
    /// How many points he would still have to spend on facing each of these at the end of a way before he could shoot at him: none if he will have
    /// made him out by then. With it, what turning to him would cost, which is nothing if he will end the move facing him anyway. It is the sum <see cref="Look"/> does at every step, and then <see cref="PickOut"/>, if they stay where they are.
    /// </summary>
    private List<(Contact Contact, int Find, int Turn)> MadeOut(Soldier s, IReadOnlyList<PathStep> steps, Stance stance, IReadOnlyList<Contact> contacts)
    {
        var n = Rules.Noticing;
        // Making one of them out wakes him for the rest, but only if it is certain that the man is there to be made out.
        var awake = contacts.Select(_ => s.Alertness).ToArray();
        var sure = contacts.Select(c => _tracks[s.Id, c.Subject].Certainty).ToArray();
        var noticed = contacts.Select(c => _tracks[s.Id, c.Subject] is var t && (t.InView || t.Confirmed >= Round - 1 && t.Place == c.Place)).ToArray();

        // Whom he has had in view so far, and the one he will turn to at the end if there is such a one.
        var had = contacts.Select(c => _tracks[s.Id, c.Subject].InView).ToArray();
        var seen = had.ToArray();
        int? turnsTo = null;
        for (var i = 1; i < steps.Count; i++)
        {
            if (i == steps.Count - 1) turnsTo = Newcomer();
            for (var k = 0; k < contacts.Count; k++)
            {
                var at = contacts[k].Place;
                var attention = Attention(steps[i].Hex, steps[i].Facing, at, awake[k]);
                if (i == steps.Count - 1 && turnsTo is { } to) attention = to == k ? 1 : Math.Min(attention, Attention(steps[i].Hex, Toward(to), at, awake[k]));
                var gain = Gain(k, steps[i].Hex, steps[i].Tick - steps[i - 1].Tick, attention);
                if (gain <= 0.01) continue;
                sure[k] = s.Dozing && _tracks[s.Id, contacts[k].Subject].New ? Believed(sure[k], gain, Metres(steps[i].Hex, at), attention) : sure[k] + gain;
                noticed[k] = true;
                var wakes = sure[k] >= n.Alerted ? Alertness.Combat : sure[k] >= n.Searching ? Alertness.Alert : sure[k] >= n.Suspicious ? Alertness.Wary : Alertness.Relaxed;
                for (var j = 0; j < contacts.Count; j++)
                    if (wakes > awake[j] && (j == k || contacts[k].InView)) awake[j] = wakes;
                seen[k] |= sure[k] >= n.Alerted && attention > n.RearShare;
            }
        }

        turnsTo ??= Newcomer();

        return contacts.Select((c, k) =>
        {
            var hex = steps[^1].Hex;
            var facing = turnsTo == k ? Toward(k) : steps[^1].Facing;
            var turn = turnsTo == k ? 0 : s.Stats.Costs.Turn(Rules.Prices.TurnPerSixth * Bearing.Apart(facing, Toward(k)) / 60);

            // Behind him he may turn and fire at somebody he was sure of a moment ago.
            if (sure[k] >= n.Alerted && (noticed[k] || Attention(hex, facing, c.Place, awake[k]) > n.RearShare)) return (c, 0, turn);
            if (c.InView && PointedOut(s, _everyone[c.Subject], FieldOf(s.Side), hex, stance, c.Place, c.Stance, awake[k])) return (c, Attention(hex, facing, c.Place, awake[k]) >= 1 ? 0 : Math.Max(1, turn), turn);
            var each = Gain(k, hex, 1, 1);
            return (c, Math.Max(Math.Max(1, turn), each <= 0 ? int.MaxValue / 2 : (int)Math.Ceiling(Math.Min(10000, (n.Alerted - sure[k]) / each))), turn);
        }).ToList();

        double Toward(int k) => Bearing.Of(steps[^1].Hex, contacts[k].Place) ?? steps[^1].Facing;

        int? Newcomer()
        {
            if (s.Alertness == Alertness.Relaxed) return null;
            var inSight = Enumerable.Range(0, contacts.Count).Where(k => seen[k] && FieldOf(s.Side).Exposure(steps[^1].Hex, stance, contacts[k].Place, contacts[k].Stance) >= n.LeastExposure).Take(2).ToList();
            return inSight.Count == 1 && !had[inSight[0]] ? inSight[0] : null;
        }

        double Gain(int k, Hex from, int ticks, double attention)
        {
            var c = contacts[k];
            var metres = Metres(from, c.Place);
            var gain = n.Worth(ticks, FieldOf(s.Side).Exposure(from, stance, c.Place, c.Stance), metres, attention, n.Of(c.Stance, false), awake[k], s.Stats.Perception);
            return LooksOutOfLight(from, c.Place, metres) ? gain * n.LitRoom : gain;
        }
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

    /// <summary>A known opponent who would be sure of somebody by a step of his way, and how awake he is taken to be.</summary>
    private readonly record struct Spotted(Contact By, Alertness Awake, int AtStep, bool IfLooking);

    /// <summary>
    /// Of those who would make him out on his way, the ones who are up and looking and would then have a shot at him before he is through. Whether any
    /// of them has settled down to wait for just that, nobody on this side can know, and so it is not said.
    /// </summary>
    private IReadOnlyList<Threat> FiredAtBy(Soldier s, IReadOnlyList<PathStep> steps, Stance stance, List<Spotted> spotted)
    {
        var threats = new List<Threat>();
        foreach (var (by, awake, first, ifLooking) in spotted)
        {
            if (awake < Alertness.Alert || CertainOf(by, s)) continue;

            var onTheWay = 0.0;
            for (var i = first; i < steps.Count; i++) onTheWay = Math.Max(onTheWay, HisShot(by, steps[i].Hex, stance, moving: true).Chance);
            var (there, stopper, _) = HisShot(by, steps[^1].Hex, stance, moving: false);
            if (onTheWay > 0) threats.Add(new Threat(by.Subject, there, onTheWay, stopper, by.InView, by.RoundsOld) { IfLooking = ifLooking });
        }

        return threats.OrderByDescending(t => t.OnTheWay).ThenBy(t => t.Enemy).ToList();
    }

    // ---- doors ----

    /// <summary>In which round one of the squad last saw into the room behind a door, on either side of it.</summary>
    private readonly Dictionary<(string Door, Hex Beyond), int> _lookedIn = new();

    /// <summary>What a door would lay open if he opened it from where he would be standing: only what his side knows, and where it has not looked.</summary>
    private DoorPlan DoorFrom(Soldier s, string id, Hex from, Stance stance)
    {
        var field = FieldOf(s.Side);
        var lines = new List<Threat>();
        foreach (var contact in Contacts(s.Side).Where(c => c.Rung >= Rung.Searching).Concat(Remembered(s.Side)))
        {
            if (field.Exposure(contact.Place, contact.Stance, from, stance) >= Rules.Noticing.LeastExposure) continue;
            var (chance, stopper, sees) = HisShot(contact, from, moving: false, field.LookThrough(id, contact.Place, contact.Stance, from, stance));
            if (sees) lines.Add(new Threat(contact.Subject, chance, 0, stopper, contact.InView, contact.RoundsOld));
        }

        // The guards know their own rooms.
        var feet = Field.Stand(from).Plan;
        var beyond = RoomsBy(Site.Doors.First(d => d.Id == id)).Where(h => Field.Stand(h).Plan.DistanceTo(feet) > Field.MiddleOf(id).DistanceTo(feet)).ToList();
        var unseen = s.Side == Side.Player && beyond.Any(room => !LookedIn(id, room));
        return new DoorPlan(id, lines.OrderByDescending(t => t.Chance).ThenBy(t => t.Enemy).ToList(), unseen);
    }

    private bool LookedIn(string id, Hex room)
        => (_lookedIn.TryGetValue((id, room), out var round) && round == Round) || Squad.Any(o => o.InPlay && SeesInto(o, room));

    private bool SeesInto(Soldier o, Hex room)
        => Metres(o.Hex, room) <= Rules.Noticing.OpeningMetres && Attention(o, room) > Rules.Noticing.RearShare
           && FieldOf(o.Side).Exposure(o.Hex, o.Stance, room, Stance.Standing) >= Rules.Noticing.PointedOutExposure;

    /// <summary>One of the squad looks about him: the rooms he can see into, behind whatever doors, have been looked into this round.</summary>
    private void LookIntoRooms(Soldier observer)
    {
        if (observer.Side != Side.Player || !observer.InPlay) return;
        foreach (var door in Site.Doors)
            foreach (var room in RoomsBy(door))
                if (!(_lookedIn.TryGetValue((door.Id, room), out var round) && round == Round) && SeesInto(observer, room)) _lookedIn[(door.Id, room)] = Round;
    }

    /// <summary>The hexes just inside a door on either side of it, where there is an inside.</summary>
    private IReadOnlyList<Hex> RoomsBy(Door door)
    {
        if (_rooms.TryGetValue(door.Id, out var known)) return known;
        var middle = Field.MiddleOf(door.Id);
        double dx = door.B.Z - door.A.Z, dz = door.A.X - door.B.X;
        var sides = new[] { new Point(middle.X + dx, middle.Z + dz), new Point(middle.X - dx, middle.Z - dz) };
        return _rooms[door.Id] = sides.Select(p => Field.Nearest(Field.Beyond(door.Id, p, Rules.Noticing.BeyondDoor))).OfType<Hex>().Where(h => Field.BuildingAt(h) is not null).ToList();
    }

    private readonly Dictionary<string, IReadOnlyList<Hex>> _rooms = new();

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
        => HisShot(contact, hex, moving, FieldOf(_everyone[contact.Observer].Side).LookAt(contact.Place, contact.Stance, hex, stance));

    private (double Chance, Stopper StoppedBy, bool Sees) HisShot(Contact contact, Hex hex, bool moving, Look look)
    {
        // Until he has been recognised he is taken to carry what most of them carry.
        var weapon = contact.Identified ? _everyone[contact.Subject].Weapon : Armoury.GuardRifle;
        var chance = HitChance(weapon, Metres(contact.Place, hex), look.For(weapon.Family), weapon.Mode("Standard") ?? weapon.Modes[0], 10, contact.Stance, 1, moving);
        return (chance, look.StoppedBy(weapon.Family), look.Eyes >= Rules.Noticing.LeastExposure);
    }
}
