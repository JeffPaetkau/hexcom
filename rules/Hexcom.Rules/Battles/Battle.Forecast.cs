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
        if (!plan.Allowed || Active is not { } s) return plan;
        int? at = order switch { FireOrder fire => fire.Target, KnifeOrder knife => knife.Target, _ => null };
        return plan with { Threats = ThreatsTo(s, plan), InTime = at is { } him && InViewOf(s.Side, _everyone[him]) && TimeToStop(_everyone[him]) is { } left ? plan.Cost <= left : null };
    }

    /// <summary>
    /// The best few shots at known opponents he would have from the end of a way, with the points he would have left. Those he could really take
    /// come first, and of those the ones at somebody who is certainly there: what the others see is no use to him until he has made the man out with his own eyes.
    /// </summary>
    private IReadOnlyList<ShotAfter> ShotsAfter(Soldier s, IReadOnlyList<PathStep> steps, MoveOrder move, Stance stance, out double facing)
    {
        facing = steps[^1].Facing;
        var field = FieldOf(s.Side);
        var (hex, points) = (steps[^1].Where, s.Ap - steps[^1].Tick);
        var contacts = Contacts(s.Side).Where(c => c.Rung >= Rung.Searching).OrderBy(c => c.Subject).ToList();
        if (contacts.All(c => LookThere(c).Eyes < Rules.Noticing.LeastExposure)) return Array.Empty<ShotAfter>();

        var shots = new List<(ShotAfter Shot, double Worth)>();
        foreach (var (contact, find, turn, about) in MadeOut(s, steps, move, stance, contacts, out facing))
        {
            if (LookThere(contact).Eyes < Rules.Noticing.LeastExposure) continue;

            var target = _everyone[contact.Subject];
            var modes = s.Weapon.Modes.Where(m => s.Stats.Costs.Shot(m.Ap) <= points - Math.Max(find, about)).ToList();
            var affordable = modes.Count > 0;
            if (!affordable) modes.Add(s.Weapon.Modes.MinBy(m => m.Ap)!);
            var best = modes.Select(m => Shot(field, s, hex, stance, target, contact.Place, contact.Stance, m, targetLeans: Leans(contact, hex), winded: move.Gait == Gait.Run || s.Winded)).MaxBy(p => p.ExpectedDamage)!;

            var refusal = ShotRefusal(best) ?? (find > 0 ? "He will not have picked him out yet" : WeaponRefusal(s, best.Mode));
            shots.Add((new ShotAfter(contact.Subject, best.Mode, best.Chance, best.DownChance, affordable, turn, best.StoppedBy, contact.RoundsOld, refusal, find, contact.InView) { Leaning = best.LeansTo is not null, Behind = best.Behind, Flanked = best.Flanked }, best.ExpectedDamage));
        }

        return shots.OrderByDescending(x => x.Shot.Refusal is null && x.Shot.Affordable).ThenByDescending(x => x.Shot.InView).ThenByDescending(x => x.Worth).ThenBy(x => x.Shot.Enemy)
            .Take(Rules.Shooting.ShotsForecast).Select(x => x.Shot).ToList();

        Look LookThere(Contact c) => field.LookAt(hex, stance, c.Place, c.Stance, eyeLeans: true, Leans(c, hex));
    }

    /// <summary>Why a shot cannot get there, whoever sees him.</summary>
    private static string? ShotRefusal(ShotPlan shot)
        => shot.Range > shot.Weapon.Range ? "Out of range"
            : shot.Exposure > 0 ? null
            : shot.StoppedBy == Stopper.EnergyFence ? "The energy fence stops it" : "Something is in the way";

    /// <summary>
    /// How many points he would still have to spend on facing each of these at the end of a way before he could shoot at him: none if he will have
    /// made him out by then. About is what a shot at him costs besides, if he is behind him. With it, what turning to him would cost, which is nothing if he will end the move facing him anyway. It is the sum <see cref="Look"/> does at every step, and then <see cref="PickOut"/>, if they stay where they are.
    /// </summary>
    private List<(Contact Contact, int Find, int Turn, int About)> MadeOut(Soldier s, IReadOnlyList<PathStep> steps, MoveOrder move, Stance stance, IReadOnlyList<Contact> contacts, out double ends)
    {
        var n = Rules.Noticing;
        // Making one of them out wakes him for the rest, but only if it is certain that the man is there to be made out.
        var awake = contacts.Select(_ => s.Alertness).ToArray();
        var sure = contacts.Select(c => _tracks[s.Id, c.Subject].Certainty).ToArray();
        var noticed = contacts.Select(c => _tracks[s.Id, c.Subject] is var t && (t.InView || t.Confirmed >= Round - 1 && t.Place == c.Place)).ToArray();

        // Whom he has had in view so far, and the one he will turn to at the end if there is such a one. Somebody who may have gone from where he was
        // last seen may or may not be the one he turns to, and then a shot is promised only if he has it whichever way he ends up facing.
        var had = contacts.Select(c => _tracks[s.Id, c.Subject].InView).ToArray();
        var seen = had.ToArray();
        int? turnsTo = null;
        var last = steps[^1];
        for (var i = 1; i < steps.Count; i++)
        {
            var ways = i < steps.Count - 1 ? null : MayFace();
            for (var k = 0; k < contacts.Count; k++)
            {
                var at = contacts[k].Place;
                var attention = Attention(steps[i].Where, steps[i].Facing, at, awake[k]);
                if (turnsTo == k) attention = 1;
                else if (ways is not null) attention = Math.Min(attention, ways.Min(way => Attention(last.Where, way, at, awake[k])));
                var gain = Gain(k, steps[i].Where, steps[i].Tick - steps[i - 1].Tick, attention);
                if (move.Gait == Gait.Run && attention < 1) gain *= Rules.Paces.SidesWhileRunning;
                if (gain <= 0.01) continue;
                sure[k] = s.Dozing && _tracks[s.Id, contacts[k].Subject].New ? Believed(sure[k], gain, Metres(steps[i].Where, at), attention) : n.Sum(sure[k], gain, attention, awake[k]);
                noticed[k] |= !n.OnlyStirs(attention, awake[k]);
                var wakes = sure[k] >= n.Alerted ? Alertness.Combat : sure[k] >= n.Searching ? Alertness.Alert : sure[k] >= n.Suspicious ? Alertness.Wary : Alertness.Relaxed;
                for (var j = 0; j < contacts.Count; j++)
                    if (wakes > awake[j] && (j == k || contacts[k].InView)) awake[j] = wakes;
                seen[k] |= sure[k] >= n.Alerted && attention > n.RearShare;
            }
        }

        var may = MayFace();
        var facing = ends = turnsTo is { } newcomer ? Toward(newcomer) : last.Facing;

        return contacts.Select((c, k) =>
        {
            var turn = turnsTo == k ? 0 : s.Stats.Costs.Turn(Rules.Prices.TurnPerSixth * Bearing.Apart(facing, Toward(k)) / 60);

            return (c, may.Max(way => ToFind(c, k, Attention(last.Where, way, c.Place, awake[k]), turn)), turn, may.Max(way => TurnToShoot(s, last.Where, way, c.Place, awake[k])));
        }).ToList();

        int ToFind(Contact c, int k, double looks, int turn)
        {
            // Behind him he may turn and fire at somebody he was sure of a moment ago.
            if (sure[k] >= n.Alerted && (noticed[k] || looks > n.RearShare && Shown(k, last.Where, looks) >= n.LeastExposure)) return 0;
            if (c.InView && PointedOut(s, _everyone[c.Subject], FieldOf(s.Side), last.Where, stance, c.Place, c.Stance, Leans(c, last.Where), awake[k])) return looks >= 1 || looks > n.RearShare && Shown(k, last.Where, looks) >= n.PointedOutExposure ? 0 : Math.Max(1, turn);
            var each = Gain(k, last.Where, 1, 1);
            return Math.Max(Math.Max(1, turn), each <= 0 ? int.MaxValue / 2 : (int)Math.Ceiling(Math.Min(10000, (n.Alerted - sure[k]) / each)));
        }

        double Toward(int k) => Bearing.Of(last.Where, contacts[k].Place) ?? last.Facing;

        List<double> MayFace()
        {
            if (s.Alertness == Alertness.Relaxed || move.KeepFacing || turnsTo is not null) return new() { turnsTo is { } settled ? Toward(settled) : last.Facing };
            var inSight = Enumerable.Range(0, contacts.Count).Where(k => seen[k] && Shown(k, last.Where, 1) >= n.LeastExposure).ToList();
            if (inSight.Count == 1 && !had[inSight[0]] && contacts[inSight[0]].InView)
            {
                turnsTo = inSight[0];
                return new() { Toward(inSight[0]) };
            }

            return inSight.Where(k => !had[k] && inSight.All(o => o == k || !contacts[o].InView)).Select(Toward).Prepend(last.Facing).ToList();
        }

        // He leans that way only if he attends to it, and is awake.
        double Shown(int k, Where from, double attention)
            => FieldOf(s.Side).Exposure(from, stance, contacts[k].Place, contacts[k].Stance, attention >= 1 && awake[k] >= Alertness.Alert, Leans(contacts[k], from));

        double Gain(int k, Where from, int ticks, double attention)
        {
            var c = contacts[k];
            var metres = Metres(from, c.Place);
            var gain = n.Worth(ticks, Shown(k, from, attention), metres, attention, n.Of(c.Stance, false), awake[k], s.Stats.Perception);
            return LooksOutOfLight(from, c.Place, metres) ? gain * n.LitRoom : gain;
        }
    }

    /// <summary>Those certain of him, as far as his side can tell, who could shoot him where the order leaves him or on his way there.</summary>
    private IReadOnlyList<Threat> ThreatsTo(Soldier s, OrderPlan plan)
    {
        var steps = plan.Move?.Steps;
        var hex = steps is { Count: > 0 } ? steps[^1].Where : s.Where;
        var stance = plan.Move is { } move ? StanceOf(move.Gait) : plan.Order is StanceOrder change ? change.Stance : s.Stance;

        // Somebody certain of him looks where he is. He himself puts his head out only the way he faces.
        double Facing(int i) => i < steps!.Count - 1 ? steps[i].Facing : plan.Move!.EndFacing;
        var faces = steps is { Count: > 0 } ? Facing(steps.Count - 1) : plan.TurnsTo is { } to ? to : plan.Order is TurnOrder turn ? turn.Bearing : plan.Order is FireOrder { Target: var at } ? Bearing.Of(s.Where, Of(s, _everyone[at]).Place) ?? s.Facing : s.Facing;
        List<Threat>? threats = null;
        foreach (var contact in Contacts(s.Side))
        {
            if (contact.Rung < Rung.Searching || !CertainOf(contact, s)) continue;

            var ours = Leans(s.Alertness, faces, hex, contact.Place);
            var (there, stopper, sees) = HisShot(contact, hex, stance, moving: false, ours);
            var onTheWay = stance == s.Stance || steps is not null ? 0.0 : HisShot(contact, hex, s.Stance, moving: false, ours).Chance;
            for (var i = 1; steps is not null && i < steps.Count; i++) onTheWay = Math.Max(onTheWay, HisShot(contact, steps[i].Where, stance, moving: true, Leans(s.Alertness, Facing(i), steps[i].Where, contact.Place)).Chance);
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
            for (var i = first; i < steps.Count; i++) onTheWay = Math.Max(onTheWay, HisShot(by, steps[i].Where, stance, moving: true, Leans(s.Alertness, steps[i].Facing, steps[i].Where, by.Place)).Chance);
            var (there, stopper, _) = HisShot(by, steps[^1].Where, stance, moving: false, Leans(s.Alertness, steps[^1].Facing, steps[^1].Where, by.Place));
            if (onTheWay > 0) threats.Add(new Threat(by.Subject, there, onTheWay, stopper, by.InView, by.RoundsOld) { IfLooking = ifLooking });
        }

        return threats.OrderByDescending(t => t.OnTheWay).ThenBy(t => t.Enemy).ToList();
    }

    // ---- doors ----

    /// <summary>In which round one of the squad last saw into the room behind a door, on either side of it.</summary>
    private readonly Dictionary<(string Door, Hex Beyond), int> _lookedIn = new();

    /// <summary>What a door would lay open if he opened it from where he would be standing: only what his side knows, and where it has not looked.</summary>
    private DoorPlan DoorFrom(Soldier s, string id, Where from, Stance stance)
    {
        var field = FieldOf(s.Side);
        var lines = new List<Threat>();
        foreach (var contact in Contacts(s.Side).Where(c => c.Rung >= Rung.Searching).Concat(Remembered(s.Side)))
        {
            var (his, ours) = (WouldLean(contact), s.Alertness >= Alertness.Alert);
            if (field.Exposure(contact.Place, contact.Stance, from, stance, his, ours) >= Rules.Noticing.LeastExposure) continue;
            var look = field.LookThrough(id, contact.Place, contact.Stance, from, stance, his, ours);
            if (look.Eyes < Rules.Noticing.LeastExposure) continue;

            // The door is no cover any more once it is open.
            var (chance, stopper, sees) = field.Suppose(id, true, () => HisShot(contact, from, stance, moving: false, look));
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

    private bool SeesInto(Soldier o, Where room)
        => Metres(o.Where, room) <= Rules.Noticing.OpeningMetres && Attention(o, room) > Rules.Noticing.RearShare
           && Sees(FieldOf(o.Side), o, room, Stance.Standing) >= Rules.Noticing.PointedOutExposure;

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

    /// <summary>About what a standard shot of a known opponent's would have at somebody in a hex, and what stops it. He leans for it if he must.</summary>
    /// <param name="leans">The one in the hex would put his head out to look at him.</param>
    internal (double Chance, Stopper StoppedBy, bool Sees) HisShot(Contact contact, Where hex, Stance stance, bool moving, bool leans)
        => HisShot(contact, hex, stance, moving, FieldOf(_everyone[contact.Observer].Side).LookAt(contact.Place, contact.Stance, hex, stance, eyeLeans: true, leans));

    /// <summary>What most of a side carry, which is what a stranger is taken to have in his hands. If no two of them have the same it is a plain rifle.</summary>
    internal Firearm UsualWeapon(Side side)
        => _usual[(int)side] ??= _everyone.Where(s => s.Side == side).GroupBy(s => s.Main).Where(g => g.Count() > 1).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault() ?? Armoury.GuardRifle;

    private readonly Firearm?[] _usual = new Firearm?[2];

    internal (double Chance, Stopper StoppedBy, bool Sees) HisShot(Contact contact, Where hex, Stance stance, bool moving, Look look)
    {
        // Until he has been recognised he is taken to carry what most of them carry.
        var weapon = contact.Identified ? _everyone[contact.Subject].Main : UsualWeapon(_everyone[contact.Subject].Side);
        var chance = FirstRound(FieldOf(_everyone[contact.Observer].Side), weapon, weapon.Mode("Standard") ?? weapon.Modes[0], 10, contact.Place, hex, stance, look, Metres(contact.Place, hex), moving: moving);
        return (chance, look.StoppedBy(weapon.Family), look.Eyes >= Rules.Noticing.LeastExposure);
    }
}
