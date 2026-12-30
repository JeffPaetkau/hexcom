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

    /// <summary>The key held for as long as a step takes.</summary>
    private async Task Trod(Key key)
    {
        Button(key, true);
        await Frames(36);
        Button(key, false);
        await Told();
        await Frames(20);
    }

    /// <summary>A slice to the right or left, as the mouse does it when his head goes no further.</summary>
    private async Task Round(int by)
    {
        _intent.ComesRound(by);
        await Frames(2);
        _intent.ComesRound(0);
    }

    private async Task BySteps()
    {
        var me = _referee.View.Active!;
        await Frames(60);
        for (var i = 0; i < 24 && _intent.Next is null; i++) { await Round(1); await Told(); await Frames(20); }
        Check("it is with him and shows the next step", With(me.Id) && _intent.Next is { Way: StepWay.Ahead }, $"{Carried} {_intent.Next}");
        await Film("standing");
        if (_intent.Next is not { } first) return;

        var (hex, ap) = (me.Hex, me.Ap);
        // He may stand before something: then he turns until he does not.
        for (var i = 0; i < 24 && _intent.Next is null or { Plan.Allowed: false } or { Asks: not null }; i++) { await Round(1); await Told(); await Frames(20); }
        (hex, ap, first) = (me.Hex, me.Ap, _intent.Next!);
        var shown = _hud.State.Hover?.Cost;
        var stood0 = Drawn(me.Id);
        await Press(Key.W);
        await Frames(6);
        await Film("walking");
        await Told();
        await Frames(4);
        Check("a tap on W is a hand's breadth ahead, for a point or three", Flat(Drawn(me.Id) - stood0) is > 0.03f and <= 0.3f && ap - me.Ap is >= 0 and <= 3 && shown == first.Plan.Cost, $"{Flat(Drawn(me.Id) - stood0):0.00} m for {ap - me.Ap}, a metre is {first.Plan.Cost}, shown {shown}");
        await Frames(20);
        await Film("after");

        foreach (var (key, off) in new[] { (Key.A, -90), (Key.D, 90) })
        {
            var (at, faced) = (Drawn(me.Id), me.Facing);
            await Trod(key);
            var went = Bearings.From(at, Drawn(me.Id));
            if (Flat(Drawn(me.Id) - at) < 0.3f) GD.Print($"hand: {key} was blocked");
            else Check($"{key} goes aside to that side, and he goes on facing his way", Math.Abs(Bearings.Difference((float)faced + off, went)) < 12 && Math.Abs(Bearings.Difference((float)faced, (float)me.Facing)) < 3, $"faced {faced:0}, went {went:0}, faces {me.Facing:0}");
            await Frames(30);
        }

        foreach (var (key, off) in new[] { (-1, -15), (1, 15) })
        {
            var (at, faced) = (me.Hex, me.Facing);
            await Round(key);
            await Told();
            await Frames(60);
            Check($"turned by a slice he comes round fifteen degrees on the spot, and the camera with him", me.Hex == at && Math.Abs(Bearings.Difference((float)faced + off, (float)me.Facing)) < 8 && Off(me.Id) < 8, $"{faced:0} to {me.Facing:0}, {Off(me.Id):0} off");
        }

        var (back, was) = (Drawn(me.Id), me.Facing);
        await Trod(Key.S);
        Check("S goes back, still facing ahead", Flat(Drawn(me.Id) - back) < 0.3f || Math.Abs(Bearings.Difference((float)was + 180, Bearings.From(back, Drawn(me.Id)))) < 12 && Math.Abs(Bearings.Difference((float)was, (float)me.Facing)) < 3, $"{Flat(Drawn(me.Id) - back):0.0} m, faced {was:0}, faces {me.Facing:0}");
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
            for (var i = 0; i < 24 && _intent.Next is null or { Plan.Allowed: false } or { Asks: not null }; i++) { await Round(1); await Told(); await Frames(30); }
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

    /// <summary>What stops him, and what does not, told as the playback tells it: he stands at the end of the step he is on, though the key stays down.</summary>
    private async Task Stopped()
    {
        var me = _referee.View.Active!;
        // One of theirs who notices him as he goes, though he has been in sight for long.
        var seen = _stage.Own.SelectMany(o => _referee.Battle.View(Side.Player).ContactsOf(o.Id)).OrderByDescending(c => c.InView).ThenByDescending(c => c.Certainty).FirstOrDefault();
        foreach (var (what, e) in new (string, BattleEvent)[]
                 {
                     ("a shot nobody saw fired", new ShotGlimpsed(default, default, default, default, null)),
                     ("the alarm", new AlarmRaised(null, null, 0)),
                     ("somebody who notices", seen is null ? null! : new ContactChanged(seen with { Mind = seen.Mind with { Noticed = Rung.Alerted } }, Rung.Alerted, true)),
                 })
        {
            if (e is null) { GD.Print("hand: nobody is known who could notice"); continue; }
            for (var i = 0; i < 24 && _intent.Next is null or { Plan.Allowed: false } or { Asks: not null }; i++) { await Round(1); await Told(); await Frames(20); }
            Button(Key.W, true);
            for (var i = 0; i < 60 && !_intent.Walking; i++) await Frames(1);
            var walking = _intent.Walking;
            await Frames(6);
            _intent.Heed(e);
            await Told();
            await Frames(30);
            var at = me.Hex;
            await Frames(60);
            // Whoever comes in sight or notices him does not [Jeff].
            if (e is ContactChanged) Check($"{what} does not stop him with the key held down", walking && _intent.StoppedBy is not ("somebody in sight" or "somebody noticed" or "shots") && (_intent.Walking || _intent.StoppedBy != ""), $"{walking} {_intent.Walking} {_intent.StoppedBy}");
            else Check($"{what} stops him, and the key held down does not send him on", walking && !_intent.Walking && me.Hex == at, $"{walking} {_intent.Walking} {at} {me.Hex}");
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
            // The mouse looks there too, and he goes up to it: then it asks, and before it he stops by himself.
            if (_look.Caught) Turned(Bearings.Difference(_look.Heading ?? 0, Bearings.From(Drawn(me.Id), _intent.PlaceOf(over))));
            await Frames(20);
            // A wall between two of the six directions he has to face a little squarer.
            foreach (var by in new[] { 15f, -30f, 45f, -60f })
            {
                if (_intent.Next is not { Asks: null }) break;
                Turned(by);
                await Frames(10);
            }
            if (_intent.Next is { Asks: null }) Turned(30);
            await Frames(10);
            if (_intent.Next is { Asks: null })
            {
                Button(Key.W, true);
                for (var n = 0; n < 200 && (n < 10 || _intent.Strolling); n++) await Frames(1);
                Button(Key.W, false);
                await Told();
                await Frames(20);
                before = me.Hex;
            }
            if (_intent.Next is not { Asks: { } asks } next || next.Plan.Move?.Steps[^1].Kind != kind) { Check($"a {kind} is asked about", false, $"from {before} to {over}, facing {me.Facing:0}: {_intent.Next?.To} {_intent.Next?.Asks} {_intent.Next?.Plan.Refusal} {string.Join(",", _intent.Next?.Plan.Move?.Steps.Select(x => x.Kind) ?? [])}"); continue; }
            // Walked up to it with the key down he is asked already: that was the first of the two presses.
            if (!next.Armed) await Press(Key.W);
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
