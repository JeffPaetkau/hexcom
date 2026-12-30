using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules.Battles;
using Soldier = Hexcom.Rules.Battles.Soldier;

namespace Hexcom.Game.Play;

// For --free-test --doors: through doorways that stand open and past the corners of a house, straight, aslant and off the middle, on either hand. In every frame how
// fast he goes, how far aside of the way he is told, and what the lens does.
public sealed partial class HandTest
{
    /// <param name="Aslant">Degrees off straight through; the way passes the middle, or the corner, at <paramref name="Off"/> metres to the right.</param>
    private sealed record Passage(float Aslant, float Off);

    /// <summary>Whether all that is measured is written down frame by frame too.</summary>
    private static bool Frame => OS.GetCmdlineUserArgs().Contains("--each-frame");

    private async Task ByDoors(SiteView site)
    {
        await Frames(90);
        var solids = new Solids(site);
        var ours = _referee.View.Own.OrderBy(o => o.Id).ToList();
        var places = RaidScene.ForTheTest(site.Site, ours.Count);
        Check("there are doorways and corners with room before and behind them", places.Count == ours.Count, $"{places.Count}");
        var doors = new List<Passage> { new(0, 0), new(0, 0.2f), new(0, -0.2f), new(0, 0.4f), new(0, -0.4f), new(0, 0.6f), new(0, -0.6f), new(15, 0), new(-15, 0), new(30, 0), new(-30, 0), new(45, 0), new(-45, 0), new(30, 0.4f), new(30, -0.4f) };
        // Off a corner it is counted away from the wall: at 0.3 there is just room for him.
        var corners = new List<Passage> { new(0, 0.1f), new(0, 0.2f), new(0, 0.35f), new(20, 0.2f), new(-20, 0.2f) };
        var left = new Dictionary<int, Queue<Passage>>();
        for (var i = 0; i < places.Count; i++) left[ours[i].Id] = new(places[i].Corner ? corners : doors.Where((_, n) => n % places.Count(p => !p.Corner) == i));
        var again = new Dictionary<Passage, int>(ReferenceEqualityComparer.Instance);
        for (var turn = 0; turn < 90 && left.Values.Any(q => q.Count > 0) && _referee.Battle.Phase != Phase.Over; turn++)
        {
            var me = _referee.View.Active!;
            // Two in a turn, as far as his points last.
            for (var n = 0; n < 2 && left.TryGetValue(me.Id, out var mine) && mine.Count > 0 && me.Ap > 55 && _referee.View.Active == me; n++)
            {
                var way = mine.Peek();
                // Without the points to get there and turn he would set off askew: then in his next turn, from where he is by now.
                if (!await Through(me, places[ours.IndexOf(ours.First(o => o.Id == me.Id))], way, solids) && (again[way] = again.GetValueOrDefault(way) + 1) < 4) break;
                mine.Dequeue();
            }
            await Next();
        }
        Check("all of them were walked", left.Values.All(q => q.Count == 0), $"{left.Values.Sum(q => q.Count)} left");
    }

    private async Task<bool> Through(Soldier me, RaidScene.Opening place, Passage way, Solids solids)
    {
        // Without a screen the frames go by faster than the clock the rules think by: so it waits for that, as the walk in the open does.
        var clock = System.Diagnostics.Stopwatch.StartNew();
        double played = 0;
        async Task Tick()
        {
            if (DisplayServer.GetName() == "headless" && (played += GetProcessDeltaTime()) - clock.Elapsed.TotalSeconds is > 0.001 and var early) System.Threading.Thread.Sleep((int)(1000 * early));
            await Frames(1);
        }
        async Task Free() { for (var i = 0; i < 240 && !(_intent.Open && !_referee.Busy); i++) await Tick(); }
        Vector2 Spot() { var spot = _referee.View.Field.Stand(me.Where).ToVector(); return new(spot.X, spot.Z); }
        async Task To(Vector2 there)
        {
            for (var i = 0; i < 30 && there - Spot() is var by && by.Length() > 0.03f; i++)
            {
                await Free();
                if (!_intent.Give(new StrideOrder(Bearings.From(default, new(by.X, 0, by.Y)), Math.Min(0.5, by.Length())))) { GD.Print($"door:   no way on to there, {by.Length():0.0} m left, open {_intent.Open}, {_referee.View.Active?.Id} for {me.Id}, {_referee.View.Plan(new StrideOrder(Bearings.From(default, new(by.X, 0, by.Y)), 0.25)).Refusal}"); break; }
                await Told();
            }
        }

        var side = place.Corner ? -1 : (Spot() - place.Middle).Dot(place.Through) < 0 ? -1 : 1;
        // To his right as he goes; off a corner away from the wall.
        var (through, right) = (-side * place.Through, place.Corner ? place.Free : new Vector2(place.Through.Y, -place.Through.X) * side);
        if (!place.Corner) right = new Vector2(-through.Y, through.X);
        var goes = through.Rotated(Mathf.DegToRad(way.Aslant * (place.Corner && right.Dot(new(-through.Y, through.X)) < 0 ? -1 : 1)));
        var start = place.Middle + right * way.Off - goes * 1.6f;
        _intent.SetPace(Gait.Walk);
        // Clear of the corner first, from wherever the last walk has left him.
        if (place.Corner) foreach (var by in new[] { Mathf.Clamp((Spot() - place.Middle).Dot(through), -1.6f, 1.2f), -1.6f }) await To(place.Middle + right * 0.9f + through * by);
        await To(start);
        _intent.Give(new HaltOrder());
        await Told();
        await Free();
        var bearing = Bearings.From(default, new(goes.X, 0, goes.Y));
        await Facing(me, bearing);

        var name = $"{(place.Corner ? $"corner to the {(right.Dot(new(-through.Y, through.X)) > 0 ? "left" : "right")}" : "doorway")}, {way.Aslant:0} deg, {way.Off:0.0} m off";
        var began = Spot();
        // One that does not begin in its place says nothing about the door.
        var askew = Math.Abs(Bearings.Difference(_look.Heading ?? (float)me.Facing, bearing));
        if (began.DistanceTo(start) > 0.12f || askew > 2 || me.Ap < 40)
        {
            GD.Print($"door:   not yet {name}: {began.DistanceTo(start):0.00} m from where it begins, {askew:0} deg askew, {me.Ap} points");
            return false;
        }
        var frames = new List<(double T, float Gone, float Speed, float Stray, float Aside, float Back, float Lens, float Yaw, float Clear)>();
        var (last, lens, yaw) = (Drawn(me.Id), _camera.Lens.GlobalPosition, _camera.Lens.GlobalRotation.Y);
        double time = 0;
        _tookLast = GetProcessDeltaTime();
        Button(Key.W, true);
        (played, clock) = (0, System.Diagnostics.Stopwatch.StartNew());
        for (var i = 0; i < 400; i++)
        {
            await Tick();
            // At this signal all stands as the frame before left it, and so it is that one's time.
            var took = (float)Math.Max(1e-4, _tookLast);
            _tookLast = GetProcessDeltaTime();
            time += took;
            var (at, eye, turned) = (Drawn(me.Id), _camera.Lens.GlobalPosition, _camera.Lens.GlobalRotation.Y);
            var (by, head) = (at - last, _cast.Of(me.Id)!.Figure.HeadTop);
            var gone = (new Vector2(at.X, at.Z) - place.Middle).Dot(through);
            var (ahead, beside) = (Bearings.Ahead(bearing), Bearings.Ahead(bearing + 90));
            frames.Add((time, gone, Flat(by) / took, Flat(by) < 0.004f ? 0 : Bearings.Difference(bearing, Bearings.From(default, by)), (eye - head).Dot(beside), -(eye - head).Dot(ahead),
                Flat(eye - lens) / took, Mathf.RadToDeg(Mathf.AngleDifference(yaw, turned)), -solids.Depth(eye)));
            if (time > 0.5 && gone < 0.9f && Flat(by) / took < 1 && frames[^2].Speed >= 1) GD.Print($"door:   {name}: slows at {gone:0.00}; walks {_intent.Strolling}, busy {_referee.Busy}, {_intent.StoppedBy}, rests {frames.Count}, last told {string.Join(" | ", _referee.Battle.Log.TakeLast(3))}");
            (last, lens, yaw) = (at, eye, turned);
            if (gone > 1 || time > 0.5 && !_intent.Strolling) break;
        }
        var passed = frames[^1].Gone > 1;
        Button(Key.W, false);
        await Told();

        // From where he has gathered way; the lens is only looked at round about the opening.
        var under = frames.Where(f => f.T > 0.35).DefaultIfEmpty(frames[^1]).ToList();
        var jerk = Enumerable.Range(1, under.Count - 1).Select(i => Math.Abs(under[i].Stray - under[i - 1].Stray)).DefaultIfEmpty(0).Max();
        var mean = under.Average(f => f.Speed);
        var lensJerk = Enumerable.Range(1, under.Count - 1).Select(i => Math.Abs(under[i].Lens - under[i - 1].Lens)).DefaultIfEmpty(0).Max();
        var over = under.Any(f => f.Aside > 0.05f) && under.Any(f => f.Aside < -0.05f);
        if (frames.All(f => f.Speed < 0.1f)) GD.Print($"door:   he never set off: {_referee.View.Plan(new StrideOrder(bearing, 0.25)) is var p} {p.Allowed} {p.Refusal}, at {began}, the card {_intent.Next?.Plan.Order} {_intent.Next?.Asks}");
        GD.Print($"door: {name,-34}: {(passed ? "through " : $"STOPPED at {frames[^1].Gone:0.0} m")} {time:0.00} s; {mean:0.00} m/s, least {under.Min(f => f.Speed):0.00}; aside of his way {under.Min(f => f.Stray):0} to {under.Max(f => f.Stray):0} deg, "
            + $"at once {jerk:0}; lens {under.Min(f => f.Lens):0.00} to {under.Max(f => f.Lens):0.00} m/s, at once {lensJerk:0.00}, back {under.Min(f => f.Back):0.00} to {under.Max(f => f.Back):0.00}, beside {under.Min(f => f.Aside):0.00} to {under.Max(f => f.Aside):0.00}"
            + $"{(over ? " CHANGED SHOULDERS" : "")}, clear {under.Min(f => f.Clear):0.00}, turns {under.Max(f => Math.Abs(f.Yaw)):0.0} deg; began {began.DistanceTo(start):0.00} off; {_intent.StoppedBy} {_intent.Next?.Asks}");
        if (Frame) foreach (var f in frames) GD.Print($"each: {name}; {f.T:0.000}; {f.Gone:0.00}; {f.Speed:0.00}; {f.Stray:0}; {f.Aside:0.00}; {f.Back:0.00}; {f.Lens:0.00}; {f.Yaw:0.00}; {f.Clear:0.00}");
        Check($"{name}: through at his pace", passed && under.Min(f => f.Speed) >= 0.85f * mean, $"{passed}, {under.Min(f => f.Speed):0.00} of {mean:0.00} m/s, {_intent.StoppedBy}");
        Check($"{name}: he is led and not pushed", jerk <= 12, $"{jerk:0} degrees at once");
        Check($"{name}: the lens goes with him, on its side and clear", !over && under.Min(f => f.Clear) > 0.05f && lensJerk < 0.5f, $"{over} {under.Min(f => f.Clear):0.00} {lensJerk:0.00}");
        return true;
    }
}
