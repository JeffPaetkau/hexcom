using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Battles;

// What the active soldier can be told to do: what each order would come to, and doing it.
public sealed partial class Battle
{
    private static readonly IReadOnlyList<Witness> Nobody = Array.Empty<Witness>();

    private readonly Dictionary<(int, Hex, Gait, int), Ways> _ways = new();
    private int _waysAsOf = -1;

    // ---- planning ----

    private OrderPlan Planned(Order order)
    {
        if (Phase == Phase.Over) return No(order, "The mission is over");
        if (Phase == Phase.Reaction) return No(order, "Waiting for a reaction");

        var s = Active!;
        var costs = s.Stats.Costs;
        var prices = Rules.Prices;
        if (TooBreathless(s, order) is { } cough) return No(order, cough);

        switch (order)
        {
            case EndTurnOrder:
                // Somebody who was watching an arc, or lying in ambush, and has done nothing else since, goes on with it. In the squad's turn this is for the one chosen;
                // the others do as their own plans would say.
                return s.Watches is { } arc && PlanHold(s, order, costs.Handle(arc.Ambush ? prices.ArmAmbush : prices.Overwatch), arc.Degrees) is { Allowed: true } again ? again with { Keeps = arc } : Yes(order, 0, warning: LetsHimFinish(s, s.Ap));

            case PassOrder:
                return s.Side != Side.Player ? No(order, "Not his to say") : s.Acted ? No(order, "He is waiting already") : Yes(order, 0);

            case DeclareOrder:
                return Yes(order, 0);

            case MoveOrder move:
                return PlanMove(s, move);

            case StrideOrder stride:
                return PlanStride(s, stride);

            case HaltOrder:
                return _byHand?.Who != s && _walk?.Who != s ? No(order, "He is not walking") : Yes(order, 0);

            case LeanOrder lean:
                return PlanLean(s, lean);

            case TurnOrder turn:
                var angle = Bearing.Apart(s.Facing, turn.Bearing);
                return angle < 1 ? No(order, "Already facing that way") : Yes(order, costs.Turn(prices.TurnPerSixth * angle / 60));

            case StanceOrder stance:
                return stance.Stance == s.Stance ? No(order, $"Already {(s.Stance == Stance.Standing ? "standing" : "crouching")}") : Yes(order, costs.Turn(prices.Stance));

            case FireOrder fire:
                return PlanFire(s, fire);

            case ReadyWeaponOrder:
                if (s.Drawn && s.Loaded < s.Weapon.Magazine && s.SidearmMagazines == 0) return No(order, "No magazine left for it");
                if (s.Weapon.Magazine > 0 ? s.Loaded == s.Weapon.Magazine : s.Heat == 0) return No(order, s.Weapon.Magazine > 0 ? "Magazine full" : "Already cool");
                return Yes(order, costs.Handle(s.Weapon.ReadyAp), Hearers(s, s.Where, Rules.Noise.Reload));

            case DrawOrder draw:
                if (s.Sidearm is null) return No(order, "He has no second weapon");
                return draw.Sidearm == s.Drawn ? No(order, "He has it in his hands") : Yes(order, Drawing(s, draw.Sidearm));

            case KnifeOrder knife:
                return PlanKnife(s, knife);

            case OverwatchOrder watch:
                return PlanHold(s, order, costs.Handle(prices.Overwatch), watch.Degrees, watch.Sidearm);

            case ArmAmbushOrder arm:
                return PlanHold(s, order, costs.Handle(prices.ArmAmbush), arm.Degrees, arm.Sidearm);

            case SpringAmbushOrder spring:
                if (Someone(spring.Target) is not { } prey || prey.Side == s.Side || !Known(s.Side, prey)) return No(order, "No such enemy");
                return Armed(s, prey).Any() ? Yes(order, costs.Handle(prices.Signal)) : No(order, "Nobody armed can see him");

            case ThrowOrder toss:
                return PlanThrow(s, toss, s.Where, s.Stance, s.Ap);

            case ThrowInOrder toss:
                return PlanThrowIn(s, toss);

            case DoorOrder door:
                if (Site.Doors.All(d => d.Id != door.DoorId)) return No(order, "No such door");
                if (Field.ToDoor(door.DoorId, Field.Stand(s.Where).Plan) > Rules.Mission.Reach) return No(order, "Too far away");
                return PlanDoor(s, door);

            case UseOrder use:
                var (refusal, price, act, at) = Usable(s, use.PlaceId);
                if (act is null) return No(order, refusal!);
                if (act == Loosen) return Working(s, order) with { TurnsTo = Bearing.Of(Field.Stand(s.Where).Plan, at) };
                if (_due.Any(d => d.Who == s && d.Kind == DueKind.Alarm)) return No(order, "He is at it");
                return Yes(order, costs.Handle(price), warning: PowerBringsRelief && s.Side == Side.Player && SwitchBy(s, use.PlaceId) is not null ? $"The station stops answering: the relief comes in {Rules.Mission.ReliefAfterPower} rounds{(ReliefBy?.Name is { } road ? $", by {char.ToLowerInvariant(road[0])}{road[1..]}" : "")}" : null) with { TurnsTo = Bearing.Of(Field.Stand(s.Where).Plan, at) };

            case CallOrder call:
                if (call.Channel is Channel.Hand or Channel.Siren) return No(order, "Not something he can choose");
                if (call.Topic == Topic.Contacts ? Worthwhile(s, call).Count == 0 : !CanTell(s, call.Topic)) return No(order, "Nothing to tell them");
                if (call.Topic == Topic.GoAndSee && Friends(s).All(f => f.Id != call.Sent || f.Coughs)) return No(order, "He does not answer");
                if (call.Topic != Topic.Contacts && !Friends(s).Any(f => Reaches(s, f, call.Channel))) return No(order, "Nobody would hear");
                var carries = call.Channel == Channel.Shout ? Rules.Talk.ShoutMetres : Rules.Talk.RadioOverheard;
                return Yes(order, costs.Handle(call.Channel == Channel.Shout ? prices.Shout : prices.Radio), Hearers(s, s.Where, carries));

            case LeaveOrder:
                if (s.Side != Side.Player) return No(order, "Not his way out");
                if (_exits.Count == 0) return No(order, "There is no way out");

                // It has its price even when it is refused, so that it can be said what would be left after going there.
                var leaving = Yes(order, costs.Handle(prices.Leave));
                return ExitAt(s.Hex) is null ? leaving with { Refusal = $"{ShortOfExit(s.Hex)} m short of the way out" }
                    : leaving.Allowed ? leaving : leaving with { Refusal = $"{leaving.Cost} points needed, {s.Ap} left" };

            case WithdrawOrder:
                return s.Side == Side.Player ? Yes(order, 0) : No(order, "Not his to call");

            default:
                return No(order, "Not possible");
        }

        OrderPlan Yes(Order o, int cost, IReadOnlyList<Witness>? witnesses = null, string? warning = null)
            => Priced(s, o, cost, witnesses ?? Nobody) with { Warning = warning };
    }

    private OrderPlan No(Order order, string why) => new(order, why, 0, Active?.Ap ?? 0, Active is null ? 0 : Kept(Active, Active.Ap), Nobody);

    private OrderPlan Priced(Soldier s, Order order, int cost, IReadOnlyList<Witness> witnesses) => Priced(s, order, cost, witnesses, s.Ap);

    private OrderPlan Priced(Soldier s, Order order, int cost, IReadOnlyList<Witness> witnesses, int points, bool runs = false)
        => new(order, cost > points ? "Not enough points" : null, cost, points - cost, Kept(s, Math.Max(0, points - cost - (NewsFor(s, points - cost).Count > 0 ? RadioCost(s) : 0)), runs), witnesses);

    private Soldier? Someone(int id) => id >= 0 && id < _everyone.Count ? _everyone[id] : null;

    private OrderPlan PlanMove(Soldier s, MoveOrder move)
    {
        if (move.To == s.Hex && s.Free is null) return No(move, "Already there");
        if (!Field.CanStand(move.To)) return No(move, "Nobody can stand there");
        if (Fallen(move.To) is { } lies && KnownFallen(s.Side, lies)) return No(move, "Somebody lies there");

        if (move is { KeepFacing: true, Gait: Gait.Run } && Bearing.Of(s.Where, move.To) is { } way && Bearing.Apart(way, s.Facing) > 90) return No(move, "He cannot run backwards");

        var steps = StepsTo(s, move.To, move.Gait, s.Ap);
        if (move.KeepFacing) steps = steps.Select(p => p with { Facing = s.Facing }).ToList();
        if (steps.Count == 0)
            return Standing(move.To) is { } there && (there.Side == s.Side || InViewOf(s.Side, there)) ? No(move, "Somebody is there") : TooFar(s, move);

        return Going(s, move, move, steps);
    }

    /// <summary>What a way comes to, by hexes or by hand.</summary>
    private OrderPlan Going(Soldier s, Order order, MoveOrder move, IReadOnlyList<PathStep> steps)
    {
        var (stance, stanceAfter) = (StanceCost(s, move.Gait), StanceOf(move.Gait));
        var spotted = new List<Spotted>();
        var shots = ShotsAfter(s, steps, move, stanceAfter, out var facing);

        // How he ends up facing matters to who sees him there: he may be putting his head out.
        var ends = steps.Take(steps.Count - 1).Append(steps[^1] with { Facing = facing }).ToList();
        var plan = Priced(s, order, steps[^1].Tick, WitnessesOf(s, ends, move.Gait, spotted), s.Ap, runs: move.Gait == Gait.Run);
        return plan with
        {
            CouldFire = FiredAtBy(s, ends, stanceAfter, spotted),
            Door = Enumerable.Range(1, steps.Count - 1).Where(i => steps[i].Door is not null).Select(i => DoorFrom(s, steps[i].Door!, steps[i - 1].Where, stanceAfter)).FirstOrDefault(),
            Move = new MovePlan(move.Gait, steps, stance, shots) { EndFacing = facing },
            TiresBy = move.Gait == Gait.Run && TiresBy(s) == 0 ? TiresAfter(s.MetresRun + steps.Zip(steps.Skip(1), (a, b) => a.Where.Plan.DistanceTo(b.Where.Plan)).Sum()) : 0,
            Warning = steps.Skip(1).Any(p => InKnownGas(s.Side, p.Hex)) ? InKnownGas(s.Side, move.To) ? "Into the gas: he will cough, and is out cold if he is still there next turn" : "Through the gas: he will cough"
                : steps.Skip(1).Any(p => p.Door is not null) ? NothingLeft(s, plan) : null,
        };
    }

    /// <summary>What to say of opening a door if whoever stands behind it finds him with less left than the quickest shot he has.</summary>
    private string? NothingLeft(Soldier s, OrderPlan plan)
    {
        if (!Rules.Quiet.WarnsAtDoors || s.Side != Side.Player || !plan.Allowed) return null;
        var quickest = new[] { s.Main, s.Sidearm }.OfType<Firearm>().Min(w => s.Stats.Costs.Shot(w.Modes.Min(m => m.Ap)) + Drawing(s, w == s.Sidearm));
        return plan.ApAfter < quickest ? $"{plan.ApAfter} left: nothing to answer with" : null;
    }

    private int StanceCost(Soldier s, Gait gait) => StanceOf(gait) == s.Stance ? 0 : s.Stats.Costs.Turn(Rules.Prices.Stance);

    private static Stance StanceOf(Gait gait) => gait == Gait.Crouched ? Stance.Crouching : Stance.Standing;

    private IReadOnlyList<PathStep> StepsTo(Soldier s, Hex to, Gait gait, int budget)
    {
        var ways = WaysOf(s, gait, budget, throughGas: InKnownGas(s.Side, to));
        return ways.Has(to) ? FromWhereHeStands(s, gait, ways.PathTo(to, s.Facing, StanceCost(s, gait) + HomeCost(s, gait))) : Array.Empty<PathStep>();
    }

    /// <summary>Where whoever is up has run into somebody this turn. He knows it now, seen or not, and does not try it again.</summary>
    private readonly HashSet<Hex> _ranInto = new();

    /// <summary>Where he can get to, round the opponents his side can see. Those it cannot see he may walk into.</summary>
    /// <param name="throughGas">Gas his side knows of is no hindrance: he has been told to go in.</param>
    internal Ways WaysOf(Soldier s, Gait gait, int budget, bool throughGas = false)
    {
        if (_waysAsOf != _log.Count) _ways.Clear();
        _waysAsOf = _log.Count;

        throughGas |= _gas.Count == 0 || InGas(s.Hex);
        var key = (s.Id, s.Hex, gait, throughGas ? budget : -1 - budget);
        if (_ways.TryGetValue(key, out var known)) return known;

        var seen = _everyone.Where(o => o.InPlay && o.Side != s.Side && InViewOf(s.Side, o)).ToList();
        var closed = seen.SelectMany(HexesOf).ToHashSet();
        if (s == Active) closed.UnionWith(_ranInto);
        if (!throughGas) closed.UnionWith(_gas.Where(g => _knowsGas.Contains((s.Side, g.Key))).SelectMany(g => g.Value.Covers));
        var friends = Friends(s).SelectMany(f => HexesOf(f).Select(h => new Occupant(f.Id, h, f.Free))).ToList();
        var fallen = _everyone.Where(o => o.Down && KnownFallen(s.Side, o)).Select(o => new Occupant(o.Id, o.Hex)).ToList();
        var walker = new Walker(RateOf(s, gait), s.Stats.Costs.Handle(Rules.Prices.Door), Keys: s.Side == Side.Hostile);
        return _ways[key] = FieldOf(s.Side).Explore(s.Hex, budget - StanceCost(s, gait) - HomeCost(s, gait), walker, closed, friends, fallen, seen.Any(o => o.Free is not null) ? closed.Select(h => FieldOf(s.Side).Stand(h)).Concat(seen.Select(o => o.Free).OfType<Spot>()).ToList() : null);
    }

    private OrderPlan PlanFire(Soldier s, FireOrder fire)
    {
        if (Someone(fire.Target) is not { } target || target.Side == s.Side || !Known(s.Side, target)) return No(fire, "No such enemy");
        if (fire.Sidearm == true && s.Sidearm is null) return No(fire, "He has no second weapon");
        var weapon = Chosen(s, fire.Sidearm);
        if (weapon.Mode(fire.Mode) is not { } mode) return No(fire, "The weapon has no such mode");

        var track = Of(s, target);

        // How the man holds himself is as plain to him as to whoever of his side has him in view, if it is where he takes him to be himself.
        // While he has him in view he aims at where the man is, and not at the hex he will remember.
        Where place = track.InView ? target.Where : track.Place;
        var known = ContactOf(s.Side, target) is { InView: true } seen && seen.Place == track.Place ? seen : Contact(track);
        var price = s.Stats.Costs.Shot(mode.Ap) + Drawing(s, fire.Sidearm) + TurnToShoot(s, s.Where, s.Facing, place, s.Alertness);
        var shot = Shot(FieldOf(s.Side), s, s.Where, s.Stance, target, place, known.Stance, mode, targetLeans: Leans(known, s.Where), with: weapon, off: OffHisGuard(known, s, price));
        var plan = Priced(s, fire, price, Nobody) with { Shot = shot };

        // Somebody behind him that he was sure of a moment ago he may turn and fire at, and take the chance that the man has gone.
        var behind = !track.InView && track.Certainty >= Rules.Noticing.Alerted && track.Confirmed >= Round - 1
                     && (Attention(s, place) <= Rules.Noticing.RearShare || shot.Exposure > 0 && NeedsToFace(s, known));
        if (!track.InView && !behind) return plan with { Refusal = "He cannot see him" };
        if ((ShotRefusal(shot) ?? WeaponRefusal(s, mode, weapon)) is { } why) return plan with { Refusal = why };

        return plan with
        {
            Witnesses = ShotWitnesses(s, target, weapon),
            Warning = shot.Risk >= 0.01 ? "May hit " + string.Join(", ", shot.Risks.Where(r => r.Chance >= 0.01).Select(r => $"{r.Name} {100 * r.Chance:0}%")) : shot.BreaksGlass ? "The first round only breaks the glass" : behind ? "He has to turn, and may find him gone" : null,
        };
    }

    /// <summary>
    /// A shot has a turn in its price as far round as he can look. At somebody further behind him he has to bring his whole body about first, and pays for that.
    /// </summary>
    private int TurnToShoot(Soldier s, Where from, double facing, Where at, Alertness awake)
        => Bearing.Of(from, at) is { } toward && Bearing.Apart(facing, toward) is var apart && Rules.Noticing.Beyond(apart, awake) ? s.Stats.Costs.Turn(Rules.Prices.TurnPerSixth * apart / 60) : 0;

    /// <summary>He would see somebody there only by leaning, and does not lean that way as he faces now.</summary>
    private bool NeedsToFace(Soldier s, Contact contact)
        => Attention(s, contact.Place) < 1 && FieldOf(s.Side).Exposure(s.Where, s.Stance, contact.Place, contact.Stance, false, Leans(contact, s.Where)) < Rules.Noticing.LeastExposure;

    private OrderPlan PlanHold(Soldier s, Order order, int cost, double degrees, bool? sidearm = null)
    {
        if (degrees is < 10 or > 180) return No(order, "An arc is 60, 120 or 180 degrees");
        if (sidearm == true && s.Sidearm is null) return No(order, "He has no second weapon");
        var weapon = Chosen(s, sidearm);
        var plan = Priced(s, order, cost + Drawing(s, sidearm), Nobody);
        if (!plan.Allowed) return Drawing(s, sidearm) > 0 ? plan with { Refusal = $"{plan.Cost} points needed to take it in hand and wait, {s.Ap} left" } : plan;

        // Watching comes before talking: his report waits for his next turn, and the bank is as promised.
        plan = plan with { BankAfter = Kept(s, plan.ApAfter), Warning = LetsHimFinish(s, s.Ap) };
        var cheapest = weapon.Modes.Min(m => s.Stats.Costs.Shot(m.Ap));
        if (plan.BankAfter < cheapest) return plan with { Refusal = "Too few points left to shoot with" };
        return WeaponRefusal(s, weapon.Modes.OrderBy(m => m.Rounds).First(), weapon) is { } why ? plan with { Refusal = why } : plan;
    }

    /// <param name="from">Where he throws from, as he stands there, with so many points: where he is, or where he may be going.</param>
    /// <param name="door">Thrown in through this one, which stands open while it flies and is shut when it goes off.</param>
    private OrderPlan PlanThrow(Soldier s, ThrowOrder toss, Where from, Stance stance, int points, string? door = null)
    {
        var field = FieldOf(s.Side);
        T Flying<T>(Func<T> what) => door is null ? what() : field.Suppose(door, true, what);
        var smoke = toss.Kind == GrenadeKind.Smoke;
        var (left, none) = toss.Kind switch { GrenadeKind.Smoke => (s.Smokes, "No smoke left"), GrenadeKind.Gas => (s.Gases, "No gas"), _ => (s.Grenades, "No grenades") };
        if (left <= 0) return No(toss, none);
        var metres = Metres(from, toss.At);
        if (metres > Rules.Grenades.Reach) return No(toss, $"Too far to throw by {Math.Ceiling(metres - Rules.Grenades.Reach):0} m");
        if (!Field.CanStand(toss.At)) return No(toss, "Nowhere for it to land");
        var peak = toss.Peak ?? Rules.Grenades.Peaks[0];
        if (Flying(() => ThrowAt(field, from, stance, toss.At, toss.Peak)) is not { } arc)
            return No(toss, Flying(() => ThrowRefusal(field, from, toss.At, peak))) with { Stopped = Flying(() => StoppedAt(field, from, toss.At, peak)) };

        var landings = Flying(() => Landings(field, metres, arc, toss.At));
        var victims = new List<BlastVictim>();
        return door is null ? GoingOff() : field.Suppose(door, false, GoingOff);

        OrderPlan GoingOff()
        {
            if (toss.Kind == GrenadeKind.Gas) return PlanGas(s, toss, landings, from, points) with { Throw = arc };
            if (smoke) return PlanSmoke(s, toss, landings, from, stance, points) with { Throw = arc };

            foreach (var v in _everyone)
            {
                // Of the others whoever his side still counts, and not whoever is still alive: it may not know.
                if (v.Side == s.Side) { if (v.InPlay) Add(v, v == s ? from : v.Where, v == s ? stance : v.Stance, v.HitPoints, 1, 0); }
                else if (ContactOf(s.Side, v) is { Rung: >= Rung.Searching } c) Add(v, c.Place, c.Stance, HealthSeen(v), StillThere(c), c.RoundsOld);
            }

            var plan = Priced(s, toss, s.Stats.Costs.Handle(Rules.Grenades.Ap), Hearers(s, toss.At, Rules.Noise.Blast, loud: true), points);
            return plan with
            {
                Throw = arc,
                Blast = new BlastPlan(toss.At, Rules.Grenades.Radius, metres * Rules.Grenades.Scatter, victims, landings),
                Warning = victims.Where(v => _everyone[v.Soldier].Side == s.Side).Select(v => (double?)v.Chance).Max() switch
                {
                    >= 0.5 => "One of ours is too close",
                    > 0 => "One of ours could be caught",
                    _ => landings.Where(l => l.FallsShort).Sum(l => l.Chance) >= 0.1 ? "It may catch on something and fall short" : null,
                },
            };
        }

        void Add(Soldier v, Where at, Stance stance, int left, double there, int old)
        {
            var hurts = landings.Select(l => (l.Chance, Damage: (int)Math.Round(BlastDamage(FieldOf(s.Side), l.At, v, at, stance)))).ToList();
            if (hurts.All(h => h.Damage < 1)) return;
            victims.Add(new BlastVictim(v.Id, there * hurts.Sum(h => h.Chance * h.Damage), there < 1 ? 0 : hurts.Min(h => h.Damage), hurts.Max(h => h.Damage),
                there * hurts.Where(h => h.Damage >= 1).Sum(h => h.Chance), there * hurts.Where(h => h.Damage >= left).Sum(h => h.Chance), there, old));
        }
    }

    private List<Track> Worthwhile(Soldier s, CallOrder call)
        => _everyone.Where(o => o.Side != s.Side && Known(s.Side, o) && (call.About is null || call.About == o.Id)).Select(o => Of(s, o))
            .Where(t => t.Certainty >= Rules.Noticing.Suspicious)
            .Where(t => Friends(s).Any(f => Reaches(s, f, call.Channel) && _tracks[f.Id, t.Subject].Certainty < Math.Min(t.Certainty * Rules.Talk.Share, Rules.Talk.Ceiling)))
            .ToList();

    // ---- who would notice ----

    /// <summary>
    /// Known opponents who would see or hear somebody going along a way, judged from what is known of them: where they are thought to be,
    /// which way they were facing, and how awake they looked. Those who would be sure of him are also put down in <paramref name="spotted"/>.
    /// </summary>
    private IReadOnlyList<Witness> WitnessesOf(Soldier s, IReadOnlyList<PathStep> steps, Gait gait, List<Spotted> spotted)
    {
        var witnesses = new List<Witness>();
        var stance = StanceOf(gait);
        var n = Rules.Noticing;
        foreach (var contact in Contacts(s.Side).Concat(Remembered(s.Side)))
        {
            var (before, awake) = Guess(contact, s);
            double sure = before, asFacing = before, heard = before;
            var dazzled = false;
            int? sureAt = null;
            var reach = Rules.Noise.Of(gait) * s.Stats.Loudness * Rules.Noise.WaryEars;
            for (var i = 1; i < steps.Count; i++)
            {
                var hex = steps[i].Where;
                var metres = Metres(contact.Place, hex);
                if (metres < reach) heard = Math.Max(heard, Math.Min(heard + Rules.Noise.FootfallGain * steps[i - 1].Where.Plan.DistanceTo(hex.Plan) * (1 - metres / reach), Rules.Noise.SmallCeiling));
                if (metres > n.FarthestMetres) continue;

                var (facing, may) = AttentionOf(contact, hex, awake);
                var ours = Leans(s.Alertness, steps[i].Facing, hex, contact.Place);
                double asHeFaced = Full(facing >= 1, facing), ifHeTurned = may > facing ? Full(true, may) : asHeFaced;
                if (Math.Max(asHeFaced, ifHeTurned) <= 0) continue;

                sure = Adds(sure, ifHeTurned, may);
                asFacing = Adds(asFacing, asHeFaced, facing);
                if (sure >= n.Alerted) sureAt ??= i;

                double Full(bool leans, double attention)
                {
                    var shows = FieldOf(s.Side).Exposure(contact.Place, contact.Stance, hex, stance, leans && awake >= Alertness.Alert, ours);
                    var full = n.Worth(steps[i].Tick - steps[i - 1].Tick, shows, metres, attention, n.Of(gait), awake, 10);
                    if (full <= 0 || !LooksOutOfLight(contact.Place, hex, metres)) return full;
                    dazzled = true;
                    return full * n.LitRoom;
                }

                double Adds(double so, double full, double attention)
                    => awake == Alertness.Relaxed && before < n.Suspicious ? Believed(so, full, metres, attention) : n.Sum(so, full, attention, awake);
            }

            if (sureAt is { } at) spotted.Add(new Spotted(contact, awake, at, IfLooking: asFacing < n.Alerted));
            Rung was = n.RungOf(before), sees = n.RungOf(Math.Min(sure, n.Ceiling)), hears = n.RungOf(heard);
            if (sees > was || hears > was)
                witnesses.Add(new Witness(contact.Subject, sees > was, hears > was, was, sees > hears ? sees : hears, contact.Rung == Rung.Unaware, dazzled, sees > was && n.RungOf(asFacing) <= was));
        }

        return witnesses;
    }

    /// <summary>
    /// How well a known opponent would be looking at a place: as he faced when last seen, and as he may be facing by now. A man nobody has had
    /// in view for a round may have turned any way, so he is given an even chance at the least.
    /// </summary>
    private (double Facing, double May) AttentionOf(Contact contact, Where place, Alertness awake)
    {
        const double evens = 0.5;
        if (contact.Heading is not { } heading || Bearing.Of(contact.Place, place) is not { } toward) return (evens, evens);
        var facing = Rules.Noticing.Attention(Bearing.Apart(heading, toward), Metres(contact.Place, place), awake);
        return (facing, contact.MayHaveTurned ? Math.Max(facing, evens) : facing);
    }

    /// <summary>How sure of somebody an opponent is and how awake, by what can be read of him now or could when he was last plain to see.</summary>
    private (double Certainty, Alertness Awake) Guess(Contact contact, Soldier of)
    {
        var mind = contact.Mind;
        var since = 0;
        if (mind.Alertness is null && _lastRead.TryGetValue((of.Side, contact.Subject), out var last)) (mind, since) = (last.Mind, Round - last.Round);

        // A fight nobody has kept up will have cooled by now.
        var awake = mind.Alertness ?? Alertness.Wary;
        if (awake == Alertness.Combat && since > Rules.Noticing.CombatCools) awake = Alertness.Alert;

        // The squad hears the siren as well as they do: nobody sleeps through that.
        if (of.Side == Side.Player && awake < Alertness.Alert && _alarmRound is { } siren && Round - siren <= Rules.Noticing.AlertCools) awake = Alertness.Alert;

        // A man in a fight, or just out of one, knows there are more of them than the one he is after.
        var certainty = awake switch { Alertness.Combat => Rules.Noticing.Searching, Alertness.Alert => Rules.Noticing.Suspicious, _ => 0 };
        if (mind.ThinksOf == of.Id && since <= Rules.Noticing.CombatCools) certainty = Math.Max(certainty, Rules.Noticing.Threshold(mind.Noticed ?? Rung.Unaware));
        return (certainty, awake);
    }

    private IReadOnlyList<Witness> Hearers(Soldier s, Where place, double radius, bool loud = false)
    {
        var witnesses = new List<Witness>();
        foreach (var contact in Contacts(s.Side).Concat(Remembered(s.Side)))
        {
            var metres = Metres(contact.Place, place);
            if (metres >= radius) continue;

            var (before, _) = Guess(contact, s);
            var after = loud ? Math.Max(before, Rules.Noise.OfShot(metres).Certainty) : Math.Max(before, Math.Min(before + Rules.Noise.SmallGain * (1 - metres / radius), Rules.Noise.SmallCeiling));
            Rung was = Rules.Noticing.RungOf(before), now = Rules.Noticing.RungOf(after);
            if (now > was) witnesses.Add(new Witness(contact.Subject, false, true, was, now, contact.Rung == Rung.Unaware));
        }

        return witnesses;
    }

    private IReadOnlyList<Witness> ShotWitnesses(Soldier s, Soldier target, Firearm weapon)
    {
        var n = Rules.Noticing;
        var witnesses = new List<Witness>();
        foreach (var contact in Contacts(s.Side).Concat(Remembered(s.Side)))
        {
            var (before, awake) = Guess(contact, s);
            var metres = Metres(contact.Place, s.Where);
            var hears = metres < weapon.Loudness;
            var after = hears ? Math.Max(before, Rules.Noise.OfShot(metres).Certainty) : before;
            var (facing, attention) = AttentionOf(contact, s.Where, awake);
            var ours = Leans(Alertness.Combat, Bearing.Of(s.Where, Of(s, target).Place) ?? s.Facing, s.Where, contact.Place);
            var sees = attention > n.RearShare && FieldOf(s.Side).Exposure(contact.Place, contact.Stance, s.Where, s.Stance, awake >= Alertness.Alert && (facing >= 1 || attention > facing), ours) >= n.LeastExposure;
            if (sees) after += 100 * weapon.Flash * attention;
            if (contact.Subject == target.Id) after = Math.Max(after, n.Alerted);
            Rung was = n.RungOf(before), now = n.RungOf(Math.Min(after, n.Ceiling));
            if (now > was) witnesses.Add(new Witness(contact.Subject, sees, hears, was, now, contact.Rung == Rung.Unaware, IfLooking: sees && facing <= n.RearShare));
        }

        return witnesses;
    }

    internal IReadOnlyList<Contact> Contacts(Side side)
        => _everyone.Where(o => o.Side != side).Select(o => ContactOf(side, o)).OfType<Contact>().ToList();

    // ---- doing ----

    /// <summary>Do it, if its plan allows. Check <see cref="Phase"/> afterwards: it may be waiting for reactions.</summary>
    public OrderPlan Commit(Order order)
    {
        var plan = Plan(order);
        if (!plan.Allowed) return plan;

        var s = Active!;
        if (order is not EndTurnOrder || s.Side == Side.Hostile) s.Ap -= plan.Cost;
        if (order is not (EndTurnOrder or PassOrder or DeclareOrder))
        {
            // One of ours who was told to wait, or to watch, and is given something else to do after all.
            s.Watches = null;
            if (s.Side == Side.Player)
            {
                s.Acted = false;
                DropArc(s);
            }
        }

        _startled.Clear();
        if (order is not (StrideOrder or DeclareOrder)) Halt();
        if (order is not (LeanOrder or Battles.TurnOrder or FireOrder or ThrowOrder or CallOrder or ReadyWeaponOrder or DrawOrder or SpringAmbushOrder or DeclareOrder or DoorOrder { To: DoorState.Crack })) LeanBack(s);
        if (_walk is { } walk && order is not (StrideOrder or DeclareOrder or MoveOrder { ByHand: true }))
            Settle(s, walk, order is HaltOrder ? null : () => Carry(s, order, plan));
        else Carry(s, order, plan);
        Flush();
        return plan;
    }

    private void Carry(Soldier s, Order order, OrderPlan plan)
    {
        var done = Clock + plan.Cost;

        // While he is at it, what the others had begun goes on. It may be the end of him.
        LetGo(s, order);
        if (order is not (EndTurnOrder or PassOrder or DeclareOrder or MoveOrder or StrideOrder or HaltOrder or ThrowInOrder or WithdrawOrder)) Overtake(done - 1);
        if (!s.InPlay)
        {
            Run(new Running(s, Clock, Array.Empty<PathStep>()));
            return;
        }

        // What he does to a door is settled before he turns to it, since then he may see that it is not as he thought.
        var stands = order is DoorOrder at ? Wanted(s, at) : default;
        if (plan.TurnsTo is { } toward && Bearing.Apart(toward, s.Facing) > 1)
            Face(s, toward, Math.Min(plan.Cost, s.Stats.Costs.Turn(Rules.Prices.TurnPerSixth * Bearing.Apart(toward, s.Facing) / 60)));

        switch (order)
        {
            case PassOrder:
                Through(s);
                return;

            case EndTurnOrder when s.Side == Side.Player:
                EndOurs();
                return;

            case EndTurnOrder:
                if (plan.Keeps is { } same) Hold(s, same, done);
                else EndTurn();
                return;

            case DeclareOrder declare:
                if (s.Activity != declare.Activity || s.Reason != declare.Reason)
                    Note(new ActivityDeclared(s.Id, declare.Activity, declare.Reason), s.Side.Flag());
                (s.Activity, s.Reason) = (declare.Activity, declare.Reason);
                return;

            case MoveOrder:
                var had = s.Alertness == Alertness.Relaxed || ((MoveOrder)order).KeepFacing ? null : InHisView(s).ToHashSet();
                if (plan.Move!.StanceCost > 0) TakeStance(s, StanceOf(plan.Move.Gait), plan.Move.StanceCost);
                if (plan.Move.Gait == Gait.Run) s.Ran = s.Winded = true;
                Go(new Running(s, Clock, plan.Move.Steps) { Gait = plan.Move.Gait, Had = had, Seen = had is null ? null : new HashSet<int>(had), Asked = order is MoveOrder { ByHand: true } ? WalkOf(s).Asked : new(), Declined = order is MoveOrder { ByHand: true } ? WalkOf(s).Declined : new() },
                    order is MoveOrder { ByHand: true } && plan.Move.Steps[^1].Kind is StepKind.Walk or StepKind.Doorway ? Bearing.Of(plan.Move.Steps[^2].Where, plan.Move.Steps[^1].Where) : null, order is MoveOrder { ByHand: true });
                return;

            case StrideOrder stride:
                Stride(s, stride, plan.Move!);
                return;

            case HaltOrder:
                return;

            case LeanOrder:
                LeanOut(s, (LeanOrder)order, plan);
                break;

            case TurnOrder turn:
                Face(s, turn.Bearing, plan.Cost);
                break;

            case StanceOrder stance:
                TakeStance(s, stance.Stance, plan.Cost);
                break;

            case FireOrder when !Of(s, _everyone[plan.Shot!.Target]).InView && !TurnsAndSees(s, plan):
                return;

            case FireOrder shoots:
                Clock = done;
                TakeInHand(s, shoots.Sidearm ?? s.Drawn, Drawing(s, shoots.Sidearm), done - plan.Cost);
                Shoot(s, _everyone[plan.Shot!.Target], plan.Shot.Mode, done);
                break;

            case ReadyWeaponOrder:
                if (s.Drawn) s.SidearmMagazines--;
                (s.Loaded, s.Heat) = (s.Weapon.Magazine, 0);
                Note(new WeaponReadied(s.Id, s.Weapon.Family, plan.Cost), Audience(s));
                Sound(s, s.Where, NoiseKind.Reload, Rules.Noise.Reload, Rules.Noise.SmallGain);
                break;

            case DrawOrder draw:
                TakeInHand(s, draw.Sidearm, plan.Cost, done - plan.Cost);
                break;

            case KnifeOrder knife:
                Clock = done;
                var stroke = s.Stats.Costs.Handle(Rules.Quiet.KnifeAp);
                if (plan.Knife!.StepsTo is { } beside) Close(s, beside, plan.Cost - stroke, done - plan.Cost);
                Stab(s, _everyone[knife.Target], done - stroke, done);
                break;

            case OverwatchOrder watch:
                TakeInHand(s, watch.Sidearm ?? s.Drawn, Drawing(s, watch.Sidearm), done - plan.Cost);
                Hold(s, new HeldArc(Bearing.Wrap(watch.Bearing), watch.Degrees), done);
                return;

            case ArmAmbushOrder arm:
                TakeInHand(s, arm.Sidearm ?? s.Drawn, Drawing(s, arm.Sidearm), done - plan.Cost);
                Hold(s, new HeldArc(Bearing.Wrap(arm.Bearing), arm.Degrees, Ambush: true), done);
                return;

            case SpringAmbushOrder spring:
                Clock = done;
                Run(new Running(_everyone[spring.Target], Clock, Array.Empty<PathStep>()) { Springer = s });
                return;

            case ThrowOrder toss:
                Clock = done;
                GoesOff(s, toss.Kind, LetsFly(s, toss.At, toss.Kind, done, toss.Peak), done);
                break;

            case ThrowInOrder toss:
                ThrowIn(s, toss, plan.In!);
                return;

            case DoorOrder door:
                Clock = done;
                MoveDoor(s, door.DoorId, stands, done);
                if (stands == DoorState.Crack && plan.Peek is { } gap && Field.IsCracked(door.DoorId)) PutOut(s, gap, Hand.Right, 0, plan.Cost);
                break;

            case UseOrder use:
                Clock = done;
                if (plan.FreeNextTurn) Unlock(s);
                else if (plan.WorkLeft is { } left) Work(s, left);
                else if (s.Side == Side.Hostile && TakesTime(s)) BeginCall(s, Channel.Siren, done - plan.Cost, ContactsOf(s).Select(c => _tracks[s.Id, c.Subject]).Where(t => !t.Reported).ToList(), () => Usable(s, use.PlaceId).Do?.Invoke(s));
                else Usable(s, use.PlaceId).Do!(s);
                break;

            case CallOrder call:
                if (call.Channel == Channel.Radio && call.Topic is not (Topic.RollCall or Topic.GoAndSee) && TakesTime(s))
                {
                    var about = call.Topic == Topic.Contacts ? Worthwhile(s, call) : new List<Track>();
                    BeginCall(s, call.Channel, done - plan.Cost, about.Where(t => !t.Reported).ToList(), () => Say(about));
                }
                else Say(call.Topic == Topic.Contacts ? Worthwhile(s, call) : new List<Track>());

                void Say(List<Track> what)
                {
                    if (call.Topic == Topic.Contacts) Tell(s, call.Channel, what);
                    else Spread(s, call);
                }

                break;

            case LeaveOrder:
                Clock = done;
                Leave(s, ExitAt(s.Hex)!);
                EndTurn();
                return;

            case WithdrawOrder:
                Withdraw();
                return;
        }

        // Whatever it was, he was at it for a while, and anybody could look at him and he at them.
        Clock = done;
        if (s.InPlay)
        {
            Watch(s, plan.Cost, moving: false);
            if (plan.Peek is not null && plan.Cost > 0 && s.Lean is not null) LookHard(s, plan.Cost);
            PickOut(s);
        }

        Run(new Running(s, done - plan.Cost, Array.Empty<PathStep>()) { Tick = plan.Cost });
    }

    private void Face(Soldier s, double bearing, int ticks)
    {
        Note(new Turned(s.Id, s.Facing, Bearing.Wrap(bearing), ticks), Audience(s));
        s.Facing = Bearing.Wrap(bearing);
        SeeOpenings(s);
        MissTheCore(s);
        SeeSmoke(s);
        SettleAll(s);
    }

    /// <summary>He swings round to fire at somebody behind him. If the man is not there he has turned, and pays for no more than that.</summary>
    private bool TurnsAndSees(Soldier s, OrderPlan plan)
    {
        var target = _everyone[plan.Shot!.Target];
        var toward = Bearing.Of(s.Where, Of(s, target).Place) ?? s.Facing;
        var turning = Math.Min(plan.Cost, s.Stats.Costs.Turn(Rules.Prices.TurnPerSixth * Bearing.Apart(toward, s.Facing) / 60));
        Face(s, toward, turning);
        if (Of(s, target).InView) return true;
        FindBodies(s);

        s.Ap += plan.Cost - turning;
        Clock += turning;
        return false;
    }

    private void TakeStance(Soldier s, Stance stance, int ticks)
    {
        s.Stance = stance;
        Note(new StanceChanged(s.Id, stance, ticks), Audience(s));
        SettleAll(s);
    }

    /// <summary>He watches, and that is all he does this turn. One of ours waits with it for the end of the turn: until then he may still be told something else.</summary>
    private void Hold(Soldier s, HeldArc arc, int done)
    {
        TakeUp(s, arc);
        Clock = done;
        EndTurn();
    }

    private void TakeUp(Soldier s, HeldArc arc)
    {
        if (Bearing.Apart(s.Facing, arc.Bearing) > 1) Face(s, arc.Bearing, 4);
        s.Held = arc;
        s.Watches = arc;
        Note(new ArcHeld(s.Id, arc), s.Side.Flag());
    }

    /// <summary>Whether one of ours who has done nothing since goes on watching when the turn ends, and at what price.</summary>
    private (HeldArc Arc, int Cost)? KeepsWatching(Soldier s)
        => s.Watches is { } arc && s.Stats.Costs.Handle(arc.Ambush ? Rules.Prices.ArmAmbush : Rules.Prices.Overwatch) is var price && PlanHold(s, new EndTurnOrder(), price, arc.Degrees).Allowed ? (arc, price) : null;
}
