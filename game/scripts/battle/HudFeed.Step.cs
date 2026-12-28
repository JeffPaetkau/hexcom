using System.Linq;
using Hexcom.Game.Interface;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// The small card of the next step, while he is moved by keys. It says less than the card of a place pointed at: he is there in a second and can look.
public sealed partial class HudFeed
{
    private StepView? StepOf(HexView? card)
    {
        if (_intent.Next is not { } next) return null;
        var plan = next.Plan;
        var moves = plan.Order is MoveOrder;
        // What is certain before what is only possible, and of each only the first: there is one line for it.
        var sure = card?.Risks.FirstOrDefault(r => r != Little) ?? (card is { Watchers.Count: > 0 } ? $"{_stage.NameOf(int.Parse(card.Watchers[0]))}{More(card.Watchers.Count)} would see him" : null);
        return new StepView
        {
            At = At(next.To), Cost = plan.Allowed ? plan.Cost : null, Heard = plan.Allowed && moves ? (float)_survey.HeardAt(_intent.Pace) : null,
            Danger = !plan.Allowed ? null : sure ?? card?.Perhaps.FirstOrDefault()?.Words, Sure = sure is not null, Asks = next.Asks, Armed = next.Armed,
            Refusal = plan.Allowed ? null : card?.WhyNot ?? plan.Refusal ?? "No way there",
            Paces = _intent.Paces.Select(p => (p.ToString(), p switch { Gait.Crouched => "crouch", Gait.Run => "run", _ => "walk" })).ToArray(), Pace = _intent.Pace.ToString(),
        };
    }

    private static string More(int all) => all > 1 ? $" and {all - 1} more" : "";
}
