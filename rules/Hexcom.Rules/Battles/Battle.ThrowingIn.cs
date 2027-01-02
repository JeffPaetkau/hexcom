using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Battles;

// Something thrown in at a door: open, throw, pull it shut, in one movement. For as long as the door stands open everybody sees through it, and may act.
public sealed partial class Battle
{
    /// <summary>Somebody nearer than this to the line of a door stands in it, metres.</summary>
    private const double InTheDoorway = 0.35;

    private OrderPlan PlanThrowIn(Soldier s, ThrowInOrder toss)
    {
        var id = toss.DoorId;
        if (Site.Doors.FirstOrDefault(d => d.Id == id) is not { } door) return No(toss, "No such door");
        var field = FieldOf(s.Side);
        var feet = Field.Stand(s.Where).Plan;
        if (Field.ToDoor(id, feet) > Rules.Mission.Reach) return No(toss, "Too far away");
        if (field.IsLocked(id) && s.Side == Side.Player) return No(toss, "Locked");
        if (Field.ToDoor(id, feet) < InTheDoorway) return No(toss, "He stands in the doorway himself");
        if (InDoorway(id, o => o.Side == s.Side || (o.InPlay ? InViewOf(s.Side, o) : KnownFallen(s.Side, o))) is { } blocks)
            return No(toss, $"{(blocks.Side == s.Side ? blocks.Name : "Somebody")} {(blocks.InPlay ? "stands" : "lies")} in the doorway: it cannot be shut");
        if (!Beyond(door, feet, toss.At)) return No(toss, "That is not behind the door");

        var throws = PlanThrow(s, new ThrowOrder(toss.At, toss.Kind), s.Where, s.Stance, int.MaxValue / 2, id);
        if (throws.Throw is null) return throws with { Order = toss };

        var costs = s.Stats.Costs;
        var opens = !field.IsOpen(id);
        var open = opens ? costs.Handle(field.IsCracked(id) ? Rules.Prices.Door - Rules.Prices.Crack : Rules.Prices.Door) : 0;
        var thrown = open + throws.Cost;
        var shut = thrown + costs.Handle(Rules.Prices.PullShut);
        var heard = toss.Kind switch { GrenadeKind.Frag => Rules.Noise.Blast, GrenadeKind.Gas => Rules.Quiet.CanisterHeard, _ => Rules.Smoke.PopMetres };
        var witnesses = Hearers(s, s.Where, Rules.Noise.Door).Concat(throws.Witnesses).GroupBy(w => w.Enemy).Select(g => g.OrderByDescending(w => w.After).First()).ToList();
        var plan = Priced(s, toss, shut, witnesses);
        return plan with
        {
            Throw = throws.Throw, Blast = throws.Blast, Gas = throws.Gas, Smoke = throws.Smoke,
            Warning = throws.Warning,
            Door = DoorFrom(s, id, s.Where, s.Stance),
            TurnsTo = Field.IntoOpening(id, feet),
            In = new ThrowInPlan(id, opens, open, thrown, shut, Rules.Noise.Door, heard, door.Matter == Matter.Light, KnownInside(s, id, toss.At)),
        };
    }

    private IReadOnlyList<InsidePlan> KnownInside(Soldier s, string doorId, Hex at)
    {
        var field = FieldOf(s.Side);
        var room = field.Suppose(doorId, false, () => GasFrom(field, at)).Covers.ToHashSet();
        var inside = _everyone.Where(o => o.Side == s.Side && o.InPlay && room.Contains(o.Hex)).Select(o => new InsidePlan(o.Id, true, 1, 0)).ToList();
        foreach (var c in Contacts(s.Side).Where(c => c.Rung >= Rung.Searching).DistinctBy(c => c.Subject))
            if (room.Contains(c.Place)) inside.Add(new InsidePlan(c.Subject, c.InView, StillThere(c), c.RoundsOld));
        return inside;
    }

    private Soldier? InDoorway(string doorId, Func<Soldier, bool> counts)
        => _everyone.FirstOrDefault(o => (o.InPlay || o.Down) && Field.ToDoor(doorId, Field.Stand(o.Where).Plan) < InTheDoorway && counts(o));

    /// <summary>
    /// Whether a place is behind a door: on the other side of the line it hangs on, and in there. That line goes on past the corner of the house, and out there
    /// nothing is behind it.
    /// </summary>
    private bool Beyond(Door door, Point from, Hex at)
    {
        double Side(Point p) => (door.B.X - door.A.X) * (p.Z - door.A.Z) - (door.B.Z - door.A.Z) * (p.X - door.A.X);
        return Side(from) * Side(Field.Stand(at).Plan) < 0 && Field.BuildingAt(at) == Field.BuildingAt(Field.Beyond(door.Id, from, 1).Hex());
    }

    /// <summary>See <see cref="SideView.Behind"/>.</summary>
    internal bool BehindDoor(string id, Hex at) => Active is { } s && Site.Doors.FirstOrDefault(d => d.Id == id) is { } door && Beyond(door, Field.Stand(s.Where).Plan, at);

    /// <summary>See <see cref="SideView.BestThrowIn"/>.</summary>
    internal OrderPlan BestThrowIn(string doorId, GrenadeKind kind)
    {
        var s = Active!;
        if (Site.Doors.FirstOrDefault(d => d.Id == doorId) is not { } door) return Plan(new ThrowInOrder(doorId, s.Hex, kind));
        var feet = Field.Stand(s.Where).Plan;
        var field = FieldOf(s.Side);
        var behind = field.Nearest(Field.Beyond(doorId, feet, 2)) ?? s.Hex;
        var room = field.Suppose(doorId, false, () => GasFrom(field, behind)).Covers.ToHashSet();
        var best = Plan(new ThrowInOrder(doorId, behind, kind));
        if (best.Throw is null && best.Refusal is { } why && !why.EndsWith("in the way", StringComparison.Ordinal)) return best;

        var middle = Field.MiddleOf(doorId);
        var worth = best.Throw is null ? double.MinValue : Worth(best);
        for (var q = -6; q <= 6; q++)
        for (var r = -6; r <= 6; r++)
        {
            var at = new Hex(behind.Q + q, behind.R + r);
            if (at == behind || !room.Contains(at) || !field.CanStand(at) || at.Point().DistanceTo(middle) > 6 || !Beyond(door, feet, at)) continue;
            var plan = Plan(new ThrowInOrder(doorId, at, kind));
            if (plan.Throw is not null && Worth(plan) is var w && w > worth + 1e-6) (best, worth) = (plan, w);
        }

        return best;

        double Worth(OrderPlan plan)
        {
            double sum = 0;
            bool Ours(int who) => _everyone[who].Side == s.Side;
            foreach (var v in plan.Blast?.Victims ?? Array.Empty<BlastVictim>()) sum += (Ours(v.Soldier) ? -3 : 1) * v.ExpectedDamage;
            foreach (var v in plan.Gas?.Inside ?? Array.Empty<GasVictim>()) sum += (Ours(v.Soldier) ? -60 : 20) * v.Chance;
            foreach (var c in plan.Smoke?.Cuts ?? Array.Empty<CutView>()) sum += 5 * (c.Before - c.After);

            // With nobody known of, some three metres in, where it does not roll back out and gets at most of the room.
            var landings = plan.Blast?.Landings ?? plan.Gas?.Landings ?? plan.Smoke!.Landings;
            sum -= 20 * landings.Where(l => l.FallsShort || !Beyond(door, feet, l.At)).Sum(l => l.Chance);
            return sum - 0.3 * Math.Abs(((ThrowInOrder)plan.Order).At.Point().DistanceTo(middle) - 3);
        }
    }

    /// <summary>
    /// Each part at its time, so that whoever sees him through the open door can act before it is shut again. Whoever is stopped after it has left his hand has
    /// thrown it, and the door stays open.
    /// </summary>
    private void ThrowIn(Soldier s, ThrowInOrder toss, ThrowInPlan plan)
    {
        var id = toss.DoorId;
        var landed = s.Hex;

        // Nobody whom the shut door will hide him from fires at him once it is shut.
        var behind = Opponents(s).Where(o => Field.Suppose(id, false, () => Field.LookAt(o.Where, o.Stance, s.Where, s.Stance, true, true)) is { Rounds: 0, Beams: 0 }).Select(o => o.Id).ToHashSet();
        var run = new Running(s, Clock, Array.Empty<PathStep>()) { Shuts = (plan.ShutAt, behind) };
        void Then(int tick, bool needsHim, Action what) => run.Acts.Enqueue(new Doing(tick, needsHim, what));

        if (plan.Opens)
            Then(plan.OpenAt, true, () =>
            {
                if (Field.IsLocked(id) && s.Side == Side.Player) FindItShut();
                else
                {
                    MoveDoor(s, id, DoorState.Open, Clock);
                    Watch(s);
                }
            });

        // While he swings his arm he is looked at as on a walk, every few steps' time.
        const int glance = 10;
        for (var tick = plan.OpenAt + glance; tick < plan.ThrownAt; tick += glance) Then(tick, true, () => Watch(s));

        Then(plan.ThrownAt, true, () =>
        {
            Watch(s);

            // He had thought it stood open. He finds it shut, and thinks again.
            if (!Field.IsOpen(id)) FindItShut();
            else (landed, run.Thrown) = (LetsFly(s, toss.At, toss.Kind, Clock), true);
        });
        Then(plan.ShutAt, true, () =>
        {
            Watch(s);
            if (InDoorway(id, _ => true) is null) MoveDoor(s, id, DoorState.Shut, Clock);
        });
        Then(plan.ShutAt, false, () => GoesOff(s, toss.Kind, landed, Clock));
        Run(run);

        void FindItShut()
        {
            if (_mistaken[(int)s.Side].Contains(id)) Learn(s, id, Clock, asItHappened: false, forced: false);
            run.Acts.Clear();
            s.Ap += plan.ShutAt - run.Tick;
        }
    }

    /// <summary>The next thing to be done, if there is still somebody to do it.</summary>
    private static Doing? NextAct(Running run)
    {
        var able = run.Subject is { InPlay: true, Coughs: false };
        while (run.Acts.TryPeek(out var next))
        {
            if (able || !next.NeedsHim) return next;
            run.Acts.Dequeue();
            if (!run.Thrown) run.Acts.Clear();
        }

        return null;
    }

    /// <summary>It leaves his hand and comes down somewhere.</summary>
    private Hex LetsFly(Soldier s, Hex at, GrenadeKind kind, int tick, double? peak = null)
    {
        switch (kind)
        {
            case GrenadeKind.Smoke: s.Smokes--; break;
            case GrenadeKind.Gas: s.Gases--; break;
            default: s.Grenades--; break;
        }

        return Fling(s, at, kind, tick, peak);
    }

    private void GoesOff(Soldier thrower, GrenadeKind kind, Hex landed, int tick)
    {
        switch (kind)
        {
            case GrenadeKind.Smoke: Grow(thrower, landed, tick); break;
            case GrenadeKind.Gas: LetOffGas(thrower, landed, tick); break;
            default: Burst(thrower, landed, tick); break;
        }
    }
}
