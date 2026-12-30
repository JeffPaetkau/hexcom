using System;
using System.Linq;
using Hexcom.Game.Interface;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;

namespace Hexcom.Game.Play;

// The small card of the next step, while he is moved by keys. It says less than the card of a place pointed at: he is there in a second and can look.
public sealed partial class HudFeed
{
    private StepView? StepOf(HexView? card)
    {
        if (_intent.Tally is { } tally && _stage.OwnOf(_stage.Active) is { } walker)
            return new StepView
            {
                At = At(walker), Cost = tally.Spent, Left = tally.Left, Heard = (float)_survey.HeardAt(_intent.Pace), Paces = Paces(), Pace = _intent.Pace.ToString(),
            };
        if (TossOf() is { } toss) return toss;
        // With his head out it is not the next step that he thinks of.
        if (_intent.Back is { } back && _stage.OwnOf(_stage.Active) is { } leans)
            return new StepView { At = At(leans), Refusal = back, Middle = true, Looks = _intent.Looks, Paces = Array.Empty<(string, string)>(), Pace = "" };
        if (_intent.Next is not { } next) return null;
        // While he comes round it is the turn that costs, and the place is his own.
        if (_intent.Turns is { } turn && _stage.OwnOf(_stage.Active) is { } own) return new StepView { At = At(own.Hex), Cost = turn, Why = "to turn", Paces = Array.Empty<(string, string)>(), Pace = "" };
        var plan = next.Plan;
        var moves = plan.Order is MoveOrder or StrideOrder;
        // What is certain before what is only possible, and of each only the first: there is one line for it.
        var sure = card?.Risks.FirstOrDefault(r => r != Little) ?? (card is { Watchers.Count: > 0 } ? $"{_stage.NameOf(int.Parse(card.Watchers[0]))}{More(card.Watchers.Count)} might see him" : null);
        return new StepView
        {
            At = next.Free && plan.Move is { } goes ? goes.Steps[^1].Spot.ToVector() : At(next.To), Cost = plan.Allowed ? plan.Cost : null,
            Why = !plan.Allowed ? null : next.Free ? (plan.Move!.Metres > 0.95 ? "a metre" : $"for {plan.Move.Metres:0.0} m") + (Dear(plan) is { } dear ? ", " + dear : "") : Dear(plan), Heard = plan.Allowed && moves ? (float)_survey.HeardAt(_intent.Pace) : null,
            Danger = !plan.Allowed ? null : sure ?? card?.Perhaps.FirstOrDefault()?.Words ?? plan.Warning, Sure = sure is not null, Asks = next.Asks, Armed = next.Armed,
            Refusal = plan.Allowed ? null : card?.WhyNot ?? plan.Refusal ?? "No way there",
            Paces = Paces(), Pace = _intent.Pace.ToString(), Looks = _intent.Looks,
        };
    }

    private (string, string)[] Paces() => _intent.Paces.Select(p => (p.ToString(), p switch { Gait.Crouched => "crouch", Gait.Run => "run", _ => "walk" })).ToArray();

    /// <summary>What makes a step dear: a rise of half a metre doubles it, and on ground without a mark on it nobody sees that coming.</summary>
    private static string? Dear(OrderPlan plan) => plan.Move is not { Steps: [var from, .., var to] } move ? null : (to.Kind, to.Spot.Y - from.Spot.Y) switch
    {
        (StepKind.Walk, > 0.12) => "uphill",
        (StepKind.Walk, < -0.3) => "downhill",
        _ => move.StanceCost == 0 ? null : move.Gait == Gait.Crouched ? "crouching" : "rising",
    };

    private static string More(int all) => all > 1 ? $" and {all - 1} more" : "";
}
