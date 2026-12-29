using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

// Walking by hand: from any spot to any other, a piece at a time. Many short orders have to come to what one long one does. So the price is summed exactly
// over the turn, and he is heard once a metre, as from hex to hex. A look is worth the time it lasts, and may be taken after every piece. Who may answer it is
// asked once for the whole walk, as in a way ordered at once, or the key would be more dangerous than the mouse.
public sealed partial class Battle
{
    /// <summary>A walk by hand as it goes on from order to order.</summary>
    private sealed class Afoot
    {
        public required Soldier Who { get; init; }

        public Gait Gait;

        /// <summary>Metres since he was last heard.</summary>
        public double Unheard;
    }

    private Afoot? _byHand;

    /// <summary>
    /// A walk by hand, by strides or from hex to hex, as long as it lasts: until he halts or does something else. For the others it is one way, of which
    /// they see only the beginning. They are asked about it once, take him to go on as he is going, and what they have begun comes to its end wherever he is
    /// by then, in this piece or in one that has not been ordered yet.
    /// </summary>
    private sealed class Walk
    {
        public required Soldier Who { get; init; }

        public readonly HashSet<int> Asked = new();

        public readonly Dictionary<int, double> Declined = new();

        /// <summary>Those he startled who had no shot, since he would have been gone by the time it came.</summary>
        public readonly HashSet<int> Missed = new();

        /// <summary>What is on its way to him between two pieces, by the battle's clock.</summary>
        public readonly List<Pending> Flights = new();
    }

    private Walk? _walk;

    private Walk WalkOf(Soldier s) => _walk?.Who == s ? _walk : _walk = new Walk { Who = s };

    /// <summary>Sends somebody on his way. A piece of a walk takes up what the one before it left in the air.</summary>
    /// <param name="onward">Which way the others will think that he is going on; null if they cannot tell.</param>
    private void Go(Running run, double? onward, bool byHand)
    {
        if (byHand)
        {
            var walk = run.Of = WalkOf(run.Subject);
            run.Pending.AddRange(walk.Flights.Select(p => p with { At = p.At - run.Began }));
            walk.Flights.Clear();
            if (onward is { } bearing) run.Foresees = () => Foreseen(run, bearing);
        }

        Run(run);
    }

    /// <summary>
    /// How somebody walked by hand would go on for all the others can tell: the same way at the same pace, along whatever he comes up against, by the doors
    /// and the people they know of, as long as his points last.
    /// </summary>
    private IReadOnlyList<PathStep> Foreseen(Running run, double bearing)
    {
        var s = run.Subject;
        var (theirs, rate) = (FieldOf(s.Side.Other()), RateOf(s, run.Gait));
        var bodies = _everyone.Where(o => o != s && (o.InPlay && o.Side != s.Side || o.Down) && (o.Side != s.Side || (o.Down ? KnownFallen(s.Side.Other(), o) : InViewOf(s.Side.Other(), o))))
            .Select(o => (Field.Stand(o.Where), o.Down ? Rules.Moving.OverFallen : Rules.Moving.Shoulders)).ToList();
        var way = run.Steps.ToList();
        var last = way[^1];
        double sum = 0;
        for (var blocked = false; !blocked;)
        {
            // A metre at a time, as from hex to hex.
            var at = way[^1].Where;
            var before = sum;
            for (var i = 0; i < 4 && !blocked; i++)
                if (theirs.Glide(at, bearing, Field.LongestPiece, bodies, _ => false, out _) is { } piece && Math.Round(sum + piece.Price * rate) <= s.Ap) (at, sum) = (piece.To, sum + piece.Price * rate);
                else blocked = true;
            if (sum > before) way.Add(new PathStep(at.Hex, at.Free!.Value, last.Tick + (int)Math.Round(sum), last.Facing, StepKind.Walk) { Free = true });
        }

        return way;
    }

    /// <summary>
    /// He has halted, or does something else, which is the same: it is as if he had been sent to where he stands and no further. What was on its way to him comes
    /// to its end there. Who held his fire only because he was as good as gone may think again.
    /// </summary>
    private void Settle(Soldier s, Walk walk, Action? then)
    {
        _walk = null;
        var run = new Running(s, Clock, Array.Empty<PathStep>()) { Asked = walk.Asked, Declined = walk.Declined, Again = walk.Missed, Then = then };
        walk.Asked.ExceptWith(walk.Missed);
        foreach (var id in walk.Missed) _startled.Add((id, s.Id));
        foreach (var flight in walk.Flights)
        {
            // Nobody who was waiting for a better moment on his way waits any longer.
            var waits = walk.Flights.Where(p => !p.Lands && p.Offer == flight.Offer).Select(p => Math.Max(0, p.At - Clock)).FirstOrDefault();
            run.Pending.Add(flight with { At = Math.Max(0, flight.At - Clock - waits) });
        }

        Run(run);
    }

    private double RateOf(Soldier s, Gait gait) => s.Stats.Costs.Movement * Rules.Moving.At(gait) * (s.CarriesCore ? Rules.Moving.Carrying : 1);

    private OrderPlan PlanStride(Soldier s, StrideOrder stride)
    {
        if (stride.Metres is not (> 0 and <= StrideOrder.Longest)) return No(stride, $"Up to {StrideOrder.Longest} m at a time");
        var facing = Bearing.Wrap(stride.Facing ?? (stride.KeepFacing ? s.Facing : stride.Bearing));
        if (stride.Gait == Gait.Run && Bearing.Apart(stride.Bearing, facing) > 90) return No(stride, "He cannot run backwards");

        var field = FieldOf(s.Side);
        var (stance, rate) = (StanceCost(s, stride.Gait), RateOf(s, stride.Gait));
        var others = Known(s).ToList();
        var bodies = others.Select(o => (field.Stand(o.Where), o.Down ? Rules.Moving.OverFallen : Rules.Moving.Shoulders)).ToList();
        var taken = others.Select(o => o.Hex).ToHashSet();
        var low = StanceOf(stride.Gait) == Stance.Crouching;
        var mates = others.Where(o => o.Side == s.Side && !o.Down).Select(o => o.Stance == Stance.Crouching && !low
            ? new Mate(o.Id, field.Stand(o.Where), Rules.Moving.NearLow, Passing.LeaningOver) : new Mate(o.Id, field.Stand(o.Where), Rules.Moving.Near, Passing.SideOn)).ToList();
        var solid = others.Where(o => o.Side != s.Side || o.Down).Select(o => (field.Stand(o.Where), o.Down ? Rules.Moving.OverFallen : Rules.Moving.Shoulders)).ToList();
        IReadOnlyList<MakesRoom> room = Array.Empty<MakesRoom>();
        var by = false;

        var steps = new List<PathStep> { new(s.Hex, field.Stand(s.Where), stance, s.Facing, StepKind.Walk) { Free = s.Free is not null } };

        // Turning is free as far as his steps carry him round, or a tiny step would be a way to look about for nothing.
        double sum = s.Stats.Costs.Posture * Rules.Prices.TurnPerSixth * Math.Max(0, Bearing.Apart(s.Facing, facing) - s.Swivel) / 60, metres = 0;
        var (blocks, dear) = (Blocks.Nothing, false);
        var pieces = (int)Math.Ceiling(stride.Metres / Field.LongestPiece - 1e-6);
        for (var i = 0; i < pieces; i++)
        {
            // One of ours in the way is gone round, or makes room.
            var heading = stride.Bearing;
            var here = field.Stand(steps[^1].Where);
            if (field.InFront(here, stride.Bearing, mates) is { } mate)
            {
                if (field.Round(here, stride.Bearing, mate, bodies) is { } round) heading = round;
                else if (here.Plan.DistanceTo(mate.At.Plan) < Rules.Moving.Shoulders + stride.Metres / pieces + 0.05)
                {
                    var before = sum;
                    if (field.GetBy(steps[^1].Where, stride.Bearing, mate, s.Id, mates, solid, rate, spent => stance + Points(before + spent)) is { } passage)
                    {
                        if (passage.Paces[^1].Tick > s.Ap)
                        {
                            (dear, by) = (true, true);
                            break;
                        }

                        steps.AddRange(passage.Paces.Select(p => new PathStep(p.To.Hex, p.To.Free!.Value, p.Tick, facing, StepKind.Walk) { Free = true, Squeezes = p.By, Room = p.By is null ? default : p.Room, Passing = p.Passing }));
                        sum += passage.Paces[^1].Price;
                        metres += passage.Paces.Sum(p => p.Metres);
                        room = passage.Room;
                        break;
                    }
                }
            }

            if (field.Glide(steps[^1].Where, heading, stride.Metres / pieces, bodies, taken.Contains, out var stops) is not { } piece)
            {
                blocks = stops;
                break;
            }

            var ticks = Points(sum + piece.Price * rate);
            if (dear = stance + ticks > s.Ap) break;
            sum += piece.Price * rate;
            metres += piece.Metres;
            steps.Add(new PathStep(piece.To.Hex, piece.To.Free!.Value, stance + ticks, facing, StepKind.Walk) { Free = true });
        }

        if (steps.Count == 1) return dear ? No(stride, by ? "Not enough points to get by" : "Not enough points") with { Cost = s.Ap + 1, ApAfter = -1, BankAfter = 0 } : No(stride, Words(blocks));

        var plan = Going(s, stride, new MoveOrder(steps[^1].Hex, stride.Gait, KeepFacing: true), steps);
        return plan with { Move = plan.Move! with { Metres = metres, Exactly = sum, Room = room, Stops = dear ? by ? "Not enough points to get by" : "Not enough points" : blocks == Blocks.Nothing ? null : Words(blocks) } };

        // What the turn's walks come to with this, less what they had come to before it.
        int Points(double more) => (int)(Math.Round(s.Walked + more, MidpointRounding.AwayFromZero) - Math.Round(s.Walked, MidpointRounding.AwayFromZero));

        static string Words(Blocks blocks) => blocks switch
        {
            Blocks.ShutDoor => "The door is shut", Blocks.LowThing => "There is something to climb over", Blocks.Steep => "Too steep", Blocks.Somebody => "Somebody is in the way",
            _ => "Something is in the way",
        };
    }

    /// <summary>Everybody else he knows to stand or lie somewhere, and goes round.</summary>
    private IEnumerable<Soldier> Known(Soldier s) => _everyone.Where(o => o != s && (o.InPlay || o.Down) && (o.Side == s.Side || (o.Down ? KnownFallen(s.Side, o) : InViewOf(s.Side, o))));

    private void Stride(Soldier s, StrideOrder stride, MovePlan move)
    {
        if (_byHand?.Who != s) _byHand = new Afoot { Who = s };
        _byHand.Gait = stride.Gait;
        if (move.StanceCost > 0) TakeStance(s, StanceOf(stride.Gait), move.StanceCost);
        if (stride.Gait == Gait.Run) s.Ran = s.Winded = true;
        s.Walked += move.Exactly;
        s.Swivel = Math.Min(Rules.Moving.TurnsPerMetre, Math.Max(0, s.Swivel - Bearing.Apart(s.Facing, move.Steps[^1].Facing)) + Rules.Moving.TurnsPerMetre * move.Metres);

        Go(new Running(s, Clock, move.Steps) { Gait = stride.Gait, ByHand = true, Room = move.Room, Asked = WalkOf(s).Asked, Declined = WalkOf(s).Declined }, stride.Bearing, true);
    }

    /// <summary>He has gone a piece: once a metre he is heard, like whoever goes from hex to hex.</summary>
    private void Tread(Soldier s, Gait gait, double metres)
    {
        if (_byHand is not { } walk) return;
        walk.Unheard += metres;
        if (walk.Unheard < 1 - 1e-6) return;
        var far = walk.Unheard;
        walk.Unheard = 0;
        Footfall(s, gait, far);
    }

    /// <summary>The walk by hand is over, if there was one: what has not been heard of it yet is heard now.</summary>
    private void Halt()
    {
        if (_byHand is not { } walk) return;
        _byHand = null;
        if (!walk.Who.InPlay) return;
        if (walk.Unheard > 0.05) Footfall(walk.Who, walk.Gait, walk.Unheard);
        Note(new MoveEnded(walk.Who.Id, walk.Who.Hex), Audience(walk.Who));
    }

    /// <summary>An opponent nobody had seen whom he would walk into.</summary>
    private Soldier? InTheWay(Soldier s, PathStep to)
        => Opponents(s).FirstOrDefault(o => o.InPlay && (o.Hex == to.Hex || Field.Stand(o.Where).DistanceTo(to.Spot) < Rules.Moving.Shoulders - 0.05));

    private Soldier? LiesAt(Spot at) => _everyone.FirstOrDefault(o => o.Down && Field.Stand(o.Where).DistanceTo(at) < Rules.Moving.OverFallen - 0.05);

    /// <summary>Stopped by somebody unseen while he was getting by a friend, he goes back to where there was room for both.</summary>
    private void BackToRoom(Soldier s)
    {
        if (_running is not { } run || run.Steps.Count == 0) return;
        bool Room(Where at) => !_everyone.Any(o => o != s && o.InPlay && o.Side == s.Side && Field.Stand(o.Where).DistanceTo(Field.Stand(at)) < Rules.Moving.Shoulders - 0.02);
        if (Room(s.Where) || run.Steps.Take(run.At + 1).LastOrDefault(p => Room(p.Where)) is not { } last) return;
        var (from, was) = (Field.Stand(s.Where), s.Hex);
        s.Where = last.Where;
        Note(new Stepped(s.Id, was, last.Hex, from, last.Spot, StepKind.Walk, s.Stance, s.Facing, 2, InViewOf(s.Side.Other(), s)) { Free = true, Squeezes = Friends(s).MinBy(f => Field.Stand(f.Where).DistanceTo(from))?.Id }, s.Side.Flag());
    }

    /// <summary>He was stopped: what he has not spent he has again.</summary>
    private static void GiveBack(Running run, int points)
    {
        run.Subject.Ap += points;
        if (run.ByHand) run.Subject.Walked = Math.Max(0, run.Subject.Walked - points);
    }

    // ---- from a spot back to the hexes ----

    /// <summary>The points it costs him to get to his hex's own place, from which every way by hexes is reckoned.</summary>
    internal int HomeCost(Soldier s, Gait gait)
        => s.Free is { } feet ? (int)Math.Round(feet.Plan.DistanceTo(Field.Stand(s.Hex).Plan) * Rules.Moving.Metre * RateOf(s, gait), MidpointRounding.AwayFromZero) : 0;

    /// <summary>A way by hexes begun from where he really stands: straight to its first hex if there is room, and otherwise by his own hex's place.</summary>
    private IReadOnlyList<PathStep> FromWhereHeStands(Soldier s, Gait gait, IReadOnlyList<PathStep> steps)
    {
        if (s.Free is not { } feet) return steps;
        var here = new PathStep(s.Hex, feet, StanceCost(s, gait), s.Facing, StepKind.Walk) { Free = true };
        var straight = steps.Count > 1 && steps[1] is { Kind: StepKind.Walk, Squeezes: null, Over: null } && FieldOf(s.Side).Open(feet, steps[1].Spot, Rules.Moving.Squeeze) && !Known(s).Any(o => Sites.Plan.DistanceTo(feet.Plan, steps[1].Spot.Plan, Field.Stand(o.Where).Plan) < Rules.Moving.Shoulders);
        return steps.Skip(straight ? 1 : 0).Prepend(here).ToList();
    }

    /// <summary>The hexes nobody else can stop in for him: his own, and one so near to where he stands that there would be no room.</summary>
    private IEnumerable<Hex> HexesOf(Soldier o)
        => o.Free is not { } feet ? new[] { o.Hex } : Enumerable.Range(0, 6).Select(o.Hex.Neighbour).Where(h => Field.CanStand(h) && Field.Stand(h).DistanceTo(feet) < Rules.Moving.Shoulders).Prepend(o.Hex);
}
