using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Soldiers;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;

namespace Hexcom.Game.Play;

// For --acts knife,struggle,core,pane,falls,throws,doors,reloads: what two men do to each other, or one with his hands, staged on the real ground and filmed from near by and low, twelve
// pictures a second with HEXCOM_FPS=24. Nothing happens in the battle. Each goes into a folder of its own; --only-places picks some of them by their number.
public partial class RaidScene
{
    /// <summary>One of them: who stands where until it begins, what begins it, and how many frames it is looked at from there.</summary>
    private sealed record Act(string Name, Vector3 Middle, float Across, int Frames, Action Before, Action Begin, Action? After = null, float Away = 2.9f, Func<string>? Tells = null, Action? During = null, Func<Vector3>? Looks = null, bool Above = false);

    private sealed class Still : ILensHolder
    {
        public LensPose? Pose;
        public bool Holding => true;
        public LensPose? Carry(float delta, LensPose free) => Pose;
    }

    private List<Act>? _acts;
    private readonly Still _lensStill = new();
    private int _act = -1, _actFrame;
    private Vector3 _looked;

    private void FilmActs(string[] kinds)
    {
        if (!_started) return;
        if (_acts is null)
        {
            _acts = kinds.SelectMany(Staged).ToList();
            _camera.Holder = _lensStill;
        }

        const int Waits = 44;
        if (_act < 0 || _actFrame > Waits + _acts[_act].Frames)
        {
            if (_act >= 0) { _acts[_act].After?.Invoke(); if (_acts[_act].Tells is { } tells) GD.Print($"act {_act:00} {_acts[_act].Name}: {tells()}"); }
            do _act++; while (_act < _acts.Count && _asked.KnifeOnly is { } only && !only.Contains(_act));
            if (_act >= _acts.Count) { GetTree().Quit(); return; }
            _actFrame = 0;
        }

        var act = _acts[_act];
        if (_actFrame < Waits) act.Before();
        if (_actFrame == 2) _lensStill.Pose = From(act);
        if (_actFrame == Waits) act.Begin();
        if (_actFrame > Waits) act.During?.Invoke();
        if (_actFrame > Waits && _actFrame % 6 == 0)
            foreach (var s in _cast.All.Select(a => a.Figure.Node).OfType<Soldiers.Soldier>().Where(s => s.TakesOne))
                GD.Print($"act {act.Name}: {s.TakesHow}{(s.HoldsOff is var (l, r) ? $"; palms off {l * 100:0} {r * 100:0} cm" : "")}");
        // He goes down where he likes, and the lens follows him with a hand's lag.
        if (act.Looks is { } looks && _lensStill.Pose is { } lens && _actFrame > 3)
        {
            _looked = _actFrame < Waits ? looks() : _looked.Lerp(looks(), 0.14f);
            var to = (_looked - lens.At).Normalized();
            _lensStill.Pose = lens with { Yaw = Mathf.Atan2(to.X, -to.Z), Pitch = Mathf.Atan2(-to.Y, new Vector2(to.X, to.Z).Length()) };
        }
        if (_actFrame >= Waits - 2 && _actFrame % 2 == 0 && DisplayServer.GetName() != "headless")
        {
            var folder = System.IO.Path.Combine(_asked.Shots, $"{_act:00}-{act.Name}");
            System.IO.Directory.CreateDirectory(folder);
            GetViewport().GetTexture().GetImage()?.SaveJpg(System.IO.Path.Combine(folder, $"{(_actFrame - Waits) / 2 + 1:000}.jpg"), 0.92f);
        }

        _actFrame++;
    }

    /// <summary>Low and close, across the line of what is done, from whichever side nothing is in the way.</summary>
    private LensPose From(Act act)
    {
        var at = act.Middle + Vector3.Up * 0.98f;
        if (act.Above)
        {
            // As the player has it.
            var from = at - Bearings.Ahead(act.Across + 35f) * 9f + Vector3.Up * 9.5f;
            var down = (at - from).Normalized();
            return new LensPose(from, Mathf.Atan2(down.X, -down.Z), Mathf.Atan2(-down.Y, new Vector2(down.X, down.Z).Length()), 42f, 0.05f);
        }

        LensPose Seen(float way, float away, float high)
        {
            var from = act.Middle + new Vector3(Mathf.Sin(Mathf.DegToRad(way)), 0, -Mathf.Cos(Mathf.DegToRad(way))) * away;
            from.Y = Mathf.Max(_site.HeightAt(from.X, from.Z), act.Middle.Y - 0.4f) + high;
            var look = (at - from).Normalized();
            return new LensPose(from, Mathf.Atan2(look.X, -look.Z), Mathf.Atan2(-look.Y, new Vector2(look.X, look.Z).Length()), 42f, 0.05f);
        }

        foreach (var (away, high) in new[] { (act.Away, 1.05f), (act.Away * 0.8f, 1.2f), (act.Away * 0.7f, 1.7f) })
            // Out of doors with the sun behind the lens as far as that goes.
            foreach (var off in new[] { 70f, -70f, 95f, -95f, 45f, -45f, 120f, -120f, 20f, -20f, 150f, -150f }.OrderBy(o => act.Looks is null ? 0 : -new Vector3(Mathf.Sin(Mathf.DegToRad(act.Across + o)), 0, -Mathf.Cos(Mathf.DegToRad(act.Across + o))).Dot(SiteView.ToSun)))
                if (Seen(act.Across + off, away, high) is var pose && !Blocked(pose.At, at) && !Blocked(pose.At, act.Middle + Vector3.Up * 0.3f)) return pose;
        return Seen(act.Across + 70f, act.Away, 1.05f);
    }

    private Actor Plays(SoldierLook look, int id)
    {
        _wardrobe.Staged[id] = look;
        var man = _cast.Need(id, Vector3.Zero, 0);
        man.Held = true;
        return man;
    }

    private static void Seen(Actor man) { if (man.Showing != Showing.Solid) { man.Figure.Show(Showing.Solid, 0); man.Showing = Showing.Solid; } }

    private IEnumerable<Act> Staged(string kind)
    {
        var hand = _cast.All.First(a => a.Side == Hexcom.Rules.Side.Player && a.Figure is SoldierFigure);
        void Gone(params Actor[] men) { foreach (var m in men) { m.Held = false; m.Figure.Show(Showing.Hidden, 0); m.Showing = Showing.Hidden; } }
        switch (kind)
        {
            case "knife" or "struggle" or "wins":
                var (down, awake) = (kind != "struggle", kind != "knife");
                // Ours against a sentry and against a patrolman with his face covered, on the flat, up and down a slope, beside a wall, and him kneeling.
                var places = Places().Where(p => p.Off == 0 || p.Kind is "open").GroupBy(p => p.Kind).SelectMany(g => g.Take(g.Key == "open" ? 3 : 1)).ToList();
                var n = 0;
                foreach (var p in places)
                {
                    var prey = Plays(SoldierLook.Enemy(n % 2 == 0 ? SoldierRole.Sentry : SoldierRole.Patrolman) with { Variant = n / 2 }, 6000 + n + (down ? awake ? 50 : 0 : 100));
                    var ahead = Bearings.From(p.By, p.Him);
                    n++;
                    yield return new Act($"{kind}-{p.Kind}", (p.By + p.Him) / 2, ahead, 84, () =>
                    {
                        (hand.Feet, hand.Crouched, hand.Bearing, hand.Wanted) = (p.By, p.Low, ahead, ahead);
                        (prey.Feet, prey.Bearing, prey.Wanted, prey.Crouched) = (p.Him, ahead + p.Off, ahead + p.Off, p.HimLow);
                        prey.Figure.Feel(Alertness.Relaxed);
                        Seen(prey); Seen(hand);
                    }, () => _playback.Stage(new Knifed(hand.Id, prey.Id, awake, down, 4)), () => Gone(prey), During: () => { if (!down) prey.Figure.Feel(Alertness.Alert); });
                }

                break;
            case "core":
                // From each side of its stand, and off with it.
                foreach (var way in new[] { 0f, 120f, 240f })
                {
                    if (_site.Site.Props.FirstOrDefault(p => p.Look == "core") is not { } cradle) yield break;
                    var middle = new Vector3((float)cradle.Centre.X, 0, (float)cradle.Centre.Z);
                    var ahead = Bearings.Ahead(way);
                    var feet = middle - ahead * 1.05f;
                    (middle.Y, feet.Y) = (_site.HeightAt(middle.X, middle.Z), _site.HeightAt(feet.X, feet.Z));
                    var gone = 0;
                    yield return new Act("core", feet + ahead * 0.35f, way, 120, () =>
                    {
                        (hand.Feet, hand.Crouched, hand.Bearing, hand.Wanted) = (feet, false, way, way);
                        (hand.Works, gone) = (true, 0);
                        hand.Figure.CarryCore(false); _site.SetCoreTaken(false); Seen(hand);
                    }, () => hand.Figure.LiftsCore(_site.CoreAt!.Value + Vector3.Up * SiteView.CoreMiddle, () => _site.SetCoreTaken(true)), () => hand.Works = false, 3.0f, During: () =>
                    {
                        if (_actFrame % 4 == 0 && hand.Figure.Node is Soldiers.Soldier { HandlesHow: { Length: > 0 } how }) GD.Print($"act core: {how}");
                        if (hand.Figure.Handles) return;
                        // And away, along the stand.
                        hand.Wanted = way + 90;
                        if (gone++ < 8) return;
                        hand.Feet += Bearings.Ahead(way + 90) * 1.3f / 24f;
                        (hand.Pace, hand.MovedOn) = (1.3f, Engine.GetProcessFrames());
                    });
                }

                break;
            case "cuts":
                // The core and a knife that fails as the game shows them, through its own lens.
                {
                    var middle = new Vector3(_site.CoreAt!.Value.X, 0, _site.CoreAt.Value.Z);
                    var stands = middle - Bearings.Ahead(120) * 1.05f;
                    stands.Y = _site.HeightAt(stands.X, stands.Z);
                    yield return new Act("cut-core", stands, 120, 150, () =>
                    {
                        (hand.Feet, hand.Crouched, hand.Bearing, hand.Wanted) = (stands, false, 90, 90);
                        Seen(hand);
                    }, () => { _camera.Holder = _action; _playback.Stage(new CoreTaken(hand.Id)); }, () => _camera.Holder = _lensStill);
                    var p = Places().First(at => at.Kind == "open" && at.Off == 0);
                    var prey = Plays(SoldierLook.Enemy(SoldierRole.Patrolman), 6301);
                    var ahead = Bearings.From(p.By, p.Him);
                    yield return new Act("cut-struggle", p.By, ahead, 84, () =>
                    {
                        hand.Figure.CarryCore(false);
                        (hand.Feet, hand.Crouched, hand.Bearing, hand.Wanted) = (p.By, true, ahead, ahead);
                        (prey.Feet, prey.Bearing, prey.Wanted) = (p.Him, ahead, ahead);
                        Seen(prey); Seen(hand);
                    }, () => { _camera.Holder = _action; _playback.Stage(new Knifed(hand.Id, prey.Id, true, false, 4)); }, () => { _camera.Holder = _lensStill; Gone(prey); });
                }

                break;
            case "pane":
                // Windows with a sill one can climb over, from outside.
                foreach (var pane in _site.Site.Walls.Where(w => w.Matter == Hexcom.Rules.Sites.Matter.Glass && w.Foot is > 0.5 and < 1.3 && w.Height > 0.8).OrderBy(w => w.Id, StringComparer.Ordinal).Take(3).ToList())
                {
                    Vector2 a = pane.A.ToVector(), b = pane.B.ToVector(), run = (b - a).Normalized(), m = (a + b) / 2;
                    var into = new Vector3(-run.Y, 0, run.X);
                    if (_battle.Field.BuildingAt(new Hexcom.Rules.Sites.Point(m.X + into.X, m.Y + into.Z).Hex()) is null) into = -into;
                    Vector3 mid = new(m.X, 0, m.Y), feet = mid - into * 0.95f, over = mid + into * 0.85f;
                    (mid.Y, feet.Y, over.Y) = (_site.HeightAt(mid.X, mid.Z), _site.HeightAt(feet.X, feet.Z), _site.HeightAt(over.X, over.Z));
                    var toward = Bearings.From(Vector3.Zero, into);
                    var on = new Vector3(mid.X, Mathf.Clamp(feet.Y + 1.32f, mid.Y + (float)pane.Foot + 0.18f, mid.Y + (float)pane.Top - 0.15f), mid.Z);
                    var gone = 0;
                    yield return new Act("pane", mid - into * 0.4f, toward, 84, () =>
                    {
                        (hand.Feet, hand.Crouched, hand.Bearing, hand.Wanted, hand.Works, gone) = (feet, false, toward, toward, true, 0);
                        hand.Figure.CarryCore(false); Seen(hand);
                    }, () => hand.Figure.BreaksPane(on, into, mid.Y + (float)pane.Foot, () => _playback.Shatter(pane.Id), edge => _playback.Sweeps(pane.Id, edge, into)), () => hand.Works = false, 2.9f, During: () =>
                    {
                        if (hand.Figure.Handles || gone > 44) return;
                        var share = ++gone / 45f;
                        hand.Feet = feet.Lerp(over, share);
                        hand.Figure.Cross(_playback.Over(feet, over), share);
                        (hand.Pace, hand.MovedOn) = (1.1f, Engine.GetProcessFrames());
                    });
                }

                break;
            case "order":
                // The real thing, with what the rules make of it: where --scenario pane or lifting has brought them, the order itself is given.
                if (_survey.Active is not { } one || _cast.Of(one.Id) is not { } doer) yield break;
                var glass = _asked.Scenario == "pane" ? _survey.Panes().FirstOrDefault() : null;
                var (faces, given) = (doer.Bearing, false);
                if (glass is not null) faces = Bearings.From(doer.Feet, new Vector3((float)(glass.A.X + glass.B.X) / 2, 0, (float)(glass.A.Z + glass.B.Z) / 2));
                else if (_site.CoreAt is { } there) faces = Bearings.From(doer.Feet, there);
                yield return new Act($"order-{_asked.Scenario}", doer.Feet + Bearings.Ahead(faces) * 0.4f, faces, 190, () => { }, () => { }, During: () =>
                {
                    if (given) return;
                    var id = glass is not null ? $"pane:{glass.Id}" : "use";
                    if (_actFrame % 24 == 0) GD.Print($"act order: open {_intent.Open}, {id} {_intent.Actions.FirstOrDefault(a => a.Id == id)?.Refusal ?? "allowed"}; there are {string.Join(" ", _intent.Actions.Select(a => a.Id))}");
                    if (!_intent.Open) return;
                    if (glass is not null) _intent.Give(new WindowOrder(glass.Id)); else _intent.Give(new UseOrder());
                    given = !_intent.Open;
                });
                break;
            case "doors":
                // Doors opened and shut by hand from where the rules let one do it: before the opening and beside the frame, from within and from without, standing and crouched.
                var nth = 0;
                foreach (var door in _site.Site.Doors.Where(d => d.Building is not null).OrderBy(d => d.Id, StringComparer.Ordinal))
                {
                    var (da, db) = (door.A.ToVector(), door.B.ToVector());
                    var through = new Vector2(-(db - da).Y, (db - da).X);
                    foreach (var group in _battle.Field.Standable().Where(h => _battle.Field.ToTouch(door.Id, h) <= 1.1).GroupBy(h => (_battle.Field.BesideFrame(door.Id, h), (_footing.At(h) is var w ? new Vector2(w.X, w.Z) - da : default).Dot(through) > 0)).OrderBy(g => g.Key.Item1).ThenBy(g => g.Key.Item2))
                    {
                        var spot = group.OrderBy(h => _battle.Field.ToTouch(door.Id, h)).ElementAt(group.Count() / 2);
                        var (feet, opens, low, missed) = (_footing.At(spot), nth % 2 == 0, nth % 5 == 3, -1f);
                        nth++;
                        var looks = Bearings.From(feet, new Vector3((da.X + db.X) / 2, feet.Y, (da.Y + db.Y) / 2));
                        yield return new Act($"door-{door.Id}-{(group.Key.Item1 ? "beside" : "before")}-{(opens ? "opens" : "shuts")}", feet + Bearings.Ahead(looks) * 0.3f, looks, 48, () =>
                        {
                            (hand.Feet, hand.Crouched, hand.Bearing, hand.Wanted, hand.Works) = (feet, low, looks, looks, true);
                            hand.Figure.CarryCore(false); Seen(hand); _site.SetDoor(door.Id, !opens, false);
                        }, () => _playback.Stage(new DoorMoved(door.Id, opens, false, hand.Id)), () => { hand.Works = false; _site.SetDoor(door.Id, false, false); },
                            Tells: () => $"{_battle.Field.ToTouch(door.Id, spot):0.00} m to reach{(low ? ", crouched" : "")}; {(missed < 0 ? "NO HAND on it" : $"palm {missed * 100:0} cm from its place a frame after the leaf began to move")}",
                            During: () => { if (hand.Figure.Node is Soldiers.Soldier { MissedDoor: { } m } && m >= 0) missed = m; }, Away: 2.6f);
                    }
                }

                break;
            case "throws":
                // Far with a step, half far, underhand, from his knee, and far with a wall at his right; each from near by and as the player has it.
                var (flat, wall) = (Places().First(p => p.Kind == "open" && p.Off == 0), Places().FirstOrDefault(p => p.Kind == "wall-beside"));
                foreach (var (name, far, low, by) in new[] { ("far", 17f, false, false), ("half", 11f, false, false), ("under", 5.5f, false, false), ("knee", 15f, true, false), ("wall", 17f, false, true) })
                    foreach (var above in new[] { false, true })
                    {
                        if (by && wall is null) continue;
                        var spot = by ? wall! : flat;
                        var ahead = Bearings.From(spot.By, spot.Him);
                        // Along the wall, with it at his right.
                        if (by) ahead = Enumerable.Range(0, 24).Select(i => i * 15f).OrderByDescending(b => _solids.Depth(spot.By + Bearings.Ahead(b + 90) * 0.7f + Vector3.Up) - _solids.Depth(spot.By + Bearings.Ahead(b) * 1.5f + Vector3.Up)).First();
                        var to = spot.By + Bearings.Ahead(ahead) * far;
                        to.Y = _site.HeightAt(to.X, to.Z);
                        var flies = false;
                        yield return new Act($"throw-{name}-{(above ? "above" : "near")}", spot.By + Bearings.Ahead(ahead) * 0.3f, ahead, 72, () =>
                        {
                            (hand.Feet, hand.Crouched, hand.Bearing, hand.Wanted, flies) = (spot.By, low, ahead, ahead, false);
                            hand.Figure.CarryCore(false); hand.Figure.Feel(Alertness.Alert); Seen(hand);
                        }, () => hand.Figure.Throw(to, Fx.Effects.FragShell, far > 8 ? 3f : 2f), Away: 3.4f, During: () =>
                        {
                            if (flies || !hand.Figure.Threw || hand.Figure.Hand is not { } from) return;
                            flies = true;
                            _ = _effects.SmokeGrenade(from, to, far > 8 ? 3f : 2f);
                        }, Above: above);
                    }

                break;
            case "reloads":
                // Ours and theirs, standing, kneeling and on the way; from near by, from his left where the hand is, and as the player has it.
                var free = Places().First(p => p.Kind == "open" && p.Off == 0).By;
                var guard = Plays(SoldierLook.Enemy(SoldierRole.Patrolman), 6300);
                foreach (var (name, who, low, pace) in new[] { ("ours-stand", hand, false, 0f), ("ours-kneel", hand, true, 0f), ("theirs-stand", guard, false, 0f), ("theirs-kneel", guard, true, 0f), ("ours-walk", hand, false, 1.3f) })
                    foreach (var above in new[] { false, true })
                    {
                        var steps = 0;
                        yield return new Act($"reload-{name}-{(above ? "above" : "near")}", free, above ? 180 : 330, 84, () =>
                        {
                            if (who != hand) Gone(hand);
                            (who.Bearing, who.Wanted, who.Crouched) = (90, 90, low);
                            who.Feet = free + Vector3.Right * (pace > 0 ? pace * (steps++ - 50) / 24f : 0);
                            who.Feet = who.Feet with { Y = _site.HeightAt(who.Feet.X, who.Feet.Z) };
                            if (pace > 0) (who.Pace, who.MovedOn) = (pace, Engine.GetProcessFrames());
                            who.Figure.CarryCore(false); who.Figure.Feel(Alertness.Alert); Seen(who);
                        }, () => who.Figure.Do(Deed.Reload, 3), After: () => { who.Pace = 0; Gone(who); }, During: () =>
                        {
                            if (pace <= 0) return;
                            who.Feet = free + Vector3.Right * (pace * (steps++ - 50) / 24f);
                            who.Feet = who.Feet with { Y = _site.HeightAt(who.Feet.X, who.Feet.Z) };
                            (who.Pace, who.MovedOn) = (pace, Engine.GetProcessFrames());
                        }, Away: 1.9f, Above: above);
                    }

                break;
            case "falls":
                // Out in the open, hit from before, from the side, from behind, running, and by something that burst.
                var open = Places().First(p => p.Kind == "open").By;
                var k = 0;
                foreach (var (name, from, blast, pace) in new[] { ("front", 0f, 0f, 0f), ("side", 80f, 0f, 0f), ("behind", 180f, 0f, 0f), ("running", 20f, 0f, 4.2f), ("burst", 50f, 0.8f, 0f), ("front2", -15f, 0f, 0f) })
                {
                    var man = Plays(SoldierLook.Enemy(k % 2 == 0 ? SoldierRole.Sentry : SoldierRole.Patrolman) with { Variant = k / 2 }, 6200 + k);
                    k++;
                    var go = 0;
                    yield return new Act($"fall-{name}", open + Vector3.Right * (pace > 0 ? 1.2f : 0), 90, 76, () =>
                    {
                        (man.Bearing, man.Wanted, man.Crouched) = (90, 90, false);
                        man.Feet = open + Vector3.Right * (pace > 0 ? pace * (go++ - 44) / 24f + 0.4f : 0);
                        man.Feet = man.Feet with { Y = _site.HeightAt(man.Feet.X, man.Feet.Z) };
                        if (pace > 0) (man.Pace, man.MovedOn) = (pace, Engine.GetProcessFrames());
                        man.Figure.Feel(Alertness.Alert); Seen(man);
                    }, () =>
                    {
                        var shot = man.Feet + new Vector3(0, 1.5f, -11).Rotated(Vector3.Up, -Mathf.DegToRad(90 + from));
                        _playback.Stage(man, shot, blast > 0 ? null : man.Chest + new Vector3(0, 0.08f - 0.12f * (k % 3), 0.05f), blast);
                    }, () => Gone(man), 3.8f, Looks: () => man.Figure is SoldierFigure { HeadTop: var top } ? top.Lerp(man.Feet, 0.45f) + Vector3.Up * 0.1f : man.Chest);
                }

                break;
        }
    }
}
