using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// For --camera-test: the camera from above by made-up keys and mouse, and orders by its two buttons. How it moves is measured in every frame: it must set off and
// come to rest gently, go past nothing, and never have a hill before it.
public sealed partial class HandTest
{
    private readonly List<(float Time, Vector3 At, float Yaw, float Distance, Vector3 Focus)> _flight = new();
    private int _taken;

    private async Task Fly(float seconds, string? film = null)
    {
        var (time, shot) = (0f, 0f);
        while (time < seconds)
        {
            await Frames(1);
            time += (float)GetProcessDeltaTime();
            _flight.Add((time, _camera.Lens.GlobalPosition, Mathf.RadToDeg(_camera.Own.Yaw), _camera.Distance, _camera.Focus));
            if (film is null || time < shot || DisplayServer.GetName() == "headless") continue;
            shot += 0.15f;
            _pictures.Save(this, System.IO.Path.Combine(_folder, $"camera-{_taken++:000}-{film}.png"), "");
        }
    }

    private async Task Snap(string name)
    {
        if (DisplayServer.GetName() == "headless" || OS.GetCmdlineUserArgs().Contains("--measure")) return;
        await Frames(2);
        _pictures.Save(this, System.IO.Path.Combine(_folder, $"camera-{_taken++:000}-{name}.png"), "");
    }

    private static bool Settles(IReadOnlyList<float> values, float slack)
    {
        var way = Math.Sign(values[^1] - values[0]);
        for (var i = 1; i < values.Count; i++) if ((values[i] - values[i - 1]) * way < -slack) return false;
        return Math.Abs(values[^1] - values[^2]) < slack + 0.05f;
    }

    private float Clearance()
    {
        // From the lens to the ground it looks at nothing of the ground may stand before it.
        var (from, to, least) = (_camera.Lens.GlobalPosition, _camera.Focus, 99f);
        for (var i = 0; i <= 17; i++) { var p = from.Lerp(to, i / 20f); least = Math.Min(least, p.Y - (float)_camera.Terrain!.Height(p.X, p.Z)); }
        return least;
    }

    private async Task ByCamera()
    {
        await Ours();
        await Frames(60);
        _camera.EdgePanning = false;
        // From an eighth, and down as it looks in play.
        _camera.LookDown();
        _camera.Set(yawDegrees: Mathf.Round(Mathf.RadToDeg(_camera.Own.Yaw) / 45f) * 45f);
        _camera.Settle();
        var screen = GetViewport().GetVisibleRect().Size;
        if (OS.GetCmdlineUserArgs().Contains("--past")) { await PastThings(Place!(), screen); return; }
        foreach (var (key, by) in new[] { (Bindings.TurnRight, 45f), (Bindings.TurnRight, 45f), (Bindings.TurnLeft, -45f), (Bindings.TurnLeft, -45f) })
        {
            _flight.Clear();
            var from = Mathf.RadToDeg(_camera.Own.Yaw);
            Input.ActionPress(key);
            await Frames(3);
            Input.ActionRelease(key);
            await Fly(1.2f, by > 0 ? "turn" : null);
            var turned = _flight.Select(f => Mathf.PosMod(f.Yaw - from + 180f, 360f) - 180f).ToList();
            var there = _flight[turned.FindIndex(t => Math.Abs(t - by) < 2f) is >= 0 and var i ? i : ^1].Time;
            Check($"{key}: an eighth of a circle, and nothing past it", Math.Abs(turned[^1] - by) < 0.2f && Settles(turned, 0.02f), $"{turned[^1]:0.0} degrees");
            GD.Print($"camera: {key}: {turned[^1]:0.00} degrees, all but two of them after {there:0.00} s");
        }

        _flight.Clear();
        Input.ActionPress(Bindings.Forward);
        await Fly(0.6f);
        Input.ActionRelease(Bindings.Forward);
        await Fly(1.0f);
        var first = _flight[0].Focus;
        var gone = _flight.Select(f => Flat(f.Focus - first)).ToList();
        Check("W pushes it on, and let go it glides to rest", gone[^1] > 5 && Settles(gone, 0.005f), $"{gone[^1]:0.0} m");
        GD.Print($"camera: W for 0.6 s: {gone[^1]:0.0} m, at most {gone.Zip(gone.Skip(1), (a, b) => b - a).Max() * 60:0} m/s");

        // Over the whole map, over hill and ditch, from near and from far; and against the edge.
        foreach (var notches in new[] { 30, -30 })
        {
            for (var i = 0; i < Math.Abs(notches); i++) _camera.Zoom(Math.Sign(notches));
            await Fly(1f);
            var (away, pitch) = (_camera.Distance, Mathf.RadToDeg(_camera.Own.Pitch));
            GD.Print($"camera: at {away:0.0} m it looks {pitch:0} degrees down");
            Check(notches > 0 ? "near it is flat" : "far it is steep", notches > 0 ? Math.Abs(away - TacticalCamera.Closest) < 0.2f && pitch < 40 : Math.Abs(away - TacticalCamera.Furthest) < 0.5f && pitch > 54, $"{away:0.0} m, {pitch:0} degrees");
            var (least, rough) = (99f, 0f);
            foreach (var (x, z) in new[] { (-50f, -40f), (50f, 40f), (-50f, 40f), (50f, -40f), (0f, 0f) })
            {
                _camera.GlideTo(new Vector2(x, z));
                _flight.Clear();
                for (var i = 0; i < 130; i++) { await Fly(0.01f); least = Math.Min(least, Clearance()); }
                // How unevenly it goes up and down: the change of its speed from frame to frame.
                for (var i = 2; i < _flight.Count; i++) rough = Math.Max(rough, Math.Abs(_flight[i].At.Y - 2 * _flight[i - 1].At.Y + _flight[i - 2].At.Y));
            }
            GD.Print($"camera: over the map at {away:0} m: never less than {least:0.00} m over the ground all the way to what it looks at, up and down at most {rough * 1000:0.0} mm a frame faster or slower");
            Check("no hill comes before it", least > 0.15f, $"{least:0.00}");
        }
        Input.ActionPress(Bindings.Right);
        await Fly(3f);
        var edge = _camera.Bounds!.Value;
        var past = (new Vector2(_camera.Focus.X, _camera.Focus.Z) - new Vector2(_camera.Focus.X, _camera.Focus.Z).Clamp(edge.Position, edge.End)).Length();
        Input.ActionRelease(Bindings.Right);
        await Fly(2f);
        var back = (new Vector2(_camera.Focus.X, _camera.Focus.Z) - new Vector2(_camera.Focus.X, _camera.Focus.Z).Clamp(edge.Position, edge.End)).Length();
        Check("it gives a little past the edge of the map, and comes back", past is > 1 and < 8 && back < 0.1f, $"{past:0.0} m, then {back:0.00}");

        for (var i = 0; i < 20; i++) _camera.Zoom(1);
        while (_camera.ChosenDistance < 20f) _camera.Zoom(-1);
        var me = _referee.View.Active!;
        await Press(Key.Home);
        Input.ActionPress(Bindings.Home);
        await Frames(2);
        Input.ActionRelease(Bindings.Home);
        await Fly(1.6f);
        Check("Home goes back to who is chosen", _intent.Chosen == me.Id && Flat(_camera.Focus - _cast.Of(me.Id)!.Feet) < 0.3f, $"{Flat(_camera.Focus - _cast.Of(me.Id)!.Feet):0.0} m");
        await Snap("home");

        // The middle button turns it freely, and the next eighth is from there the nearest that way.
        _at = screen / 2;
        Button(MouseButton.Middle, true);
        for (var i = 0; i < 20; i++) { GetViewport().PushInput(new InputEventMouseMotion { Position = _at, GlobalPosition = _at, Relative = new Vector2(4, 0), ScreenRelative = new Vector2(4, 0) }); await Frames(1); }
        Button(MouseButton.Middle, false);
        await Fly(0.6f);
        var free = Mathf.PosMod(Mathf.RadToDeg(_camera.Own.Yaw), 45f);
        Input.ActionPress(Bindings.TurnRight);
        await Frames(2);
        Input.ActionRelease(Bindings.TurnRight);
        await Fly(1f);
        var on = Mathf.PosMod(Mathf.RadToDeg(_camera.Own.Yaw) + 1f, 45f) - 1f;
        Check("held, the middle button turns it freely, and E goes on to the next eighth", free is > 1 and < 44 && Math.Abs(on) < 0.3f, $"{free:0.0}, then {on:0.0}");

        await Tilting(screen, me);

        // Left chooses and never sends him; right sends him.
        Hex Aside() => _intent.Hover ?? default;
        var spots = (from x in new[] { 0.35f, 0.42f, 0.58f, 0.65f, 0.5f } from y in new[] { 0.35f, 0.6f, 0.5f } select new Vector2(x, y) * screen).ToList();
        foreach (var spot in spots)
        {
            await Move(spot);
            await Frames(8);
            if (_intent.Hover is not { } there || there == me.Hex || _referee.View.Plan(new MoveOrder(there, _intent.Pace)) is not { Allowed: true }) continue;
            var (hex, log) = (me.Hex, _referee.View.LogLength);
            await Click(spot);
            await Frames(20);
            Check("a left click on the ground sends nobody", me.Hex == hex && _referee.View.LogLength == log && _intent.Open);
            await Frames(40);
            await Move(spot);
            await Frames(8);
            var meant = Aside();
            await Right(spot);
            await Told();
            await Frames(30);
            Check("a right click sends him there", me.Hex == meant || _referee.Battle.Log.OfType<Stepped>().Any(s => s.Soldier == me.Id), $"{me.Hex} for {meant}");
            break;
        }

        await Ours();
        me = _referee.View.Active!;
        await Press(Key.Tab);
        await Fly(1.6f);
        var at = _stage.Own.Where(o => o.InPlay && o.Id != me.Id).Min(o => Flat(_cast.Of(o.Id)!.Feet - _camera.Focus));
        Check("Tab goes to the next of ours, a little above the middle", at < 1.8f, $"{at:0.0} m");
        await Snap("tab");

        // Over and past the houses with the pointer, and turning: how often a roof goes, and whether it ever changes its mind within a second.
        var site = Place!();
        var house = site.Site.Buildings.OrderByDescending(b => b.Outline.Max(p => p.X) - b.Outline.Min(p => p.X)).First();
        var middle = new Vector2((float)house.Outline.Average(p => p.X), (float)house.Outline.Average(p => p.Z));
        _camera.GlideTo(middle);
        await Fly(1.6f);
        await Snap("house-shut");
        // By the clock as well: moving the pointer takes frames of its own, and one of them may be long.
        var (changes, last, changed) = (0, false, 0ul);
        var soonest = 99f;
        var told = "";
        // By the clock and not by the frame: on a busy machine the same way of the hand takes the same time.
        for (float i = 0, began = Time.GetTicksMsec(); i < 240; i = (Time.GetTicksMsec() - began) * 0.015f)
        {
            await Move(new Vector2(0.5f + 0.38f * Mathf.Sin(i * 0.11f), 0.5f + 0.25f * Mathf.Cos(i * 0.17f)) * screen);
            await Frames(1);
            var open = site.Opened(house.Id);
            if (open == last) continue;
            var now = Time.GetTicksMsec();
            if (changes > 0) soonest = Math.Min(soonest, (now - changed) / 1000f);
            told += $" {(open ? "open" : "shut")} at {now / 1000f:0.00}";
            (last, changes, changed) = (open, changes + 1, now);
        }
        Check("the pointer going to and fro over a house does not make it flicker", changes <= 4 && soonest > 0.6f, $"{changes} times, {soonest:0.00} s:{told}");
        await Move(_camera.Lens.UnprojectPosition(new Vector3(middle.X, site.HeightAt(middle.X, middle.Y), middle.Y)));
        await Fly(1.2f);
        Check("and resting over it the pointer opens it", site.Opened(house.Id));
        // Away for a moment less than it stays open, and back. It used to shut then, and open again two frames later. Where frames are so long that it has
        // shut before the pointer is back, it has to stay shut for a while.
        var over = _camera.Lens.UnprojectPosition(new Vector3(middle.X, site.HeightAt(middle.X, middle.Y), middle.Y));
        var (off, shut, jerked) = (0f, 0ul, false);
        var left = Time.GetTicksMsec();
        await Move(Off());
        while ((off = (Time.GetTicksMsec() - left) / 1000f) < 0.72f) await Frames(1);
        await Move(over);
        for (var wait = 0f; wait < 1.2f; wait += (float)GetProcessDeltaTime())
        {
            var before = site.Opened(house.Id);
            await Frames(1);
            var now = site.Opened(house.Id);
            if (before && !now) shut = Time.GetTicksMsec();
            jerked |= !before && now && Time.GetTicksMsec() - shut < 600;
        }
        Check("and come back to in the last moment it does not jerk", !jerked && site.Opened(house.Id), $"{off:0.00} s away");

        // Somewhere on the screen that is not over this house.
        Vector2 Off()
        {
            var eye = _camera.Lens.GlobalPosition;
            for (var i = 0; i < 24; i++)
            {
                var at = screen * (new Vector2(0.5f, 0.45f) + 0.38f * Vector2.FromAngle(i * Mathf.Tau / 24));
                var far = eye + _camera.Lens.ProjectRayNormal(at) * 200f;
                var clear = true;
                for (var s = 0; s <= 400 && clear; s++) clear = eye.Lerp(far, s / 400f) is var p && !Rules.Sites.Plan.Inside(house.Outline, new Rules.Sites.Point(p.X, p.Z));
                if (clear) return at;
            }
            return Vector2.Zero;
        }
        await Snap("house-open");
        Input.ActionPress(Bindings.TurnRight);
        await Frames(2);
        Input.ActionRelease(Bindings.TurnRight);
        await Fly(1.2f, "house-turn");
        await PastThings(site, screen);
    }

    /// <summary>A thing before the place pointed at is seen through, and whole again when it is not in the way; and over to somebody and back.</summary>
    private async Task PastThings(SiteView site, Vector2 screen)
    {
        foreach (var look in new[] { "container", "rock", "tank-long", "shuttle" })
        {
            var all = site.Hiding.Where(t => t.Prop.Look.StartsWith(look) && !site.Site.Buildings.Any(b => Rules.Sites.Plan.Inside(b.Outline, t.Prop.Centre))).ToList();
            if (all.Count == 0) continue;
            var (prop, ground) = all.MaxBy(t => t.Prop.Height);
            // A little beyond it, as one looks.
            _camera.GlideTo(new Vector2((float)prop.Centre.X, (float)prop.Centre.Z), 16f);
            await Move(screen * new Vector2(0.05f, 0.93f));
            await Fly(1.6f);
            var eye = _camera.Lens.GlobalPosition;
            var way = new Vector2((float)prop.Centre.X - eye.X, (float)prop.Centre.Z - eye.Z).Normalized();
            var far = (float)Math.Min(prop.Width, prop.Depth) / 2 + 0.9f;
            var place = new Vector2((float)prop.Centre.X, (float)prop.Centre.Z) + way * far;
            while (Rules.Sites.Plan.ToLocal(prop.Centre, prop.TurnDegrees, new Rules.Sites.Point(place.X, place.Y)) is var (x, z) && Math.Abs(x) < prop.Width / 2 + 0.3 && Math.Abs(z) < prop.Depth / 2 + 0.3) place += way * 0.3f;
            var spot = _camera.Lens.UnprojectPosition(new Vector3(place.X, site.HeightAt(place.X, place.Y), place.Y));
            Check($"a {look} nobody is behind is whole", !site.Through(prop.Id), $"{prop.Id} at {prop.Centre}, lens {_camera.Lens.GlobalPosition:0.0}, chosen {_intent.Chosen} at {(_intent.Chosen is { } c ? _cast.Of(c)!.Feet : default):0.0}, target {_intent.Target}, pointer at {_intent.Cursor:0.0}");
            await Move(spot);
            await Fly(0.6f);
            Check($"pointed at what is behind it, a {look} is seen through", site.Through(prop.Id), $"{prop.Id} {prop.Height:0.0} m, {spot}");
            await Snap($"past-{look}");
            await Move(screen * new Vector2(0.05f, 0.93f));
            await Fly(1.4f);
            Check($"and the {look} is whole again after it", !site.Through(prop.Id));
        }

        // The windsock right before the lens, whoever is behind it or nobody.
        if (site.Hiding.FirstOrDefault(t => t.Prop.Look == "windsock") is { Prop: { } sock })
        {
            var at = new Vector2((float)sock.Centre.X, (float)sock.Centre.Z);
            // Low down, as a player has it who looks along the houses.
            _camera.Set(at, null, 17f, 22f);
            await Move(screen * new Vector2(0.05f, 0.93f));
            await Fly(1.6f);
            var eye = _camera.Lens.GlobalPosition;
            // So that the lens comes to stand five metres before it.
            _camera.GlideTo(at + (at - new Vector2(eye.X, eye.Z)) - (at - new Vector2(eye.X, eye.Z)).Normalized() * 6f, 22f);
            await Fly(1.8f);
            Check("the windsock before the lens is seen through", site.Through(sock.Id), $"lens {_camera.Lens.GlobalPosition:0.0}, sock {sock.Centre}");
            await Snap("past-windsock");
            _camera.GlideTo(at + new Vector2(0, 40f), 16f);
            await Fly(2f);
            Check("and is whole again further off", !site.Through(sock.Id));
            _camera.LookDown();
        }

        // The one who is chosen, looked at over whatever stands nearest to him.
        var chosen = _cast.Of(_referee.View.Active!.Id)!;
        var turned = _camera.Own.Yaw;
        await Move(screen * new Vector2(0.05f, 0.93f));
        foreach (var (prop, ground) in site.Hiding.OrderBy(t => new Vector2((float)t.Prop.Centre.X - chosen.Feet.X, (float)t.Prop.Centre.Z - chosen.Feet.Z).Length()).Take(6))
        {
            var beside = new Vector3((float)prop.Centre.X, chosen.Feet.Y, (float)prop.Centre.Z);
            _camera.GlideTo(new Vector2(chosen.Feet.X, chosen.Feet.Z), 14f);
            _camera.Face(Mathf.DegToRad(Bearings.From(beside, chosen.Feet)));
            await Fly(1.8f);
            // Whether it hides him is asked of the picture: a straight line in steps, and not the way the game does it.
            var (eye, hidden) = (_camera.Lens.GlobalPosition, false);
            for (var i = 0; i <= 400 && !hidden; i++)
            {
                var at = eye.Lerp(chosen.Chest, i / 400f);
                var (x, z) = Rules.Sites.Plan.ToLocal(prop.Centre, prop.TurnDegrees, new Rules.Sites.Point(at.X, at.Z));
                hidden = Math.Abs(x) < prop.Width / 2 && Math.Abs(z) < prop.Depth / 2 && at.Y > ground && at.Y < ground + prop.Height;
            }
            if (!hidden) continue;
            Check("what stands before the chosen man is seen through", site.Through(prop.Id), prop.Id);
            await Snap($"past-to-him-{prop.Look}");
            break;
        }
        _camera.Face(turned);

        var me = _referee.View.Active!;
        _camera.GlideTo(new Vector2(_cast.Of(me.Id)!.Feet.X, _cast.Of(me.Id)!.Feet.Z) + new Vector2(0, 60));
        await Fly(1.6f);
        var (from, yaw) = (_camera.Focus, _camera.Own.Yaw);
        _hud.RaiseGlance($"{me.Id}");
        await Fly(1.4f);
        var there = Flat(_camera.Focus - _cast.Of(me.Id)!.Feet);
        _hud.RaiseGlance(null);
        await Fly(1.6f);
        Check("to somebody named on a card and back", there < 6f && Flat(_camera.Focus - from) < 0.3f && Mathf.Abs(Mathf.AngleDifference(yaw, _camera.Own.Yaw)) < 0.01f, $"{there:0.0} m from him, back {Flat(_camera.Focus - from):0.0} m off");
    }
}
