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
    private async Task ByFriends(Rules.Sites.Site site)
    {
        await Frames(90);
        var four = _referee.View.Own.OrderBy(o => o.Id).Select(o => o.Id).ToList();
        var (hall, along) = RaidScene.InTheCorridor(site);
        var middle = RaidScene.ForTheTest(site, 3)[0].Middle;
        var (corridor, door, low) = (false, false, false);
        var stands = new HashSet<int>();
        // To the very middle, where there is least room on either side: they begin on the middle of a hex.
        async Task To(Soldier me, Vector2 there)
        {
            for (var i = 0; i < 8; i++)
            {
                var spot = _referee.View.Field.Stand(me.Where).ToVector();
                var by = there - new Vector2(spot.X, spot.Z);
                if (by.Length() < 0.03f || !_intent.Give(new StrideOrder(Bearings.From(default, new(by.X, 0, by.Y)), Math.Min(0.5, by.Length()), Facing: me.Facing))) break;
                await Told();
                await Frames(20);
            }
            _intent.Give(new HaltOrder());
            await Told();
            stands.Add(me.Id);
        }
        for (var turn = 0; turn < 30 && !(corridor && door && low) && _referee.Battle.Phase != Phase.Over; turn++)
        {
            var me = _referee.View.Active!;
            if (me.Id == four[1] && !stands.Contains(me.Id)) await To(me, hall + along * 1.9f);
            else if (me.Id == four[3] && !stands.Contains(me.Id)) await To(me, middle);
            else if (me.Id == four[0] && !corridor && stands.Contains(four[1])) corridor = await Past(me, four[1], "in the corridor");
            else if (me.Id == four[2] && !door && stands.Contains(four[3])) door = await Past(me, four[3], "in the doorway");
            else if (me.Id == four[3] && door && me.Stance != Stance.Crouching) { _intent.Give(new StanceOrder(Stance.Crouching)); await Told(); }
            else if (me.Id == four[2] && door && !low && _referee.Battle.Everyone[four[3]].Stance == Stance.Crouching) low = await Past(me, four[3], "past one on his knee in the doorway");
            await Next();
        }
        Check("all three were walked", corridor && door && low, $"{corridor} {door} {low}");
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
        var (count, watch) = (_referee.Battle.Log.Count, new PairWatch());
        var (from, last, time, bodies, what, lens, least, gone, most, shot) = (Drawn(me.Id), Drawn(me.Id), 0.0, 9f, "", 9f, 9f, 0f, 0f, false);
        var was = _camera.Lens.GlobalPosition;
        var solids = new Solids(Place!());
        float quick = 0, jerk = 0, before = -1;
        Button(Key.W, true);
        for (var i = 0; i < 600 && gone < metres; i++)
        {
            await Frames(1);
            var took = (float)Math.Max(1e-4, GetProcessDeltaTime());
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
            if (time > 0.4) (least, quick) = (Math.Min(least, pace), Math.Max(quick, goes));
            if (time > 0.4 && before >= 0) jerk = Math.Max(jerk, Math.Abs(goes - before));
            if (Frame) GD.Print($"each: {where}; {time:0.000}; {gone - metres + 1.6f:0.00}; {pace:0.00}; {Flat(friend.Figure.Node.GlobalPosition - home):0.00}; {goes:0.00}; {watch.Off(friend, eye):0.00}; {watch.Between(him, friend).Metres:0.00}; {friend.Yields.Length():0.00}; {(_camera.Holder as HeadCamera)?.Stand}; head {solids.Inside(him.Figure.HeadTop + Vector3.Down * 0.13f)}, lens {solids.Inside(eye)}, side {(friend.Figure.Node.GlobalPosition - at).Dot(way.Cross(Vector3.Up)):0.00}");
            (last, was, before) = (at, eye, goes);
            if (!shot && gone > metres - 1.6f) { shot = true; await Picture(); (last, was, before) = (Drawn(me.Id), _camera.Lens.GlobalPosition, -1); }
            if (time > 0.6 && !_intent.Strolling) break;
        }
        var through = gone >= metres;
        Button(Key.W, false);
        await Told();
        await Frames(120);
        var made = _referee.Battle.Log.Skip(count).OfType<MadeRoom>().ToList();
        GD.Print($"friend: {where}: {(through ? "past him" : $"STOPPED {gone - metres + 1.6f:0.0} m past")} in {time:0.00} s, least {least:0.00} m/s; he made room {made.Count} times {made.FirstOrDefault()?.Passing}{(made.FirstOrDefault() is { } m ? $" {m.Aside.Plan.DistanceTo(m.Home.Plan):0.00} m, {m.There} {m.Returns} {m.Back}" : "")}, drawn up to {most:0.00} m; bodies at least {bodies * 100:0} cm apart ({what}), "
            + $"lens {lens * 100:0} cm from him, up to {quick:0.0} m/s, at once {jerk:0.00}; {_intent.StoppedBy}");
        Check($"{where}: past him in one go", through && least > 0.3f, $"{through}, {least:0.00} m/s, {_intent.StoppedBy}");
        Check($"{where}: never one through the other", bodies > -0.01f, $"{bodies * 100:0} cm, {what}");
        Check($"{where}: the lens stays out of him", lens > 0.03f, $"{lens * 100:0} cm");
        var stands = _referee.Battle.Everyone[other];
        Check($"{where}: he stands where he stood, and looks where he looked", Flat(friend.Figure.Node.GlobalPosition - home) < 0.05f && stands.Where.Equals(place) && stands.Facing == facing, $"{Flat(friend.Figure.Node.GlobalPosition - home):0.00} m off");
        return true;
    }
}
