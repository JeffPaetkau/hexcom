using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Soldier = Hexcom.Rules.Battles.Soldier;

namespace Hexcom.Game.Play;

// For --free-test --doors --peek: Q and E held at a corner on either hand, at a shut door and where there is nothing. How soon the lens is out and back, that it is
// never in a wall and ends where the rules have his eyes, and what it costs. With --outside he is filmed from beyond the corner, and in the room behind the door.
public sealed partial class HandTest
{
    private int _peeked, _found;

    private async Task ByPeeking(SiteView site)
    {
        await Frames(90);
        var (solids, places) = (new Solids(site), RaidScene.ToLookFrom(site.Site));
        var ours = _referee.View.Own.OrderBy(o => o.Id).Select(o => o.Id).ToList();
        Check("there is a corner for either hand and a door", places.Count == 3 && ours.Count >= 4, $"{string.Join(", ", places.Select(p => p.Id))}");
        var left = new HashSet<int>(ours.Take(4));
        for (var turn = 0; turn < 16 && left.Count > 0 && _referee.Battle.Phase != Phase.Over; turn++)
        {
            var me = _referee.View.Active!;
            var which = ours.IndexOf(me.Id);
            if (left.Contains(me.Id) && which < places.Count)
            {
                var place = places[which];
                await Placed(me, place);
                if (place.Door) await AtADoor(me, place, solids); else await AtACorner(me, place, solids);
                left.Remove(me.Id);
            }
            else if (left.Remove(me.Id)) await Nowhere(me);
            await Next();
        }
        Check("all four had their turn, and somebody was found round a corner", left.Count == 0 && _found > 0);
    }

    private async Task Placed(Soldier me, RaidScene.Lookout place)
    {
        await FreeAgain();
        for (var i = 0; i < 12; i++)
        {
            var spot = _referee.View.Field.Stand(me.Where).ToVector();
            var by = place.At - new Vector2(spot.X, spot.Z);
            if (by.Length() < 0.04f) break;
            if (!_intent.Give(new StrideOrder(Bearings.From(default, new(by.X, 0, by.Y)), Math.Min(0.5, by.Length())))) break;
            await Told();
            await FreeAgain();
        }
        _intent.Give(new HaltOrder());
        await Told();
        await FreeAgain();
        await Facing(me, Bearings.From(default, new(place.Faces.X, 0, place.Faces.Y)));
        await FreeAgain();
    }

    private async Task FreeAgain() { for (var i = 0; i < 300 && !(_intent.Open && !_referee.Busy); i++) await Frames(1); }

    /// <summary>Follows the lens until it rests, or for so many seconds: when it got to within two centimetres of a place, how fast it went, and how near to anything solid.</summary>
    private async Task<(float There, float Fastest, float Deepest, string What)> Lens(Func<Vector3?> to, Solids solids, float seconds = 1.2f)
    {
        var (time, there, fastest, deepest, what, last) = (0f, -1f, 0f, -9f, "", _camera.Lens.GlobalPosition);
        _tookLast = GetProcessDeltaTime();
        while (time < seconds)
        {
            await Frames(1);
            var took = (float)Math.Max(1e-4, _tookLast);
            _tookLast = GetProcessDeltaTime();
            time += took;
            var at = _camera.Lens.GlobalPosition;
            fastest = Math.Max(fastest, at.DistanceTo(last) / took);
            var (deep, name) = solids.Inside(at);
            var post = InAPost(at);
            if (post > deep) (deep, name) = (post, "a corner post");
            if (deep > deepest) (deepest, what) = (deep, name);
            if (there < 0 && to() is { } place && at.DistanceTo(place) < 0.12f) there = time;
            last = at;
        }
        GD.Print($"hand: the lens is there after {there:0.00} s, {fastest:0.0} m/s at most, {-deepest * 100:0} cm from {(what == "" ? "anything" : what)} at the nearest");
        return (there, fastest, deepest, what);
    }

    /// <summary>How soon after the key whoever he sees is drawn, and how soon he can be told something again.</summary>
    private async Task<string> Drawing()
    {
        var (time, seen, open) = (0.0, "", -1.0);
        var were = _cast.All.Where(a => a.Showing == Showing.Solid).Select(a => a.Id).ToHashSet();
        for (var i = 0; i < 70; i++)
        {
            await Frames(1);
            time += GetProcessDeltaTime();
            foreach (var a in _cast.All.Where(a => a.Showing == Showing.Solid && were.Add(a.Id))) seen += $" {a.Id} drawn after {time:0.00} s,";
            if (_intent.Open && i > 5) { if (open < 0) open = time; } else open = -1;
        }
        if (_referee.View.Active is { } me) seen += string.Join("", _referee.View.Contacts.Select(c => $" [{c.Subject} at {c.Place} {(_stage.ContactOf(me.Id, c.Subject) is { InView: true } ? "seen by him" : c.InView ? "seen by another" : "known")}]"));
        return $"{seen} can be told again after {open:0.00} s";
    }

    /// <summary>The corners of the houses are drawn 42 cm thick, and of that no rule knows anything.</summary>
    private float InAPost(Vector3 at)
    {
        var deepest = -9f;
        foreach (var line in Place!().Site.Buildings.Select(b => b.Outline))
            for (var i = 0; i < line.Count; i++)
            {
                Vector2 here = line[i].ToVector(), along = (here - line[(i + line.Count - 1) % line.Count].ToVector()).Normalized(), off = new Vector2(at.X, at.Z) - here;
                deepest = Math.Max(deepest, 0.21f - Math.Max(Math.Abs(off.Dot(along)), Math.Abs(off.Cross(along))));
            }
        return deepest;
    }

    private static Key Of(bool right) => right ? Key.E : Key.Q;

    private async Task Look(string name)
    {
        if (DisplayServer.GetName() == "headless") return;
        await Frames(2);
        _pictures.Save(this, System.IO.Path.Combine(_folder, $"peek-{_peeked++:00}-{name}.png"), "");
    }

    /// <summary>From a fixed place while he goes out and comes back: the lens is not at his head then, and he is in the picture.</summary>
    private async Task Outside(string name, Actor him, Vector3 from, Vector3 at, Key key)
    {
        if (!OS.GetCmdlineUserArgs().Contains("--outside") || DisplayServer.GetName() == "headless") return;
        var (his, way) = (_camera.Holder, at - from);
        var stood = new Stood { At = new LensPose(from, Mathf.DegToRad(Bearings.From(from, at)), Mathf.Atan2(-way.Y, new Vector2(way.X, way.Z).Length()), 45f, 0.05f) };
        async Task Shot(int n)
        {
            him.Figure.Node.Visible = true;
            _camera.Holder = stood;
            await Frames(2);
            _pictures.Save(this, System.IO.Path.Combine(_folder, $"peek-{_peeked:00}-{name}-{n:00}.png"), "");
            _camera.Holder = his;
        }
        await Shot(0);
        Button(key, true);
        for (var n = 1; n < 8; n++) { await Frames(6); await Shot(n); }
        await Frames(50);
        await Shot(8);
        Button(key, false);
        for (var n = 9; n < 14; n++) { await Frames(6); await Shot(n); }
        await Frames(60);
        await Shot(14);
        _peeked++;
        await FreeAgain();
    }

    private async Task AtACorner(Soldier me, RaidScene.Lookout place, Solids solids)
    {
        var (him, key, name) = (_cast.Of(me.Id)!, Of(place.Right), place.Right ? "right" : "left");
        await Frames(20);
        Check($"corner on the {name}: the card has it", _intent.Looks.Any(l => l.StartsWith($"{key}: look round, 3 AP")), string.Join(" | ", _intent.Looks));
        await Look($"{name}-before");
        var (ap, rest, seen) = (me.Ap, _camera.Lens.GlobalPosition, Known());
        Button(key, true);
        var told = Drawing();
        var (there, fast, deep, what) = await Lens(() => me.Lean?.ToVector(), solids);
        GD.Print($"hand: corner on the {name}: {await told}");
        Check($"corner on the {name}: 3 points, and the lens is at his eyes", ap - me.Ap == 3 && me.Lean is not null && there is > 0 and < 0.6f, $"{ap - me.Ap} points, after {there:0.00} s, {fast:0.0} m/s");
        Check($"corner on the {name}: the lens keeps out of the walls", deep < 0, $"{deep * 100:0} cm in {what}");
        await Look($"{name}-out");
        GD.Print($"hand: corner on the {name}: he stands at {_referee.View.Field.Stand(me.Where)}, the guard is meant at {place.Guard}, the place was {place.At}");
        if (Known() > seen) _found++;
        if (Known() > seen) Check("whoever is round the corner is seen, drawn, and does not take him back", me.Lean is not null && AllDrawn(), $"{seen} to {Known()}, leaning {me.Lean is not null}");
        var (far, all) = (me.Lean!.Value, me.Leans.Far);
        _intent.LeansFurther(-2);
        await Frames(30);
        await FreeAgain();
        var half = me.Leans.Far;
        _intent.LeansFurther(2);
        await Frames(30);
        await FreeAgain();
        Check($"corner on the {name}: the wheel takes him half the way back and out again, for nothing", all == 1 && half == 0.5 && me.Lean == far && ap - me.Ap == 3, $"{all}, {half}, {me.Leans.Far}, {ap - me.Ap} points");
        Turned(place.Right ? 25 : -25);
        await Frames(30);
        await Look($"{name}-out-aside");
        Turned(place.Right ? -25 : 25);
        ap = me.Ap;
        Button(key, false);
        (there, fast, deep, what) = await Lens(() => rest, solids, 1.6f);
        Check($"corner on the {name}: let go he is back, for nothing", me.Lean is null && me.Ap == ap && deep < 0 && _camera.Lens.GlobalPosition.DistanceTo(rest) < 0.08f, $"after {there:0.00} s, {fast:0.0} m/s, {deep * 100:0} cm in {what}, {_camera.Lens.GlobalPosition.DistanceTo(rest):0.00} m off");
        await FreeAgain();

        Button(Of(!place.Right), true);
        await Frames(40);
        Check($"corner on the {name}: nothing on the other side, and no points for it", me.Lean is null && me.Ap == ap, $"{ap - me.Ap} points");
        Button(Of(!place.Right), false);
        await FreeAgain();

        var (free, feet) = (new Vector2(-place.Faces.Y, place.Faces.X) * (place.Right ? 1 : -1), _referee.View.Field.Stand(me.Where).ToVector());
        await Outside($"{name}-outside", him, feet + new Vector3(free.X, 0, free.Y) * 1.9f + new Vector3(place.Faces.X, 0, place.Faces.Y) * 2.6f + Vector3.Up * 1.5f, feet + Vector3.Up * 1.1f + new Vector3(free.X, 0, free.Y) * 0.2f, key);

        Button(key, true);
        await Frames(50);
        var (leant, from) = (me.Lean is not null, Drawn(me.Id));
        Button(place.Right ? Key.D : Key.A, true);
        await Frames(40);
        Button(place.Right ? Key.D : Key.A, false);
        await Frames(50);
        Check($"corner on the {name}: a step takes him out of it, and the key still down does not send him out again", leant && me.Lean is null && Flat(Drawn(me.Id) - from) > 0.2f, $"{leant}, {me.Lean is null}, {Flat(Drawn(me.Id) - from):0.00} m");
        Button(key, false);
        await FreeAgain();
        if (place.Right) return;

        await Placed(me, place);
        for (var n = 0; n < 60 && me.Ap >= 3; n++)
        {
            var by = me.Ap > 30 ? 170 : 15;
            _intent.Give(new TurnOrder((me.Facing + (n % 2 == 0 ? by : -by) + 360) % 360));
            await Told();
            await FreeAgain();
        }
        ap = me.Ap;
        Button(key, true);
        await Frames(40);
        Check("too few points: he stays where he is", me.Ap == ap && me.Lean is null, $"{ap} points");
        Button(key, false);
        await FreeAgain();
    }

    private int Known() => _referee.View.Active is { } me ? _referee.View.Contacts.Count(c => _stage.ContactOf(me.Id, c.Subject) is { InView: true }) : 0;

    private bool AllDrawn() => _referee.View.Active is { } me && _referee.View.Contacts.Where(c => _stage.ContactOf(me.Id, c.Subject) is { InView: true } his && Cast.Drawn(his)).All(c => _cast.Of(c.Subject) is { Showing: not Showing.Hidden });

    private async Task AtADoor(Soldier me, RaidScene.Lookout place, Solids solids)
    {
        var (him, field, id) = (_cast.Of(me.Id)!, _referee.Battle.Field, place.Id);
        await Frames(20);
        Check("at a shut door the card has it", _intent.Looks.Any(l => l.StartsWith("Q or E: look in, 6 AP, heard 3 m")), string.Join(" | ", _intent.Looks));
        await Look("door-before");
        var (ap, rest) = (me.Ap, _camera.Lens.GlobalPosition);
        Button(Key.E, true);
        var told = Drawing();
        var (there, fast, deep, what) = await Lens(() => me.Lean?.ToVector(), solids);
        GD.Print($"hand: door: {await told}");
        Check("a crack: 6 points, and the lens is at his eyes before the gap", ap - me.Ap == 6 && field.StateOf(id) == DoorState.Crack && me.PeeksAt == id && there is > 0 and < 0.7f && deep < 0,
            $"{ap - me.Ap} points, {field.StateOf(id)}, after {there:0.00} s, {fast:0.0} m/s, {deep * 100:0} cm in {what}");
        await Look("door-gap");
        Check("who stands behind it is seen and drawn", Known() > 0 && AllDrawn(), $"{Known()}");
        await FreeAgain();
        await Frames(15);
        Check("the card says what can be done with the door", _intent.Looks.Count >= 3, string.Join(" | ", _intent.Looks));
        ap = me.Ap;
        foreach (var (by, name) in new[] { (-32f, "left"), (64f, "right"), (-32f, "middle") })
        {
            Turned(by);
            await Frames(70);
            await FreeAgain();
            Check($"looking to the {name} his head goes the other way, for nothing", me.Lean is not null && me.Ap == ap && (name == "middle" ? me.Leans.Far == 0 : me.Leans is { Far: > 0 } l && l.Side == (name == "left" ? Hand.Right : Hand.Left)),
                $"{me.Leans}, looks {Bearings.Difference(Bearings.From(default, new(place.Faces.X, 0, place.Faces.Y)), _look.Heading ?? 0):0} deg aside, to the middle {_referee.View.Plan(new DoorOrder(id, DoorState.Crack)).Refusal ?? "allowed"}, {ap - me.Ap} points, the lens {_camera.Lens.GlobalPosition.DistanceTo(me.Lean?.ToVector() ?? default):0.00} m from his eyes");
            await Look($"door-gap-{name}");
        }
        Button(Key.E, false);
        (there, fast, deep, what) = await Lens(() => rest, solids, 1.6f);
        Check("let go he is back, and the door stands as it did", me.Lean is null && me.Ap == ap && deep < 0 && field.StateOf(id) == DoorState.Crack, $"after {there:0.00} s, {fast:0.0} m/s, {deep * 100:0} cm in {what}");
        await FreeAgain();
        await Look("door-left-ajar");

        var faces = new Vector3(place.Faces.X, 0, place.Faces.Y);
        var feet = _referee.View.Field.Stand(me.Where).ToVector();
        var side = new Vector3(-faces.Z, 0, faces.X);
        await Outside("door-outside", him, feet + side * 1.5f - faces * 1.3f + Vector3.Up * 1.5f, feet + faces * 0.3f + Vector3.Up * 1.2f, Key.E);

        ap = me.Ap;
        Button(Key.E, true);
        await Frames(60);
        await FreeAgain();
        var again = ap - me.Ap;
        Button(Key.Q, true);
        await Frames(60);
        await FreeAgain();
        Check("to look again is 3, and the other key shuts it for 2", again == 3 && ap - me.Ap == 5 && field.StateOf(id) == DoorState.Shut && me.Lean is null, $"{again}, {ap - me.Ap}, {field.StateOf(id)}");
        Button(Key.Q, false);
        Button(Key.E, false);
        await FreeAgain();

        ap = me.Ap;
        Button(Key.E, true);
        await Frames(60);
        await FreeAgain();
        await Press(Key.X);
        await Frames(60);
        Check("X opens it all the way for 2 more", field.StateOf(id) == DoorState.Open && ap - me.Ap == 8, $"{field.StateOf(id)}, {ap - me.Ap}");
        await Look("door-open");
        Button(Key.E, false);
        await FreeAgain();
    }

    private async Task Nowhere(Soldier me)
    {
        await FreeAgain();
        var ap = me.Ap;
        foreach (var key in new[] { Key.Q, Key.E })
        {
            Button(key, true);
            await Frames(8);
            if (key == Key.E) await Look("nothing");
            await Frames(30);
            Check($"{key} where there is nothing to look round: no points, and he stays", me.Ap == ap && me.Lean is null, $"{ap - me.Ap} points");
            Button(key, false);
            await Frames(10);
        }
    }
}
