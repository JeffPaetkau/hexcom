using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Interface;

// --hits: that every button is where it is drawn and as large as it looks. --keys: that each key, click and double click asks for what it should, and nothing else.
public partial class HudDemo
{
    private static readonly string[] Pressable = { "orders", "flanked", "mates", "blocked", "ten", "team", "end-asks", "knife", "gas", "blast", "smoke", "reaction", "surprise", "quiet-bar", "full-row", "briefing", "pause", "options", "debrief" };

    private int _bad, _good;

    private void Check(string what, bool ok, string more = "")
    {
        if (ok) _good++; else _bad++;
        if (!ok) GD.Print($"hits: FAILED {what} {more}");
    }

    /// <summary>
    /// In each moment every button is pressed by a made-up mouse in its middle and in its four corners, and it has to be that button which takes it. Then the pointer
    /// is put on it, and what changes on the picture has to be that button: nothing has been drawn elsewhere than where it is pressed.
    /// </summary>
    private async void Hits()
    {
        async System.Threading.Tasks.Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw); }
        var least = new Vector2(999, 999);
        foreach (var moment in Pressable)
        {
            Enter(moment);
            await Frames(4);
            _hud.Settle();
            await Frames(3);
            _after?.Invoke();
            await Frames(3);
            var buttons = _hud.Clickable.Where(b => b.Part != nameof(TagLayer)).ToList();
            Check($"{moment}: there is something to press", buttons.Count > 0);
            var scale = GetViewport().GetFinalTransform();
            var bare = GetViewport().GetTexture().GetImage();
            foreach (var (part, id, at) in buttons)
            {
                // What is pressed changes the state, and so each is asked of the same one.
                var inner = at.Grow(-2);
                if (!_hud.PageOpen) least = new Vector2(Mathf.Min(least.X, at.Size.X), Mathf.Min(least.Y, at.Size.Y));
                _hud.PointAt(at.GetCenter());
                await Frames(3);
                var lit = GetViewport().GetTexture().GetImage();
                var (changed, inside) = Changed(bare, lit, scale * at);
                // A portrait may say nothing to the pointer where he cannot be had, and a row that is chosen is lit already.
                if (_hud.State.Selected != id && _hud.State.Target?.Id != id && part is nameof(ActionBar) or nameof(HeadRow) or nameof(EndTurnButton) or nameof(TargetPanel) or nameof(KnifePanel) or nameof(BlastPanel) or nameof(ReactionPanel) && !(part == nameof(EndTurnButton) && _hud.EndAsks))
                    Check($"{moment}: {id} lights where it is pressed", changed is { } box && inside > 0.02f && (scale * at).Grow(4).Encloses(box) && (box.Size.X > 0.7f * (scale * at).Size.X && box.Size.Y > 0.6f * (scale * at).Size.Y), $"{part} at {scale * at}, lit {changed}, {inside:0.00} of it");
                foreach (var spot in new[] { inner.GetCenter(), inner.Position, new Vector2(inner.End.X, inner.Position.Y), inner.End, new Vector2(inner.Position.X, inner.End.Y) })
                {
                    _hud.LetGo();
                    _hud.Struck = null;
                    var on = scale * spot;
                    foreach (var down in new[] { true, false }) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = on, GlobalPosition = on });
                    Input.FlushBufferedEvents();
                    Check($"{moment}: a press at {spot} is for {id}", _hud.Struck == (part, id), $"{part} at {at}, went to {_hud.Struck}");
                    if (_hud.Struck is null) break;
                    Enter(moment);
                    _hud.Settle();
                    await Frames(2);
                    _after?.Invoke();
                    await Frames(1);
                }
            }
            _hud.PointAt(new Vector2(-50, -50));
        }
        GD.Print($"hits: {_good + _bad} checks, {_bad} failed, {GetViewport().GetTexture().GetImage().GetSize()}, the smallest button of the battle {least.X:0} by {least.Y:0} units, {(GetViewport().GetFinalTransform() * new Rect2(Vector2.Zero, least)).Size} pixels");
        GetTree().Quit(_bad == 0 ? 0 : 1);
    }


    private async void Keys()
    {
        async System.Threading.Tasks.Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
        var heard = new List<string>();
        _hud.ActionChosen += id => heard.Add(id);
        _hud.Confirmed += () => heard.Add("confirm");
        _hud.Cancelled += () => heard.Add("cancel");
        _hud.EndTurnPressed += () => heard.Add("end");
        _hud.NextTarget += way => heard.Add($"next {way}");
        _hud.SoldierChosen += id => heard.Add($"choose {id}");
        _hud.SoldierCentred += id => heard.Add($"centre {id}");
        _hud.TargetChosen += id => heard.Add($"aim {id}");
        _hud.ReactionAnswered += id => heard.Add($"answer {id ?? "hold"}");
        _hud.Glanced += id => heard.Add(id is null ? "look back" : $"look at {id}");

        void Press(Key key, bool shift = false) { foreach (var down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down, ShiftPressed = shift }); Input.FlushBufferedEvents(); }
        void Keep(Key key, bool down) { Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down }); Input.FlushBufferedEvents(); }
        void Click(Vector2 at, bool twice = false)
        {
            var on = GetViewport().GetFinalTransform() * at;
            foreach (var down in new[] { true, false }) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, DoubleClick = twice && down, Position = on, GlobalPosition = on });
            Input.FlushBufferedEvents();
        }
        async System.Threading.Tasks.Task Said(string what, string wanted, Action act, double after = 0.05)
        {
            heard.Clear();
            act();
            await Wait(after);
            var said = string.Join(", ", heard);
            Check(what, said == wanted, $"asked for \"{said}\" and not \"{wanted}\"");
        }
        async System.Threading.Tasks.Task At(string moment, Func<HudState, HudState>? change = null) { Enter(moment); _hud.LetGo(); if (change is not null) _hud.Show(_shown = change(_shown)); _hud.Settle(); await Wait(0.5); }

        await At("orders");
        await Said("F2", "choose kade", () => Press(Key.F2), 0.5);
        await Said("F2 twice", "choose kade, choose kade, centre kade", () => { Press(Key.F2); Press(Key.F2); });
        await Said("Tab", "next 1", () => Press(Key.Tab));
        await Said("Shift and Tab", "next -1", () => Press(Key.Tab, true));
        await Said("4", "overwatch", () => Press(Key.Key4));
        await Said("H", "pace", () => Press(Key.H));
        await Said("9, let go at once", "stand", () => Press(Key.Key9));
        Keep(Key.Key9, true);
        await Said("9 held gives no order", "", () => { }, 0.5);
        Check("and it shows the ground", _hud.WeighsStance);
        await Said("nor when it is let go", "", () => Keep(Key.Key9, false));
        Check("and the ground is as it was", !_hud.WeighsStance);
        await Said("a click on getting down", "stand", () => Click(_hud.PlaceOf("stand")));
        Check("which shows nothing until the pointer has been away", !_hud.WeighsStance);
        await Said("a greyed order", "", () => Press(Key.Key0));
        await Said("a click on a portrait", "choose voss", () => Click(_hud.PlaceOf("voss")));
        await Said("a double click on a portrait", "choose voss, choose voss, centre voss", () => { Click(_hud.PlaceOf("voss")); Click(_hud.PlaceOf("voss"), true); });
        await Said("a click on a head", "aim gate2", () => Click(_hud.PlaceOf("gate2")));
        await Said("a click on a grey head", "", () => Click(_hud.PlaceOf("tower")));
        await Said("End turn once, with three who can act", "", () => Press(Key.Backspace));
        Check("and it asks", _hud.EndAsks);
        await Said("Esc takes that back", "", () => Press(Key.Escape));
        Check("and it asks no more", !_hud.EndAsks && !_hud.PageOpen);
        await Said("End turn twice", "end", () => { Press(Key.Backspace); Press(Key.Backspace); });
        await At("orders");
        await Said("End turn by the button, twice", "end", () => { Click(_hud.PlaceOf("end")); Click(_hud.PlaceOf("end"), true); });
        await At("orders");
        await Said("End turn, and again when it has stopped asking", "", () => { }, 0);
        Press(Key.Backspace);
        await Wait(4.3);
        await Said("late", "", () => Press(Key.Backspace));
        // Whom the card names, one after the other, and back again. The key is held for it.
        void Hold(Key key, bool down) { Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down }); Input.FlushBufferedEvents(); }
        await At("hover-back");
        await Said("O held", "look at officer", () => Hold(Key.O, true), 0.2);
        Check("and the card stays as it is", _hud.Glancing);
        await Said("O let go", "look back", () => Hold(Key.O, false));
        await Said("O again at once", "look at tower, look back", () => Press(Key.O));
        await At("orders");
        await Said("O with nobody named", "", () => Press(Key.O));
        await At("aiming-back");
        await Said("the cursor on a name of the aiming card", "look at officer", () => _hud.PointAt(_hud.PlaceOf("name:officer")), 0.2);
        await Said("and off it", "look back", () => _hud.PointAt(new Vector2(-50, -50)), 0.2);
        _hud.LetGo();
        await At("spent");
        await Said("End turn with nobody who can act", "end", () => Press(Key.Backspace));
        await At("orders", s => s with { Phase = HudPhase.Busy });
        await Said("End turn while the last order is shown", "", () => { Press(Key.Backspace); Press(Key.Backspace); });
        await Said("counts when it is over", "end", () => _hud.Show(_shown = _shown with { Phase = HudPhase.Orders }));
        await At("orders", s => s with { Phase = HudPhase.Busy });
        Press(Key.Backspace); Press(Key.Backspace);
        await Said("but not with somebody new in sight", "", () => _hud.Show(_shown = _shown with { Phase = HudPhase.Orders, Enemies = _shown.Enemies.Append(new EnemyTag { Id = "new", At = default }).ToArray() }));
        await At("mates");
        await Said("Space fires", "confirm", () => Press(Key.Space));
        await Said("the button fires", "confirm", () => Click(_hud.PlaceOf("fire")));
        await Said("Esc goes back", "cancel", () => Press(Key.Escape));
        await Said("and so does the button", "cancel", () => Click(_hud.PlaceOf("back")));
        await At("others");
        await Said("in their turn nothing is ordered", "", () => { Press(Key.Key4); Press(Key.Backspace); Press(Key.Tab); Press(Key.Space); });
        await Said("but one of ours can be looked at", "centre kade", () => Press(Key.F2));
        await At("reaction");
        await Said("Space takes the suggested answer", "answer snap", () => Press(Key.Space));
        await At("reaction");
        await Said("2 takes the second", "answer standard", () => Press(Key.Key2));
        await At("reaction");
        await Said("3 cannot be had", "", () => Press(Key.Key3));
        await Said("Esc holds fire", "answer hold", () => Press(Key.Escape));
        await At("reaction");
        await Said("a click answers", "answer standard", () => Click(_hud.PlaceOf("standard")));
        await At("ten");
        _cost.Clear();
        HudPart.Spent = 0;
        for (var i = 0; i < 120; i++) { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); _cost.Add(HudPart.Spent); HudPart.Spent = 0; }
        _cost.Sort();
        GD.Print($"hits: {_cost[60]:0.00} ms of our own drawing code a frame with ten enemies, the median; the worst {_cost[^1]:0.00}");
        // Nothing of the page changes while it is read but the dashes of the way.
        await At("briefing");
        for (var i = 0; i < 90; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        _cost.Clear();
        (HudPart.Spent, HudPart.Draws) = (0, 0);
        for (var i = 0; i < 120; i++) { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); _cost.Add(HudPart.Spent); HudPart.Spent = 0; }
        _cost.Sort();
        Check("the briefing is drawn once and then lies still", HudPart.Draws == 0, $"drawn {HudPart.Draws} times in 120 frames");
        GD.Print($"hits: {_cost[60]:0.00} ms a frame under the briefing, the median; the worst {_cost[^1]:0.00}");
        GD.Print($"hits: keys: {_good + _bad} checks, {_bad} failed");
        GetTree().Quit(_bad == 0 ? 0 : 1);
    }

    /// <summary>The box round all that is different inside a button and a little way out of it, and how much of the button that is.</summary>
    private static (Rect2? Box, float Share) Changed(Image a, Image b, Rect2 at)
    {
        // The line of words over a row changes with it: only what is beside the button counts, and not what is above.
        var look = at.GrowIndividual(9, -4 * at.Size.Y / 79, 9, -1).Intersection(new Rect2(Vector2.Zero, a.GetSize()));
        Rect2? box = null;
        var (n, of) = (0, 0);
        for (var y = (int)look.Position.Y; y < (int)look.End.Y; y += 2)
            for (var x = (int)look.Position.X; x < (int)look.End.X; x += 2)
            {
                var spot = new Vector2(x, y);
                of++;
                var (p, q) = (a.GetPixel(x, y), b.GetPixel(x, y));
                if (Mathf.Abs(p.R - q.R) + Mathf.Abs(p.G - q.G) + Mathf.Abs(p.B - q.B) < 0.035f) continue;
                n++;
                box = box is { } known ? known.Expand(spot) : new Rect2(spot, Vector2.Zero);
            }
        return (box, n / (float)Math.Max(of, 1));
    }
}
