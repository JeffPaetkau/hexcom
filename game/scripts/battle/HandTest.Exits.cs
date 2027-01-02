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

        if (view.Mission.Core is CoreState.Carried or CoreState.Out) { await GoingOut(); return; }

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

    /// <summary>The core is ours: pointed at, a hex of the way out says whether he gets out, and a right click asks what is meant.</summary>
    private async Task GoingOut()
    {
        async Task Over() { for (var i = 0; i < 1500 && !(_intent.Open && !_referee.Busy); i++) await Frames(1); await Frames(3); }
        Hex? Next(int least) => _referee.View.Active is { } s ? _referee.View.Reach(s, _intent.Pace).All.Where(r => r.Cost > 0 && r.Hex != s.Hex && r.ApAfter >= least && _referee.View.ExitAt(r.Hex) is not null).OrderBy(r => r.Cost).Select(r => (Hex?)r.Hex).FirstOrDefault() : null;
        if (_referee.View.Active is not { } me || Next(15) is not { } to) { GD.Print("hand: nobody can get out from here"); return; }
        await Point(to);
        var (card, only) = (_hud.State.Hover, _referee.View.Plan(new MoveOrder(to, _intent.Pace)));
        Check("its card says first what he has left after leaving", card?.Exit is { Can: true } exit && exit.Words == $"Out from here: 5 AP, {only.ApAfter - 5} left after it", $"{card?.Exit?.Words} of {only.ApAfter}");
        await Picture();
        await Right(_at);
        Check("a right click there asks", _intent.Offered is { Count: 2 } rows && rows[0].Cost == only.Cost + 5 && rows[1].Cost == only.Cost && _referee.View.Active?.Hex == me.Hex, $"{string.Join(", ", _intent.Offered ?? [])}");
        await Picture();
        await Press(Key.Escape);
        Check("Esc takes the question away and nobody has moved", _intent.Offered is null && _intent.Open && _referee.View.Active?.Hex == me.Hex);
        await Right(_at);
        await Click(_at + new Vector2(40, 30));
        await Over();
        var now = _stage.OwnOf(me.Id);
        Check("only go there: he stands there and has not left", now is { Left: false } && now.Hex == to, $"{now?.Hex} {to}");
        if (_referee.View.Active?.Id != me.Id || now is not { Left: false, Ap: >= 5 }) return;
        Check("and End turn would say so", _hud.State.CanLeave == me.Name, _hud.State.CanLeave ?? "nobody");
        if (Next(5) is not { } further) return;
        await Point(further);
        await Right(_at);
        await Click(_at + new Vector2(40, 0));
        await Over();
        Check("go and leave: he is out", _stage.OwnOf(me.Id) is { Left: true }, $"{_stage.OwnOf(me.Id)?.Hex} {further}");
    }
}
