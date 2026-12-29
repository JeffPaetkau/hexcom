using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Side = Hexcom.Rules.Side;

namespace Hexcom.Game.Play;

// For --step-test: moving by keys with the camera behind his head.
public sealed partial class HandTest
{
    private async Task Film(string name)
    {
        await Frames(1);
        // Saving one takes longer than what is to be measured.
        if (OS.GetCmdlineUserArgs().Contains("--measure")) return;
        _pictures.Save(this, System.IO.Path.Combine(_folder, $"step-{name}.png"), "");
    }

    /// <summary>Once he can be told again: how many frames of it he stood still on the way, though he had further to go.</summary>
    private async Task Told() { await Frames(3); await Ours(); }

    private async Task BySteps()
    {
        var me = _referee.View.Active!;
        await Frames(60);
        for (var i = 0; i < 24 && _intent.Next is null; i++) { await Press(Key.E); await Told(); await Frames(20); }
        Check("it is with him and shows the next step", With(me.Id) && _intent.Next is { Way: StepWay.Ahead }, $"{Carried} {_intent.Next}");
        await Film("standing");
        if (_intent.Next is not { } first) return;

        var (hex, ap) = (me.Hex, me.Ap);
        // He may stand before something: then he turns until he does not.
        for (var i = 0; i < 24 && _intent.Next is null or { Plan.Allowed: false } or { Asks: not null }; i++) { await Press(Key.E); await Told(); await Frames(20); }
        (hex, ap, first) = (me.Hex, me.Ap, _intent.Next!);
        var shown = _hud.State.Hover?.Cost;
        await Press(Key.W);
        await Frames(6);
        await Film("walking");
        await Told();
        await Frames(4);
        Check("W is one step to the place shown, at the price shown", me.Hex == first.To && hex.DistanceTo(me.Hex) == 1 && ap - me.Ap == first.Plan.Cost && shown == first.Plan.Cost, $"{hex} to {me.Hex}, wanted {first.To}; {ap - me.Ap} for {first.Plan.Cost}, shown {shown}");
        await Frames(20);
        await Film("after");

        foreach (var (key, off) in new[] { (Key.A, -90), (Key.D, 90) })
        {
            var (at, faced) = (me.Hex, me.Facing);
            await Press(key);
            await Told();
            var went = Bearings.From(_intent.PlaceOf(at), _intent.PlaceOf(me.Hex));
            if (at == me.Hex) GD.Print($"hand: {key} was blocked");
            else Check($"{key} is a step aside to that side, and he goes on facing his way", at.DistanceTo(me.Hex) == 1 && Math.Abs(Bearings.Difference((float)faced + off, went)) < 52 && Math.Abs(Bearings.Difference((float)faced, (float)me.Facing)) < 1, $"faced {faced:0}, went {went:0}");
            await Frames(30);
        }

        foreach (var (key, off) in new[] { (Key.Q, -15), (Key.E, 15) })
        {
            var (at, faced) = (me.Hex, me.Facing);
            await Press(key);
            await Told();
            await Frames(60);
            Check($"{key} turns him fifteen degrees on the spot, and the camera with him", me.Hex == at && Math.Abs(Bearings.Difference((float)faced + off, (float)me.Facing)) < 8 && Off(me.Id) < 8, $"{faced:0} to {me.Facing:0}, {Off(me.Id):0} off");
        }

        var (back, was) = (me.Hex, me.Facing);
        await Press(Key.S);
        await Told();
        Check("S is a step back, still facing ahead", back == me.Hex || Bearings.Difference((float)was + 180, Bearings.From(_intent.PlaceOf(back), _intent.PlaceOf(me.Hex))) is > -32 and < 32 && Math.Abs(Bearings.Difference((float)was, (float)me.Facing)) < 31, $"{back} to {me.Hex}, faced {was:0}, faces {me.Facing:0}");
        await Frames(40);

        // The wheel: another pace, another price, and nothing spent.
        ap = me.Ap;
        var (pace, price) = (_intent.Pace, _intent.Next?.Plan.Cost);
        var by = pace == Gait.Crouched ? 1 : -1;
        await Wheel(by);
        await Frames(4);
        Check("the wheel changes the pace and the price, and costs nothing", _intent.Pace != pace && _intent.Next?.Plan.Cost != price && me.Ap == ap, $"{pace} to {_intent.Pace}, {price} to {_intent.Next?.Plan.Cost}");
        await Film("slower");
        await Wheel(-by);
        await Frames(4);
        Check("and back", _intent.Pace == pace && _intent.Next?.Plan.Cost == price, $"{_intent.Pace}");

        // A click on the ground is nothing from here.
        var log = _referee.View.LogLength;
        Button(MouseButton.Left, true);
        await Frames(2);
        Button(MouseButton.Left, false);
        await Frames(10);
        Check("a click on the ground gives no order from there", _referee.View.LogLength == log && _intent.Open);

        for (var turns = 0; turns < 4 && _referee.Battle.Phase != Phase.Over; turns++)
        {
            me = _referee.View.Active!;
            // Towards where there is the most room.
            for (var i = 0; i < 24 && _intent.Next is null or { Plan.Allowed: false } or { Asks: not null }; i++) { await Press(Key.E); await Told(); await Frames(30); }
            // Each pace once: that it is the pace he is seen at, and does not stop between two hexes.
            await Wheel(-3);
            await Wheel(turns % 3);
            await Frames(4);
            var goes = _intent.Pace;
            var (start, points) = (me.Hex, me.Ap);
            var body = _cast.Of(me.Id)!;
            Button(Key.W, true);
            int frames = 0, stood = 0, idle = 0, moved = 0;
            var from = Engine.GetProcessFrames();
            var since = 0;
            for (var began = Time.GetTicksMsec(); Time.GetTicksMsec() - began < 25000;)
            {
                await Frames(1);
                if (_intent.Offer is not null) break;
                if (!_intent.Walking && _intent.Open) { if (++since > 4) break; } else since = 0;
                // Only what lies between two hexes: not the wait before the first and after the last.
                if (Engine.GetProcessFrames() - body.MovedOn > 1) idle++;
                else
                {
                    if (moved++ > 0 && idle > 0) { stood += idle; GD.Print($"hand: stood {idle} frames at {me.Hex}: {_playback.LastPlayed}"); }
                    idle = 0;
                }
                if (++frames % 45 == 0 && DisplayServer.GetName() != "headless") await Film($"held-{turns}-{frames / 45}");
            }
            await Film($"stopped-{turns}");
            var there = me.Hex;
            await Frames(40);
            Check($"held, W walked him {start.DistanceTo(there)} steps for {points - me.Ap} points and he stopped by himself: {_intent.StoppedBy}", !_intent.Walking && me.Hex == there && (_intent.StoppedBy != "" || start == there), $"{_intent.Walking} {me.Hex} {there}");
            GD.Print($"hand: walking on by the key: {goes}, {start.DistanceTo(there)} hexes in {moved} moving frames, stood {stood} between them; stopped by {_intent.StoppedBy}");
            // Without the picture running nobody is seen to walk, and then nothing is known of how he does. Without a screen the frames go by faster than the rules
            // can answer, and that he stands then says nothing either.
            if (start != there) Check($"he was seen to walk, and never stood between two hexes ({moved} frames, {stood} of them he stood)", moved > 0 && (stood == 0 || DisplayServer.GetName() == "headless"), moved == 0 ? "not tested: nothing moved; it wants --camera-watch or a screen" : "");
            Button(Key.W, false);
            await Frames(5);
            if (_intent.Offer is null && _intent.Open)
            {
                await ToSignal(GetTree().CreateTimer(0.4), SceneTreeTimer.SignalName.Timeout);
                await Press(Key.Backspace);
            }
            await Told();
            await Frames(60);
        }
    }

    /// <summary>What stops him, told as the playback tells it: he stands at the end of the step he is on, though the key stays down.</summary>
    private async Task Stopped()
    {
        var me = _referee.View.Active!;
        var guard = _referee.Battle.Everyone.First(s => s.Side == Side.Hostile && s.InPlay);
        // One of theirs who notices him as he goes, though he has been in sight for long.
        var seen = _stage.Own.SelectMany(o => _referee.Battle.View(Side.Player).ContactsOf(o.Id)).FirstOrDefault(c => c.Subject == guard.Id);
        foreach (var (what, e) in new (string, BattleEvent)[]
                 {
                     ("a shot nobody saw fired", new ShotGlimpsed(default, default, default, default, null)),
                     ("the alarm", new AlarmRaised(null, null, 0)),
                     ("somebody who notices", seen is null ? null! : new ContactChanged(seen with { Mind = seen.Mind with { Noticed = Rung.Alerted } }, Rung.Alerted, true)),
                 })
        {
            if (e is null) { GD.Print("hand: nobody is known who could notice"); continue; }
            for (var i = 0; i < 24 && _intent.Next is null or { Plan.Allowed: false } or { Asks: not null }; i++) { await Press(Key.E); await Told(); await Frames(20); }
            Button(Key.W, true);
            for (var i = 0; i < 60 && !_intent.Walking; i++) await Frames(1);
            var walking = _intent.Walking;
            await Frames(6);
            _intent.Heed(e);
            await Told();
            await Frames(30);
            var at = me.Hex;
            await Frames(60);
            Check($"{what} stops him, and the key held down does not send him on", walking && !_intent.Walking && me.Hex == at, $"{walking} {_intent.Walking} {at} {me.Hex}");
            Button(Key.W, false);
            await Frames(10);
        }
    }

    /// <summary>Something to go over or through near by: a first press asks, a second does it.</summary>
    private async Task OverIt()
    {
        foreach (var kind in new[] { Rules.Grounds.StepKind.Vault, Rules.Grounds.StepKind.Doorway, Rules.Grounds.StepKind.Ladder })
        {
            await Frames(40);
            var me = _referee.View.Active!;
            // Upright: bent double he gets over nothing.
            _intent.SetPace(Gait.Walk);
            var gait = Gait.Walk;
            var reach = _referee.View.Reach(me, gait);
            var ways = reach.All.Select(r => (r.Cost, Steps: reach.PathTo(r.Hex))).Where(w => w.Cost <= me.Ap && w.Steps.Count > 1 && w.Steps[^1].Kind == kind).OrderBy(w => w.Cost).ToList();
            if (ways.Count == 0) { GD.Print($"hand: no {kind} in reach of {me.Ap} points, only {string.Join(", ", reach.All.GroupBy(x => reach.PathTo(x.Hex)[^1].Kind).Select(g => $"{g.Count()} {g.Key}"))}"); continue; }
            var (before, over) = (ways[0].Steps[^2].Hex, ways[0].Steps[^1].Hex);
            if (before != me.Hex) { _intent.Give(new MoveOrder(before, gait)); await Told(); }
            if (_referee.View.Active != me || me.Hex != before) { GD.Print($"hand: did not get to the {kind}"); continue; }
            _intent.Give(new TurnOrder(Bearings.From(_intent.PlaceOf(before), _intent.PlaceOf(over))));
            await Told();
            while (_playback.WalkLeft(me.Id) > 0) await Frames(5);
            await Frames(60);
            if (_intent.Next is not { Asks: { } asks } next || next.To != over) { Check($"a {kind} is asked about", false, $"from {before} to {over}, facing {me.Facing:0}: {_intent.Next?.To} {_intent.Next?.Asks} {_intent.Next?.Plan.Refusal} {string.Join(",", _intent.Next?.Plan.Move?.Steps.Select(x => x.Kind) ?? [])}"); continue; }
            await Press(Key.W);
            for (var ms = Time.GetTicksMsec(); Time.GetTicksMsec() - ms < 300;) await Frames(5);
            Check($"the first press only asks: {asks}", me.Hex == before && _intent.Open && _intent.Next is { Armed: true }, $"{me.Hex} open {_intent.Open} busy {_referee.Busy} mode {_intent.Mode} page {_hud.PageOpen} left {_playback.WalkLeft(me.Id):0.00} armed {_intent.Next?.Armed}");
            await Film($"asks-{kind}");
            Button(Key.W, true);
            await Over(me.Id);
            Button(Key.W, false);
            await Told();
            Check("the second does it", me.Hex == next.To, $"{me.Hex} {next.To}");
            await Frames(30);
            await Film($"over-{kind}");
        }
    }
}
