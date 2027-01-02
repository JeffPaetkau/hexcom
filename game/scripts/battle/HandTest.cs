using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Game.Interface;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Minds;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.Play;

/// <summary>
/// Plays with events pushed into the viewport as a mouse and a keyboard would send them, and checks that each did what a hand would expect.
/// The owner's own mouse is never touched. Best started from <c>--scenario contact</c>, where there is somebody to aim at.
/// </summary>
public sealed partial class HandTest : Node
{
    private Referee _referee => _live().Referee;
    public Func<Playback> Playing { get; init; } = null!;

    private Playback _playback => Playing();

    private Stage _stage => _live().Stage;
    private Intent _intent => _live().Intent;
    private Cast _cast => _live().Cast;

    /// <summary>Asked for each time: another way in chosen on the briefing replaces them all.</summary>
    private readonly Func<(Referee Referee, Stage Stage, Intent Intent, Cast Cast)> _live;
    private readonly TacticalCamera _camera;
    private readonly BattleHud _hud;
    private readonly Pictures _pictures;
    private readonly string _folder;
    private readonly Func<string> _situation;
    private int _failed, _step;
    private Vector2 _at;

    public HandTest(Func<(Referee, Stage, Intent, Cast)> live, TacticalCamera camera, BattleHud hud, Pictures pictures, string folder, Func<string> situation, Action<int> leave)
        => (_live, _camera, _hud, _pictures, _folder, _situation, _leave) = (live, camera, hud, pictures, folder, situation, leave);

    // By the game's own way out, which waits for what is still being worked out on other threads.
    private readonly Action<int> _leave;

    public Func<SiteView>? Place { get; init; }

    public override void _Ready()
    {
        Directory.CreateDirectory(_folder);
        Run();
    }

    private async void Run()
    {
        try
        {
            await Frames(30);
            // Asked, or at the end: what the rest of this would answer or shut is what is to be looked at.
            if (OS.GetCmdlineUserArgs().Contains("--dot") && _referee.Battle.Phase is (Phase.Over or Phase.Reaction))
            {
                await Things();
                goto Done;
            }
            if (_hud.PageOpen)
            {
                Check("the briefing is up", true);
                if (OS.GetCmdlineUserArgs().Contains("--keys-test")) await Page("the briefing");
                for (var i = 0; i < 3; i++) await Press(Key.Up);
                var (gate, text) = (_hud.Way, _situation());
                await Frames(90);
                await Picture();
                for (var i = 0; i < 3; i++) await Press(Key.Down);
                // Easy, Hard and back, with the mouse.
                async Task<string> Garrison(float x) { await Click(new Vector2(x, 813f)); await Frames(40); await Picture(); return _situation(); }
                string After(MindModel m) => Papers.Rounds(m.Rules(RuleBook.Default, _hud.Way).Mission.ReliefAfter);
                var normal = _situation();
                var (easy, hard) = (await Garrison(916f), await Garrison(1036f));
                Check("a click on Easy gives them longer, and one on Hard takes it back", easy != normal && easy.Contains($" {After(MindModel.Easy)} later") && hard.Contains($" {After(MindModel.Hard)} later"), $"{easy} / {hard}");
                await Garrison(976f);
                // Specialists and back.
                var alike = _situation();
                await Click(new Vector2(742f, 813f));
                await Frames(40);
                await Picture();
                Check("a click on Specialists asks for them", _hud.Asked(SquadChoice.Id) == 1, $"{_hud.Asked(SquadChoice.Id)}");
                await Click(new Vector2(654f, 813f));
                await Frames(40);
                Check("and one on Trainees takes them back", _hud.Asked(SquadChoice.Id) == 0 && _situation() == alike);
                Check("the page says another time for the relief by another way in", gate == "gate" && _hud.Way != gate && _situation() != text, $"{gate} {_hud.Way}");
                // Begun before the battle for that choice is ready: it has to wait for it, and be the right one.
                await Press(Key.Space);
                Check("space begins", !_hud.PageOpen);
                var asked = Time.GetTicksMsec();
                await Ours();
                GD.Print($"hand: the first order can be given {(Time.GetTicksMsec() - asked) / 1000.0:0.0} s after that");
                Check("and it is the time the battle keeps to", _situation().Contains($" {Papers.Rounds(_referee.Battle.Rules.Mission.ReliefAfter)} later"), _situation());
                var way = _hud.Way;
                var starts = _referee.Battle.Site.Places.Where(p => p.Kind == PlaceKind.Start && p.Group == way).Select(p => p.At.ToVector()).ToList();
                // At the doors they stand where that test wants them.
                if (!OS.GetCmdlineUserArgs().Any(a => a is "--doors" or "--in-sight")) Check($"the squad starts where it was told, {way}", starts.Count > 0 && _stage.Own.All(o => _cast.Of(o.Id) is { } a && starts.Min(p => p.DistanceTo(new Vector2(a.Feet.X, a.Feet.Z))) < 2f));
            }
            await Ours();
            if (OS.GetCmdlineUserArgs().Contains("round"))
            {
                // That is the whole test: what he has left after it is not enough for the rest.
                await RoundTheCorner();
                goto Done;
            }
            if (OS.GetCmdlineUserArgs().Any(a => a is "knife" or "silenced" or "gas" or "fallen" or "--pistol-watch"))
            {
                await Quietly();
                if (OS.GetCmdlineUserArgs().Contains("--shot-when")) await Pass();
                goto Done;
            }

            if (OS.GetCmdlineUserArgs().Contains("--camera-test"))
            {
                await ByCamera();
                goto Done;
            }

            if (OS.GetCmdlineUserArgs().Contains("--four-test"))
            {
                await AllFour();
                goto Done;
            }

            if (OS.GetCmdlineUserArgs().Contains("--step-test"))
            {
                await (OS.GetCmdlineUserArgs().Any(a => a is "vault" or "barrier" or "window" or "--over") ? OverIt() : OS.GetCmdlineUserArgs().Contains("--long-run") ? FarRun() : OS.GetCmdlineUserArgs().Contains("--stops") ? Stopped() : BySteps());
                goto Done;
            }

            if (OS.GetCmdlineUserArgs().Contains("--look-test"))
            {
                await ByMouse();
                goto Done;
            }

            if (OS.GetCmdlineUserArgs().Contains("--free-test"))
            {
                if (OS.GetCmdlineUserArgs().Contains("--under-fire")) await UnderFire();
                else if (OS.GetCmdlineUserArgs().Contains("--in-sight")) await InSight(Place!());
                else if (OS.GetCmdlineUserArgs().Contains("--throws")) await ByThrowing(Place!());
                else if (OS.GetCmdlineUserArgs().Contains("--peek")) await ByPeeking(Place!());
                else if (OS.GetCmdlineUserArgs().Contains("--friends")) await ByFriends(Place!());
                else if (OS.GetCmdlineUserArgs().Contains("--doors")) await ByDoors(Place!());
                else if (OS.GetCmdlineUserArgs().Contains("--free-film")) await Walkabout();
                else await ByHand();
                goto Done;
            }

            if (OS.GetCmdlineUserArgs().Contains("--keys-test"))
            {
                await ByKeys();
                goto Done;
            }

            if (OS.GetCmdlineUserArgs().Contains("--ride-test"))
            {
                await Ride();
                goto Done;
            }

            if (OS.GetCmdlineUserArgs().Contains("--behind-test"))
            {
                await FromBehindHim();
                goto Done;
            }

            var me = _referee.View.Active!;
            var log = _referee.View.LogLength;

            // On the panel in the corner: nothing may reach the ground under it.
            await Click(new Vector2(200f, 800f));
            await Click(new Vector2(800f, 830f + 20f));
            Check("a click on a panel gives no order", _referee.View.LogLength == log && _intent.Open);
            await Right(new Vector2(200f, 800f));
            Check("nor does a right click on one", _referee.View.LogLength == log, $"{_intent.Mode}, {string.Join(", ", _referee.Battle.Log.Skip(log).Select(e => e.ToString()))}, over the interface {_hud.CursorOnInterface}, cursor {_intent.Cursor}, screen {_hud.Screen}");
            if (_intent.Mode != Mode.Move) await Press(Key.Escape);

            // Where somebody is in view at once he is dealt with first: after a walk he may be out of it.
            async Task Aim()
            {
                var faced = me.Facing;
                await Press(Key.Tab);
                Check("and how far he can shoot is shown with it", _hud.State.Range is not null);
                Check("Tab lines up on somebody", _intent.Mode == Mode.Aim && _intent.Target is not null, _intent.Mode.ToString());
                await Frames(40);
                await Picture();
                var aimed = _referee.View.Plan(new FireOrder(_intent.Target!.Value, _intent.FireMode!.Name));
                var odds = aimed.Shot?.Chance ?? 0;
                // Of a shot that is refused, for whatever reason, the bar gives no odds.
                Check("the panel, the bar and the rules give the same odds", _hud.State.Target is { } shown && Math.Abs(shown.Chance - odds) < 0.0001
                    && (_hud.State.Actions.First(a => a.Id == _intent.Selected).Chance is { } onBar ? Math.Abs(onBar - odds) < 0.0001 : !aimed.Allowed),
                    $"{_hud.State.Target?.Chance} {odds}, on the bar {_hud.State.Actions.First(a => a.Id == _intent.Selected).Chance}, {me.Ap} points, {aimed.Refusal}");
                await Right(new Vector2(700f, 300f));
                Check("a right click backs out and does not turn him", _intent.Mode == Mode.Move && me.Facing == faced);
                var target = _intent.Targets()[0];
                await Click(_camera.Lens.UnprojectPosition(_cast.Of(target)!.Chest));
                Check("a click on him lines up", _intent.Mode == Mode.Aim && _intent.Target == target, $"{_intent.Mode} {_intent.Target}, wanted {target} at {_cast.Of(target)!.Feet} seen {_cast.Of(target)!.Showing}, unit {_intent.HoverUnit}, place {_intent.HoverPlace?.Id}, he does {_intent.Direct?.Name}, last {_referee.Battle.Log.LastOrDefault()}, lens {_camera.Lens.GlobalPosition}, mouse {_at} {_hud.Screen}");
                await Frames(30);
                var shots = me.Record.Shots;
                var refused = _referee.View.Plan(new FireOrder(target, _intent.FireMode!.Name)).Refusal;
                await Click(_camera.Lens.UnprojectPosition(_cast.Of(target)!.Chest));
                await Ours();
                if (refused is null) Check("and a second click fires", me.Record.Shots > shots, $"{me.Record.Shots}");
                else
                {
                    Check($"a second click does not fire what is refused ({refused})", me.Record.Shots == shots && _intent.Mode == Mode.Aim);
                    await Press(Key.Escape);
                }
            }
            var aimed = _intent.Targets().Count > 0;
            if (aimed) await Aim();

            await Keys(false);

            // How far he can shoot: a tap leaves it up, another takes it away, and held it is there for as long.
            await Press(Key.Z);
            Check("a tap of Z shows how far he can shoot", _hud.State.Range is not null);
            await Frames(60);
            await Picture();
            await Press(Key.Z);
            await Frames(2);
            Check("another takes it away", _hud.State.Range is null);
            Button(Key.Z, true);
            await Frames(20);
            // Whether it was a tap goes by real time, and without a screen the frames are over sooner.
            await Really(500);
            var up = _hud.State.Range is not null;
            Button(Key.Z, false);
            await Frames(3);
            Check("held, it goes when the key is let go", up && _hud.State.Range is null);

            // A door within reach: the card says that the click opens it, and it does.
            if (_hud.State.Actions.FirstOrDefault(a => a.Id.StartsWith("door:")) is { } handy)
            {
                var door = _referee.Battle.Site.Doors.First(d => $"door:{d.Id}" == handy.Id);
                var foot = _referee.View.Field.Stand(me.Hex).ToVector().Y;
                await Frames(60);
                await Move(_camera.Lens.UnprojectPosition(new Vector3((float)(door.A.X + door.B.X) / 2f, foot + 1f, (float)(door.A.Z + door.B.Z) / 2f)));
                await Frames(10);
                Check("the card at a door says what a click does", _hud.State.Hover?.Does == handy.Name && _hud.State.Hover.Cost == handy.Cost, $"{_hud.State.Hover?.Does} {_hud.State.Hover?.Cost}, door {_intent.HoverDoor}, unit {_intent.HoverUnit}");
                await Picture();
                var open = _referee.View.Field.IsOpen(door.Id);
                await Click(_at);
                await Ours();
                Check("and the click does it", _referee.View.Field.IsOpen(door.Id) != open);
                await Press(Key.X);
                await Ours();
                Check("X is the thing in reach: the same door again", _referee.View.Field.IsOpen(door.Id) == open);
                await Frames(60);
            }

            // The core or a panel within reach, the same way.
            if (_hud.State.Actions.FirstOrDefault(a => a.Id == "use") is { } use)
            {
                var place = _referee.Battle.Site.Places.First(p => p.Kind is PlaceKind.Objective or PlaceKind.Power && _referee.View.Plan(new UseOrder(p.Id)).Allowed);
                await Frames(60);
                await Move(_camera.Lens.UnprojectPosition(_intent.PlaceOf(Hex.At(place.At.X, place.At.Z))));
                await Frames(10);
                Check($"the card at {place.Id} says what a click does", _hud.State.Hover?.Does == use.Name, $"{_hud.State.Hover?.Does}, wanted {use.Name}, unit {_intent.HoverUnit}, place {_intent.HoverPlace?.Id}");
                await Picture();
                var body = Crate.OfPlace(_referee.Battle.Site, place.Id, _intent.PlaceOf)!;
                await Move(_camera.Lens.UnprojectPosition(body.Foot + Vector3.Up * (body.High - 0.1f)));
                await Frames(10);
                // One of theirs right behind it comes first: to line up on him costs nothing.
                var covered = _intent.HoverUnit is { } over && !_stage.IsOurs(over);
                Check("and so it does with the pointer on the top of the thing, but for one of theirs who is in the way", covered ? _hud.State.Hover?.Does is null : _hud.State.Hover?.Does == use.Name, $"{_hud.State.Hover?.Does}, unit {_intent.HoverUnit} at {_cast.Of(_intent.HoverUnit ?? -1)?.Feet}, the thing at {body.Foot} {body.High}, lens {_camera.Lens.GlobalPosition}, place {_intent.HoverPlace?.Id}, cursor {_intent.Cursor}");
                await Picture();
                if (covered) await Move(_camera.Lens.UnprojectPosition(_intent.PlaceOf(Hex.At(place.At.X, place.At.Z))));
                await Click(_at);
                await Ours();
                Check($"and the click does it: {use.Name}", place.Kind == PlaceKind.Objective ? _referee.Battle.Mission.Core == CoreState.Carried : _referee.Battle.Mission.PowerCut);
                await Frames(60);
                await Picture();
                if (_referee.View.Active is not { } next || next.Id != me.Id || me.Ap < 60) await Press(Key.Backspace);
                await Ours();
                me = _referee.View.Active!;
            }

            // One of his own men: nothing is shown, and a click sends him nowhere. Past the man's head the ground is meant, and says so.
            if (_stage.Own.FirstOrDefault(o => o.InPlay && o.Id != me.Id && new Rect2(250f, 180f, 1000f, 480f).HasPoint(_camera.Lens.UnprojectPosition(_cast.Of(o.Id)!.Feet))) is { } mate)
            {
                var stood = me.Hex;
                await Click(_camera.Lens.UnprojectPosition(_cast.Of(mate.Id)!.Feet + Vector3.Up * 0.02f));
                await Frames(60);
                Check("a click on one of ours sends nobody anywhere", _referee.View.Active == me && _intent.Open && me.Hex == stood, $"{me.Name} from {stood} to {me.Hex}, clicked {mate.Name} at {mate.Hex}, active {_referee.View.Active?.Name}, open {_intent.Open}; {string.Join(", ", _referee.Battle.Log.TakeLast(4))}");
                await Frames(60);
                await Move(_camera.Lens.UnprojectPosition(_cast.Of(mate.Id)!.Chest));
                await Frames(10);
                Check("the ground past a man is only ordered with its card up", _intent.HoverUnit is not null || _intent.Hover is null || _intent.Hover == me.Hex || _hud.State.Hover is not null, $"{_intent.Hover} unit {_intent.HoverUnit} ground {_intent.Cursor}");
                await Picture();
            }

            // Think for a while: he must still be seen to walk afterwards.
            await Frames(400);

            // Out of reach: how far short he is, and no order from a click.
            var gait = me.Stance == Stance.Crouching ? Gait.Crouched : Gait.Walk;
            var beyond = _referee.View.Reach(me, gait);
            // The first of some that is not behind a rise from here.
            Hex? off_ = null;
            foreach (var one in Enumerable.Range(-60, 121).SelectMany(q => Enumerable.Range(-60, 121).Select(r => new Hex(me.Hex.Q + q, me.Hex.R + r)))
                    .Where(h => !beyond.Contains(h) && _referee.View.Field.CanStand(h) && Clear(h) && _referee.View.Plan(new MoveOrder(h, gait)).Far is not null)
                    .OrderBy(h => h.DistanceTo(me.Hex)).Skip(20).Take(12))
            {
                await Move(OnScreen(one));
                if (_intent.Hover != one) continue;
                off_ = one;
                break;
            }
            if (off_ is { } off)
            {
                await Move(OnScreen(off));
                await Frames(10);
                var far = _intent.Hover is { } on && on != me.Hex ? _referee.View.Plan(new MoveOrder(on, gait)).Far : null;
                Check("out of reach the card says by how much", far is not null && _hud.State.Hover?.WhyNot?.Contains($" {far.Short} point") == true, $"{_intent.Hover}, wanted {off}: {_hud.State.Hover?.WhyNot} {far?.Short}");
                await Picture();
                log = _referee.View.LogLength;
                await Click(OnScreen(off));
                await Frames(10);
                Check("and a click there sends nobody", _referee.View.LogLength == log && _intent.Open);
            }

            // Point, then walk.
            Hex[] Goals() => _referee.View.Reach(me, Gait.Crouched).All.Where(r => r.Cost is > 15 and < 40 && Clear(r.Hex)).OrderBy(r => r.Hex.Q).Select(r => r.Hex).ToArray();
            for (var i = 0; i < 4 && Goals().Length == 0; i++)
            {
                _camera.GlideTo(new Vector2(_cast.Of(me.Id)!.Feet.X, _cast.Of(me.Id)!.Feet.Z));
                await Frames(90);
                if (Goals().Length > 0) break;
                GD.Print($"hand: {_stage.NameOf(me.Id)} has nowhere to walk to with {me.Ap} left");
                await Press(Key.Backspace);
                await Ours();
                me = _referee.View.Active!;
                await Frames(120);
            }
            var goal = Goals()[0];
            await Move(OnScreen(goal));
            Check($"pointing at {goal} finds it", _intent.Hover == goal, $"found {_intent.Hover}, unit {_intent.HoverUnit}, over the interface {_hud.CursorOnInterface}, at {OnScreen(goal)}");
            await Picture();
            var left = _cast.Of(me.Id)!.Feet;
            await Click(OnScreen(goal));
            // Without a screen nobody walks: what happens is only put where it ends.
            if (DisplayServer.GetName() != "headless") Check("after a long think he sets out, and is not there at once", _cast.Of(me.Id)!.Feet.DistanceTo(left) < 1f, $"{_cast.Of(me.Id)!.Feet.DistanceTo(left):0.0} m in a few frames");
            await Ours();
            await Frames(200);
            Check("a click walks there", me.Hex == goal, $"he is at {me.Hex}");
            Check("and leaves him the rest of his turn", _referee.View.Active == me && me.Ap < 100, $"{me.Ap} left");

            // With nobody about, the next order can be given before he has got there, and he goes on to it.
            if (_playback.Quiet && me.Ap > 55 && !OS.GetCmdlineUserArgs().Contains("--scenario"))
            {
                Hex Near(Hex not, int least, int most) => _referee.View.Reach(me, Gait.Crouched).All.Where(r => r.Cost > least && r.Cost < most && r.Hex != not && Clear(r.Hex)).OrderBy(r => -r.Hex.Q).First().Hex;
                await Click(OnScreen(Near(me.Hex, 28, 38)));
                var short_ = 0f;
                for (var began = Time.GetTicksMsec(); Time.GetTicksMsec() - began < 20000;)
                {
                    await Frames(1);
                    if (_referee.Busy || !_intent.Open) continue;
                    short_ = _cast.Of(me.Id)!.Feet.DistanceTo(_intent.PlaceOf(me.Hex));
                    break;
                }
                var noticed = !_playback.Quiet;
                await Ours();
                // Whoever comes in sight on the way is shown first, and then he is asked.
                if (noticed) GD.Print("hand: somebody came in sight on the way: the next order had to wait for that");
                else
                {
                    Check("the next order is taken while he is still walking", short_ > 0.5f, $"he was {short_:0.0} m short");
                    var further = Near(me.Hex, 6, me.Ap - 5);
                    await Click(OnScreen(further));
                    await Ours();
                    Check("and he goes on to it", me.Hex == further, $"he is at {me.Hex}, not {further}");
                }
                await Frames(60);
            }

            // A short right click turns him.
            var before = me.Facing;
            // Somewhere round him that is clear of the panels and not the way he faces already.
            var by = Enumerable.Range(0, 12).Where(i => Bearings.Difference((float)me.Facing, i * 30f) is > 40f or < -40f)
                .Select(i => _camera.Lens.UnprojectPosition(_cast.Of(me.Id)!.Feet + new Vector3(Mathf.Sin(i * Mathf.Pi / 6), 0, -Mathf.Cos(i * Mathf.Pi / 6)) * 5f))
                .FirstOrDefault(p => new Rect2(60f, 110f, 1480f, 560f).HasPoint(p) && !_hud.Covers(p), new Vector2(800f, 300f));
            await Right(by);
            await Ours();
            if (Math.Abs(me.Facing - before) <= 5 && me.Ap < 10) GD.Print($"hand: {me.Name} has {me.Ap} points, too few to turn with");
            else Check("a right click turns him", Math.Abs(me.Facing - before) > 5, $"{before:0} to {me.Facing:0} with {me.Ap} points, clicked {by}, cursor {_intent.Cursor}, he at {_cast.Of(me.Id)!.Feet}");
            before = me.Facing;
            log = _referee.View.LogLength;
            await Drag(new Vector2(700f, 400f), new Vector2(820f, 430f));
            Check("a right drag only turns the camera", me.Facing == before && _referee.View.LogLength == log);

            if (!aimed && _intent.Targets().Count > 0) await Aim();
            else if (!aimed) GD.Print("hand: nobody to aim at");

            if (_referee.View.Active == me)
            {
                await Press(Key.Escape);
                Check("Escape opens the menu", _hud.PageOpen);
                await Picture();
                log = _referee.View.LogLength;
                await Click(new Vector2(1200f, 300f));
                await Press(Key.Escape);
                Check("Escape shuts it and nothing happened behind it", !_hud.PageOpen && _referee.View.LogLength == log);

                // A page that opens while a button is down must not leave the camera holding the mouse, nor let its keys move the view behind it.
                Button(MouseButton.Right, true);
                await Move(_at + new Vector2(60f, 10f));
                var held = _camera.Dragging;
                await Press(Key.Escape);
                Button(MouseButton.Right, false);
                await Frames(3);
                Check("a button held while the menu opens is let go", held && _hud.PageOpen && !_camera.Dragging, $"held {held}, page {_hud.PageOpen}, still dragging {_camera.Dragging}");
                await Press(Key.Escape);
                if (_hud.PageOpen) await Press(Key.Escape);
            }

            // Smoke: by its key, a place, and thrown with the mouse.
            await Ours();
            for (var i = 0; i < 4 && _referee.View.Active is { } one && (one.Smokes == 0 || one.Ap < 40) && _referee.View.Own.Any(o => o.InPlay && o.Smokes > 0); i++)
            {
                await Press(Key.Backspace);
                await Frames(10);
                await Ours();
            }
            if (_referee.View.Active is { Smokes: > 0, Ap: >= 40 } thrower)
            {
                var had = thrower.Smokes;
                await Press(Key.T);
                await Frames(90); // the camera is still on its way to him, and a place on the screen would not stay one
                Check("T takes the smoke in hand", _intent is { Mode: Mode.Grenade, Selected: "smoke" }, $"{_intent.Mode} {_intent.Selected}");
                var place = _referee.View.Reach(thrower, Gait.Crouched).All.Where(r => Clear(r.Hex) && OnScreen(r.Hex).X < _hud.Screen.X - 420 && _referee.View.Plan(new ThrowOrder(r.Hex, GrenadeKind.Smoke)).Allowed).MaxBy(r => r.Cost).Hex;

                await Move(OnScreen(place));
                await Frames(10);
                Check("and what it would do there is said", _hud.State.Smoke is { Refusal: null }, $"aimed at {place}, cursor on {(_intent.Cursor is { } c ? Hex.At(c.X, c.Z) : null)}, panel {(_hud.State.Smoke is { } v ? v.Refusal ?? "fine" : "none")}, screen {OnScreen(place)}");
                await Picture();

                // From another place: Shift keeps where it lands, and the cursor chooses where he goes.
                var landing = _intent.Cursor;
                Button(Key.Shift, true);
                await Frames(3);
                var from = _referee.View.Reach(thrower, Gait.Crouched).All.Where(r => r.Cost > 0 && r.Hex != thrower.Hex && Clear(r.Hex) && _referee.View.ThrowFrom(thrower, r.Hex, thrower.Stance, place, GrenadeKind.Smoke).Allowed).OrderBy(r => r.Cost).Select(r => (Hex?)r.Hex).FirstOrDefault();
                if (from is null) GD.Print($"hand: nowhere to go to for that throw, with {thrower.Ap} points");
                if (from is { } spot)
                {
                    await Move(OnScreen(spot));
                    await Frames(10);
                    Check("with Shift held it still lands there and is thrown from where he points", _intent.Pinned == landing && _intent.ThrowsFrom == spot && _hud.State.Smoke is { Elsewhere: true, Refusal: null, Walk: > 0 } && _hud.State.Hover?.Throw is not null,
                        $"{_intent.Pinned} {landing}, from {_intent.ThrowsFrom} not {spot}, {_hud.State.Smoke?.Refusal}, {_hud.State.Hover?.Throw}");
                    await Picture();
                    await Click(OnScreen(spot));
                    Button(Key.Shift, false);
                    await Frames(20);
                    await Ours();
                    Check("a click goes there with the smoke still in hand", thrower.Hex == spot && thrower.Smokes == had && _intent is { Mode: Mode.Grenade, Selected: "smoke" }, $"{thrower.Hex} {spot}, {thrower.Smokes} of {had}, {_intent.Mode} {_intent.Selected}");
                    await Frames(90);
                    await Move(OnScreen(place));
                    await Frames(10);
                }
                Button(Key.Shift, false);
                await Frames(3);
                Check("let go, the cursor says again where it lands", _intent.Pinned is null);
                await Click(OnScreen(place));
                await Frames(20);
                await Ours();
                Check("a click throws it and the cloud stands", thrower.Smokes == had - 1 && _referee.View.Field.Clouds.Count > 0, $"{thrower.Smokes} left, {_referee.View.Field.Clouds.Count} clouds");
                await Picture();
            }

            await Looks();

            // Overwatch: by the bar, out of it, in again and set.
            await Ours();
            for (var i = 0; i < 4 && _intent.Actions.First(a => a.Id == "overwatch").Refusal is { } no; i++)
            {
                GD.Print($"hand: no overwatch: {no}");
                await Frames(25);
                await Press(Key.Backspace);
                await Ours();
            }
            me = _referee.View.Active!;
            await Press(Key.Key4);
            Check("its number picks overwatch", _intent.Mode == Mode.Overwatch, _intent.Mode.ToString());
            await Move(new Vector2(900f, 330f));
            await Frames(10);
            await Picture();
            await Right(new Vector2(900f, 330f));
            Check("a right click backs out of it", _intent.Mode == Mode.Move);
            await Press(Key.Key4);
            // By what happened and not by whose turn it is: a quick man may have the next one too, and without a picture it comes at once.
            log = _referee.View.LogLength;
            await Click(new Vector2(900f, 330f));
            await Frames(5);
            Check("a click on the ground sets it and ends his turn", _referee.Busy || _referee.View.LogLength > log);

            // Now let turns go by with the end-turn key, answering whatever is asked.
            var strolled = false;
            _mayEnd = true;
            for (var turns = 0; turns < 6 && _referee.Battle.Phase != Phase.Over; turns++)
            {
                await Ours();
                if (_referee.Battle.Phase == Phase.Over) break;
                await Keys();
                await Ours();
                // Asked for while he is still on his way it counts when he has got there.
                if (!strolled && turns > 0 && Stroll(_referee.View.Active!) is { } near)
                {
                    var (walker, ended) = (_referee.View.Active!.Id, _referee.Battle.Log.OfType<TurnEnded>().Count());
                    _intent.Give(new MoveOrder(near, Gait.Crouched));
                    await Frames(2);
                    var phase = _hud.State.Phase;
                    // Without a screen he is there at once.
                    if (DisplayServer.GetName() != "headless")
                    {
                        strolled = true;
                        var knew = _stage.Contacts.Count(c => c.InView);
                        await Press(Key.Backspace);
                        for (var began = Time.GetTicksMsec(); Time.GetTicksMsec() - began < 9000 && _referee.Battle.Log.OfType<TurnEnded>().Count() == ended;) await Frames(1);
                        // Somebody new on the way, and he is asked again instead: that is no less right.
                        var more = _stage.Contacts.Count(c => c.InView) > knew && _hud.State.Phase == HudPhase.Orders && !_hud.EndWished;
                        Check($"End turn while he walks {(more ? "is asked again when somebody new is in view" : "counts when he is there")}; pressed in {phase}, {knew} in view then", more || _referee.Battle.Log.OfType<TurnEnded>().Skip(ended).FirstOrDefault()?.Soldier == walker, $"{_hud.State.Phase}, {_stage.Contacts.Count(c => c.InView)} in view now");
                        continue;
                    }
                    await Ours();
                }
                log = _referee.View.LogLength;
                await Frames(25);
                // As a player does it: the camera pushed far off somebody's shoulder a moment before the turn is ended.
                if (_camera.Holder is not { Holding: true }) { _camera.Set(new Vector2(_camera.Focus.X + 45f, _camera.Focus.Z + 30f)); Button(MouseButton.WheelDown, true); Button(MouseButton.WheelUp, true); await Frames(5); }
                // In the first third of a second of a turn it is meant for the last one, and does nothing.
                await ToSignal(GetTree().CreateTimer(0.4), SceneTreeTimer.SignalName.Timeout);
                var (enders, own) = (_referee.Battle.Log.OfType<TurnEnded>().Count(), _referee.View.Active!.Id);
                await Press(Key.Backspace);
                Check("Backspace ends the turn", _referee.Busy || _referee.View.LogLength > log || !_intent.Open);
                // Pressed again while that is still shown it asks for nothing more: least of all for his next turn, which may come at once.
                await Press(Key.Backspace);
                Check("pressed twice it ends one turn", !_hud.EndWished && _referee.Battle.Log.OfType<TurnEnded>().Skip(enders).Count(t => t.Soldier == own) <= 1, $"wished {_hud.EndWished}, {_hud.State.Phase} {_hud.State.Soldier?.Name}, {_stage.NameOf(own)} ended {_referee.Battle.Log.OfType<TurnEnded>().Skip(enders).Count(t => t.Soldier == own)}");
                await Ours();
                if (_referee.Battle.Phase == Phase.Over || _camera.Holder is { Holding: true } || _referee.View.Active is not { } next || _cast.Of(next.Id) is not { } called) continue;
                // The rules are a turn ahead of the picture; the camera sets off when the picture gets there.
                var middle = new Rect2(0.35f, 0.36f, 0.3f, 0.34f);
                Vector2 Seen() => _camera.Lens.UnprojectPosition(called.Feet) / _camera.Lens.GetViewport().GetVisibleRect().Size;
                for (var began = Time.GetTicksMsec(); Time.GetTicksMsec() - began < 5000 && !(_intent.Open && !_camera.Gliding && middle.HasPoint(Seen()));) await Frames(1);
                Check("the camera goes to whoever is up", middle.HasPoint(Seen()), $"{next.Name} at {Seen()}");
            }
        }
        catch (Exception e)
        {
            _failed++;
            GD.Print($"hand: FAILED with {e}");
        }
        Done:
        foreach (var line in _said) GD.Print(line);
        foreach (var (key, where) in _pressed.OrderBy(p => p.Key)) GD.Print($"hand: key {OS.GetKeycodeString(key)} did its own thing in {where.Count} situations: {string.Join("; ", where)}");
        GD.Print($"hand: {_bars} bars in sight and {_greys} grey ones were right, {_used} times a reaction was told as used");
        GD.Print($"hand: {_ticks} shots marked at whoever fired, {_winds} by the wind alone");
        GD.Print($"hand: {_watchers} said to see him there, {_earlier} times one seen earlier, {_somebodies} times somebody not made out");
        GD.Print($"hand: {_step} steps, {_failed} failed");
        // A test that did nothing has tested nothing.
        _leave(_failed > 0 || _step == 0 && !OS.GetCmdlineUserArgs().Contains("--film-knife") ? 4 : 0);
    }

    /// <summary>A place some steps away that leaves him points over, out of anybody's way.</summary>
    private Hex? Stroll(Rules.Battles.Soldier me)
        => _referee.View.Reach(me, Gait.Crouched).All.Where(r => r.Cost is > 12 && r.Cost < me.Ap - 10).OrderBy(r => r.Cost).Select(r => (Hex?)r.Hex).FirstOrDefault();

    private readonly System.Collections.Generic.List<string> _said = new();
    private readonly System.Collections.Generic.Dictionary<Key, System.Collections.Generic.HashSet<string>> _pressed = new();

    /// <summary>Written out here and not asked of the bar: what the README promises.</summary>
    private static Key KeyFor(ActionKind kind) => kind switch
    {
        ActionKind.SnapShot => Key.Key1, ActionKind.StandardShot => Key.Key2, ActionKind.AimedShot or ActionKind.Burst => Key.Key3, ActionKind.Overwatch => Key.Key4,
        ActionKind.Ambush => Key.Key5, ActionKind.Grenade => Key.Key6, ActionKind.Smoke => Key.Key7, ActionKind.Reload or ActionKind.Cool => Key.Key8,
        ActionKind.Crouch or ActionKind.Stand => Key.Key9, ActionKind.CallIn => Key.Key0,
        ActionKind.Pistol => Key.P, ActionKind.Knife => Key.K, ActionKind.Gas => Key.N, _ => Key.None,
    };

    /// <summary>Every number for what he has now: it takes that in hand, or does it if it needs no aiming, and nothing else.</summary>
    private async Task Keys(bool orders = true)
    {
        var me = _referee.View.Active!;
        var many = _intent.Actions.Count;
        foreach (var id in _intent.Actions.Select(a => a.Id).ToList())
        {
            if (_intent.Actions.FirstOrDefault(a => a.Id == id) is not { } action) continue;
            var key = KeyFor(action.Kind);
            if (key == Key.None || _referee.View.Active != me) continue;
            var (stance, log, ap) = (me.Stance, _referee.View.LogLength, me.Ap);
            if (action.Cost > ap && action.Refusal is null) Check($"{action.Name} is grey without the points for it", false, $"{me.Name}: costs {action.Cost}, has {ap}");
            var now = action.Kind is ActionKind.Reload or ActionKind.Cool or ActionKind.CallIn or ActionKind.Crouch or ActionKind.Stand;
            // An order given for the test must leave him enough for the rest of it.
            if (now && action.Refusal is null && (!orders || ap < 40)) continue;
            await Press(key);
            await Ours();
            bool right;
            if (action.Refusal is not null) right = _intent.Mode == Mode.Move && _referee.View.LogLength == log;
            else if (action.Kind is ActionKind.Crouch or ActionKind.Stand) right = me.Stance != stance;
            else if (now) right = me.Ap < ap && me.Stance == stance;
            else right = _intent.Selected == action.Id && _intent.Mode != Mode.Move;
            if (!right) Check($"key {OS.GetKeycodeString(key)} is {action.Name}", false, $"{me.Name}: {_intent.Selected} {_intent.Mode}, refused {action.Refusal}, {ap} to {me.Ap}");
            else if (action.Refusal is null)
            {
                if (!_pressed.TryGetValue(key, out var where)) _pressed[key] = where = new();
                where.Add($"{me.Name}, {action.Name} of {many}");
            }
            if (_intent.Mode != Mode.Move) await Press(Key.Escape);
            if (right && me.Stance != stance && _referee.View.Active == me) { await Press(key); await Ours(); }
        }
        Check($"every number does its own thing for {me.Name}, with {many} on the bar", true);
    }

    private void Check(string what, bool held, string detail = "")
    {
        _step++;
        if (!held) _failed++;
        // Kept to the end: printing one line costs a tenth of a second, which a measurement would take for the game's.
        _said.Add($"hand: {(held ? "ok    " : "FAILED")} {what} {(held ? "" : detail)}");
    }

    /// <summary>For the scenario "round": a grenade past a corner, at somebody he can only reach leaning out.</summary>
    private async Task RoundTheCorner()
    {
        if (_referee.View.Active is not { Grenades: > 0 } thrower || Scenarios.Round(_referee.Battle) is not { } hidden) return;
        var feet = _cast.Of(thrower.Id)!.Feet;
        var body = _cast.Of(thrower.Id)!.Figure;
        var there = _referee.View.Field.Stand(hidden.Place).ToVector();
        if (!OS.GetCmdlineUserArgs().Contains("--focus")) _camera.Set(new Vector2(Mathf.Lerp(feet.X, there.X, 0.4f), Mathf.Lerp(feet.Z, there.Z, 0.4f)), Bearings.From(feet, there) + 70f, 42f, 8f + feet.DistanceTo(there) * 0.8f);
        await Press(Key.G);
        await Frames(90);
        var at = OnScreen(hidden.Place);
        await Move(at);
        await Frames(120);
        var order = _intent.Cursor is { } c ? _intent.ThrowAt(c) : null;
        var arc = order is null ? null : _referee.View.Plan(order).Throw;
        Check("he leans out while the grenade is in his hand, and it is said", arc is { Leans: true } && body.LeanedOut && _hud.State.Blast is { Leaning: true, Refusal: null }, $"{hidden.Place} {order} {arc} {body.LeanedOut} {at}");
        GD.Print($"hand: {_stage.NameOf(thrower.Id)} at {feet} throws from {arc?.From}, {arc?.Peak} m high, at {there}");
        await Picture();
        await Click(at);
        for (var i = 1; i <= 12; i++)
        {
            await Frames(4);
            _pictures.Save(this, Path.Combine(_folder, $"round-{i:00}.png"), "");
        }
        await Frames(20);
        await Ours();
        Check("it left his hand where that was shown", arc is not null && _referee.Battle.Log.OfType<GrenadeThrown>().LastOrDefault(g => g.Soldier == thrower.Id) is { } g && (g.From, g.Peak, g.Leaning) == (arc.From, arc.Peak, true));
        await Frames(100);
        Check("and he is back in after it", !body.LeanedOut && body.Node.GlobalPosition.DistanceTo(_cast.Of(thrower.Id)!.Feet) < 0.4f);
        await Picture();
    }

    /// <summary>For --hand-test --pistol-watch: what he lies in wait with is said before, is in the price, and is what he then has in his hands, whatever he held.</summary>
    private async Task PistolWatch()
    {
        ActionView On(string id) => _hud.State.Actions.First(a => a.Id == id);
        foreach (var (pistol, key, id, order) in new (bool, Key, string, Func<Soldier, Order>)[]
                 {
                     (true, Key.Key4, "overwatch", me => new OverwatchOrder(me.Facing, Intent.FirstArc, true)), (true, Key.Key5, "ambush", me => new ArmAmbushOrder(me.Facing, Intent.FirstArc, true)),
                     (false, Key.Key4, "overwatch", me => new OverwatchOrder(me.Facing, Intent.FirstArc, false)),
                 })
        {
            Soldier me;
            for (var i = 0; ; i++)
            {
                await Ours();
                me = _referee.View.Active!;
                // The rifle is tried with one who has the pistol in his hands from the turn before.
                if (me.Sidearm is not null && _referee.View.Plan(order(me)).Allowed && (pistol || ReferenceEquals(me.Weapon, me.Sidearm))) break;
                if (i > 12) { Check($"somebody could try {id}", false); return; }
                await Press(Key.Backspace);
                await Frames(30);
            }
            var plan = _referee.View.Plan(order(me));
            GD.Print($"hand: {me.Name} with {me.Weapon.Name} in hand, {_intent.Targets().Count} in view");
            if (pistol)
            {
                Check("until the pistol is chosen it is with the rifle", On(id).Name is "Overwatch" or "Ambush", On(id).Name);
                await Press(Key.P);
                await Frames(6);
                Check("P is taken with nobody in view as well", _intent.Pistol && _hud.State.Range?.What.StartsWith("Pistol") == true, $"{_intent.Mode} {_intent.Selected} {_hud.State.Range?.What}");
                await Film($"pistol-chosen-{id}");
            }
            Check("the bar says with what, and the rules' price", On(id).Name.EndsWith(", pistol") == pistol && On(id).Cost == plan.Cost, $"{On(id).Name} {On(id).Cost}, {plan.Cost}");
            await Press(key);
            await Move(new Vector2(900f, 330f));
            await Frames(40);
            Check("the ground shows the range of that weapon", _hud.State.Range is { } r && r.What.StartsWith("Pistol") == pistol && r.What.Contains("deadly") == (pistol && plan.BankAfter >= me.Stats.Costs.Shot(me.Sidearm!.Modes[^1].Ap)), $"{_hud.State.Range?.What}");
            Check("and the points say what he keeps", _hud.State.Preview is { } p && p.Spend == plan.Cost, $"{_hud.State.Preview}");
            await Picture();
            await Click(new Vector2(900f, 330f));
            for (var i = 0; i < 120 && me.Held is null; i++) await Frames(1);
            await Told();
            await Frames(20);
            Check($"he holds it with the {(pistol ? "pistol" : "rifle")}", me.Held is not null && ReferenceEquals(me.Weapon, pistol ? me.Sidearm : me.Main) && _hud.State.Squad.First(s => s.Name == me.Name).WithPistol == pistol, $"{me.Held} {me.Weapon.Name}, on his tag {_hud.State.Squad.First(s => s.Name == me.Name).WithPistol}");
            await Picture();
        }
    }

    /// <summary>For the scenarios "knife", "silenced" and "gas": what is said of it beforehand is what the rules plan, and then it is done.</summary>
    private async Task Quietly()
    {
        await Ours();
        var battle = _referee.Battle;
        if (_referee.View.Active is not { } me) return;
        if (OS.GetCmdlineUserArgs().Contains("--pistol-watch")) { await PistolWatch(); return; }
        if (!OS.GetCmdlineUserArgs().Contains("knife") && battle.Plan(new FireOrder(_intent.Targets().FirstOrDefault(-1), "Aimed", true)) is { Allowed: true, Shot.Unsuspecting: true })
        {
            await Press(Key.P);
            await Frames(10);
            var plan = battle.Plan(new FireOrder(_intent.Target ?? -1, "Aimed", true));
            Check("P takes the pistol, aimed, and says what the rules say", _hud.State.Target is { Heard: > 0 } t && t.Cost == plan.Cost && Math.Abs(t.Chance - plan.Shot!.Chance) < 0.001 && t.Drops is not null == plan.Shot.Unsuspecting, $"{_hud.State.Target}");
            await Picture();
            await Press(Key.P);
            Check("again it is a quicker shot", _intent is { Pistol: true, FireMode.Name: "Standard" }, $"{_intent.FireMode?.Name}");
            await Press(Key.P); await Press(Key.P);
            var (rounds, rifle, seen) = (me.LoadedIn(me.Sidearm!), me.LoadedIn(me.Main), _referee.View.LogLength);
            await Press(Key.Space);
            await Frames(20);
            await Ours();
            Check("space fires the pistol and not the rifle", me.LoadedIn(me.Sidearm!) == rounds - 1 && me.LoadedIn(me.Main) == rifle, $"{me.LoadedIn(me.Sidearm!)} of {rounds}, {me.LoadedIn(me.Main)} of {rifle}");
            await Picture();
            if (_referee.View.Active == me && _intent.Targets().FirstOrDefault(-1) is var next and >= 0)
            {
                await Press(Key.Key2);
                await Frames(6);
                Check("2 is the rifle again, whatever he holds", _hud.State.Target is null || _hud.State.Target.Cost == battle.Plan(new FireOrder(_intent.Target ?? next, "Standard", false)).Cost, $"{_hud.State.Target}");
                await Press(Key.Escape);
            }
        }
        if (OS.GetCmdlineUserArgs().Contains("--film-knife")) { await Strokes(); return; }
        await Ours();
        me = _referee.View.Active!;
        if (_intent.KnifeTargets().Count > 0)
        {
            await Press(Key.K);
            await Frames(10);
            Check("K takes the knife and says how it stands", _intent.Mode == Mode.Knife && _hud.State.Knife is { Spots.Count: > 0 } or { Refusal: not null }, $"{_intent.Mode} {_hud.State.Knife}");
            await Picture();
            if (_hud.State.Knife is { Refusal: null, Walk: { } walk } && _intent.Target is { } prey)
            {
                var had = me.Ap;
                await Press(Key.Space);
                await Frames(20);
                await Ours();
                if (_referee.View.Active == me && _referee.View.Contacts.Any(c => c.Subject == prey && c.InView)) Check("he goes there for it and has it in his hand still", _intent.Mode == Mode.Knife || _intent.KnifeTargets().Count == 0, $"{_intent.Mode}, {had} - {walk} is {me.Ap}");
                await Picture();
            }
            if (_intent.Mode == Mode.Knife && _hud.State.Knife is { Refusal: null, Walk: null } now && _intent.Target is { } man)
            {
                var strokes = battle.Log.OfType<Knifed>().Count();
                await Press(Key.Space);
                await Frames(20);
                await Ours();
                var stroke = battle.Log.OfType<Knifed>().Skip(strokes).FirstOrDefault();
                Check("space uses it, and what was sure is so", stroke is not null && stroke.Soldier == man && (!now.Sure || stroke.Down), $"{stroke}, told {now.Chance}");
                await Picture();
            }
            else if (_intent.Mode != Mode.Move) await Press(Key.Escape);
        }
        await Ours();
        me = _referee.View.Active!;
        if (me is not { Gases: > 0, Ap: >= 30 } || Scenarios.Roomful(battle) is not { } room) return;
        var feet = _cast.Of(me.Id)!.Feet;
        var middle = battle.Field.Stand(room.Place).ToVector();
        _camera.Set(new Vector2((feet.X + middle.X) / 2, (feet.Z + middle.Z) / 2));
        await Press(Key.N);
        await Frames(90);
        await Move(OnScreen(room.Place));
        await Frames(10);
        var gas = _intent.Cursor is { } c ? battle.Plan(_intent.ThrowAt(c)).Gas : null;
        Check("N takes the gas, and who breathes it is said", gas is not null && _hud.State.Gas is { } g && g.Inside.Count == gas.Inside.Count, $"{_hud.State.Gas}, cursor {_intent.Hover} for {room.Place}, at {OnScreen(room.Place)}, over {_hud.UnderCursor}, {(_intent.Cursor is { } k ? battle.Plan(_intent.ThrowAt(k)).Refusal : "")}, {_intent.Mode} {_intent.Selected}");
        await Picture();
        if (_hud.State.Gas is not { Refusal: null }) return;
        await Click(OnScreen(room.Place));
        await Frames(20);
        await Ours();
        Check("a click throws it and it hangs there", me.Gases == 0 && _referee.View.Gas.Count > 0, $"{me.Gases} left, {_referee.View.Gas.Count} hang");
        await Picture();
    }

    /// <summary>With <c>--shot-when</c>: nothing but the end of each turn until the moment comes, and then the picture ends the run.</summary>
    /// <summary>For <c>--film-knife</c>: whoever can get at somebody with the knife does it, turn after turn, until it is done; and what came of each stroke.</summary>
    private async Task Strokes()
    {
        var battle = _referee.Battle;
        for (int turn = 0, struck = 0; turn < 40 && struck < 3 && battle.Phase != Phase.Over; turn++)
        {
            await Ours();
            if (_referee.View.Active is not { } me) break;
            for (var go = 0; go < 4 && _referee.View.Active == me && _intent.KnifeTargets().Count > 0; go++)
            {
                if (_intent.Mode != Mode.Knife) await Press(Key.K);
                await Frames(10);
                if (_hud.State.Knife is not { Refusal: null } now || _intent.Target is not { } prey) { GD.Print($"stroke: turn {turn}, {me.Id} cannot: {_hud.State.Knife?.Refusal ?? "nobody"}"); break; }
                var (before, had) = (battle.Log.OfType<Knifed>().Count(), me.Ap);
                await Press(Key.Space);
                await Frames(4);
                var shown = _cast.Of(me.Id)?.Figure.TakesOne == true;
                for (var i = 0; i < 40 && !shown; i++) { await Frames(1); shown = _cast.Of(me.Id)?.Figure.TakesOne == true; }
                await Ours();
                if (battle.Log.OfType<Knifed>().Skip(before).FirstOrDefault() is { } stroke)
                {
                    struck++;
                    GD.Print($"stroke: turn {turn}, {me.Id} at {stroke.Soldier}, told {now.Chance:0.00}, down {stroke.Down}, struggled {stroke.Struggled}, SHOWN {shown}");
                    break;
                }
                GD.Print($"stroke: turn {turn}, {me.Id} goes for {prey}, {had} points, {me.Ap} left");
                if (had == me.Ap) break;
            }
            await Ours();
            if (_intent.Mode != Mode.Move) await Press(Key.Escape);
            await Press(Key.Backspace);
            await Frames(20);
        }
    }

    private async Task Pass()
    {
        for (var turn = 0; turn < 60 && _referee.Battle.Phase != Phase.Over; turn++)
        {
            for (var i = 0; i < 150 || _pictures.Waiting; i++) await Frames(1);
            await Ours();
            await Press(Key.Backspace);
            await Frames(20);
        }
    }

    /// <summary>The other screen in the middle of a turn and back again, as from the options page: the order in hand stays, and the button is where it is drawn.</summary>
    private async Task Looks()
    {
        await Ours();
        var (was, mode, end) = (HudStyle.Slate, _intent.Mode, _hud.PlaceOf("end"));
        _hud.Ranging = true;
        await Frames(6);
        var before = _hud.State.Range?.Bands[0].Item1;
        _hud.RaiseOption("screen", was ? 0 : 1);
        await Frames(12);
        Check("the legend has the colours of the ground on it", before is not null && _hud.State.Range?.Bands[0].Item1 is { } now && now == Fx.Marks.ShotGood && now != before, $"{before} {_hud.State.Range?.Bands[0].Item1}");
        var there = _hud.PlaceOf("end");
        Check("the other screen comes up while playing", HudStyle.Slate != was && there.DistanceTo(end) > 8 && _intent.Mode == mode, $"{HudStyle.Slate} {end} {there} {_intent.Mode}");
        await Picture();
        _hud.RaiseOption("screen", was ? 1 : 0);
        _hud.Ranging = false;
        await Frames(12);
        Check("and goes again", HudStyle.Slate == was && _hud.PlaceOf("end").DistanceTo(end) < 1, $"{end} {_hud.PlaceOf("end")}");
    }

    private async Task Picture()
    {
        // Saving one takes a tenth of a second, which would be all that a measurement saw.
        if (OS.GetCmdlineUserArgs().Contains("--measure")) return;
        await Frames(2);
        _pictures.Save(this, Path.Combine(_folder, $"hand-{_step:00}.png"), "");
    }

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Marked();
        }
    }

    /// <summary>Until an order is wanted, answering reactions with the space bar on the way.</summary>
    private async Task Ours()
    {
        await Frames(3);
        for (var i = 0; i < 6000 && !_intent.Open; i++)
        {
            if (_referee.Battle.Phase == Phase.Over && !_referee.Busy)
            {
                if (_mayEnd) return;
                throw new InvalidOperationException($"the raid was over in round {_referee.Battle.Round}, before this test had done its work: it needs another seed");
            }
            if (_intent.Offer is { } offer)
            {
                await Frames(40);
                await Picture();
                if (OS.GetCmdlineUserArgs().Contains("--keys-test")) await Weighed();
                await Press(Key.Space);
                await Frames(3);
                Check("space answers a reaction", _intent.Offer != offer);
            }
            await Frames(1);
        }
        if (!_intent.Open) throw new TimeoutException("no order was ever asked for");
        // A hand points when the picture stands still.
        for (var began = Time.GetTicksMsec(); _camera.Gliding && Time.GetTicksMsec() - began < 3000;) await Frames(1);
        await Frames(12);
        Healths();
        Shots();
        Strangers();
    }

    /// <summary>What has to be tried has been, and only turns are played on.</summary>
    private bool _mayEnd;

    private Exchange? _marked;
    private int _ticks, _winds;

    /// <summary>A shot is marked at whoever fired only when he is seen; of somebody unseen one of eight winds is all that may be told. Said only when it is wrong.</summary>
    private void Marked()
    {
        if (_hud.ShotShown is not { } e || e == _marked) return;
        _marked = e;
        if (e.Shooter != "Somebody unseen") { _ticks++; return; }
        _winds++;
        if (e.ShooterAt is not null || e.CameFrom is not { } wind || Mathf.PosMod(wind, 45f) > 0.01f) Check("of a shot from somebody unseen only the wind is told", false, $"{e.ShooterAt} {e.CameFrom}");
        // A round that hit nothing ends in the air on the true line: a mark there would lead back to him.
        if (e.TargetAt is { } at && _referee.Battle.Log.OfType<ShotFired>().Any(s => s.Struck == Struck.Nothing && s.End.ToVector().DistanceTo(at) < 0.3f)) Check("nothing is marked where a round from somebody unseen ends in the air", false, $"{at}");
    }

    private int _bars, _greys, _used;

    /// <summary>
    /// Everybody in sight shows what he has left, and nobody else anything but what he had when last seen: never less than that, since what he lost
    /// unseen is nobody's to know. Said only when it is wrong.
    /// </summary>
    private void Healths()
    {
        double Share(int id) => _referee.Battle.Everyone[id] is var him ? Math.Clamp((double)him.HitPoints / him.Stats.HitPoints, 0.05, 1) : 0;
        foreach (var c in _stage.Contacts.Where(c => c.InView))
        {
            var shown = _hud.State.Enemies.FirstOrDefault(e => e.Id == $"{c.Subject}")?.Health;
            if (shown is not { } bar || Math.Abs(bar - Share(c.Subject)) > 0.001) Check($"the bar of {_stage.NameOf(c.Subject)} in sight is what he has left", false, $"{shown} {Share(c.Subject)}");
            else _bars++;
        }
        foreach (var m in _hud.State.Markers.Where(m => m.Health is not null))
        {
            var id = int.Parse(m.Id.Split('-')[1]);
            if (m.News != "seen" || m.Health < Share(id) - 0.001) Check($"the bar of {m.Label} out of sight is what was seen", false, $"{m.News} {m.Health} {Share(id)}");
            else _greys++;
        }
    }

    /// <summary>Nothing on the screen says which way somebody looks who is not made out, or who was seen earlier and not now.</summary>
    private void Strangers()
    {
        if (_hud.State.Hover is not { } hex) return;
        foreach (var id in hex.Watchers)
            if (!_stage.Contacts.Any(c => $"{c.Subject}" == id && c.Identified && (c.InView || c is { How: LearnedBy.Sight, RoundsOld: 0 }))) Check($"who is said to see him there is made out and in sight", false, id);
            else _watchers++;
        if (hex.Perhaps.Any(p => p.Words.StartsWith("Somebody"))) _somebodies++;
        if (hex.Perhaps.Any(p => p.Words.Contains("still looks"))) _earlier++;
    }

    private int _watchers, _somebodies, _earlier;

    /// <summary>Whoever of ours has had his shot out of turn is told so, and nobody else. By the log, and not by what the picture kept.</summary>
    private void Shots()
    {
        var most = _referee.Battle.Rules.Reactions.ShotsBetweenTurns;
        foreach (var own in _stage.Own.Where(o => o.InPlay && _hud.State.Squad.Any(s => s.Id == $"{o.Id}")))
        {
            var had = _referee.Battle.Log.Reverse().TakeWhile(e => e is not TurnBegan t || t.Soldier != own.Id).Count(e => e is Reacted { Action: ReactionAction.Fire } r && r.Soldier == own.Id);
            var used = most > 0 && had >= most && _stage.Active != own.Id;
            var told = _hud.State.Squad.First(s => s.Id == $"{own.Id}").ShotOut;
            if (used != told) Check($"{own.Name}'s shot out of turn is told as it is", false, $"{had} of {most}, told {told}");
            else if (told) _used++;
        }
    }

    /// <summary>Not where one of ours or his tag is in the way.</summary>
    private bool Clear(Hex hex) => new Rect2(Vector2.Zero, _hud.Screen).HasPoint(OnScreen(hex)) && !_hud.Covers(OnScreen(hex)) && _stage.Own.All(o => _camera.Lens.UnprojectPosition(_cast.Of(o.Id)!.Feet) is var at && Math.Abs(at.X - OnScreen(hex).X) > 70f | OnScreen(hex).Y > at.Y + 25f | OnScreen(hex).Y < at.Y - 130f);

    private Vector2 OnScreen(Hex hex) => _camera.Lens.UnprojectPosition(_referee.View.Field.Stand(hex).ToVector());

    private void Button(Key key, bool down) => GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down });

    private async Task Press(Key key)
    {
        GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true });
        await Frames(2);
        GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false });
        await Frames(2);
    }

    private async Task Move(Vector2 to)
    {
        // In pixels of the window, as a real mouse is told: at any size but 1600 by 900 the layout is stretched.
        var stretch = GetViewport().GetFinalTransform();
        GetViewport().PushInput(new InputEventMouseMotion { Position = stretch * to, GlobalPosition = stretch * to, Relative = stretch.BasisXform(to - _at) });
        _at = to;
        _hud.PointAt(to);
        await Frames(3);
    }

    private async Task Click(Vector2 at)
    {
        await Move(at);
        Button(MouseButton.Left, true);
        await Frames(2);
        Button(MouseButton.Left, false);
        await Frames(2);
    }

    private async Task Right(Vector2 at)
    {
        await Move(at);
        Button(MouseButton.Right, true);
        await Frames(2);
        Button(MouseButton.Right, false);
        await Frames(3);
    }

    private async Task Drag(Vector2 from, Vector2 to)
    {
        await Move(from);
        Button(MouseButton.Right, true);
        for (var i = 1; i <= 6; i++) await Move(from.Lerp(to, i / 6f));
        Button(MouseButton.Right, false);
        await Frames(4);
    }

    private void Button(MouseButton button, bool down)
        => GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = button, Pressed = down, Position = GetViewport().GetFinalTransform() * _at, GlobalPosition = GetViewport().GetFinalTransform() * _at });
}
