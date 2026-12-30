using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Game.Interface;
using Hexcom.Rules;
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
        if (OS.GetCmdlineUserArgs().Contains("--door")) { await AtADoor(); return; }
        if (OS.GetCmdlineUserArgs().Contains("--dot")) { await Things(); return; }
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
        for (var i = 0; i < 12 && _intent.Next is null or { Plan.Allowed: false } or { Asks: not null } or { Plan.Move.Metres: < 0.995 }; i++) { await Press(Key.E); await Told(); await Frames(20); }
        var (heading, hex, marked) = (_look.Heading!.Value, me.Hex, _intent.Next?.To);
        Button(Key.W, true);
        float astray = 0;
        // His first metre: further on he may slide along something.
        Vector3 set = Drawn(me.Id), metre = set;
        for (var i = 0; i < 240 && (i < 20 || _intent.Walking) && me.Hex.DistanceTo(hex) < 5 && _intent.Offer is null && _stage.Active == me.Id; i++) { await Frames(1); astray = Math.Max(astray, Math.Abs(Bearings.Difference(heading, LensBearing))); if (Flat(metre - set) < 1) metre = Drawn(me.Id); }
        Button(Key.W, false);
        if (_intent.Offer is not null) { await ToSignal(GetTree().CreateTimer(0.4), SceneTreeTimer.SignalName.Timeout); await Press(Key.Space); }
        await Told();
        await Frames(60);
        var steps = me.Hex.DistanceTo(hex);
        var went = Bearings.From(set, metre);
        if (_cast.Of(me.Id)!.Down || _stage.OwnOf(me.Id) is not { InPlay: true }) { GD.Print("hand: he was shot on the way"); goto Others; }
        Check($"W walks him where he looks: {steps} hexes at {went:0} for {heading:0}, and the picture does not turn", Flat(metre - set) > 0.5f && Math.Abs(Bearings.Difference(heading, went)) < 5 && astray < 1, $"{astray:0.0} degrees astray, marked {marked}, stopped by {_intent.StoppedBy}, active {_stage.Active}, asked {_intent.Offer is not null}");

        if (_referee.View.Active == me && me.Ap > 3)
        {
            var (body, head) = (me.Facing, _look.Heading!.Value);
            await Press(Key.E);
            await Told();
            await Frames(40);
            // E puts his head out where there is something to look round, and turns nobody: that the mouse does.
            Check("E leaves body and head as they were turned", Math.Abs(Bearings.Difference((float)body, (float)me.Facing)) < 1 && Math.Abs(Bearings.Difference(head, _look.Heading!.Value)) < 1 && me.Lean == default, $"{body:0} to {me.Facing:0}, {head:0} to {_look.Heading:0}");
        }

        // Whatever wants the pointer has it.
        Button(Key.Alt, true);
        await Frames(3);
        var free = !_look.Caught && !_hud.Caught;
        await Move(new Vector2(700f, 860f));
        var over = _hud.CursorOnInterface;
        await Really(400);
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

    /// <summary>The hand brings a place under the dot.</summary>
    private async Task LookAt(Vector3 at)
    {
        for (var i = 0; i < 5; i++)
        {
            var way = at - _camera.Lens.GlobalPosition;
            await LookBy(Bearings.Difference(LensBearing, Mathf.RadToDeg(Mathf.Atan2(way.X, -way.Z))), Mathf.RadToDeg(-Mathf.Atan2(way.Y, new Vector2(way.X, way.Z).Length()) - Mathf.Asin(_camera.Lens.GlobalBasis.Z.Y)), 8, 6);
        }
    }

    /// <summary>Turned by an order and not by a key, he looks where he did: the hand brings the lens before him again.</summary>
    private async Task Straight(int id)
    {
        if (_look.Heading is { } now) await LookBy(Bearings.Difference(now, _cast.Of(id)!.Wanted), 0);
    }

    private async Task Press1()
    {
        Button(MouseButton.Left, true);
        await Frames(2);
        Button(MouseButton.Left, false);
    }

    private async Task Facing(Vector3 at)
    {
        var me = _referee.View.Active!;
        var toward = Bearings.From(_cast.Of(me.Id)!.Feet, at);
        if (Math.Abs(Bearings.Difference((float)me.Facing, toward)) > 20) { _intent.Give(new TurnOrder(toward)); await Told(); }
        await Frames(80);
    }

    /// <summary>With --dot: whatever the scenario has near him, brought under the dot and clicked; and the question and the end, which want the pointer.</summary>
    private async Task Things()
    {
        var battle = _referee.Battle;
        if (battle.Phase == Phase.Over)
        {
            await Frames(200);
            Check("at the end the pointer is there", !_look.Caught && !_hud.Caught, $"page {_hud.PageOpen}");
            return;
        }
        if (battle.Phase == Phase.Reaction)
        {
            for (var i = 0; i < 400 && _intent.Offer is null; i++) await Frames(1);
            await Frames(40);
            Check("asked for a reaction he has the pointer", _intent.Offer is not null && !_look.Caught && !_hud.Caught, $"{_intent.Offer is not null} {_look.Caught}");
            await Film("dot-asked");
            await ToSignal(GetTree().CreateTimer(0.4), SceneTreeTimer.SignalName.Timeout);
            await Press(Key.Space);
            await Told();
            await Frames(60);
            Check("and on our turn the mouse looks again", _look.Caught || _intent.Offer is not null);
            return;
        }
        await Frames(90);
        var me = _referee.View.Active!;
        if (_stage.Mission is { Core: CoreState.InPlace } && _referee.Battle.Site.Places.First(p => p.Kind == Hexcom.Rules.Sites.PlaceKind.Objective) is var place && battle.Plan(new UseOrder(place.Id)).Allowed)
        {
            var at = battle.Field.Stand(Hex.At(place.At.X, place.At.Z)).ToVector();
            await Facing(at);
            for (var up = 0f; up < 1.6f && _intent.Direct is null; up += 0.25f) await LookAt(at + Vector3.Up * up);
            Check("the core is under the dot", _intent.Direct is { Order: UseOrder }, $"{_intent.HoverPlace?.Id} {_intent.Direct}, {_cast.Of(me.Id)!.Feet} for {at}");
            await Film("dot-core");
            await Press1();
            await Told();
            Check("and a click takes it", battle.Mission.Core == CoreState.Carried, $"{battle.Mission.Core}");
        }

        for (var turns = 0; turns < 4; turns++)
        {
            me = _referee.View.Active!;
            var reach = _referee.View.Reach(me, _intent.Pace);
            var ways = reach.All.Where(x => x.Cost <= me.Ap).Select(x => reach.PathTo(x.Hex)).Where(p => p.Count > 1 && p[^1].Kind == Hexcom.Rules.Grounds.StepKind.Doorway && battle.Site.Doors.Any(d => d.Id == p[^1].Door) && !battle.Field.IsOpen(p[^1].Door ?? "")).OrderBy(p => p.Count).ToList();
            if (ways.Count == 0) { if (turns < 3) await Next(); continue; }
            var (before, door) = (ways[0][^2].Hex, battle.Site.Doors.First(d => d.Id == ways[0][^1].Door));
            if (before != me.Hex) { _intent.Give(new MoveOrder(before, _intent.Pace)); await Told(); }
            if (_referee.View.Active != me || me.Hex != before) continue;
            var middle = new Vector3((float)(door.A.X + door.B.X) / 2, 0, (float)(door.A.Z + door.B.Z) / 2);
            middle.Y = _cast.Of(me.Id)!.Feet.Y + 1.1f;
            await Facing(middle);
            await LookAt(middle);
            Check("a door is under the dot", _intent.Direct is { Order: DoorOrder o } && o.DoorId == door.Id, $"{_intent.HoverDoor} {_intent.Direct} for {door.Id}, {me.Ap} points");
            await Film("dot-door");
            await Press1();
            await Told();
            Check("and a click opens it", battle.Field.IsOpen(door.Id) || battle.Plan(new DoorOrder(door.Id)) is { Allowed: false });
            break;
        }

        foreach (var (key, kind, name) in new[] { (Key.G, GrenadeKind.Frag, "grenade"), (Key.T, GrenadeKind.Smoke, "smoke"), (Key.N, GrenadeKind.Gas, "gas") })
        {
            bool Has() => _referee.View.Active is { } a && a.Ap >= 45 && (kind == GrenadeKind.Frag ? a.Grenades : kind == GrenadeKind.Smoke ? a.Smokes : a.Gases) > 0;
            for (var i = 0; i < 6 && !Has() && battle.Phase != Phase.Over; i++) await Next();
            if (!Has()) { GD.Print($"hand: nobody has {name} and the points for it"); continue; }
            me = _referee.View.Active!;
            await Press(key);
            await Frames(60);
            Check($"{name} in his hand, the mouse still looks", _intent.Mode == Mode.Grenade && _look.Caught, $"{_intent.Mode} {_intent.Selected}");
            var feet = _cast.Of(me.Id)!.Feet;
            var body = _cast.Of(me.Id)!.Bearing;
            // Before a shut door the first press is for that.
            if (_intent.ThrowsIn is not null) { await Press(key); await Frames(10); }
            foreach (var (metres, side) in from metres in new[] { 9f, 12f, 7f, 15f } from side in new[] { 0f, 25f, -25f, 45f, -45f } select (metres, side))
            {
                var far = feet + Bearings.Ahead(body + side) * metres;
                if (_referee.View.ThrowPeaks(Hex.At(far.X, far.Z)).Count == 0) continue;
                await LookAt(far);
                // How far it is to go is for the mouse, up or down.
                for (var i = 0; i < 40 && metres - (_intent.Far ?? metres) is var by && Math.Abs(by) > 0.05f; i++)
                {
                    var way = new Vector2(0, -Mathf.Clamp(by, -1.5f, 1.5f)) / _look.Degrees;
                    GetViewport().PushInput(new InputEventMouseMotion { Position = _hud.Cursor, GlobalPosition = _hud.Cursor, Relative = way, ScreenRelative = way });
                    await Frames(1);
                }
                await Frames(5);
                if (_intent.Cursor is { } c && battle.Plan(_intent.ThrowAt(c)).Allowed) break;
            }
            var where = _intent.Cursor;
            Check($"and the {name} goes where the dot is", where is { } w && battle.Plan(_intent.ThrowAt(w)).Allowed, $"{where}");
            await Film($"dot-{name}");
            var thrown = battle.Log.OfType<GrenadeThrown>().Count();
            await Press1();
            await Frames(8);
            if (_intent.AsksToThrow) await Press1();
            await Told();
            Check("at a click", battle.Log.OfType<GrenadeThrown>().Count() == thrown + 1);
            if (_intent.Mode != Mode.Move) await Press(Key.Escape);
        }
    }
}
