using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Game.Interface;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// How he holds himself, and at what pace he goes: the stance first, for which there is a button and a price, and the pace out of it.
public sealed partial class Intent
{
    private static readonly IReadOnlyList<string> Upright = new[] { "walk", "run" };

    /// <summary>Of whoever takes the core: said before, for afterwards it is too late to choose another.</summary>
    internal const string Laden = "He will walk with it: no running";

    public Gait Pace => _survey.Going;

    /// <summary>For the tests: how many places the ground shows as within his reach.</summary>
    internal int Shown => _survey.Reach?.All.Count() ?? 0;

    private static string Named(Gait pace) => pace switch { Gait.Crouched => "sneak", Gait.Run => "run", _ => "walk" };

    private static Order Changed(Soldier me) => new StanceOrder(me.Stance == Stance.Standing ? Stance.Crouching : Stance.Standing);

    private ActionView StanceOf(Soldier me)
    {
        var plan = _survey.Plan(Changed(me));
        var down = me.Stance == Stance.Standing;
        return new ActionView
        {
            Id = "stance", Kind = down ? ActionKind.Crouch : ActionKind.Stand, Name = down ? "Crouch" : "Stand up", Cost = plan.Cost,
            Refusal = plan.Cost > me.Ap ? $"{Survey.Short(plan.Cost - me.Ap)}: he has {me.Ap} left" : plan.Refusal,
            Detail = down ? "Lower, quieter and harder to hit. He sneaks then: the ground shows how far." : "Easier to see and to hit. He walks or runs then: the ground shows how far.",
        };
    }

    private ActionView PaceOf(Soldier me) => new()
    {
        Id = "pace", Kind = ActionKind.Pace, Name = "Pace", Pace = Named(Pace), Paces = me.Stance == Stance.Standing && !_survey.BoundToWalk(me) ? Upright : Array.Empty<string>(),
        Refusal = me.Stance == Stance.Crouching ? "Stand up to walk or run" : _survey.BoundToWalk(me) ? "Cannot run with the core" : null,
        Detail = "Running he is quickest and heard far off, has no aimed shot, and a long run costs points of his next turn.",
    };

    /// <summary>He goes at this pace from his next order on. It costs nothing until then.</summary>
    public void SetPace(Gait pace)
    {
        if (!Open || _referee.Busy || Me is not { Stance: Stance.Standing } || pace == Pace) return;
        _survey.SetPace(pace);
        Relist();
    }

    /// <summary>While the button for getting down or up is pointed at, or its key held, the ground shows what he could reach then.</summary>
    private void Foreshow()
    {
        var wanted = Open && !_referee.Busy && Mode == Mode.Move && _hud.WeighsStance && Me is { } me && _survey.Plan(Changed(me)).Allowed;
        if (wanted == _survey.Foreshows) return;
        _survey.Foreshows = wanted;
        Version++;
    }
}
