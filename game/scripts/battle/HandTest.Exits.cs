using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

public sealed partial class HandTest
{
    /// <summary>What is drawn as a way out is where one can leave: hex by hex, for all of them.</summary>
    private async Task Exits()
    {
        foreach (var paint in PaintWays()) paint();
        await Frames(2);
        var view = _referee.View;
        var all = view.Field.Standable().ToList();
        foreach (var exit in view.Mission.Exits)
        {
            bool Drawn(Hex h) => InWayOut(exit.Id, h);
            var (drawn, leaves) = (all.Where(Drawn).ToHashSet(), all.Where(h => view.ExitAt(h)?.Id == exit.Id).ToHashSet());
            Check($"{exit.Name}: the ground drawn is the {leaves.Count} hexes one can leave from", leaves.Count > 0 && drawn.SetEquals(leaves), $"{drawn.Except(leaves).Count()} drawn too many, {leaves.Except(drawn).Count()} missing, as {string.Join(" ", drawn.Except(leaves).Concat(leaves.Except(drawn)).Take(4).Select(h => h.Centre))}");
        }

        // One step before it, where somebody can get there now.
        if (view.Active is not { } me || view.Round == 1) return;
        var before = view.Reach(me, _intent.Pace).All.Where(r => r.Cost > 0 && view.ExitAt(r.Hex) is null && Enumerable.Range(0, 6).Any(i => view.ExitAt(r.Hex.Neighbour(i)) is not null)).OrderBy(r => r.Cost).Select(r => (Hex?)r.Hex).FirstOrDefault();
        if (before is not { } to || !_intent.Give(new MoveOrder(to, _intent.Pace))) return;
        for (var i = 0; i < 900 && !(_intent.Open && !_referee.Busy); i++) await Frames(1);
        await Frames(3);
        var leave = _intent.Actions.FirstOrDefault(a => a.Id == "leave");
        GD.Print($"hand: {me.Name} has {me.Ap}, {leave?.Word}, {leave?.Cost} AP, {leave?.Refusal}");
        Check("one step before it the button says so, with the price of both", _referee.View.Active?.Hex != to || leave is { Word: "1 step short", Cost: > 5, Refusal: { } why } && why.StartsWith("One step short"));
    }
}
