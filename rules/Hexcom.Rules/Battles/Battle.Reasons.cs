using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Battles;

// Why not, and why so bad: what a player wants to hear when an order is refused or a chance is lower than it was a moment ago.
public sealed partial class Battle
{
    /// <summary>More points than any way across a site costs.</summary>
    private const int WholeGround = 3000;

    private Landmarks? _landmarks;

    /// <summary>He cannot be there this turn: how much he is short of, and which way he would have to go.</summary>
    private OrderPlan TooFar(Soldier s, MoveOrder move)
    {
        var ways = WaysOf(s, move.Gait, WholeGround);
        if (!ways.Has(move.To)) return No(move, OnlyLocked(s, move.To) ? "The only way there is through a locked door" : "There is no way there");

        var steps = ways.PathTo(move.To, s.Facing, StanceCost(s, move.Gait));
        var (cost, turn) = (steps[^1].Tick, Turning(steps));
        var by = turn is { } at ? ByTheDoor(steps) ?? Round(at) : null;
        return No(move, $"Too far by {Points(cost - s.Ap)}{(by is null ? "" : $": the way goes {by}")}") with
        {
            Cost = cost, ApAfter = s.Ap - cost, BankAfter = 0,
            Far = new FarMove(cost, cost - s.Ap, Length(steps), by, turn, steps),
        };

        string Round(Hex hex)
        {
            var words = (_landmarks ??= new Landmarks(Field)).Via(hex);
            return words.StartsWith("through ", StringComparison.Ordinal) ? words
                : words.StartsWith("at ", StringComparison.Ordinal) ? "through " + words[3..]
                : words.StartsWith("on ", StringComparison.Ordinal) ? "over " + words[3..]
                : words.StartsWith("out ", StringComparison.Ordinal) ? "a long way round"
                : "round " + words;
        }
    }

    internal (Place Exit, double Metres)? NearestExit(Soldier s)
    {
        if (ExitAt(s.Hex) is { } here) return (here, 0);
        var ways = WaysOf(s, Gait.Walk, WholeGround);
        var best = ways.Hexes.Where(h => ExitAt(h) is not null).OrderBy(ways.PriceOf).Select(h => (Hex?)h).FirstOrDefault();
        return best is { } at ? (ExitAt(at)!, Length(ways.PathTo(at, s.Facing))) : null;
    }

    private static string Points(int points) => points == 1 ? "1 point" : $"{points} points";

    private static double Length(IReadOnlyList<PathStep> steps)
        => steps.Zip(steps.Skip(1), (a, b) => a.Spot.DistanceTo(b.Spot)).Sum();

    /// <summary>To a place close by on the other side of a building's wall he goes round by its door, and that is what there is to say, whatever stands by the way.</summary>
    private string? ByTheDoor(IReadOnlyList<PathStep> steps)
    {
        const double closeBy = 5;
        if (steps[0].Spot.DistanceTo(steps[^1].Spot) > closeBy) return null;
        var houses = steps.Select(p => Field.BuildingAt(p.Hex)).ToList();
        return houses[0] is { } left && houses.Any(h => h != left) ? $"out by the door of the {left.Name.ToLowerInvariant()}"
            : houses[^1] is { } into && houses[0] != into ? $"in by the door of the {into.Name.ToLowerInvariant()}" : null;
    }

    /// <summary>Where a way that is not about straight is furthest off the straight line; null for one that goes there directly.</summary>
    private static Hex? Turning(IReadOnlyList<PathStep> steps)
    {
        Spot from = steps[0].Spot, to = steps[^1].Spot;
        if (Length(steps) < 1.25 * from.DistanceTo(to) + 2) return null;
        return steps.MaxBy(p => Sites.Plan.DistanceTo(from.Plan, to.Plan, p.Spot.Plan))!.Hex;
    }

    /// <summary>Somebody with keys could get there.</summary>
    private bool OnlyLocked(Soldier s, Hex to)
        => s.Side == Side.Player && FieldOf(s.Side).Explore(s.Hex, WholeGround, new Walker(1, 1, Keys: true), Array.Empty<Hex>()).Has(to);

    /// <summary>
    /// A throw from a hex he is not in yet, over the ground as his side knows it and with the doors as they stand now. The points are those he
    /// would have left there, and if he cannot be there this turn that is the answer.
    /// </summary>
    internal OrderPlan PlanThrowFrom(Soldier s, Hex from, Stance stance, ThrowOrder toss)
    {
        var gait = stance == Stance.Crouching ? Gait.Crouched : Gait.Walk;
        if (from == s.Hex) return PlanThrow(s, toss, s.Where, stance, s.Ap - StanceCost(s, gait));
        if (StepsTo(s, from, gait, s.Ap) is { Count: > 0 } steps) return PlanThrow(s, toss, from, stance, s.Ap - steps[^1].Tick);

        var move = PlanMove(s, new MoveOrder(from, gait));
        return No(toss, move.Refusal!) with { Far = move.Far };
    }

    /// <summary>What to say of a chance that is worse because of what he has already loosed off this turn.</summary>
    private static string? WorseFor(int earlier, double by)
        => by <= 0 ? null : $"{earlier switch { 1 => "Second", 2 => "Third", 3 => "Fourth", _ => "One more" }} attack this turn: {Points((int)Math.Round(by * 100))} worse";
}
