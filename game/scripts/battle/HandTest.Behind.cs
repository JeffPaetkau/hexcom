using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// For --behind-test: the camera behind the soldier's head, switched by key and remembered, no hand on it, and playing from there.
public sealed partial class HandTest
{
    private bool Carried => _camera.Holder is { Holding: true };

    private bool Chosen => _hud.Options.First(o => o.Id == "behind").Value > 0.5f;

    private Vector2 Facing(int who) => _cast.Of(who) is { } a ? new Vector2(Mathf.Sin(Mathf.DegToRad(a.Bearing)), -Mathf.Cos(Mathf.DegToRad(a.Bearing))) : default;

    /// <summary>How far to the side of what he faces the lens looks, degrees.</summary>
    private float Off(int who)
    {
        var ahead = -_camera.Lens.GlobalBasis.Z;
        return Mathf.RadToDeg(Math.Abs(Facing(who).AngleTo(new Vector2(ahead.X, ahead.Z))));
    }

    private float From(int who) => _camera.Lens.GlobalPosition.DistanceTo(_cast.Of(who)!.Figure.HeadTop);

    private bool With(int who) => Carried && From(who) < 1.3f;

    private async Task Wheel(int notches)
    {
        for (var i = 0; i < Math.Abs(notches); i++)
        {
            Button(notches > 0 ? MouseButton.WheelUp : MouseButton.WheelDown, true);
            Button(notches > 0 ? MouseButton.WheelUp : MouseButton.WheelDown, false);
            await Frames(3);
        }
    }

    private async Task FromBehindHim()
    {
        var me = _referee.View.Active!;
        await Frames(30);
        Check("the free camera is the one it starts with", !Carried && !Chosen);
        var free = _camera.Lens.GlobalTransform;
        Button(Key.M, true);
        await Frames(100);
        var seen = With(me.Id) && !Chosen;
        Button(Key.M, false);
        await Frames(30);
        Check("held, M shows what he sees, and lets go of it where the free camera was", seen && !Carried && _camera.Lens.GlobalTransform.Origin.DistanceTo(free.Origin) < 0.5f, $"{seen} {Carried} {_camera.Lens.GlobalTransform.Origin.DistanceTo(free.Origin):0.0} m");

        await Press(Key.M);
        await Frames(40);
        Check("a tap of M puts it behind his head", With(me.Id) && Chosen && Off(me.Id) < 6f, $"{Carried} {Chosen} {From(me.Id):0.00} m, {Off(me.Id):0} off");
        await Picture();

        var still = _camera.Lens.GlobalTransform;
        await Wheel(-8);
        await Wheel(3);
        await Drag(new Vector2(700f, 400f), new Vector2(980f, 300f));
        Button(MouseButton.Middle, true);
        await Move(new Vector2(500f, 500f));
        Button(MouseButton.Middle, false);
        foreach (var key in new[] { Key.Q, Key.E, Key.W, Key.D }) await Press(key);
        await Frames(40);
        var now = _camera.Lens.GlobalTransform;
        Check("no hand moves it", Carried && _intent.Open && now.Origin.DistanceTo(still.Origin) < 0.12f && now.Basis.Z.AngleTo(still.Basis.Z) < 0.03f, $"{now.Origin.DistanceTo(still.Origin):0.00} m, {Mathf.RadToDeg(now.Basis.Z.AngleTo(still.Basis.Z)):0.0} degrees");

        // At the side of the picture he turns his head, and back again when the pointer leaves it. That is not turning: it costs nothing.
        var (points, faced) = (me.Ap, me.Facing);
        await Move(new Vector2(1570f, 420f));
        await Frames(110);
        var aside = Off(me.Id);
        await Picture();
        await Move(new Vector2(800f, 420f));
        await Frames(110);
        Check("the pointer at the side has him look that way, and he looks back again", aside is > 45f and < 65f && Off(me.Id) < 6f && me.Ap == points && me.Facing == faced, $"{aside:0} and {Off(me.Id):0} degrees");

        Button(Key.M, true);
        await Frames(100);
        var up = !Carried && From(me.Id) > 15f;
        await Picture();
        Button(Key.M, false);
        await Frames(20);
        Check("held, M shows the view from above for as long", up && With(me.Id) && Chosen, $"{up} {Carried} {Chosen} {From(me.Id):0.0}");
        Theirs(me.Id);

        // As far as he gets in this turn, among what can be pointed at from there.
        for (var turns = 0; turns < 4; turns++)
        {
            var (goal, found, tried) = await Ahead(me);
            if (goal is not null || tried > 0)
            {
                Check("the ground he can reach is pointed at from there", goal is not null && found >= tried * 0.7f, $"{found} of {tried}");
                if (goal is not { } there) break;
                await Move(OnScreen(there));
                await Frames(20);
                await Picture();
                await Click(OnScreen(there));
                await Move(new Vector2(800f, 420f));
                await Ours();
                await Frames(60);
                Check("and a click sends him there with it behind him", me.Hex == there && With(me.Id), $"{me.Hex} {there} {From(me.Id):0.00}");
                await Picture();
                break;
            }
            // Nothing but walls before him: then he turns.
            await Right(new Vector2(1420f, 380f));
            await Move(new Vector2(800f, 420f));
            await Ours();
            await Frames(60);
        }

        if (_referee.View.Active == me && me.Ap > 15)
        {
            var before = me.Facing;
            await Right(new Vector2(1400f, 130f));
            await Move(new Vector2(800f, 420f));
            await Ours();
            await Frames(90);
            var turned = Bearings.Difference((float)before, (float)me.Facing);
            Check("a right click turns him that way, on the sky as well, and he is followed", turned is > 20f and < 60f && With(me.Id) && Off(me.Id) < 6f, $"{turned:0} degrees, {Off(me.Id):0} off");
            await Picture();
        }

        if (_referee.View.Active == me && _intent.Targets().Count > 0)
        {
            await Press(Key.Tab);
            await Frames(100);
            var target = _cast.Of(_intent.Target!.Value)!;
            var at = _camera.Lens.UnprojectPosition(target.Chest);
            Check($"whom he aims at, {target.Feet.DistanceTo(_cast.Of(me.Id)!.Feet):0} m off, is in the middle of the picture", With(me.Id) && new Rect2(600f, 250f, 400f, 350f).HasPoint(at), $"{at}");
            await Picture();
            await Click(at);
            Check("and a click on him there is the shot", _intent.Mode != Mode.Aim || _referee.Busy || _referee.View.Plan(new FireOrder(target.Id, _intent.FireMode!.Name)).Refusal is not null, $"{_intent.Mode}");
            await Ours();
            if (_intent.Mode != Mode.Move) await Press(Key.Escape);
        }
        else GD.Print("hand: nobody to aim at");

        for (var turns = 0; turns < 5 && _referee.Battle.Phase != Phase.Over; turns++)
        {
            var who = _referee.View.Active!;
            await ToSignal(GetTree().CreateTimer(0.4), SceneTreeTimer.SignalName.Timeout);
            await Press(Key.Backspace);
            // Whoever is up is the one it is with, from the moment he is.
            int with = 0, without = 0;
            for (var began = Time.GetTicksMsec(); !_intent.Open && _referee.Battle.Phase != Phase.Over && Time.GetTicksMsec() - began < 60000;)
            {
                await Frames(1);
                if (_intent.Offer is { } offer) { await Frames(30); Check("asked for a reaction it is with him who is asked", With(offer.Reactor)); await Picture(); await ToSignal(GetTree().CreateTimer(0.4), SceneTreeTimer.SignalName.Timeout); await Press(Key.Space); }
                if (!Carried) continue;
                if (_stage.Own.Any(o => With(o.Id))) with++; else without++;
            }
            if (_referee.Battle.Phase == Phase.Over) return;
            await Frames(12);
            var next = _referee.View.Active!;
            Check("on the next man's turn it is with him, and in between always with one of ours", With(next.Id) && without <= 3, $"{_stage.NameOf(who.Id)} to {_stage.NameOf(next.Id)} {From(next.Id):0.00} m, {Off(next.Id):0} off; {with} and {without}");
            Theirs(next.Id);
            await Picture();
        }
        await Press(Key.M);
        await Frames(140);
        Check("another tap gives the free camera back", !Carried && !Chosen);
        await Picture();
        if (DisplayServer.GetName() != "headless") await LastLook();
    }

    /// <summary>He is shot down, for the picture alone: the lens lets go of him, sinks with him, and shows him lying.</summary>
    private async Task LastLook()
    {
        await Ours();
        if (_camera.Holder is not HeadCamera { Holding: true } eye) await Press(Key.M);
        eye = (HeadCamera)_camera.Holder!;
        await Frames(40);
        if (eye.Whom is not { } id || _cast.Of(id) is not { } him) { Check("somebody to look at", false); return; }
        var from = him.Feet + Bearings.Ahead(him.Bearing) * 12f + Vector3.Up * 1.4f;
        var (lens, worst, swiftest, least, frames) = (_camera.Lens.GlobalPosition, 0f, 0f, 9f, 0);
        _playback.Stage(him, from, him.Chest);
        var began = Time.GetTicksMsec();
        await Frames(2);
        var begun = eye.Looking;
        // In the game's own time: a picture saved meanwhile takes longer than what is shown of it.
        var (seconds, step) = (0f, 1f);
        for (; eye.Looking && Time.GetTicksMsec() - began < 20000; frames++)
        {
            await Frames(1);
            var at = _camera.Lens.GlobalPosition;
            // What is seen now was moved in the frame before.
            if (frames > 0) swiftest = Mathf.Max(swiftest, at.DistanceTo(lens) / Mathf.Max(0.004f, step));
            seconds += step = (float)GetProcessDeltaTime();
            if (eye.Check(at).Within) worst++;
            least = Mathf.Min(least, at.Y - him.Feet.Y);
            lens = at;
            if (frames % 40 == 20) { _step++; await Picture(); }
        }
        var trunk = him.Figure is SoldierFigure f ? (f.Trunk.Hips + f.Trunk.Neck) / 2f : him.Feet;
        var off = (_camera.Lens.UnprojectPosition(trunk) / _camera.Lens.GetViewport().GetVisibleRect().Size - new Vector2(0.5f, 0.5f)).Length();
        Check($"shot down he is looked at for {seconds:0.0} s, from {least:0.00} m at the lowest, {lens.DistanceTo(trunk):0.0} m off at the end, never faster than {swiftest:0.0} m/s",
            begun && seconds is > 1.5f and < 6f && swiftest < 8f && off < 0.12f && worst == 0 && least > 0.35f, $"begun {begun}, {off:0.00} off the middle, {worst} frames in something");
        await Picture();
        await Frames(100);
        await Picture();
    }

    /// <summary>Whoever of theirs is drawn is in his own sight.</summary>
    private void Theirs(int who)
    {
        var drawn = _cast.All.Where(a => a.Side == Hexcom.Rules.Side.Hostile && !a.Down && a.Showing != Showing.Hidden).ToList();
        Check($"of theirs {drawn.Count} are drawn, and he sees them himself", drawn.All(a => _stage.ContactOf(who, a.Id) is { InView: true }), string.Join(", ", drawn.Select(a => _stage.NameOf(a.Id))));
    }

    private async Task<(Hex? Goal, int Found, int Tried)> Ahead(Rules.Battles.Soldier me)
    {
        var free = new Rect2(460f, 110f, 900f, 660f);
        var all = _referee.View.Reach(me, Gait.Crouched).All.Where(r => r.Hex != me.Hex && r.Cost <= me.Ap).ToList();
        bool Open(Hex hex)
        {
            // Not what stands behind a wall from there.
            Vector3 from = _camera.Lens.GlobalPosition, to = _referee.View.Field.Stand(hex).ToVector() + Vector3.Up * 0.05f;
            // Nor behind a rise in the ground.
            for (var share = 0.05f; share < 0.95f; share += 0.01f)
                if (from.Lerp(to - Vector3.Up * 0.05f, share) is var on && on.Y - 0.02f < (float)_camera.Terrain!.Height(on.X, on.Z)) return false;
            return _intent.Stops?.Invoke(from, (to - from).Normalized()) is not { } stop || stop > from.DistanceTo(to) - 0.1f;
        }
        var seen = all.Where(r => !_camera.Lens.IsPositionBehind(_referee.View.Field.Stand(r.Hex).ToVector()) && free.HasPoint(OnScreen(r.Hex)) && Clear(r.Hex) && Open(r.Hex))
            .OrderByDescending(r => me.Hex.DistanceTo(r.Hex)).Select(r => r.Hex).ToList();
        int found = 0, tried = 0, furthest = 0;
        Hex? goal = null;
        foreach (var hex in seen.Where((_, i) => i % Math.Max(1, seen.Count / 24) == 0))
        {
            tried++;
            await Move(OnScreen(hex));
            await Frames(2);
            if (_intent.Hover != hex)
            {
                GD.Print($"hand: not found: {hex}, {me.Hex.DistanceTo(hex)} hexes off, but {_intent.Hover}, unit {_intent.HoverUnit}, door {_intent.HoverDoor}, over the interface {_hud.CursorOnInterface}, at {OnScreen(hex)}");
                continue;
            }
            found++;
            goal ??= hex;
            furthest = Math.Max(furthest, me.Hex.DistanceTo(hex));
        }
        GD.Print($"hand: {seen.Count} of {all.Count} places in reach are in the picture from there; {found} of {tried} tried are found, the furthest {furthest} hexes off of {all.Select(r => me.Hex.DistanceTo(r.Hex)).DefaultIfEmpty().Max()}");
        return (goal, found, tried);
    }
}
