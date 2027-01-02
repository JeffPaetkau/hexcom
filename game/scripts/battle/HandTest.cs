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

    /// <summary>By which way in the squad comes, for the bot that decides in its place.</summary>
    public Func<string?>? Way { get; init; }

    public Func<SiteView>? Place { get; init; }

    /// <summary>Somebody outside plays, by words in this folder.</summary>
    public string? LedFrom { get; init; }

    /// <summary>The ways out, drawn at once, and whether the middle of a hex lies in what is drawn for one.</summary>
    public Func<System.Collections.Generic.IEnumerable<Action>> PaintWays { get; init; } = () => [];
    public Func<string, Hex, bool> InWayOut { get; init; } = (_, _) => false;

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
            if (LedFrom is { } folder)
            {
                await Lead(folder);
                _step++;
                goto Done;
            }
            // Asked, or at the end: what the rest of this would answer or shut is what is to be looked at.
            if (_hud.PageOpen)
            {
                Check("the briefing is up", true);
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
                Check($"the squad starts where it was told, {way}", starts.Count > 0 && _stage.Own.All(o => _cast.Of(o.Id) is { } a && starts.Min(p => p.DistanceTo(new Vector2(a.Feet.X, a.Feet.Z))) < 2f));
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

            if (OS.GetCmdlineUserArgs().Contains("--point-test"))
            {
                await Pointing();
                goto Done;
            }

            if (OS.GetCmdlineUserArgs().Contains("--exit-test"))
            {
                await Exits();
                goto Done;
            }

            if (OS.GetCmdlineUserArgs().Contains("--stance-test"))
            {
                await Stances();
                goto Done;
            }

            if (OS.GetCmdlineUserArgs().Contains("--camera-test"))
            {
                await ByCamera();
                goto Done;
            }

            if (OS.GetCmdlineUserArgs().Contains("--cut-test"))
            {
                await Cuts();
                goto Done;
            }

            await OurTurn();
            if (!OS.GetCmdlineUserArgs().Contains("--turn-only")) await WholeRaid();
        }
        catch (Exception e)
        {
            _failed++;
            GD.Print($"hand: FAILED with {e}");
        }
        Done:
        foreach (var line in _said) GD.Print(line);
        GD.Print($"hand: {_bars} bars in sight and {_greys} grey ones were right, {_used} times a reaction was told as used");
        GD.Print($"hand: {_ticks} shots marked at whoever fired, {_winds} by the wind alone");
        GD.Print($"hand: {_watchers} said to see him there, {_earlier} times one seen earlier, {_somebodies} times somebody not made out");
        GD.Print($"hand: {_step} steps, {_failed} failed");
        // A test that did nothing has tested nothing.
        _leave(_failed > 0 || _step == 0 && !OS.GetCmdlineUserArgs().Contains("--film-knife") ? 4 : 0);
    }

    private readonly System.Collections.Generic.List<string> _said = new();

    /// <summary>Written out here and not asked of the bar: what the README promises.</summary>
    private static Key KeyFor(ActionKind kind) => kind switch
    {
        ActionKind.SnapShot => Key.Key1, ActionKind.StandardShot => Key.Key2, ActionKind.AimedShot or ActionKind.Burst => Key.Key3, ActionKind.Overwatch => Key.Key4,
        ActionKind.Ambush => Key.Key5, ActionKind.Grenade => Key.Key6, ActionKind.Smoke => Key.Key7, ActionKind.Reload or ActionKind.Cool => Key.Key8,
        ActionKind.Crouch or ActionKind.Stand => Key.Key9, ActionKind.CallIn => Key.Key0,
        ActionKind.Pistol => Key.P, ActionKind.Knife => Key.K, ActionKind.Gas => Key.N, _ => Key.None,
    };

    private void Check(string what, bool held, string detail = "")
    {
        _step++;
        if (!held) _failed++;
        // Kept to the end: printing one line costs a tenth of a second, which a measurement would take for the game's.
        var line = $"hand: {(held ? "ok    " : "FAILED")} {what} {(held ? "" : detail)}";
        if (OS.GetCmdlineUserArgs().Contains("--measure")) _said.Add(line);
        else GD.Print(line);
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
            var stood = _camera.Stand;
            await Press(Key.P);
            await Frames(10);
            await Still();
            bool In(Vector3 at) => new Rect2(Vector2.Zero, _hud.Screen).HasPoint(_camera.Lens.UnprojectPosition(at)) && !_hud.Covers(_camera.Lens.UnprojectPosition(at));
            var (own, his) = (_cast.Of(me.Id)!.Chest, _cast.Of(_intent.Target ?? -1)?.Chest ?? default);
            Check("aiming has both in the picture, the other higher up", In(own) && In(his) && _camera.Lens.UnprojectPosition(his).Y < _camera.Lens.UnprojectPosition(own).Y, $"{_camera.Lens.UnprojectPosition(own)}, {_camera.Lens.UnprojectPosition(his)}");
            await Press(Key.Escape);
            await Frames(10);
            await Still();
            var back = _camera.Stand;
            Check("Esc takes the camera back to where it was", back.Focus.DistanceTo(stood.Focus) < 0.2f && Mathf.Abs(Mathf.AngleDifference(back.Yaw, stood.Yaw)) < 0.01f && Mathf.Abs(back.Distance - stood.Distance) < 0.2f, $"{stood} then {back}");
            await Press(Key.P);
            await Frames(10);
            await Still();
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
        // While one of ours walks the next order is open already; a test that looks at what came of it waits until he is there.
        for (var i = 0; i < 6000 && !(_intent.Open && (_early || _playback is { Idle: true, Strolling: false })); i++)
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
                if (_weighed++ == 0) await Weighed();
                // A press within the first 0.3 s was meant for what was there before the question, and is let go; frames without a picture are shorter than that.
                for (var asked = Time.GetTicksMsec(); Time.GetTicksMsec() - asked < 350;) await Frames(1);
                await Press(Key.Space);
                await Frames(3);
                Check("space answers a reaction", _intent.Offer != offer);
            }
            await Frames(1);
        }
        if (!_intent.Open) throw new TimeoutException("no order was ever asked for");
        // A hand points when the picture stands still.
        await Still();
        await Frames(12);
        Healths();
        Shots();
        Strangers();
    }

    /// <summary>What has to be tried has been, and only turns are played on.</summary>
    private bool _mayEnd;

    /// <summary>How often he was asked; the first time the keys of the question are tried.</summary>
    private int _weighed;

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
            var had = _referee.Battle.Log.Reverse().TakeWhile(e => e is not SideTurnBegan { Side: Rules.Side.Player }).Count(e => e is Reacted { Action: ReactionAction.Fire } r && r.Soldier == own.Id);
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

    private void Button(MouseButton button, bool down)
        => GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = button, Pressed = down, Position = GetViewport().GetFinalTransform() * _at, GlobalPosition = GetViewport().GetFinalTransform() * _at });

    private static float Flat(Vector3 v) => new Vector2(v.X, v.Z).Length();

    /// <summary>Until he can be told again.</summary>
    private async Task Told() { await Frames(3); await Ours(); }

    private async Task Film(string name)
    {
        await Frames(1);
        _pictures.Save(this, Path.Combine(_folder, $"step-{name}.png"), "");
    }

    /// <summary>By the clock on the wall: without a screen the game's own runs ahead of it, and a tap is measured by the wall's.</summary>
    private async Task Really(ulong ms)
    {
        for (var from = Time.GetTicksMsec(); Time.GetTicksMsec() - from < ms;) await Frames(1);
    }

    /// <summary>A question: Tab goes through the answers as if they were pointed at, and the last of them is given by Space.</summary>
    private async Task Weighed()
    {
        var all = _hud.State.Reaction!.Options.Count(o => o.Refusal is null) + 1;
        var seen = new System.Collections.Generic.List<string>();
        for (var i = 0; i < all; i++)
        {
            await Press(Key.Tab);
            if (_hud.ReactionHot is { } hot) seen.Add(hot);
        }
        await Press(Key.Tab);
        await Film("question");
        var (meant, given) = (_hud.ReactionHot, "nothing");
        void Heard(string? id) => given = id ?? "hold";
        _hud.ReactionAnswered += Heard;
        await Press(Key.Space);
        _hud.ReactionAnswered -= Heard;
        Check($"Tab goes through the {all} answers and Space gives the one that is lit", seen.Distinct().Count() == all && given == meant, $"{string.Join(" ", seen)}; {meant}, given {given}");
    }
}
