using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// For --behind-test: the camera behind the soldier, switched by key and by option, and playing from there.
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

    private float From(int who) => _camera.Lens.GlobalPosition.DistanceTo(_cast.Of(who)!.Chest);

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
        await Press(Key.M);
        await Frames(150);
        Check("a tap of M hangs it behind him", Carried && Chosen && From(me.Id) < 12f && Off(me.Id) < 62f, $"{Carried} {Chosen} {From(me.Id):0.0} m, {Off(me.Id):0} off");
        await Picture();

        Button(Key.M, true);
        await Frames(110);
        var up = !Carried && From(me.Id) > 20f;
        await Picture();
        Button(Key.M, false);
        await Frames(140);
        Check("held, it shows the view from above for as long", up && Carried && Chosen && From(me.Id) < 12f, $"{up} {Carried} {Chosen} {From(me.Id):0.0}");

        await Wheel(-8);
        await Frames(120);
        Check("the wheel all the way out goes up there too", !Carried && Chosen && From(me.Id) > 20f, $"{Carried} {From(me.Id):0.0}");
        await Wheel(8);
        await Frames(150);
        Check("and the wheel in comes down again", Carried && From(me.Id) < 12f, $"{Carried} {From(me.Id):0.0}");

        var off = Off(me.Id);
        await Drag(new Vector2(700f, 400f), new Vector2(980f, 400f));
        await Frames(50);
        var round = Off(me.Id);
        Check("a right drag takes it round him and he stays as he is", Carried && Math.Abs(round - off) > 25f && _intent.Open, $"{off:0} to {round:0}");
        await Picture();

        // As far as he gets in this turn, among what can be pointed at from there.
        // (Home and F are asked of the system, where made-up events do not arrive.)
        await Drag(new Vector2(980f, 400f), new Vector2(700f, 400f));
        await Frames(60);
        var free = new Rect2(460f, 110f, 900f, 660f);
        var all = _referee.View.Reach(me, Gait.Crouched).All.Where(r => r.Hex != me.Hex && r.Cost <= me.Ap).ToList();
        var seen = all.Where(r => free.HasPoint(OnScreen(r.Hex)) && !_camera.Lens.IsPositionBehind(_referee.View.Field.Stand(r.Hex).ToVector()) && Clear(r.Hex)).OrderByDescending(r => me.Hex.DistanceTo(r.Hex)).Select(r => r.Hex).ToList();
        int found = 0, tried = 0, furthest = 0;
        Hex? goal = null;
        foreach (var hex in seen.Where((_, i) => i % Math.Max(1, seen.Count / 24) == 0))
        {
            tried++;
            await Move(OnScreen(hex));
            await Frames(2);
            if (_intent.Hover != hex) continue;
            found++;
            goal ??= hex;
            furthest = Math.Max(furthest, me.Hex.DistanceTo(hex));
        }
        GD.Print($"hand: {seen.Count} of {all.Count} places in reach are in the picture from behind; {found} of {tried} tried are found, the furthest {furthest} m off of {all.Max(r => me.Hex.DistanceTo(r.Hex))}");
        Check("the ground he can reach is pointed at from there", goal is not null && found >= tried * 0.7f, $"{found} of {tried}");
        await Move(OnScreen(goal!.Value));
        await Frames(20);
        await Picture();
        await Wheel(-6);
        await Frames(100);
        var above = !Carried;
        await Click(OnScreen(goal.Value));
        await Frames(60);
        Check("an order given from above brings it down behind him", above && Carried, $"{above} {Carried}");
        await Ours();
        await Frames(120);
        Check("and he goes there with it behind him", me.Hex == goal && Carried && From(me.Id) < 12f, $"{me.Hex} {goal} {From(me.Id):0.0}");
        await Picture();

        if (_referee.View.Active == me && _intent.Targets().Count > 0)
        {
            await Press(Key.Tab);
            await Frames(120);
            var target = _cast.Of(_intent.Target!.Value)!;
            var at = _camera.Lens.UnprojectPosition(target.Chest);
            var away = target.Feet.DistanceTo(_cast.Of(me.Id)!.Feet);
            Check($"whom he aims at, {away:0} m off, is in the picture", new Rect2(100f, 60f, 1400f, 700f).HasPoint(at), $"{at}");
            await Picture();
            await Press(Key.Escape);
            await Frames(90);
            await Click(_camera.Lens.UnprojectPosition(target.Chest));
            Check("and a click on him from there lines up", _intent.Mode == Mode.Aim && _intent.Target == target.Id, $"{_intent.Mode} {_intent.Target}");
            await Press(Key.Escape);
        }
        else GD.Print("hand: nobody to aim at");

        await Press(Key.Backspace);
        await Ours();
        await Frames(150);
        var next = _referee.View.Active!;
        Check("on the next man's turn it is behind him", Carried && From(next.Id) < 12f && Off(next.Id) < 62f, $"{_stage.NameOf(next.Id)} {From(next.Id):0.0} m, {Off(next.Id):0} off");
        await Picture();
        await Press(Key.M);
        await Frames(140);
        Check("another tap gives the free camera back", !Carried && !Chosen);
        await Picture();
    }
}
