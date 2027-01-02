using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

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

        if (view.Active is { } at && view.Field.Site.Doors.Where(d => !view.Field.IsOpen(d.Id) && view.Plan(new DoorOrder(d.Id)) is { Allowed: false })
                .Select(d => (Door: d, Plan: view.Plan(new GoToOrder(new DoorOrder(d.Id), _intent.Pace)))).Where(t => t.Plan is { Allowed: true, First: not null }).OrderBy(t => t.Plan.Cost).FirstOrDefault() is { Plan: not null } far)
        {
            await ToADoor(at, far.Door, far.Plan);
            return;
        }

        // One that stands open already, if he is near it.
        if (view.Active is { } near && view.Field.Site.Doors.Where(d => view.Field.IsOpen(d.Id)).OrderBy(d => near.Hex.Point().DistanceTo(d.A)).FirstOrDefault() is { } open && near.Hex.Point().DistanceTo(open.A) < 4)
        {
            await Point(Hex.At((open.A.X + open.B.X) / 2, (open.A.Z + open.B.Z) / 2));
            await ThroughTheGap(open);
            return;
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

    /// <summary>A shut door further off: pointed at, its card has one price for going there and opening it, and one click does both.</summary>
    private async Task ToADoor(Soldier me, Door door, OrderPlan plan)
    {
        var field = _referee.View.Field;
        await Point(Hex.At((door.A.X + door.B.X) / 2, (door.A.Z + door.B.Z) / 2));
        var foot = field.Stand(plan.First!.At).ToVector();
        foreach (var high in new[] { 1.2f, 1.7f, 0.7f })
        {
            await Move(_camera.Lens.UnprojectPosition(new Vector3((float)(door.A.X + door.B.X) / 2, foot.Y + high, (float)(door.A.Z + door.B.Z) / 2)));
            if (_intent.Direct is not null) break;
        }
        var card = _hud.State.Hover;
        GD.Print($"hand: {me.Name} {me.Ap} AP, {door.Id}: {card?.Does}, {card?.Cost} AP; {card?.Way}; {string.Join("; ", card?.Risks.Select(r => r.Words) ?? [])}");
        Check("a door further off: one price for going there and opening it", card is { Does: not null, Way: not null } && card.Cost == plan.Cost, $"{card?.Cost} {plan.Cost} {_intent.HoverDoor} {_intent.Hover}");
        await Picture();
        await Right(_at);
        for (var i = 0; i < 1500 && !(_intent.Open && !_referee.Busy); i++) await Frames(1);
        Check("and he has gone there and opened it, or stopped before it", field.IsOpen(door.Id) || _referee.View.EventsFrom(0).OfType<StoppedBefore>().Any(), $"{_stage.OwnOf(me.Id)?.Hex} {plan.First!.At}");
        if (_referee.View.Field.IsOpen(door.Id)) await ThroughTheGap(door);
    }

    /// <summary>A door that stands open: the floor seen through it is the floor, and only its frame is the door.</summary>
    private async Task ThroughTheGap(Door door)
    {
        await Still();
        if (_referee.View.Active is not { } me) return;
        Vector2 a = door.A.ToVector(), b = door.B.ToVector();
        var reach = _referee.View.Reach(me, _intent.Pace).All.Where(r => r.Cost > 0 && r.Hex != me.Hex).Select(r => r.Hex).ToHashSet();
        int seen = 0, right = 0;
        var wrong = "";
        // All the way round, for from most sides there is no floor to be seen in the gap.
        for (var turn = 0; turn < 8; turn++, _camera.Turn(1), await Still())
        foreach (var hex in reach.Where(h => h.Point().DistanceTo(new((a.X + b.X) / 2, (a.Y + b.Y) / 2)) < 4).OrderBy(h => h.Point().DistanceTo(door.A)).ToList())
        {
            Vector3 eye = _camera.Lens.GlobalPosition, foot = _referee.View.Field.Stand(hex).ToVector();
            if (!Clear(hex) || Geometry2D.SegmentIntersectsSegment(new(eye.X, eye.Z), new(foot.X, foot.Z), a, b) is not { VariantType: Variant.Type.Vector2 } met) continue;
            var at = met.AsVector2();
            var high = Mathf.Lerp(foot.Y, eye.Y, at.DistanceTo(new(foot.X, foot.Z)) / new Vector2(eye.X, eye.Z).DistanceTo(new(foot.X, foot.Z))) - foot.Y;
            if (at.DistanceTo(a) < 0.25f || at.DistanceTo(b) < 0.25f || high > door.Height - 0.25f) continue;
            await Move(OnScreen(hex));
            seen++;
            if (_intent.HoverDoor is null && _intent.Direct is null && _intent.Hover == hex) right++; else wrong += $"{hex}: {_intent.Hover} {_intent.HoverDoor}; ";
        }
        if (seen == 0) { GD.Print("hand: no floor to be seen through the open door from here"); return; }
        Check($"through the open door it is the floor that is meant, {seen} times", right == seen, wrong);
        await Move(_camera.Lens.UnprojectPosition(new Vector3(a.X, _referee.View.Field.Stand(me.Hex).ToVector().Y + 1.9f, a.Y)));
        Check("and its frame is still the door", _intent.HoverDoor == door.Id, _intent.HoverDoor ?? "nothing");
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
