using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Soldier = Hexcom.Rules.Battles.Soldier;

namespace Hexcom.Game.Play;

// For --free-test --doors --peek --throws: aimed by the hand at 5, 12 and 20 m, over a wall, at what cannot be got at, with a friend in the ring, and in at a door
// that stands a crack open. Where the ring was is where it has to come down, the arc has to begin where his hand lets go, and the lens to keep both in sight.
public sealed partial class HandTest
{
    private int _tossed;

    /// <summary>The throw as it was drawn last.</summary>
    public Func<(Vector3 From, Vector3 To, float Peak)>? Arc { get; init; }

    private async Task ByThrowing(SiteView site)
    {
        await Frames(90);
        var places = RaidScene.ToLookFrom(site.Site);
        var ours = _referee.View.Own.OrderBy(o => o.Id).Select(o => o.Id).ToList();
        var left = new List<string> { "open", "far", "wall", "blocked", "friend", "door" };
        for (var turn = 0; turn < 24 && left.Count > 0 && _referee.Battle.Phase != Phase.Over; turn++)
        {
            var me = _referee.View.Active!;
            await FreeAgain();
            if (ours.IndexOf(me.Id) == 2 && left.Contains("door") && me is { Ap: > 70, Smokes: > 0 })
            {
                await Placed(me, places[2]);
                if (await InAtTheCrack(me, places[2].Id)) left.Remove("door");
            }
            else
                // Who has the room for it is out in the open, and the last of them.
                foreach (var what in left.Where(w => w != "door" && (w is "wall" || turn > 12 || ours.IndexOf(me.Id) == 3)).ToList())
                    if (me is { Ap: >= 60, Grenades: > 0 }) { if (await Tried(me, what, turn)) left.Remove(what); }
            if (_intent.Mode != Mode.Move) await Press(Key.Escape);
            await Next();
        }
        Check("every kind of throw found its place", left.Count == 0, string.Join(", ", left));
    }

    /// <summary>Looks for a bearing and a distance for it, and aims there.</summary>
    private async Task<bool> Tried(Soldier me, string what, int round)
    {
        var feet = _referee.View.Field.Stand(me.Where).ToVector();
        Vector3 Out(float bearing, float metres) => feet + Bearings.Ahead(bearing) * metres;
        IReadOnlyList<double> Ways(Vector3 at) => _referee.View.ThrowPeaks(Hex.At(at.X, at.Z));
        bool Ground(Vector3 at) => _referee.View.Field.CanStand(Hex.At(at.X, at.Z));
        bool Mate(Vector3 at, float near) => _stage.Own.Any(o => o.InPlay && o.Id != me.Id && Flat(_cast.Of(o.Id)!.Feet - at) < near);
        bool Fits(float b) => what switch
        {
            "open" => new[] { 5f, 12f }.All(m => Ways(Out(b, m)).Count >= 4 && !Mate(Out(b, m), 5.2f)),
            // Seen all the way there.
            "far" => new[] { 5f, 20f }.All(m => Ways(Out(b, m)).Count == 6 && !Mate(Out(b, m), 4.5f)),
            "wall" => Metres(b) > 0,
            // And beside it too, for it lands in the middle of a hex.
            "blocked" => Ways(Out(b, 4)).Count == 6 && new[] { -6f, 0, 6 }.All(by => Ground(Out(b + by, 12)) && new[] { 11.2f, 12, 12.8f }.All(m => Ways(Out(b + by, m)).Count == 0)),
            _ => false,
        };
        float Metres(float b) => new[] { 9f, 11f, 13f, 7f, 15f }.FirstOrDefault(m => Ways(Out(b, m)) is { Count: > 1 } w && w[0] >= 2 && _referee.View.Plan(new ThrowOrder(Hex.At(Out(b, m).X, Out(b, m).Z))).Throw is { Leans: false } && !Mate(Out(b, m), 6));

        var bearing = Enumerable.Range(0, 72).Select(i => (float)Mathf.PosMod(me.Facing + i * 5 * (i % 2 == 0 ? 0.5 : -0.5), 360)).Where(Fits).Select(b => (float?)b).FirstOrDefault();
        var friend = _stage.Own.Where(o => o.InPlay && o.Id != me.Id).Select(o => _cast.Of(o.Id)!.Feet).FirstOrDefault(f => Flat(f - feet) is > 5.5f and < 26 && Ways(f).Count > 0 && (round > 12 || Ways(feet + (f - feet).Normalized() * 5).Count == 6));
        if (what == "friend") bearing = friend == default ? null : Bearings.From(feet, friend);
        if (bearing is not { } way)
        {
            if (what is "open" or "blocked") GD.Print($"throw: {what}: not for {me.Name} at {feet}");
            return false;
        }

        await Facing(me, way);
        if (what == "far" && me.Stance != Stance.Standing) { await Press(Key.Key9); await Told(); await FreeAgain(); }
        await Press(Key.Key6);
        await Frames(40);
        if (_intent.ThrowsIn is not null) { await Press(Key.Key6); await Frames(20); }
        Check($"{what}: the grenade is in his hand, and the hand says how far", _intent is { Throws: true, Far: not null }, $"{_intent.Mode} {_intent.Far}");
        switch (what)
        {
            case "open":
                await Aimed(me, way, 5, what);
                await Aimed(me, way, 12, what);
                await Thrown(me, what);
                break;
            case "far":
                await Aimed(me, way, 20, what);
                await Thrown(me, what);
                break;
            case "wall":
                await Aimed(me, way, Metres(way), what);
                var low = _intent.ThrowAt(_intent.Landing!.Value).Peak ?? _referee.View.Plan(_intent.ThrowAt(_intent.Landing!.Value)).Throw?.Peak;
                await Wheel(1);
                await Frames(20);
                var high = _referee.View.Plan(_intent.ThrowAt(_intent.Landing!.Value)).Throw?.Peak;
                Check("over a wall: the wheel takes it higher, as far as that goes", high > low || _intent.WaysToThrow == 1, $"{low} to {high} of {_intent.WaysToThrow}");
                await Thrown(me, what);
                break;
            case "blocked":
                await Aimed(me, way, 12, what);
                var log = _referee.View.LogLength;
                Check("blocked: it is said why, and the arc ends at it", _hud.State.Step is { Refusal: not null } && _referee.View.Plan(_intent.ThrowAt(_intent.Landing!.Value)).Stopped is not null, $"{_hud.State.Step}");
                await Press1();
                await Frames(20);
                Check("blocked: a click throws nothing", _referee.View.LogLength == log);
                await Press(Key.Escape);
                break;
            case "friend":
                await Aimed(me, way, Flat(friend - feet), what);
                log = _referee.View.LogLength;
                Check("a friend in the ring is named in red", _hud.State.Step is { Sure: true, Danger: { } danger } && danger.StartsWith("May hit"), $"{_hud.State.Step?.Danger}");
                await Press1();
                await Frames(20);
                Check("and the first click only asks", _referee.View.LogLength == log && _hud.State.Step?.Asks is not null);
                await Tossing("friend-asked");
                await Press(Key.Key6);
                await Frames(10);
                Check("the same key puts it away", _intent.Mode == Mode.Move, $"{_intent.Mode}");
                break;
        }
        return true;
    }

    private async Task Tossing(string name)
    {
        if (DisplayServer.GetName() == "headless") return;
        await Frames(2);
        _pictures.Save(this, System.IO.Path.Combine(_folder, $"throw-{_tossed++:00}-{name}.png"), "");
    }

    /// <summary>Up is further: moved as a hand would, until it is so far.</summary>
    private async Task Aimed(Soldier me, float bearing, float metres, string what)
    {
        var from = _intent.Far ?? 0;
        var moved = 0f;
        for (var i = 0; i < 40 && Math.Abs(metres - (_intent.Far ?? 0)) > 0.05f; i++)
        {
            var by = Mathf.Clamp(metres - (_intent.Far ?? 0), -1.5f, 1.5f);
            moved += Math.Abs(by);
            var way = new Vector2(0, -by) / _look.Degrees;
            GetViewport().PushInput(new InputEventMouseMotion { Position = _hud.Cursor, GlobalPosition = _hud.Cursor, Relative = way, ScreenRelative = way });
            await Frames(1);
        }
        await Frames(60);
        var feet = _referee.View.Field.Stand(me.Where).ToVector();
        var at = _intent.Landing ?? default;
        var on = _camera.Lens.UnprojectPosition(at) / GetViewport().GetVisibleRect().Size;
        GD.Print($"throw: {what}, {metres:0} m: {moved:0} degrees of the hand from {from:0.0} m, it lands {Flat(at - feet):0.0} m off, {Bearings.Difference(bearing, Bearings.From(feet, at)):0} degrees aside, at {on.X:0.00} {on.Y:0.00} of the picture, unseen {_intent.LandsUnseen}, card: {_hud.State.Step?.Cost} {_hud.State.Step?.Why} {_hud.State.Step?.Refusal} {_hud.State.Step?.Danger} {string.Join(" | ", _hud.State.Step?.Looks ?? Array.Empty<string>())}");
        Check($"{what}, {metres:0} m: it lands there, in the picture", Math.Abs(Flat(at - feet) - metres) < 1.1f && on.X is > 0.3f and < 0.7f && on.Y is > 0.3f and < 0.8f, $"{Flat(at - feet):0.0} m, {on}");
        await Tossing($"{what}-{metres:0}");
    }

    private async Task Thrown(Soldier me, string what)
    {
        var (drawn, had, ring) = (Arc!(), _referee.Battle.Log.Count, _intent.Landing!.Value);
        var plan = _referee.View.Plan(_intent.ThrowAt(ring));
        var may = (plan.Blast?.Landings ?? plan.Smoke?.Landings)!.Select(l => l.At).ToHashSet();
        await Press1();
        // Scattered wide it may still get at one of ours, and then he asks.
        await Frames(8);
        if (_intent.AsksToThrow) await Press1();
        var (body, let, least, most) = (_cast.Of(me.Id)!.Figure, (Vector3?)null, 9f, -9f);
        for (var i = 0; i < 420 && !(_intent.Open && i > 60); i++)
        {
            await Frames(1);
            if (let is null && body.Threw && i > 20) let = body.Hand;
            var y = _camera.Lens.IsPositionBehind(ring) ? 9 : _camera.Lens.UnprojectPosition(ring).Y / GetViewport().GetVisibleRect().Size.Y;
            (least, most) = (Math.Min(least, y), Math.Max(most, y));
            if (i is 60 or 90 or 120 or 150) await Tossing($"{what}-flies");
        }
        var flown = _referee.Battle.Log.Skip(had).OfType<GrenadeThrown>().FirstOrDefault(g => g.Soldier == me.Id);
        if (flown is null) { Check($"{what}: a click throws it", false, $"{plan.Refusal}"); return; }
        var to = flown.To.ToVector();
        GD.Print($"throw: {what}: it came down {Flat(to - ring):0.0} m from the ring's middle, rose {flown.Peak} as drawn {drawn.Peak}; the hand let go {(let is { } l ? new Vector3((l - drawn.From).Dot(Bearings.Ahead(Bearings.From(drawn.From, to) + 90)), l.Y - drawn.From.Y, (l - drawn.From).Dot(Bearings.Ahead(Bearings.From(drawn.From, to)))) : default)} (right, up, ahead; {me.Stance}) from where the arc began; the ring stayed at {least:0.00} to {most:0.00} of the picture's height");
        Check($"{what}: it comes down where the ring was, or beside it as far as was shown", flown.Peak == drawn.Peak && may.Contains(Hex.At(to.X, to.Z)), $"{Flat(to - ring):0.0} m");
        Check($"{what}: the lens keeps to where it comes down", most < 0.95f && least > 0.05f, $"{least:0.00} to {most:0.00}");
    }

    private async Task<bool> InAtTheCrack(Soldier me, string id)
    {
        Button(Key.E, true);
        await Frames(70);
        await FreeAgain();
        await Frames(15);
        Check("at the crack the card has the price of throwing in", _intent.Looks.Any(l => l.StartsWith("Throw in, 6: ") && l.Contains("AP")), string.Join(" | ", _intent.Looks));
        await Tossing("crack");
        await Press(Key.Key7);
        await Frames(40);
        Check("the smoke goes in at the crack", _intent.ThrowsIn is { Allowed: true } && _hud.State.Step is { Cost: > 0 }, $"{_intent.ThrowsIn?.Refusal} {_hud.State.Step}");
        await Tossing("crack-in-hand");
        var (ap, cost, had) = (me.Ap, _hud.State.Step?.Cost, _referee.Battle.Log.Count);
        await Press1();
        for (var i = 0; i < 6; i++) { await Frames(25); await Tossing("crack-thrown"); }
        await Told();
        Button(Key.E, false);
        await FreeAgain();
        Check("thrown in for what the card said, and the door is shut", _referee.Battle.Log.Skip(had).OfType<GrenadeThrown>().Any() && _referee.Battle.Field.StateOf(id) == DoorState.Shut && ap - me.Ap == cost, $"{ap - me.Ap} of {cost}, {_referee.Battle.Field.StateOf(id)}");
        return true;
    }
}
