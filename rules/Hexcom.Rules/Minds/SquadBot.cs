using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Minds;

/// <summary>One way of going about the raid: points to pass on the way to the core.</summary>
public sealed record Approach(string Name, IReadOnlyList<Point> Via)
{
    /// <summary>The four ways into the relay station.</summary>
    public static readonly IReadOnlyList<Approach> Outpost = new[]
    {
        new Approach("gate", new Point[] { new(-21, 34), new(-9, 35.5), new(4.5, 28), new(3, 15) }),
        new Approach("gap", new Point[] { new(-37, 12), new(-34.5, -6), new(-28.5, -10.8), new(-17, -8) }),
        new Approach("rear", new Point[] { new(-37, 12), new(-37, -14), new(-24, -33), new(-6, -33) }),
        new Approach("pad", new Point[] { new(-14, 42), new(22, 42.5), new(46, 31), new(53, 8), new(41, -1) }),
    };
}

/// <summary>
/// A stand-in for a decent player: goes in low by one of the ways, keeps together, looks before it crosses, opens fire when several of them
/// can, fights from cover, takes the core and gets out. It exists to measure the other side by, not to be beaten.
/// </summary>
public sealed class SquadBot : IMind
{
    private static readonly MindModel Skill = new() { Mistake = 1.5, Caution = 1.0, PoorShot = 0.2, TaskPull = 0.4 };

    private readonly Approach? _approach;
    private readonly int _seed;
    private Lay? _lay;
    private Fighter _fighter = null!;
    private Mover _mover = null!;
    private List<Hex> _way = new();
    private int _leg;
    private bool _loud;
    private int _heardTo;
    private readonly Dictionary<int, (int Round, int Moves, int Orders, HashSet<int> Futile)> _turns = new();
    private readonly bool _rash;

    /// <param name="rash">Runs in upright by the shortest way and shoots at whatever it sees: the player the enemy should punish.</param>
    public SquadBot(int seed = 1, Approach? approach = null, bool rash = false) => (_seed, _approach, _rash) = (seed, approach, rash);

    public Trace Trace { get; } = new();

    public string Plan => _approach?.Name ?? "";

    private void Wake(SideView view)
    {
        if (_lay is not null) return;
        _lay = new Lay(view.Field);
        _fighter = new Fighter(_lay, Skill);
        _mover = new Mover(_lay, _fighter);
        _way = (_approach?.Via ?? Array.Empty<Point>()).Select(p => _lay.Near(p)).Where(h => h is not null).Select(h => h!.Value).ToList();
    }

    public Order Decide(SideView view, Soldier me)
    {
        Wake(view);
        if (!_turns.TryGetValue(me.Id, out var turn) || turn.Round != view.Round) turn = (view.Round, 0, 0, new HashSet<int>());
        turn.Orders++;
        _turns[me.Id] = turn;
        if (turn.Orders > 12) return new EndTurnOrder();
        Hear(view);
        var (order, why) = Next(view, me, ref turn);
        _turns[me.Id] = turn;
        Trace.Think(view, me, _loud ? "Loud" : "Quiet", order, why, "");
        return order;
    }

    public ReactionOption React(SideView view, ReactionOffer offer)
    {
        Wake(view);
        Hear(view);
        var fire = offer.Options.Where(o => o.Action == ReactionAction.Fire && o.Shot is not null).OrderByDescending(o => o.Shot!.ExpectedDamage - o.Cost * 0.03).FirstOrDefault();
        var hold = offer.Options.FirstOrDefault(o => o.Action == ReactionAction.Hold) ?? offer.Suggested;
        var about = view.ContactOn(offer.Subject);
        if (offer.Kind == ReactionKind.Ambush && fire is not null) return fire;
        if (!_loud && about?.Mind.Noticed is null or < Rung.Searching && (fire?.Shot?.DownChance ?? 0) < 0.35) return hold;
        if (fire is not null && fire.Shot!.Chance >= 0.25) return fire;
        return offer.Suggested.Action == ReactionAction.Fire ? hold : offer.Suggested;
    }

    /// <summary>Once anybody has shot, or has been plainly seen, there is nothing left to be quiet about.</summary>
    private void Hear(SideView view)
    {
        var upTo = view.LogLength;
        foreach (var e in view.EventsFrom(_heardTo))
            if (e is ShotFired or ShotGlimpsed or AlarmRaised or Hurt) _loud = true;
        if (view.Contacts.Any(c => c.InView && c.Mind.Noticed >= Rung.Alerted)) _loud = true;
        _heardTo = upTo;
    }

    private (Order, string) Next(SideView view, Soldier me, ref (int Round, int Moves, int Orders, HashSet<int> Futile) turn)
    {
        var squad = view.Own.Where(s => s.InPlay).ToList();
        var mates = squad.Where(s => s.Id != me.Id).ToList();
        var threats = view.Contacts.Select(c =>
        {
            // The bot may use what any of its people see, but he fires only at what he sees himself.
            var t = Threat.From(c);
            var own = view.ContactsOf(me.Id).FirstOrDefault(x => x.Subject == c.Subject);
            return t with { Shootable = own is { InView: true, Rung: >= Rung.Alerted } };
        }).ToList();
        var futile = turn.Futile;
        var mission = view.Mission;

        // Hands on the thing we came for.
        var take = new UseOrder(mission.Core == CoreState.InPlace ? view.Field.Site.Places.FirstOrDefault(p => p.Kind == PlaceKind.Objective)?.Id : null);
        if (mission.Core is CoreState.InPlace or CoreState.Dropped && mission.CoreAt is { } lies && _lay!.Metres(lies, me.Hex) < 2.5 && Can(view, take)) return (take, "takes the core");
        if (Can(view, new LeaveOrder()) && (me.CarriesCore || mission.Core == CoreState.Out || (mission.Core == CoreState.Carried && Reach(mission) is { } c0 && _lay!.Metres(c0, me.Hex) < 6)))
            return (new LeaveOrder(), "gets out");

        var goal = Goal(view, me, squad, threats, out var room, out var pull);
        var flood = _lay!.Flood(goal);

        if (_loud || threats.Any(t => t.Shootable))
        {
            // Nobody has noticed: not worth the noise unless there are enough of us on him, or he is right in the way.
            var quiet = 0.0;
            if (!_loud && !_rash)
            {
                if (Trap(view, me, squad, mates, threats) is { } trap) return trap;
                quiet = 30;
            }

            var close = threats.Where(t => t.Fresh || _lay.Metres(t.At, me.Hex) < 40).ToList();
            if (close.Count > 0 && (_loud || quiet == 0 || turn.Moves == 0))
            {
                var want = new Want(flood, room, _loud ? pull : 0.5, Nerve: _rash ? 0.3 : me.CarriesCore ? 1.0 : 0.35, Quiet: quiet);
                var intent = _fighter.Choose(view, me, close.Where(t => !futile.Contains(t.Id) || !t.Shootable).ToList(), want, mates, unchecked(_seed * 97 + me.Id * 13 + view.Round / 2 * 7), me.Ap, Skill.Mistake);
                if (intent.Target is { } target && (intent.ShootFirst || intent.End == me.Hex) && !futile.Contains(target))
                {
                    if (intent.ShootStance != me.Stance && Can(view, new StanceOrder(intent.ShootStance))) return (new StanceOrder(intent.ShootStance), "ready to shoot");
                    var fire = new FireOrder(target, intent.Mode);
                    if (view.Plan(fire) is { Allowed: true, Shot: { } shot } line && !HostileMind.FriendInTheWay(line) && shot.Chance > (_loud || _rash ? 0.12 : 0.45)) return (fire, $"shoots, {shot.Chance:P0}");
                    futile.Add(target);
                }

                if (intent.End != me.Hex && turn.Moves < 2)
                {
                    turn.Moves++;
                    if (Can(view, new MoveOrder(intent.End))) return (new MoveOrder(intent.End), $"moves up ({intent.Detail})");
                }

                if (Fighter.RoundsReady(me) < me.Weapon.Modes.Max(m => m.Rounds) && Can(view, new ReadyWeaponOrder())) return (new ReadyWeaponOrder(), "reloads");
                return Finish(view, me, close, goal);
            }
        }

        // Nobody about: go on, in bounds, together.
        var strung = mates.Count == 0 ? 0 : mates.Max(m => flood[m.Hex]) / 5 - flood[me.Hex] / 5;
        if (turn.Moves < 1 && (strung < 14 || _rash || me.CarriesCore))
        {
            turn.Moves++;
            var low = !_rash && !me.CarriesCore && InSightOfThem(view, me.Hex.Point());
            var gait = low ? Gait.Crouched : Gait.Walk;
            var spend = _rash ? me.Ap : me.CarriesCore ? me.Ap - 10 : me.Ap - 30;
            var leg = _mover.Covered(view, me, goal, spend, threats, mates, 1.5, gait);
            if (leg is { } l && l != me.Hex && Can(view, new MoveOrder(l, gait))) return (new MoveOrder(l, gait), "goes on");
        }

        return Finish(view, me, threats, goal);
    }

    /// <summary>From the outer rocks inwards somebody might be looking, whether or not we know of him.</summary>
    private static bool InSightOfThem(SideView view, Point p) => view.Field.BuildingAt(p.Hex()) is null && p.X > -42 && p.X < 56;

    private static Hex? Reach(MissionState m) => m.CoreAt;

    private Hex Goal(SideView view, Soldier me, List<Soldier> squad, List<Threat> threats, out double room, out double pull)
    {
        room = 1;
        // Once the alarm has gone there is a clock on it.
        pull = view.Mission.AlarmRaised ? 0.6 : 0.4;
        var mission = view.Mission;
        if (mission.Core is CoreState.Carried or CoreState.Out)
        {
            var carrier = squad.FirstOrDefault(s => s.CarriesCore) ?? me;
            var exit = mission.Exits.Select(e => _lay!.Near(e.At)).Where(h => h is not null).Select(h => h!.Value)
                .OrderBy(h => _lay!.Flood(h)[carrier.Hex] / 5 + threats.Count(t => t.Fresh && _lay!.Metres(t.At, h) < _lay!.Metres(carrier.Hex, h)) * 6).First();
            pull = me.CarriesCore ? 1.1 : 0.7;
            return exit;
        }

        var core = mission.CoreAt is { } c ? _lay!.Near(c.Point(), 3) ?? c : squad[0].Hex;
        while (_leg < _way.Count && squad.Count(s => _lay!.Metres(s.Hex, _way[_leg]) < 8 || _lay.Flood(core)[s.Hex] < _lay.Flood(core)[_way[_leg]]) * (_loud ? 3 : 2) >= squad.Count) _leg++;
        if (_leg < _way.Count)
        {
            room = 4;
            return _way[_leg];
        }

        // One or two go in for it; the others stand where they can see the doors.
        var taker = squad.OrderBy(s => _lay!.Flood(core)[s.Hex] + (s.Role == Role.Marksman ? 100 : 0)).First();
        room = taker == me ? 0.5 : 7;
        pull = taker == me ? 0.9 : 0.5;
        return core;
    }

    private (Order, string) Finish(SideView view, Soldier me, List<Threat> threats, Hex goal)
    {
        if (Fighter.RoundsReady(me) * 2 <= (me.Weapon.Magazine > 0 ? me.Weapon.Magazine : 4) && Can(view, new ReadyWeaponOrder())) return (new ReadyWeaponOrder(), "reloads");
        if (!_rash && me.Stance == Stance.Standing && Can(view, new StanceOrder(Stance.Crouching))) return (new StanceOrder(Stance.Crouching), "gets down");
        var worst = threats.OrderByDescending(t => _fighter.Danger(me.Hex, Stance.Standing, t)).FirstOrDefault();
        var bearing = threats.Count > 0 ? Bearing.Of(me.Hex, worst.At) : Bearing.Of(me.Hex, goal);
        if (_loud && view.Plan(new OverwatchOrder(bearing ?? me.Facing, 90)) is { Allowed: true, BankAfter: >= 25 }) return (new OverwatchOrder(bearing ?? me.Facing, 90), "watches");
        if (_turned != (me.Id, view.Round) && bearing is { } b && Bearing.Apart(b, me.Facing) > 25 && Can(view, new TurnOrder(b))) 
        {
            _turned = (me.Id, view.Round);
            return (new TurnOrder(b), "looks that way");
        }

        return (new EndTurnOrder(), "waits");
    }

    /// <summary>
    /// The way to open a fight: wait until two or more of them have him cold, lie in wait, and all fire on the word of whoever's turn comes
    /// first. Null when it is better to go on creeping.
    /// </summary>
    private (Order, string)? Trap(SideView view, Soldier me, List<Soldier> squad, List<Soldier> mates, List<Threat> threats)
    {
        double Shot(Soldier s, Threat t) => _lay!.Metres(s.Hex, t.At) > 45 || _lay.Field.LookAt(s.Hex, s.Stance, t.At, t.Stance).Glass
            ? 0 : s.Weapon.Modes.Where(m => m.Ap <= 45).Max(m => 1 - Math.Pow(1 - _fighter.Chance(s, s.Hex, s.Stance, t, m), m.Rounds));
        var mine = threats.Where(t => t.Shootable).OrderByDescending(t => squad.Sum(s => Shot(s, t))).ToList();
        if (mine.Count == 0) return null;
        var prey = mine[0];
        var bearing = Bearing.Of(me.Hex, prey.At) ?? me.Facing;
        if (mates.Any(m => m.Held is { Ambush: true } && Shot(m, prey) > 0.35) && Can(view, new SpringAmbushOrder(prey.Id))) return (new SpringAmbushOrder(prey.Id), "gives the word");
        if (squad.Count(s => Shot(s, prey) > 0.45) < 2 || Shot(me, prey) < 0.45 || _waited > 8) return null;
        var lie = new ArmAmbushOrder(bearing, 60);
        if (!Can(view, lie)) return null;
        _waited++;
        return (lie, "lies in wait");
    }

    private int _waited;
    private (int, int) _turned;

    private static bool Can(SideView view, Order order) => view.Plan(order).Allowed;
}
