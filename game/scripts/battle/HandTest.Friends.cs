using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Soldier = Hexcom.Rules.Battles.Soldier;

namespace Hexcom.Game.Play;

// For --free-test --doors --friends: with the key held past one's own people, in a corridor, in a doorway, and past one on his knee. In every frame how far the two
// bodies are from each other and the lens from the friend.
public sealed partial class HandTest
{
    /// <param name="Spot">Where the friend stands, and which way the passage runs there.</param>
    private sealed record Pair(int Walker, int Friend, Vector2 Spot, Vector2 Along, string Where) { public int Stage; }

    private async Task ByFriends(SiteView place)
    {
        await Frames(90);
        var four = _referee.View.Own.OrderBy(o => o.Id).Select(o => o.Id).ToList();
        var (hall, along) = RaidScene.InTheCorridor(place.Site);
        var aside = new Vector2(-along.Y, along.X);
        var door = RaidScene.ForTheTest(place.Site, 3)[0];
        var pairs = OS.GetCmdlineUserArgs().Contains("--narrow")
            ? new Pair[] { new(four[0], four[1], hall + along * 2.1f - aside * 0.35f, along, "in a passage of 1.1 m"), new(four[2], four[3], hall - along * 5, along, "in an opening of 0.95 m") }
            : new Pair[] { new(four[0], four[1], hall + along * 1.9f, along, "in a corridor of 2 m"), new(four[2], four[3], door.Middle, door.Through, "in a doorway of 1.4 m") };

        Vector2 Feet(Soldier me) { var spot = _referee.View.Field.Stand(me.Where); return new((float)spot.X, (float)spot.Z); }
        async Task<bool> To(Soldier me, Vector2 there)
        {
            for (var i = 0; i < 16 && Feet(me).DistanceTo(there) > 0.03f; i++)
            {
                for (var k = 0; k < 240 && !(_intent.Open && !_referee.Busy); k++) await Frames(1);
                var by = there - Feet(me);
                if (!_intent.Give(new StrideOrder(Bearings.From(default, new(by.X, 0, by.Y)), Math.Min(0.5, by.Length()), Facing: me.Facing))) break;
                await Told();
                await Frames(10);
            }
            _intent.Give(new HaltOrder());
            await Told();
            return Feet(me).DistanceTo(there) <= 0.05f;
        }
        // On the middle line of the passage first, then along it.
        async Task<bool> Along(Soldier me, Pair pair, float off)
        {
            var side = (Feet(me) - pair.Spot).Dot(pair.Along) < 0 ? -1 : 1;
            return await To(me, pair.Spot + pair.Along * side * 2.2f) && (off == 2.2f || await To(me, pair.Spot + pair.Along * side * off));
        }

        for (var turn = 0; turn < 60 && pairs.Any(p => p.Stage < 4) && _referee.Battle.Phase != Phase.Over; turn++)
        {
            var me = _referee.View.Active!;
            foreach (var p in pairs)
            {
                if (me.Id == p.Friend && p.Stage == 0 && await Along(me, p, 0)) p.Stage = 1;
                else if (me.Id == p.Friend && p.Stage == 2) { _intent.Give(new StanceOrder(Stance.Crouching)); await Told(); p.Stage = 3; }
                else if (me.Id == p.Walker && p.Stage is 1 or 3 && await Along(me, p, 2.2f) && me.Ap >= 45 && await Past(me, p.Friend, (p.Stage == 3 ? "past one on his knee " : "") + p.Where)) p.Stage++;
            }
            await Next();
        }
        Check("all of them were walked", pairs.All(p => p.Stage == 4), string.Join(" ", pairs.Select(p => p.Stage)));
    }

    private int _seen;

    private sealed class Stood : ILensHolder
    {
        public required LensPose At { get; init; }
        public bool Holding => true;
        public LensPose? Carry(float delta, LensPose free) => At;
    }

    /// <summary>A picture of the two, numbered; with --from-ahead from beyond the friend and looking back, for which the lens leaves his head and nothing of it can be measured.</summary>
    private async Task Seen(Actor friend, float bearing)
    {
        if (OS.GetCmdlineUserArgs().Contains("--measure")) return;
        var his = _camera.Holder;
        var ahead = OS.GetCmdlineUserArgs().Contains("--from-ahead");
        if (ahead) _camera.Holder = new Stood { At = new LensPose(friend.Feet + Bearings.Ahead(bearing) * 2.6f + Vector3.Up * 1.75f, Mathf.DegToRad(bearing + 180), 0.2f, 50f, 0.05f) };
        await Frames(2);
        _pictures.Save(this, System.IO.Path.Combine(_folder, $"friend-{_seen++:00}.png"), "");
        if (ahead) _camera.Holder = his;
    }

    private async Task<bool> Past(Soldier me, int other, string where)
    {
        Actor him = _cast.Of(me.Id)!, friend = _cast.Of(other)!;
        var (home, place, facing) = (friend.Figure.Node.GlobalPosition, _referee.Battle.Everyone[other].Where, _referee.Battle.Everyone[other].Facing);
        var way = (home - Drawn(me.Id)) with { Y = 0 };
        var (metres, bearing) = (way.Length() + 1.6f, Bearings.From(default, way));
        way = way.Normalized();
        _intent.SetPace(Gait.Walk);
        await Facing(me, bearing);
        if (Math.Abs(Bearings.Difference(_look.Heading ?? (float)me.Facing, bearing)) > 2) return false;
        var (count, watch) = (_referee.Battle.Log.Count, new PairWatch());
        var (from, last, time, bodies, what, lens, least, gone, most, shots, skips) = (Drawn(me.Id), Drawn(me.Id), 0.0, 9f, "", 9f, 9f, 0f, 0f, 0, 0);
        var was = _camera.Lens.GlobalPosition;
        var solids = new Solids(Place!());
        float quick = 0, jerk = 0, before = -1, slow = 0;
        _tookLast = GetProcessDeltaTime();
        Button(Key.W, true);
        for (var i = 0; i < 600 && gone < metres; i++)
        {
            await Frames(1);
            // At this signal all stands as the frame before left it, and so it is that one's time.
            var took = (float)Math.Max(1e-4, _tookLast);
            _tookLast = GetProcessDeltaTime();
            time += took;
            var (at, eye) = (Drawn(me.Id), _camera.Lens.GlobalPosition);
            gone = (at - from).Dot(way);
            most = Math.Max(most, Flat(friend.Figure.Node.GlobalPosition - home));
            if (him.Figure is SoldierFigure && friend.Figure is SoldierFigure)
            {
                if (watch.Between(him, friend) is var gap && gap.Metres < bodies) (bodies, what) = (gap.Metres, $"{gap.What} at {gone - metres + 1.6f:0.0}");
                lens = Math.Min(lens, watch.Off(friend, eye));
            }
            var (pace, goes) = (Flat(at - last) / took, Flat(eye - was) / took);
            // The frames in which a picture is saved are the test's own.
            if (time > 0.4 && skips-- <= 0) (least, quick) = (Math.Min(least, pace), Math.Max(quick, goes));
            if (time > 0.4 && pace < 1) slow += took;
            if (time > 0.4 && before >= 0) jerk = Math.Max(jerk, Math.Abs(goes - before));
            if (Frame) GD.Print($"each: {where}; {time:0.000}; {gone - metres + 1.6f:0.00}; {pace:0.00}; {Flat(friend.Figure.Node.GlobalPosition - home):0.00}; {goes:0.00}; {watch.Off(friend, eye):0.00}; {watch.Between(him, friend).Metres:0.00}; {friend.Yields.Length():0.00}; {(_camera.Holder as HeadCamera)?.Stand}; he {(him.Figure as SoldierFigure)?.Given()} friend {(friend.Figure as SoldierFigure)?.Given()}; head {solids.Inside(him.Figure.HeadTop + Vector3.Down * 0.13f)}, lens {solids.Inside(eye)}, side {(friend.Figure.Node.GlobalPosition - at).Dot(way.Cross(Vector3.Up)):0.00}");
            (last, was, before) = (at, eye, goes);
            if (shots < 3 && gone > metres - 1.6f + new[] { -0.75f, -0.25f, 0.35f }[shots])
            {
                shots++;
                await Seen(friend, bearing);
                await Frames(1);
                (last, was, before, skips, _tookLast) = (Drawn(me.Id), _camera.Lens.GlobalPosition, -1, 1, GetProcessDeltaTime());
            }
            if (time > 0.6 && !_intent.Strolling) break;
        }
        var through = gone >= metres;
        Button(Key.W, false);
        await Told();
        await Frames(120);
        await Seen(friend, bearing);
        var made = _referee.Battle.Log.Skip(count).OfType<MadeRoom>().ToList();
        GD.Print($"friend: {where}: {(through ? "past him" : $"STOPPED {gone - metres + 1.6f:0.0} m past")} in {time:0.00} s, least {least:0.00} m/s, under 1 m/s for {slow:0.00} s; he made room {made.Count} times {made.FirstOrDefault()?.Passing}{(made.FirstOrDefault() is { } m ? $" {m.Aside.Plan.DistanceTo(m.Home.Plan):0.00} m, {m.There} {m.Returns} {m.Back}" : "")}, drawn up to {most:0.00} m; bodies at least {bodies * 100:0} cm apart ({what}), "
            + $"lens {lens * 100:0} cm from him, up to {quick:0.0} m/s, at once {jerk:0.00}; {_intent.StoppedBy}");
        // Turning his side to the friend holds him up for a few frames; standing there would be another matter.
        Check($"{where}: past him in one go", through && slow < 0.15f, $"{through}, under 1 m/s for {slow:0.00} s, {_intent.StoppedBy}");
        // Two with their weapons fill an opening of 0.95 m: there their sleeves touch.
        Check($"{where}: never one through the other", bodies > (where.Contains("0.95") ? -0.03f : -0.01f), $"{bodies * 100:0} cm, {what}");
        Check($"{where}: the lens stays out of him", lens > 0.03f && quick <= 3.1f, $"{lens * 100:0} cm, {quick:0.0} m/s");
        var stands = _referee.Battle.Everyone[other];
        // In a narrow place he looks for himself where his weapon is clear of the walls, a hand's breadth or two from his place, whether anybody went by or not.
        Check($"{where}: he stands where he stood, and looks where he looked", friend.Yields == Vector3.Zero && Flat(friend.Figure.Node.GlobalPosition - friend.Feet) < 0.2f && stands.Where.Equals(place) && stands.Facing == facing, $"{Flat(friend.Figure.Node.GlobalPosition - home):0.00} m off, {Flat(friend.Figure.Node.GlobalPosition - friend.Feet):0.00} from his place now and {Flat(home - friend.Feet):0.00} before, yields {friend.Yields.Length():0.00}");
        return true;
    }
}
