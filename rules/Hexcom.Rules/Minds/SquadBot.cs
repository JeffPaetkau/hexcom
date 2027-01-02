using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Minds;

/// <summary>One way of going about the raid: points to pass on the way to the core.</summary>
/// <param name="Forced">There is no creeping past whoever watches this way: they have to be dealt with first.</param>
/// <param name="Low">It is only a way in for somebody who keeps down.</param>
public sealed record Approach(string Name, IReadOnlyList<Point> Via, bool Forced = false, bool Low = false)
{
    /// <summary>The four ways into the relay station.</summary>
    public static readonly IReadOnlyList<Approach> Outpost = new[]
    {
        new Approach("gate", new Point[] { new(-9, 35.5), new(4.5, 28), new(3, 15) }, Forced: true),
        new Approach("gap", new Point[] { new(-34.5, -14), new(-28.5, -10.8), new(-17, -8) }),
        new Approach("rear", new Point[] { new(-24, -33), new(-6, -33) }),
        // Down the gully, bending with it, to where it comes out by the pad.
        new Approach("pad", new Point[] { new(47.5, -31), new(43.5, -25.5), new(39, -21.5) }, Low: true),
    };
}

/// <summary>
/// A stand-in for a decent player: goes in low by one of the ways, keeps together, looks before it crosses, opens fire when several of them
/// can, fights from cover, takes the core and gets out. It exists to measure the other side by, not to be beaten.
/// </summary>
public sealed partial class SquadBot : IMind
{
    private static readonly MindModel Skill = new() { Mistake = 1.5, Caution = 1.0, PoorShot = 0.2, TaskPull = 0.4, Eager = 0, Closes = 0.4 };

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
        _fighter = new Fighter(_lay, Skill) { Theirs = view.UsualWeapon };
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
        var moves = turn.Moves;
        var next = Next(view, me, ref turn);
        var (order, why) = IntoRooms(view, me, next);
        // What comes before going in does not count against going in.
        if (!ReferenceEquals(order, next.Item1)) turn.Moves = moves;
        _turns[me.Id] = turn;
        Trace.Think(view, me, _loud ? "Loud" : "Quiet", order, why, "");
        return order;
    }

    public ReactionOption React(SideView view, ReactionOffer offer)
    {
        Wake(view);
        Hear(view);
        var fire = offer.Options.Where(o => o.Action == ReactionAction.Fire && o.Shot is { } s && s.Risk <= RuleBook.Default.Reactions.FriendRisk).OrderByDescending(o => o.Shot!.ExpectedDamage - o.Cost * 0.03).FirstOrDefault();
        var hold = offer.Options.FirstOrDefault(o => o.Action == ReactionAction.Hold) ?? offer.Suggested;
        var about = view.ContactOn(offer.Subject);
        if (offer.Kind == ReactionKind.Interrupt) return (offer.Suggested.Shot?.Chance ?? offer.Suggested.Knife?.Chance ?? 1) >= 0.3 ? offer.Suggested : hold;
        if (offer.Kind == ReactionKind.Ambush && fire is not null) return _loud ? fire : hold;
        if (!_loud && about?.Mind.Awareness != Awareness.Alerted && (fire?.Shot?.DownChance ?? 0) < 0.35) return hold;
        if (fire is not null && fire.Shot!.Chance >= 0.25) return fire;
        return offer.Suggested.Action == ReactionAction.Fire ? hold : offer.Suggested;
    }

    /// <summary>Once anybody has shot, or has been plainly seen, there is nothing left to be quiet about.</summary>
    private void Hear(SideView view)
    {
        var upTo = view.LogLength;
        foreach (var e in view.EventsFrom(_heardTo))
            if (e is ShotFired shot && shot.Weapon != Armoury.QuietPistol.Name || e is ShotGlimpsed or AlarmRaised || e is Hurt hurt && (!hurt.Quietly || view.Own.Any(o => o.Id == hurt.Soldier))) _loud = true;
        _loud |= !view.Hidden;
        _heardTo = upTo;
        if (_loud && _loudSince < 0) _loudSince = view.Round;
    }

    private (Order, string) Next(SideView view, Soldier me, ref (int Round, int Moves, int Orders, HashSet<int> Futile) turn)
    {
        var squad = view.Own.Where(s => s.InPlay).ToList();
        var mates = squad.Where(s => s.Id != me.Id).ToList();
        _mover.Pace = _fighter!.Pace = _rash || (_loud && (view.Mission.Core != CoreState.InPlace || Hurry(view))) ? view.Quickest(me) : Gait.Walk;
        var threats = view.Contacts.Select(c =>
        {
            // The bot may use what any of its people see, but he fires only at what he sees himself.
            var t = Threat.From(c);
            var own = view.ContactsOf(me.Id).FirstOrDefault(x => x.Subject == c.Subject);
            return t with { Shootable = own is { InView: true, Rung: >= Rung.Alerted } };
        }).ToList();
        var futile = turn.Futile;
        var mission = view.Mission;
        if (OutOfGas(view, me) is { } air) return (air, "out of the gas");
        if (!_rash && Quietly(view, me, mates, ref turn) is { } quietly) return quietly;
        if (_loud && me.Drawn && Can(view, new DrawOrder(false))) return (new DrawOrder(false), "the rifle again");

        // Hands on the thing we came for.
        var take = new UseOrder(mission.Core == CoreState.InPlace ? view.Field.Site.Places.FirstOrDefault(p => p.Kind == PlaceKind.Objective)?.Id : null);
        if (mission.Core is CoreState.InPlace or CoreState.Dropped && mission.CoreAt is { } lies && _lay!.Metres(lies, me.Hex) < 5 && InHand(view, take) is { } hands)
        {
            // It is work, and takes all he has: not with somebody before him whom he could shoot, unless it is done with that. And on his knees.
            var done = !hands.FreeNextTurn && hands.WorkLeft is null or 0;
            if (done || _rash) return (hands.Order, "takes the core");
            if (!threats.Any(t => t.Shootable && !futile.Contains(t.Id)))
                return me.Stance == Stance.Standing && Can(view, new StanceOrder(Stance.Crouching)) ? (new StanceOrder(Stance.Crouching), "kneels at the core") : (hands.Order, "works at the core");
        }

        if (Can(view, new LeaveOrder()) && (me.CarriesCore || mission.Core == CoreState.Out || (mission.Core == CoreState.Carried && Reach(mission) is { } c0 && _lay!.Metres(c0, me.Hex) < 6)))
            return (new LeaveOrder(), "gets out");

        var goal = Goal(view, me, squad, threats, out var room, out var pull);
        var flood = _lay!.Flood(goal);

        // Somebody is about and nobody has noticed us: pick the ground to do it from, get everybody onto it, and wait for a good moment.
        if (!_loud && !_rash && _approach?.Forced != false && FromHere(view, me, squad, mates, threats, ref turn) is { } patient) return patient;

        if (_loud || threats.Any(t => t.Shootable))
        {
            // Nobody has noticed: not worth the noise unless there are enough of us on him, or he is right in the way.
            if (!_loud && !_rash)
                if (Trap(view, me, squad, mates, threats) is { } trap) return trap;

            // Whoever is in front waits for one other: nobody goes into a room full of them by himself.
            if (_loud && !_rash && !Hurry(view) && !me.CarriesCore && mates.Count > 0 && mission.Core == CoreState.InPlace && !threats.Any(t => t.Shootable)
                && (mates.Min(m => flood[m.Hex]) - flood[me.Hex]) / 5 > 9) return Finish(view, me, threats, goal);

            var close = threats.Where(t => t.Fresh || _lay.Metres(t.At, me.Hex) < 40).ToList();
            // As long as they are hidden nobody moves up on anybody: he goes on where he is not noticed, below.
            if (close.Count > 0 && (_loud || _rash))
            {
                // One smoke each: for getting out of it hurt, for whoever has the core, or for a run at it with several of them looking.
                if (_loud && !_rash && turn.Moves == 0 && (me.CarriesCore || me.HitPoints * 2 < me.Stats.HitPoints || close.Count(t => t.Fresh && _lay.Exposure(t.At, t.Stance, me.Hex, Stance.Standing) > 0.3) > 1)
                    && Screen.Between(view, _lay, me, close) is { } smoke) return (smoke, "smoke");
                if (_loud && Grenade(view, me, mates, close) is { } bomb) return (bomb, "grenade");
                var want = new Want(flood, room, _loud ? pull : 0.5, Nerve: _rash ? 0.3 : me.CarriesCore ? 1.0 : 0.35);
                var intent = _fighter.Choose(view, me, close.Where(t => !futile.Contains(t.Id) || !t.Shootable).ToList(), want, mates, unchecked(_seed * 97 + me.Id * 13 + view.Round / 2 * 7), me.Ap, Skill.Mistake);
                if (intent.Target is { } target && (intent.ShootFirst || intent.End == me.Hex) && !futile.Contains(target))
                {
                    if (intent.ShootStance != me.Stance && futile.Add(-1 - turn.Moves) && Can(view, new StanceOrder(intent.ShootStance))) return (new StanceOrder(intent.ShootStance), "ready to shoot");
                    var fire = new FireOrder(target, intent.Mode);
                    if (view.Plan(fire) is { Allowed: true, Shot: { } shot } line && !HostileMind.FriendInTheWay(line) && shot.Chance > (_loud || _rash ? 0.12 : 0.45)) return (fire, $"shoots, {shot.Chance:P0}");
                    futile.Add(target);
                }

                if (intent.End != me.Hex && turn.Moves < 2)
                {
                    turn.Moves++;
                    if (_fighter.Go(view, me, intent) is var go && Can(view, go)) return (go, $"moves up ({intent.Detail})");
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
            // In dead ground, with nobody near enough to hear him, he walks. Creeping everywhere takes all night.
            var low = !_rash && !me.CarriesCore && InSightOfThem(view, me.Hex.Point()) && Exposed(view, me, threats);
            low |= !_loud && !_rash && _approach?.Low == true && _leg < _way.Count && InSightOfThem(view, me.Hex.Point());
            var gait = low ? Gait.Crouched : !InSightOfThem(view, me.Hex.Point()) && threats.All(t => _lay.Metres(t.At, me.Hex) > 35) ? view.Quickest(me) : _mover.Pace;
            if (!_loud && !_rash && !me.CarriesCore && gait != Gait.Run)
                return Unnoticed(view, me, goal, me.Ap - 30, threats, mates, "goes on") ?? Finish(view, me, threats, goal);

            var spend = _rash ? me.Ap : me.CarriesCore ? me.Ap - 10 : me.Ap - 30;
            var leg = _mover.Covered(view, me, goal, spend, threats, mates, 1.5, gait);
            if (gait == Gait.Walk && _loud && leg is { } far && _mover.Open(Mover.Way(view, far, gait), threats) > 3) gait = view.Quickest(me);
            if (leg is { } l && l != me.Hex && Can(view, new MoveOrder(l, gait))) return (new MoveOrder(l, gait), "goes on");
        }

        return Finish(view, me, threats, goal);
    }

    /// <summary>One of those we know of could hear him walk, or see him if he looked.</summary>
    private bool Exposed(SideView view, Soldier me, List<Threat> threats)
        => threats.Any(t => _lay!.Metres(t.At, me.Hex) < 10 || (_lay.Metres(t.At, me.Hex) < 50 && _lay.Exposure(t.At, Stance.Standing, me.Hex, Stance.Standing) > 0.1));

    /// <summary>From the outer rocks inwards somebody might be looking, whether or not we know of him.</summary>
    private static bool InSightOfThem(SideView view, Point p) => view.Field.BuildingAt(p.Hex()) is null && p.X > -42 && p.X < 56;

    private static Hex? Reach(MissionState m) => m.CoreAt;

    /// <summary>The relief is three rounds off or less and they have not got what they came for.</summary>
    private bool Hurry(SideView view)
        => !_rash && view.Mission is { Core: CoreState.InPlace, ReliefRound: { } due } && due - view.Round is >= 0 and <= 3 && _loudSince >= 0 && view.Round - _loudSince >= 1;

    /// <summary>At the thing with his hands, or the few steps to where he can be.</summary>
    private static OrderPlan? InHand(SideView view, Order order)
        => view.Plan(order) is { Allowed: true } here ? here : view.Plan(new GoToOrder(order)) is { Allowed: true, First.Cost: < 30 } there ? there : null;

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

        // The clock on the wall says when more of them come, and by which road. He would rather be indoors by then than have them behind him.
        var hurry = Hurry(view);
        if (hurry) pull = 1.1;

        // They come to him first: having picked the ground he stays on it for a couple of rounds and lets them walk into it.
        if (!hurry && _loud && !_rash && _base is not null && view.Round - _loudSince < 3) pull *= 0.3;

        var core = mission.CoreAt is { } c ? _lay!.Near(c.Point(), 3) ?? c : squad[0].Hex;
        while (_leg < _way.Count && squad.Count(s => _lay!.Metres(s.Hex, _way[_leg]) < 8 || _lay.Flood(core)[s.Hex] < _lay.Flood(core)[_way[_leg]]) * (_loud ? 3 : 2) >= squad.Count) _leg++;
        if (_leg < _way.Count)
        {
            room = 4;
            return _way[_leg];
        }

        // One or two go in for it; the others stand where they can see the doors.
        // Two while there is much left to do and nobody to be seen: the second goes on where the first has run out of points.
        var hands = !_rash && mission.WorkLeft > 40 && !threats.Any(t => t.Fresh) ? 2 : 1;
        var takes = squad.OrderBy(s => _lay!.Flood(core)[s.Hex] + (s.Role == Role.Marksman ? 100 : 0)).Take(hands).Contains(me);
        room = takes ? 0.5 : 7;
        pull = Math.Max(takes ? 0.9 : 0.5, hurry ? 0.8 : 0);
        return core;
    }

    private (Order, string) Finish(SideView view, Soldier me, List<Threat> threats, Hex goal)
    {
        if (Fighter.RoundsReady(me) * 2 <= (me.Weapon.Magazine > 0 ? me.Weapon.Magazine : 4) && Can(view, new ReadyWeaponOrder())) return (new ReadyWeaponOrder(), "reloads");
        if (!_rash && me.Stance == Stance.Standing && Can(view, new StanceOrder(Stance.Crouching))) return (new StanceOrder(Stance.Crouching), "gets down");
        var worst = threats.OrderByDescending(t => _fighter.Danger(me.Hex, Stance.Standing, t)).FirstOrDefault();
        var bearing = threats.Count > 0 ? Bearing.Of(me.Hex, worst.At) : Bearing.Of(me.Hex, goal);
        // Somebody who has made something of them is on his way to see what it was.
        var comes = !_rash && view.Contacts.Any(c => c.InView && c.Mind.Awareness == Awareness.Suspicious && _lay!.Metres(c.Place, me.Hex) < 30);
        if ((_loud || comes) && view.Plan(new OverwatchOrder(bearing ?? me.Facing, 90)) is { Allowed: true, BankAfter: >= 25 }) return (new OverwatchOrder(bearing ?? me.Facing, 90), "watches");
        return (new EndTurnOrder(), "waits");
    }

    /// <summary>
    /// The way to open a fight: wait until two or more of them have him cold, lie in wait, and all fire on the word of whoever's turn comes
    /// first. Null when it is better to go on creeping.
    /// </summary>
    private (Order, string)? Trap(SideView view, Soldier me, List<Soldier> squad, List<Soldier> mates, List<Threat> threats)
    {
        double Shot(Soldier s, Threat t) => _lay!.Metres(s.Hex, t.At) > 45 || _lay.Field.LookAt(s.Hex, s.Stance, t.At, t.Stance).Glass
            ? 0 : s.Weapon.Modes.Where(m => m.Ap <= 45).Max(m => _fighter.AnyHit(_fighter.Chance(s, s.Hex, s.Stance, t, m), m.Rounds));
        var mine = threats.Where(t => t.Shootable).OrderByDescending(t => squad.Sum(s => Shot(s, t))).ToList();
        if (mine.Count == 0) return null;
        var prey = mine[0];
        // Somebody with company is left alone for a while: patience costs nothing, and three of them shooting back costs a good deal.
        var company = threats.Count(t => t.Id != prey.Id && t.Fresh && (_lay!.Metres(t.At, prey.At) < 14 || squad.Count(s => _lay.Exposure(t.At, Stance.Standing, s.Hex, s.Stance) > 0.2) > 1));
        var noticed = view.ContactOn(prey.Id)?.Mind.Awareness >= Awareness.Suspicious;
        if (company > 0 && !noticed && _baseSince >= 0 && view.Round - _baseSince < 7) return null;

        // Everybody who has him fires in this one turn: nobody who expects nothing is behind cover.
        var ready = squad.Count(s => s.Ap >= 35 && Shot(s, prey) > 0.45);
        if (ready < (noticed ? 1 : Math.Min(squad.Count, view.Round - _baseSince > 8 ? 2 : 3)) || Shot(me, prey) < 0.45) return null;
        var best = me.Weapon.Modes.Select(m => view.Plan(new FireOrder(prey.Id, m.Name))).Where(p => p.Allowed && !HostileMind.FriendInTheWay(p)).MaxBy(p => p.Shot!.DownChance + p.Shot.ExpectedDamage / 50);
        return best is null ? null : (best.Order, $"opens fire, {ready} of them have him");
    }

    /// <summary>
    /// The first place on the way in from which one of them can be got at becomes the ground to do it from. Everybody comes up to it and finds
    /// something to lie behind with a line out, and only then does anybody think of firing. Null when it is time to go on.
    /// </summary>
    private (Order, string)? FromHere(SideView view, Soldier me, List<Soldier> squad, List<Soldier> mates, List<Threat> threats, ref (int Round, int Moves, int Orders, HashSet<int> Futile) turn)
    {
        if (view.Mission.Core is CoreState.Carried or CoreState.Out) return null;
        var near = threats.Where(t => t.Certainty >= 60 && t.Fresh && _lay!.Metres(t.At, me.Hex) < 40).ToList();
        if (_base is null)
        {
            if (near.Count == 0 || view.Round < _baseSince + 3) return null;
            (_base, _baseSince) = (me.Hex, view.Round);
        }

        var ground = _base!.Value;
        var waited = view.Round - _baseSince;
        if (waited > 14 || (waited > 5 && threats.All(t => _lay!.Metres(t.At, ground) > 45 || !t.Fresh)))
        {
            // Nobody has come by. On to the next bit.
            (_base, _baseSince) = (null, view.Round);
            return null;
        }

        if (Trap(view, me, squad, mates, threats) is { } trap) return trap;
        if (turn.Moves < 1)
        {
            turn.Moves++;
            if (_lay!.Walk(me.Hex, ground) is > 11)
            {
                if (Unnoticed(view, me, ground, me.Ap - 12, threats, mates, "comes up") is { } up) return up;
            }
            else if (near.Count > 0)
            {
                double Lines(Hex h, Stance stance) => near.Max(t => _lay.Field.LookAt(h, stance, t.At, t.Stance).Glass ? 0 : me.Weapon.Modes.Where(m => m.Ap <= 45).Max(m => _fighter.Chance(me, h, stance, t, m)));
                double Seen(Hex h) => near.Max(t => _lay.Exposure(t.At, Stance.Standing, h, Stance.Crouching));
                double Worth(Hex h) => Lines(h, Stance.Crouching) - Seen(h) * 0.4 + (_lay.HasCover(h) ? 0.15 : 0);
                var best = view.Reach(me, Gait.Crouched, me.Ap - 20).All
                    .Where(r => r.Hex != me.Hex && _lay.HasCover(r.Hex) && _lay.Metres(r.Hex, ground) < 11 && near.All(t => _lay.Metres(t.At, r.Hex) > 13) && mates.All(m => _lay.Metres(m.Hex, r.Hex) > 2.5))
                    .Select(r => (r.Hex, Worth: Worth(r.Hex) - r.Cost * 0.001)).OrderByDescending(x => x.Worth).Take(6)
                    .Select(x => (x.Hex, Worth: x.Worth - 0.02 * _mover.Open(Mover.Way(view, x.Hex, Gait.Crouched), near))).OrderByDescending(x => x.Worth).FirstOrDefault();
                if (best.Worth > Worth(me.Hex) + 0.12 && Can(view, new MoveOrder(best.Hex, Gait.Crouched)) && view.Plan(new MoveOrder(best.Hex, Gait.Crouched)).Witnesses.All(w => w.After < Rung.Suspicious)) return (new MoveOrder(best.Hex, Gait.Crouched), "gets into place");
            }
        }

        if (me.Stance == Stance.Standing && Can(view, new StanceOrder(Stance.Crouching))) return (new StanceOrder(Stance.Crouching), "gets down");
        var look = threats.Where(t => t.Fresh).OrderBy(t => _lay!.Metres(t.At, me.Hex)).Select(t => (Hex?)t.At).FirstOrDefault();
        return (new EndTurnOrder(), "lies still until the others are ready");
    }

    private Hex? _base;
    private int _baseSince = -3;
    private int _loudSince = -1;

    /// <summary>Rounds in a row in which somebody could not go on without being noticed.</summary>
    private int _held, _heldIn;

    /// <summary>
    /// As long as they are hidden he goes only where none of the guards they know of would make anything of it: upright if he can, or else low. If they have been held up
    /// for some rounds he takes the risk that one of them comes to see what it was. Null when he had better stay where he is.
    /// </summary>
    private (Order, string)? Unnoticed(SideView view, Soldier me, Hex goal, int spend, List<Threat> threats, List<Soldier> mates, string words)
    {
        var bold = _held >= 3;
        foreach (var gait in new[] { Gait.Walk, Gait.Crouched })
        {
            var toll = new Dictionary<Hex, double>();
            double Toll(Hex h) => toll.TryGetValue(h, out var t) ? t : toll[h] = view.Notices(h, gait).Sum(n => n.Notice == NoticeLevel.Alerted ? 200 : bold ? 20 : 80);
            if (_mover.Covered(view, me, goal, spend, threats, mates, 0.2, gait, Toll, openly: 0.1) is not { } leg || leg == me.Hex) continue;
            if (view.Plan(new MoveOrder(leg, gait)) is { Allowed: true } go && go.Witnesses.All(w => w.After < (bold && gait == Gait.Crouched ? Rung.Alerted : Rung.Suspicious)))
            {
                _held = 0;
                return (go.Order, words);
            }
        }

        if (_heldIn != view.Round) (_held, _heldIn) = (_held + 1, view.Round);
        return null;
    }

    /// <summary>For somebody who has dug himself in where a rifle does not reach him, and for two at once.</summary>
    private Order? Grenade(SideView view, Soldier me, List<Soldier> mates, List<Threat> threats)
    {
        if (me.Grenades == 0) return null;
        foreach (var t in threats.Where(t => t.Fresh && t.Blur < 3 && t.Certainty >= 60 && _lay!.Metres(t.At, me.Hex) is > 7 and < 25))
        {
            var order = new ThrowOrder(t.At);
            var plan = view.Plan(order);
            if (!plan.Allowed || plan.Blast is null || mates.Any(m => _lay!.Metres(m.Hex, t.At) < 6.5)) continue;
            var caught = threats.Count(o => o.Fresh && _lay!.Metres(o.At, t.At) < 4);
            if ((caught > 1 || _lay!.Exposure(me.Hex, me.Stance, t.At, t.Stance) < 0.45) && _fighter!.BetterThrown(view, me, threats, plan)) return order;
        }

        return null;
    }

    private static bool Can(SideView view, Order order) => view.Plan(order).Allowed;
}
