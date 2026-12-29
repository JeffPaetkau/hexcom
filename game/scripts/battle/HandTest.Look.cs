using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Game.Interface;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// For --look-test: the mouse looks for him. The movements are made up as events, and the pointer on the desk is never touched.
public sealed partial class HandTest
{
    private Look _look => GetParent().GetChildren().OfType<Look>().First();

    /// <summary>The hand goes so many degrees to the right and down, over so many frames. Says how far from his body the lens was at most, and its greatest leap.</summary>
    private async Task<(float Off, float Leap)> LookBy(float right, float down, int frames = 20, int rest = 6)
    {
        float most = 0, leap = 0;
        var him = _cast.Of(_stage.Active!.Value)!;
        var was = _look.Heading ?? 0;
        for (var i = 0; i < frames + rest; i++)
        {
            if (i < frames)
            {
                var by = new Vector2(right, down) / frames / _look.Degrees;
                GetViewport().PushInput(new InputEventMouseMotion { Position = _hud.Cursor, GlobalPosition = _hud.Cursor, Relative = by, ScreenRelative = by });
            }
            await Frames(1);
            if (OS.GetCmdlineUserArgs().Contains("--frames")) GD.Print($"look: body {him.Bearing:0.0} wanted {him.Wanted:0} even {him.Even is not null} on {him.TurnsOn} lens {_look.Heading:0.0} urge {_intent.Urge} may {_intent.MayTurn} faces {_intent.Faces}");
            if (_look.Heading is not { } now) continue;
            most = Math.Max(most, Math.Abs(Bearings.Difference(him.Bearing, now)));
            leap = Math.Max(leap, Math.Abs(Bearings.Difference(was, now)));
            was = now;
        }
        return (most, leap);
    }

    private float LensBearing => Mathf.RadToDeg(Mathf.Atan2(-_camera.Lens.GlobalBasis.Z.X, _camera.Lens.GlobalBasis.Z.Z));

    private async Task ByMouse()
    {
        if (OS.GetCmdlineUserArgs().Contains("--aim")) { await ByTheDot(); return; }
        await Frames(90);
        var me = _referee.View.Active!;
        Check("on our turn the mouse looks, and what is meant is in the middle", _look.Caught && _hud.Caught && !_hud.CursorOnInterface && _hud.Cursor.DistanceTo(GetViewport().GetVisibleRect().Size / 2) < 1, $"{_look.Caught} {_hud.Cursor}");
        Check("and the pointer on the desk is not taken by a test", Input.MouseMode == Input.MouseModeEnum.Visible);
        await Film("look-begins");

        var (points, faced, began) = (me.Ap, me.Facing, _look.Heading!.Value);
        await LookBy(35, 0);
        Check("thirty-five degrees of the hand are thirty-five of the lens, and cost nothing", Math.Abs(Bearings.Difference(began, _look.Heading!.Value) - 35) < 1.5f && Math.Abs(Bearings.Difference(LensBearing, _look.Heading.Value)) < 1 && me.Ap == points && me.Facing == faced, $"{began:0} to {_look.Heading:0}, lens {LensBearing:0}");
        await Film("look-aside");
        await LookBy(0, 90);
        var low = Mathf.RadToDeg(Mathf.Asin(_camera.Lens.GlobalBasis.Z.Y));
        await Film("look-down");
        await LookBy(0, -120);
        var high = Mathf.RadToDeg(Mathf.Asin(_camera.Lens.GlobalBasis.Z.Y));
        await Film("look-up");
        Check("up and down he looks thirty-five degrees", Math.Abs(low - 35) < 1 && Math.Abs(high + 35) < 1, $"{low:0} down, {-high:0} up");
        await LookBy(0, 45);

        await LookBy(31, 0);
        await Told();
        await Frames(40);
        Check("a slip of the hand past the end of his neck does not turn him", me.Ap == points && me.Facing == faced, $"{me.Facing:0}, {points - me.Ap} points");

        if (me.Watches is not null)
        {
            await LookBy(60, 0, 40, 30);
            await Told();
            Check("while he watches a sector the mouse does not turn him, for that would end it", me.Ap == points && me.Facing == faced && me.Watches is not null, $"{me.Facing:0}");
            await Press(Key.E);
            await Told();
            await Frames(40);
            await LookBy(Bearings.Difference(_look.Heading!.Value, (float)me.Facing + 55), 0);
            (points, faced) = (me.Ap, me.Facing);
        }
        var (off, leap) = await LookBy(60, 0, 40, 60);
        await Told();
        await Frames(40);
        var came = Bearings.Difference((float)faced, (float)me.Facing);
        Check("going on he comes along with his body, a point for fifteen degrees", came is > 20 and < 75 && points - me.Ap == (int)Math.Round(came / 15), $"{came:0} degrees for {points - me.Ap} points; may {_intent.MayTurn} urge {_intent.Urge} watches {me.Watches} mode {_intent.Mode}, {_look.Heading:0} over {_cast.Of(me.Id)!.Bearing:0}");
        Check("and never sees further round than his neck goes, nor by leaps", off <= 60.5f && leap < 8, $"{off:0.0} off, {leap:0.0} in a frame");
        await Film("look-round");

        // Back over his front, and on along a line between two directions.
        await LookBy(-Bearings.Difference((float)me.Facing, _look.Heading!.Value) + 20, 10);
        await Frames(20);
        for (var i = 0; i < 12 && _intent.Next is null or { Plan.Allowed: false } or { Asks: not null }; i++) { await Press(Key.E); await Told(); await Frames(20); }
        var (heading, hex, marked) = (_look.Heading!.Value, me.Hex, _intent.Next?.To);
        Button(Key.W, true);
        float astray = 0;
        for (var i = 0; i < 240 && (i < 20 || _intent.Walking) && me.Hex.DistanceTo(hex) < 5 && _intent.Offer is null && _stage.Active == me.Id; i++) { await Frames(1); astray = Math.Max(astray, Math.Abs(Bearings.Difference(heading, LensBearing))); }
        Button(Key.W, false);
        if (_intent.Offer is not null) { await ToSignal(GetTree().CreateTimer(0.4), SceneTreeTimer.SignalName.Timeout); await Press(Key.Space); }
        await Told();
        await Frames(60);
        var steps = me.Hex.DistanceTo(hex);
        var went = Bearings.From(_intent.PlaceOf(hex), _intent.PlaceOf(me.Hex));
        if (_cast.Of(me.Id)!.Down || _stage.OwnOf(me.Id) is not { InPlay: true }) { GD.Print("hand: he was shot on the way"); goto Others; }
        Check($"W walks him where he looks: {steps} hexes at {went:0} for {heading:0}, and the picture does not turn", steps > 0 && Math.Abs(Bearings.Difference(heading, went)) < (steps > 3 ? 15 : 31) && astray < 1, $"{astray:0.0} degrees astray, marked {marked}, stopped by {_intent.StoppedBy}, active {_stage.Active}, asked {_intent.Offer is not null}");

        if (_referee.View.Active == me && me.Ap > 3)
        {
            var (body, head) = (me.Facing, _look.Heading!.Value);
            await Press(Key.E);
            await Told();
            await Frames(40);
            Check("E turns body and head together", Math.Abs(Bearings.Difference((float)body, (float)me.Facing)) is > 7 and < 23 && Math.Abs(Bearings.Difference(head, _look.Heading!.Value) - Bearings.Difference((float)body, (float)me.Facing)) < 1.5f, $"{body:0} to {me.Facing:0}, {head:0} to {_look.Heading:0}");
        }

        // Whatever wants the pointer has it.
        Button(Key.Alt, true);
        await Frames(3);
        var free = !_look.Caught && !_hud.Caught;
        await Move(new Vector2(700f, 860f));
        var over = _hud.CursorOnInterface;
        Button(Key.Alt, false);
        await Frames(3);
        Check("Alt gives the pointer for the bar, and let go he looks again", free && over && _look.Caught, $"{free} {over} {_look.Caught}");
        await Press(Key.Escape);
        await Frames(10);
        free = _hud.PageOpen && !_look.Caught;
        await Film("look-page");
        await Press(Key.Escape);
        await Frames(10);
        Check("a page has the pointer, and gives it back", free && !_hud.PageOpen && _look.Caught, $"{free} {_hud.PageOpen} {_look.Caught}");
        _look.Notification((int)NotificationApplicationFocusOut);
        free = !_look.Caught;
        _look.Elsewhere = true;
        await Frames(5);
        var stays = !_look.Caught;
        _look.Elsewhere = false;
        await Frames(5);
        Check("another window in front has the pointer", free && stays && _look.Caught, $"{free} {stays} {_look.Caught}");

        Others:
        // The turns of the others: free, and nothing that needs an answer without a pointer.
        // One frame of it is only who was told first.
        int wrong = 0, offers = 0, before = 0;
        for (var turns = 0; turns < 3 && _referee.Battle.Phase != Phase.Over; turns++)
        {
            await ToSignal(GetTree().CreateTimer(0.4), SceneTreeTimer.SignalName.Timeout);
            await Press(Key.Backspace);
            for (var from = Time.GetTicksMsec(); !_intent.Open && _referee.Battle.Phase != Phase.Over && Time.GetTicksMsec() - from < 40000;)
            {
                await Frames(2);
                before = _look.Caught && (_intent.Active is null || _intent.Offer is not null || _hud.PageOpen) ? before + 1 : 0;
                if (before > 1) wrong++;
                if (_intent.Offer is null) continue;
                offers++;
                await Frames(30);
                await ToSignal(GetTree().CreateTimer(0.4), SceneTreeTimer.SignalName.Timeout);
                await Press(Key.Space);
            }
            await Frames(60);
            if (_intent.Open) Check("on the next man's turn the mouse looks for him, from where he faces", _look.Caught && Math.Abs(Bearings.Difference(_look.Heading!.Value, (float)_referee.View.Active!.Facing)) < 6, $"{_look.Caught} {_look.Heading:0} for {_referee.View.Active!.Facing:0}");
        }
        Check($"while others act and when he is asked ({offers} times) the pointer is free", wrong == 0, $"{wrong} frames");
        Check("and at the end the pointer on the desk was never touched", Input.MouseMode == Input.MouseModeEnum.Visible);
    }

    /// <summary>With --aim: somebody to shoot at, the hand taking the lens away from him and back, and the click.</summary>
    private async Task ByTheDot()
    {
        await Frames(90);
        for (var turns = 0; turns < 6 && (_intent.Targets().Count == 0 || _referee.View.Active!.Ap < 25); turns++) await Next();
        var me = _referee.View.Active!;
        if (_intent.Targets().Count == 0) { Check("somebody to aim at", false); return; }
        var first = _cast.Of(_intent.Targets()[0])!;
        var toward = Bearings.From(_cast.Of(me.Id)!.Feet, first.Feet);
        if (Math.Abs(Bearings.Difference((float)me.Facing, toward)) > 10) { _intent.Give(new TurnOrder(toward)); await Told(); await Frames(60); }
        if (_referee.View.Active != me || _intent.Targets().Count == 0) { Check("still somebody to aim at", false); return; }
        float Beside() => _intent.Target is { } t && _cast.Of(t) is { } who ? Bearings.Difference(_cast.Of(me.Id)!.Bearing, Bearings.From(_cast.Of(me.Id)!.Feet, who.Feet)) : 180;
        for (var i = 0; i < 8 && Math.Abs(Beside()) > 50; i++) { await Press(Key.Tab); await Frames(5); }
        if (Math.Abs(Beside()) > 50) { GD.Print("hand: whom he could aim at is further round than his neck goes"); return; }
        await Frames(80);
        var target = _intent.Target;
        Check("Tab takes aim, and the lens is on him", _intent.Mode == Mode.Aim && _intent.OnMark && !_look.Strayed, $"{_intent.Mode} {target}");
        await Film("look-aim");
        var (_, leap) = await LookBy(Beside() > 0 ? -25 : 25, 0);
        Check("the hand takes the lens away from him, and no click there fires", _look.Strayed && !_intent.OnMark && leap < 5, $"{leap:0.0} in a frame");
        await Film("look-strayed");
        var shots = me.Record.Shots;
        // Back until he is under the dot.
        var at = _cast.Of(target!.Value)!.Figure.HeadTop + Vector3.Down * 0.15f;
        for (var i = 0; i < 6; i++)
        {
            var way = at - _camera.Lens.GlobalPosition;
            await LookBy(Bearings.Difference(LensBearing, Mathf.RadToDeg(Mathf.Atan2(way.X, -way.Z))), Mathf.RadToDeg(-Mathf.Atan2(way.Y, new Vector2(way.X, way.Z).Length()) - Mathf.Asin(_camera.Lens.GlobalBasis.Z.Y)), 10, 10);
        }
        Check("whoever is under the dot is the one meant", _intent.HoverUnit is not null && _intent.HoverUnit == _intent.Target, $"{_intent.HoverUnit} {_intent.Target}; at {_camera.Lens.UnprojectPosition(at)} of {_hud.Cursor}, body {_cast.Of(me.Id)!.Bearing:0} looks {_look.Heading:0}, {_intent.Cursor?.DistanceTo(at):0.0} m off, {at.DistanceTo(_camera.Lens.GlobalPosition):0} m away");
        var refused = _referee.View.Plan(new FireOrder(_intent.Target!.Value, _intent.FireMode!.Name)).Refusal;
        Button(MouseButton.Left, true);
        await Frames(2);
        Button(MouseButton.Left, false);
        await Told();
        Check("a click fires", me.Record.Shots > shots || refused is not null, $"{me.Record.Shots - shots} shots, {refused}");
        if (_intent.Mode != Mode.Move) await Press(Key.Escape);
    }
}
