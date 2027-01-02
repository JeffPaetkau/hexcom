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
        return plan with { Threats = ThreatsTo(s, plan), Back = plan.Order is FireOrder or KnifeOrder or ThrowOrder or ThrowInOrder or DoorOrder or LeanOrder ? BackFrom(s, plan) : plan.Back,  InTime = at is { } him && InViewOf(s.Side, _everyone[him]) && TimeToStop(_everyone[him]) is { } left ? plan.Cost <= left : null };
    }

    /// <summary>
    /// The best few shots at known opponents he would have from the end of a way, with the points he would have left. Those he could really take
    /// come first, and of those the ones at somebody who is certainly there.
    /// </summary>
    private IReadOnlyList<ShotAfter> ShotsAfter(Soldier s, IReadOnlyList<PathStep> steps, MoveOrder move, Stance stance, IReadOnlyList<Witness> witnesses)
    {
        var field = FieldOf(s.Side);
        var (hex, points) = (steps[^1].Where, s.Ap - steps[^1].Tick);
        var shots = new List<(ShotAfter Shot, double Worth)>();
        foreach (var contact in (s.Side == Side.Player ? Contacts(s.Side) : ContactsOf(s)).Where(c => c.Rung >= Rung.Searching).OrderBy(c => c.Subject))
        {
            if (field.LookAt(hex, stance, contact.Place, contact.Stance, eyeLeans: true, Leans(contact)).Eyes < Rules.Noticing.LeastExposure) continue;

            var target = _everyone[contact.Subject];
            var modes = s.Weapon.Modes.Where(m => !(m.Careful && (s.Ran || move.Gait == Gait.Run)) && s.Stats.Costs.Shot(m.Ap) <= points).ToList();
            var affordable = modes.Count > 0;
            if (!affordable) modes.Add(s.Weapon.Modes.MinBy(m => m.Ap)!);

            // Who suspects nothing has no cover, unless he will have made something of the one who comes before he is there.
            var made = witnesses.FirstOrDefault(w => w.Enemy == contact.Subject);
            OffGuard Off(FireMode mode) => OffHisGuard(contact, s, s.Stats.Costs.Shot(mode.Ap)) switch
            {
                OffGuard.No => OffGuard.No,
                _ when made is { After: >= Rung.Alerted } => OffGuard.No,
                _ when made is not null => OffGuard.Unready,
                var off => off,
            };
            var best = modes.Select(m => Shot(field, s, hex, stance, target, contact.Place, contact.Stance, m, targetLeans: Leans(contact), off: Off(m))).MaxBy(p => p.ExpectedDamage)!;
            var refusal = ShotRefusal(best) ?? WeaponRefusal(s, best.Mode);
            shots.Add((new ShotAfter(contact.Subject, best.Mode, best.Chance, best.DownChance, affordable, best.StoppedBy, contact.RoundsOld, refusal, s.Side == Side.Player ? SeenNow(contact) : contact.InView) { Leaning = best.LeansTo is not null, Behind = best.Behind, Flanked = best.Flanked }, best.ExpectedDamage));
        }

        return shots.OrderByDescending(x => x.Shot.Refusal is null && x.Shot.Affordable).ThenByDescending(x => x.Shot.InView).ThenByDescending(x => x.Worth).ThenBy(x => x.Shot.Enemy)
            .Take(Rules.Shooting.ShotsForecast).Select(x => x.Shot).ToList();
    }

    /// <summary>Why a shot cannot get there, whoever sees him.</summary>
    private static string? ShotRefusal(ShotPlan shot)
        => shot.Range > shot.Weapon.Range ? "Out of range"
            : shot.Exposure > 0 ? null
            : shot.StoppedBy == Stopper.EnergyFence ? "The energy fence stops it" : "Something is in the way";

    /// <summary>Those certain of him, as far as his side can tell, who could shoot him where the order leaves him or on his way there.</summary>
    private IReadOnlyList<Threat> ThreatsTo(Soldier s, OrderPlan plan)
    {
        var steps = plan.Move?.Steps;
        var hex = steps is { Count: > 0 } ? steps[^1].Where : s.Where;
        var stance = plan.Move is { } move ? StanceOf(move.Gait) : plan.Order is StanceOrder change ? change.Stance : s.Stance;

        List<Threat>? threats = null;
        foreach (var contact in Contacts(s.Side))
        {
            if (contact.Rung < Rung.Searching || !Threatens(contact, s)) continue;

            var ours = Leans(s);
            var (there, stopper, sees) = HisShot(contact, hex, stance, goes: null, ours);
            var onTheWay = stance == s.Stance || steps is not null ? 0.0 : HisShot(contact, hex, s.Stance, goes: null, ours).Chance;
            for (var i = 1; steps is not null && i < steps.Count; i++) onTheWay = Math.Max(onTheWay, HisShot(contact, steps[i].Where, stance, plan.Move!.Gait, ours).Chance);
            if (there <= 0 && onTheWay <= 0 && !sees) continue;
            (threats ??= new()).Add(new Threat(contact.Subject, there, onTheWay, stopper, contact.InView, contact.RoundsOld));
        }

        return threats is null ? Array.Empty<Threat>() : threats.OrderByDescending(t => Math.Max(t.Chance, t.OnTheWay)).ThenBy(t => t.Enemy).ToList();
    }

    /// <summary>
    /// Of those who would make him out on his way, the ones who are up and looking and would then have a shot at him before he is through. Whether any
    /// of them has settled down to wait for just that, nobody on this side can know, and so it is not said.
    /// </summary>
    private IReadOnlyList<Threat> FiredAtBy(Soldier s, IReadOnlyList<PathStep> steps, Gait gait, Stance stance, List<Spotted> spotted)
    {
        var threats = new List<Threat>();
        foreach (var (by, awake, first, ifLooking) in spotted)
        {
            if (awake < Alertness.Alert || Threatens(by, s)) continue;

            var onTheWay = 0.0;
            for (var i = first; i < steps.Count; i++) onTheWay = Math.Max(onTheWay, HisShot(by, steps[i].Where, stance, gait, Leans(s)).Chance);
            var (there, stopper, _) = HisShot(by, steps[^1].Where, stance, goes: null, Leans(s));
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
        foreach (var contact in Contacts(s.Side).Where(c => c.Rung >= Rung.Searching))
        {
            var (his, ours) = (WouldLean(contact), Leans(s));
            if (field.Exposure(contact.Place, contact.Stance, from, stance, his, ours) >= Rules.Noticing.LeastExposure) continue;
            var look = field.LookThrough(id, contact.Place, contact.Stance, from, stance, his, ours);
            if (look.Eyes < Rules.Noticing.LeastExposure) continue;

            // The door is no cover any more once it is open.
            var (chance, stopper, sees) = field.Suppose(id, true, () => HisShot(contact, from, stance, goes: null, look));
            if (sees) lines.Add(new Threat(contact.Subject, chance, 0, stopper, contact.InView, contact.RoundsOld));
        }

        // The guards know their own rooms.
        var feet = Field.Stand(from).Plan;
        var beyond = RoomsBy(Site.Doors.First(d => d.Id == id)).Where(h => Field.Stand(h).Plan.DistanceTo(feet) > Field.MiddleOf(id).DistanceTo(feet)).ToList();
        var unseen = s.Side == Side.Player && beyond.Any(room => !LookedIn(id, room));
        return new DoorPlan(id, lines.OrderByDescending(t => t.Chance).ThenBy(t => t.Enemy).ToList(), unseen) { Gas = GasBehindDoor(s, id, from) };
    }

    private bool LookedIn(string id, Hex room)
        => (_lookedIn.TryGetValue((id, room), out var round) && StillHolds(round)) || Squad.Any(o => o.InPlay && (o.Hex == room || SeesInto(o, room)));

    private bool SeesInto(Soldier o, Where room)
        => Metres(o.Where, room) <= Rules.Noticing.OpeningMetres && Attention(o, room) > Rules.Noticing.RearShare
           && Sees(FieldOf(o.Side), o, room, Stance.Standing) >= Rules.Noticing.RoomExposure;

    /// <summary>One of the squad looks about him: the rooms he can see into, behind whatever doors, have been looked into this round.</summary>
    private void LookIntoRooms(Soldier observer)
    {
        if (observer.Side != Side.Player || !observer.InPlay) return;
        _lookedFrom[(observer.Where, observer.Stance)] = Round;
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

    /// <summary>He would fire at this one if he saw him: he is alerted, as far as can be told, or has just fired at him.</summary>
    private bool Threatens(Contact contact, Soldier of)
        => _everyone[contact.Subject].Side == Side.Player || MindOf(contact).Alertness == Alertness.Combat
           || _firedAt.TryGetValue((contact.Subject, of.Id), out var round) && Round - round <= Rules.Noticing.CombatCools;

    /// <summary>About what a standard shot of a known opponent's would have at somebody in a hex, and what stops it. He leans for it if he must.</summary>
    /// <param name="leans">The one in the hex would put his head out to look at him.</param>
    internal (double Chance, Stopper StoppedBy, bool Sees) HisShot(Contact contact, Where hex, Stance stance, Gait? goes, bool leans)
        => HisShot(contact, hex, stance, goes, FieldOf(_everyone[contact.Observer].Side).LookAt(contact.Place, contact.Stance, hex, stance, eyeLeans: true, leans));

    /// <summary>What most of a side carry, which is what a stranger is taken to have in his hands. If no two of them have the same it is a plain rifle.</summary>
    internal Firearm UsualWeapon(Side side)
        => _usual[(int)side] ??= _everyone.Where(s => s.Side == side).GroupBy(s => s.Main).Where(g => g.Count() > 1).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault() ?? Armoury.GuardRifle;

    private readonly Firearm?[] _usual = new Firearm?[2];

    internal (double Chance, Stopper StoppedBy, bool Sees) HisShot(Contact contact, Where hex, Stance stance, Gait? goes, Look look)
    {
        // Until he has been recognised he is taken to carry what most of them carry.
        var weapon = contact.Identified ? _everyone[contact.Subject].Main : UsualWeapon(_everyone[contact.Subject].Side);
        if (_everyone[contact.Subject].Side == Side.Hostile && Metres(contact.Place, hex) > Rules.Noticing.FarthestMetres) return (0, Stopper.None, false);
        // A pane takes the first round, so through one he fires a burst if he has it.
        var mode = (look.Glass ? weapon.Modes.FirstOrDefault(m => m.Rounds > 1) : null) ?? weapon.Mode("Standard") ?? weapon.Modes[0];
        var chance = FirstRound(FieldOf(_everyone[contact.Observer].Side), weapon, mode, 10, contact.Place, hex, stance, look, Metres(contact.Place, hex), goes: goes);
        return (chance, look.StoppedBy(weapon.Family), look.Eyes >= Rules.Noticing.LeastExposure);
    }
}
