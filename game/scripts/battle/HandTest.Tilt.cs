using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// Part of --camera-test: tilting and turning freely, by keys, with Alt, and by a middle button that is worn.
public sealed partial class HandTest
{
    private float Pitch => Mathf.RadToDeg(_camera.Own.Pitch);

    private void Swing(float x, float y) => GetViewport().PushInput(new InputEventMouseMotion { Position = _at, GlobalPosition = _at, Relative = new Vector2(x, y), ScreenRelative = new Vector2(x, y) });

    private async Task<List<float>> Tilts(float seconds)
    {
        var all = new List<float> { Pitch };
        for (var time = 0f; time < seconds; time += (float)GetProcessDeltaTime()) { await Frames(1); all.Add(Pitch); }
        return all;
    }

    private async Task Tilting(Vector2 screen, Soldier me)
    {
        Input.ActionPress(Bindings.Home);
        await Frames(2);
        Input.ActionRelease(Bindings.Home);
        await Fly(1.6f);
        var (usual, round) = (Pitch, Mathf.RadToDeg(_camera.Own.Yaw));

        // By keys: as far as it goes either way, and gently.
        foreach (var (action, key, end) in new[] { (Bindings.Flatter, Key.Pagedown, 22f), (Bindings.Steeper, Key.Pageup, 80f) })
        {
            GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true });
            var kept = GetViewport().IsInputHandled();
            GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false });
            Check($"{key} is the camera's in a raid", !kept && InputMap.EventIsAction(new InputEventKey { PhysicalKeycode = key, Pressed = true }, action), $"kept by the interface: {kept}");
            Input.ActionPress(action);
            var tilts = await Tilts(0.5f);
            Input.ActionRelease(action);
            var at = tilts.Count;
            tilts.AddRange(await Tilts(0.8f));
            var steps = tilts.Zip(tilts.Skip(1), (a, b) => Math.Abs(b - a)).ToList();
            Check($"{key} tilts it {(end < usual ? "flatter" : "steeper")}, setting off and stopping gently", Math.Abs(tilts[^1] - tilts[0]) > 8 && Settles(tilts, 0.02f) && steps[0] < steps.Max() / 2 && steps[at] > 0, $"{tilts[0]:0.0} to {tilts[^1]:0.0}");
            Input.ActionPress(action);
            await Tilts(2.2f);
            Input.ActionRelease(action);
            await Tilts(0.8f);
            Check($"and no further than {end:0} degrees", Math.Abs(Pitch - end) < 0.5f, $"{Pitch:0.0}");
            await Snap($"tilt-{end:0}");
        }
        Input.ActionPress(Bindings.TurnRight);
        await Frames(2);
        Input.ActionRelease(Bindings.TurnRight);
        await Fly(1f);
        Check("turned by an eighth it stays tilted", Math.Abs(Pitch - 80f) < 0.5f, $"{Pitch:0.0}");
        Input.ActionPress(Bindings.Home);
        await Frames(2);
        Input.ActionRelease(Bindings.Home);
        await Fly(1.6f);
        Check("Home sets the tilt back as well", Math.Abs(Pitch - usual) < 0.5f, $"{Pitch:0.0}, usually {usual:0.0}");

        // With Alt held the mouse has the camera and nothing else.
        await Move(screen * new Vector2(0.42f, 0.5f));
        await Frames(8);
        var (pointed, log, hex) = (_intent.Hover, _referee.View.LogLength, me.Hex);
        var (yaw, pitch) = (Mathf.RadToDeg(_camera.Own.Yaw), Pitch);
        float Turned() => Mathf.PosMod(Mathf.RadToDeg(_camera.Own.Yaw) - yaw + 180f, 360f) - 180f;
        Input.ActionPress(Bindings.Freely);
        await Frames(2);
        for (var i = 0; i < 20; i++) { Swing(4, 3); await Frames(1); }
        await Fly(0.4f);
        // As many degrees as the middle button makes of it.
        Check("with Alt held the mouse turns and tilts it", Math.Abs(Turned() - Mathf.RadToDeg(80 * 0.0045f)) < 0.5f && Math.Abs(Pitch - pitch - Mathf.RadToDeg(60 * 0.0045f * 0.6f)) < 0.5f, $"{Turned():0.0} round, {Pitch - pitch:0.0} down");
        Check("and points at nothing meanwhile", pointed is not null && _intent.Hover is null && _hud.State.Hover is null && !_hud.CursorOnInterface, $"{pointed}, then {_intent.Hover}");
        foreach (var button in new[] { MouseButton.Left, MouseButton.Right }) { Button(button, true); await Frames(2); Button(button, false); await Frames(4); }
        Check("nor does a click give an order", me.Hex == hex && _referee.View.LogLength == log && _intent.Chosen == me.Id);
        Input.ActionRelease(Bindings.Freely);
        await Frames(3);
        var there = Turned();
        Swing(40, 0);
        await Fly(0.3f);
        await Move(_at);
        await Frames(8);
        Check("let go, the mouse points again and turns nothing", !_camera.Dragging && Math.Abs(Turned() - there) < 1f && _intent.Hover is not null, $"{Turned() - there:0.0}");

        // Alt+Tab: the other window hears that Alt comes up, and this one never does.
        Input.ActionPress(Bindings.Freely);
        await Frames(2);
        var took = _camera.Dragging;
        _camera.Notification((int)Node.NotificationApplicationFocusOut);
        await Frames(2);
        there = Turned();
        for (var i = 0; i < 10; i++) { Swing(8, 0); await Frames(1); }
        await Fly(0.3f);
        Check("gone to another window with Alt held, it does not go on turning", took && !_camera.Dragging && Math.Abs(Turned() - there) < 0.2f, $"{took}, {Turned() - there:0.0}");
        Input.ActionRelease(Bindings.Freely);
        await Frames(2);
        Input.ActionPress(Bindings.Freely);
        await Frames(2);
        Check("and back here Alt takes it again", _camera.Dragging);
        Input.ActionRelease(Bindings.Freely);
        await Frames(2);

        // A worn button: up for an instant, and down again.
        await Fly(0.5f);
        there = Turned();
        Button(MouseButton.Middle, true);
        for (var i = 0; i < 10; i++) { Swing(4, 0); await Frames(1); }
        Button(MouseButton.Middle, false);
        var always = true;
        for (var i = 0; i < 3; i++) { Swing(4, 0); await Frames(1); always &= _camera.Dragging; }
        Button(MouseButton.Middle, true);
        for (var i = 0; i < 10; i++) { Swing(4, 0); await Frames(1); always &= _camera.Dragging; }
        await Fly(0.4f);
        var gone = Mathf.PosMod(Turned() - there + 180f, 360f) - 180f;
        Check("a middle button that drops out for an instant goes on as if nothing had been", always && Math.Abs(gone - Mathf.RadToDeg(92 * 0.0045f)) < 0.5f, $"{gone:0.0} of {Mathf.RadToDeg(92 * 0.0045f):0.0} degrees, held throughout: {always}");
        Button(MouseButton.Middle, false);
        await Fly(0.3f);
        Check("and let go for good it lets go", !_camera.Dragging);
        Input.ActionPress(Bindings.Home);
        await Frames(2);
        Input.ActionRelease(Bindings.Home);
        // What comes after looks from where it always did.
        _camera.Set(yawDegrees: round + Mathf.Round((Mathf.RadToDeg(_camera.Own.Yaw) - round) / 360f) * 360f);
        await Fly(1.6f);
    }
}
