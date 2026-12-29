using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace Hexcom.Game.Interface;

/// <summary>
/// The interface on its own, over a mock-up of an outpost at dusk, in one made-up moment after another.
/// </summary>
/// <remarks>
/// <code>
/// godot --path game --windowed --position 7700,760 res://scenes/HudDemo.tscn -- --shot out.png --state aiming --size 1920x1080
/// godot ... -- --all folder --size 3840x2160
/// </code>
/// Without a capture it runs live: PageUp and PageDown go through the moments, and what the interface asks for is printed.
/// </remarks>
public partial class HudDemo : Node3D
{
    private readonly Dictionary<string, Vector3> _heads = new();
    private readonly Dictionary<string, List<Node3D>> _figures = new();

    /// <summary>Noon on pale ground, to see whether everything still reads.</summary>
    private static bool Bright => Array.IndexOf(OS.GetCmdlineUserArgs(), "--bright") >= 0;
    private BattleHud _hud = null!;
    private Camera3D _camera = null!;
    private readonly Queue<string> _left = new();
    private string _state = "orders";
    private string? _folder, _file;
    private int _frames;
    private HudState _shown = new();

    private static readonly string[] Moments =
    {
        "all", "tires", "tired", "gas-door", "frag-door", "smoke-door", "door-refused", "fall-1", "fall-2", "fall-3", "fall-4", "fall-ours", "unknown-acts", "four", "four-down", "four-grow", "step", "step-seen", "step-asks", "step-none", "orders", "hover", "hover-far", "aiming", "aiming-refused", "refused", "overwatch", "behind", "reaction", "surprise", "others", "ten", "ten-more",
        "contact", "alarm", "round", "bunched", "few", "controls", "core-other", "door", "shot-past", "fired-far", "quiet-bar", "knife", "knife-walk", "knife-stares", "knife-refused", "pistol", "pistol-startled", "pistol-fight", "gas", "gas-ours", "gas-refused", "hover-perhaps", "hover-full", "hover-safe", "danger", "danger-aiming", "aiming-blocked", "blast-ago", "smoke-ago", "burst", "blast", "blast-ours", "blast-nobody", "blast-refused", "smoke", "smoke-nobody", "smoke-refused", "shot-pending", "shot-hit", "shot-miss", "shot-down", "shot-unseen", "hits", "log", "core", "briefing", "briefing-alike", "briefing-pad", "briefing-late", "hover-near", "pause", "options", "credits", "debrief", "account", "account-end", "lost", "tip", "tip-alarm", "tip-reaction",
    };

    public override void _Ready()
    {
        var given = OS.GetCmdlineUserArgs();
        if (Array.IndexOf(given, "--icons") is >= 0 and var n && n + 1 < given.Length)
        {
            HudIcons.Sheet().SavePng(given[n + 1]);
            SetProcess(false);
            GetTree().Quit();
            return;
        }
        var args = OS.GetCmdlineUserArgs();
        string? Value(string flag) { var at = Array.IndexOf(args, flag); return at >= 0 && at + 1 < args.Length ? args[at + 1] : null; }

        _file = Value("--shot");
        _folder = Value("--all");
        _state = Value("--state") ?? "orders";
        if (_file is not null || _folder is not null)
        {
            var window = GetWindow();
            window.Mode = Window.ModeEnum.Windowed;
            window.Borderless = true;
            window.Unfocusable = true;
            if (Value("--size") is { } size && size.Split('x') is { Length: 2 } wh)
                window.Size = new Vector2I(int.Parse(wh[0], CultureInfo.InvariantCulture), int.Parse(wh[1], CultureInfo.InvariantCulture));
            window.Position = new Vector2I(7700, 760);
        }
        if (_folder is not null)
        {
            foreach (var moment in (Value("--only")?.Split(',') ?? Moments)) _left.Enqueue(moment);
            _state = _left.Dequeue();
        }

        if (Array.IndexOf(args, "--probe") >= 0)
        {
            _probe = Presses();
            var window = GetWindow();
            window.Unfocusable = true;
        }

        BuildPlace();
        BuildPeople();

        _hud = new BattleHud { Locate = id => _heads.TryGetValue(_bunched.ContainsKey(id) ? "reyes" : id, out var at) ? at + _away + _bunched.GetValueOrDefault(id) : null, StandIns = true };
        AddChild(_hud);
        _hud.Options = new[]
        {
            new OptionView("speed", "Battle speed", OptionKind.Choice, 1, new[] { "Slow", "Normal", "Fast", "Fastest" }),
            new OptionView("follow", "Camera follows the action", OptionKind.Toggle, 1),
            new OptionView("edge", "Move the view at the screen’s edge", OptionKind.Toggle, 0),
            new OptionView("reach", "Show how far he can go", OptionKind.Choice, 0, new[] { "Outline", "Hexes", "Path only" }),
            new OptionView("master", "Volume", OptionKind.Slider, 0.8f),
            new OptionView("effects", "Effects", OptionKind.Slider, 0.9f),
            new OptionView("music", "Music", OptionKind.Slider, 0.5f),
            new OptionView("interface", "Interface", OptionKind.Slider, 0.6f),
            new OptionView("fullscreen", "Full screen", OptionKind.Toggle, 1),
        };
        Listen();
        Enter(_state);
    }

    public override void _Process(double delta)
    {
        if (_probe is not null) { Probe(); return; }
        if (_file is null && _folder is null) return;
        _frames++;
        if (_frames == 3 && _state == "briefing-pad") _hud.PointAt(_hud.PlaceOf("way:rear"));
        if (_frames == 5) _hud.Settle();
        var then = _frames == 6 ? _after : null;
        then?.Invoke();
        if (_frames < 9) return;

        var path = _file ?? System.IO.Path.Combine(_folder!, _state + ".png");
        var image = GetViewport().GetTexture().GetImage();
        var error = image.SavePng(path);
        GD.Print($"{error}: {image.GetWidth()}x{image.GetHeight()} {path}");
        if (_left.TryDequeue(out var next)) { _frames = 0; Enter(_state = next); return; }
        GetTree().Quit(error == Error.Ok ? 0 : 1);
    }

    private string _seen = "";

    /// <summary>The corners of the lit door in the front of the main building.</summary>
    private static readonly Vector3[] _door = (from x in new[] { 3.1f, 4.9f } from y in new[] { 0f, 2.6f } from z in new[] { -12.5f, -12.4f } select new Vector3(x, y, z)).ToArray();

    /// <summary>The others of the squad this far from the man whose turn it is, for the tags to sort out.</summary>
    private readonly Dictionary<string, Vector3> _bunched = new();

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton b) _seen += $"{b.ButtonIndex} {(b.Pressed ? "down" : "up")}, ";
        if (@event is not InputEventKey { Pressed: true } key) return;
        var at = Array.IndexOf(Moments, _state);
        if (key.Keycode == Key.Pagedown) Enter(_state = Moments[(at + 1) % Moments.Length]);
        if (key.Keycode == Key.Pageup) Enter(_state = Moments[(at + Moments.Length - 1) % Moments.Length]);
    }

    // ---- The keys and clicks, pressed by themselves: what is asked for is printed against what was done

    private IEnumerator<(string What, Action Do)>? _probe;
    private int _wait;
    private ulong _began;
    private readonly List<double> _cost = new();

    private void Probe()
    {
        // A third of a second apart, because the interface refuses faster ones on purpose.
        if (_state == "ten") { _cost.Add(HudPart.Spent); HudPart.Spent = 0; }
        if (_wait-- > 0) return;
        _wait = 30;
        if (!_probe!.MoveNext()) { GetTree().Quit(); return; }
        GD.Print($"--- {_probe.Current.What}");
        _probe.Current.Do();
    }

    private IEnumerator<(string, Action)> Presses()
    {
        (string, Action) Key_(Key key, bool shift = false) => ($"key {(shift ? "shift " : "")}{key}", () =>
        {
            foreach (var down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down, ShiftPressed = shift });
        });
        (string, Action) Click(string what, Func<Vector2> at, MouseButton button = MouseButton.Left, Vector2 drag = default) => ($"{button} {what}", () =>
        {
            var spot = GetViewport().GetFinalTransform() * at();
            Input.ParseInputEvent(new InputEventMouseMotion { Position = spot, GlobalPosition = spot });
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = button, Pressed = true, Position = spot, GlobalPosition = spot });
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = button, Pressed = false, Position = spot + drag, GlobalPosition = spot + drag });
        });
        var screen = _hud.Screen;
        yield return ("ten enemies", () => Enter(_state = "ten"));
        yield return ("wait", () => { });
        yield return ("what a frame costs", () => { _cost.Sort(); GD.Print($"{_cost[_cost.Count / 2]:0.00} ms of our own drawing code a frame with ten enemies, the median"); Enter(_state = "orders"); });
        yield return Key_(Key.Space);
        yield return Key_(Key.Key4);
        yield return Key_(Key.Tab);
        yield return Key_(Key.Tab, true);
        yield return Key_(Key.Space);
        yield return Key_(Key.Escape);
        yield return Key_(Key.T);
        foreach (var key in new[] { Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5, Key.Key6, Key.Key7, Key.Key8, Key.Key9, Key.Key0, Key.X }) yield return Key_(key);
        yield return ("a door in reach", () => Enter("door"));
        yield return Key_(Key.X);
        yield return Key_(Key.Key6);
        yield return Key_(Key.Escape);
        yield return ("smoke in hand", () => Enter("smoke"));
        yield return Click("throw it", () => _hud.PlaceOf("throw"));
        yield return Key_(Key.Space);
        yield return Key_(Key.Escape);
        yield return ("orders", () => Enter("orders"));
        yield return Key_(Key.V);
        yield return Click("the ground, short", () => screen / 2, MouseButton.Right);
        yield return Key_(Key.Key2);
        yield return Click("the ground, dragged", () => screen / 2, MouseButton.Right, new Vector2(60, 0));
        yield return Click("fire on the target panel", () => _hud.PlaceOf("fire"));
        yield return Click("next on the target panel", () => _hud.PlaceOf("right"));
        yield return Key_(Key.Escape);
        yield return Click("third action", () => _hud.PlaceOf("standard"));
        yield return Key_(Key.Escape);
        yield return ("a tip", () => _hud.ShowTip("Tip", "A click here goes through to the ground."));
        yield return Click("through the tip", () => new Vector2(120, 110));
        yield return ("is the cursor on the interface", () => GD.Print(_hud.CursorOnInterface));
        yield return Click("the sentry", () => _camera.UnprojectPosition(_heads["gate1"]) + new Vector2(0, 12));
        yield return Click("bare ground", () => new Vector2(screen.X * 0.6f, screen.Y * 0.62f));
        yield return Key_(Key.Escape);
        yield return Key_(Key.Down);
        yield return Key_(Key.Down);
        yield return Key_(Key.Enter);
        yield return Key_(Key.Escape);
        yield return Key_(Key.Escape);
        yield return Key_(Key.Backspace);
        yield return ("a dangerous end of turn", () => Enter("danger"));
        yield return Click("its amber band", () => _hud.PlaceOf("end") - new Vector2(0, 34));
        yield return ("reaction comes", () => Enter("reaction"));
        yield return Key_(Key.Space);
        yield return ("reaction comes", () => Enter("reaction"));
        yield return Key_(Key.Key3);
        yield return ("reaction comes", () => Enter("reaction"));
        yield return Key_(Key.Key4);
        yield return ("reaction comes", () => Enter("reaction"));
        yield return Click("second option", () => _hud.PlaceOf("standard"));
        yield return ("briefing", () => Enter("briefing"));
        yield return Key_(Key.O);
        yield return Key_(Key.Escape);
        yield return Key_(Key.Space);
        yield return Click("end turn", () => _hud.PlaceOf("end"));
        yield return ("briefing", () => Enter("briefing"));
        yield return Key_(Key.Right);
        yield return Key_(Key.Right);
        yield return Click("easy", () => _hud.PlaceOf("c:difficulty0"));
        yield return Key_(Key.Down);
        yield return Key_(Key.Down);
        yield return Key_(Key.Down);
        yield return Key_(Key.Up);
        yield return Key_(Key.A);
        yield return Key_(Key.D);
        yield return Click("the row of the rear wall", () => _hud.PlaceOf("way:rear"));
        yield return Click("the gap on the map", () => _hud.PlaceOf("way:gap", true));
        yield return ("the same page again, with its pictures", () => { _hud.OpenBriefing(Brief() with { Way = "gate" }); GD.Print($"still {_hud.Way}"); });
        yield return Key_(Key.Tab);
        yield return Key_(Key.Space);
        yield return ("a tip for a thing", () => _hud.ShowTip("Tip", "Do it.", id: "move"));
        yield return ("another thing done", () => { _hud.HideTip("end"); GD.Print($"tip showing {_hud.TipShowing}"); });
        yield return ("the thing done", () => { _hud.HideTip("move"); GD.Print($"tip showing {_hud.TipShowing}"); });
        var shot = new Exchange("Ito", null, true, "Sentry", null, "Standard shot", "", ExchangeResult.Pending);
        yield return ("an exchange, and a banner with it", () => { _hud.ShowExchange(shot); _hud.Announce(new Banner("CONTACT")); });
        yield return ("its result", () => _hud.UpdateExchange(shot with { Result = "Missed", Outcome = ExchangeResult.Miss }));
        yield return ("another at once", () => _hud.ShowExchange(shot with { Shooter = "Voss" }));
        for (var i = 1; i <= 3; i++) yield return ($"pending, {i}", () => GD.Print($"showing {_hud.ExchangeDepth > 0}"));
        yield return ("its result", () => { _hud.UpdateExchange(shot with { Shooter = "Voss", Result = "Killed", Outcome = ExchangeResult.Down }); _began = Time.GetTicksMsec(); });
        for (var i = 0; i < 7; i++) yield return ("later", () => GD.Print($"after {(Time.GetTicksMsec() - _began) / 1000.0:0.0} s showing {_hud.ExchangeDepth > 0}"));
        yield return ("cleared", () => { _hud.ShowExchange(shot); _hud.ClearFeedback(); GD.Print($"showing {_hud.ExchangeDepth > 0}"); });
        void Up(MouseButton button, bool down) => Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = button, Pressed = down, Position = screen / 2, GlobalPosition = screen / 2 });
        foreach (var button in new[] { MouseButton.Left, MouseButton.Right, MouseButton.Middle })
        {
            yield return ($"{button} goes down on the ground", () => { _hud.CloseDebrief(); _seen = ""; Up(button, true); });
            yield return ("the debrief opens, and it comes up", () => { Enter("debrief"); Up(button, false); });
            yield return ("so the battle has seen", () => GD.Print(_seen));
            yield return ("pressed again on the page", () => { _seen = ""; Up(button, true); Up(button, false); });
            yield return ("the battle has seen", () => GD.Print(_seen));
        }
        yield return ("debrief", () => { _hud.CloseDebrief(); Enter("debrief"); GD.Print("space, R and enter at once"); foreach (var k in new[] { Key.Space, Key.R, Key.Enter }) Key_(k).Item2(); });
        yield return ("wait", () => { });
        yield return ("wait", () => { });
        yield return Key_(Key.Space);
        yield return ("still there", () => GD.Print(_hud.PageOpen));
        yield return Key_(Key.K);
        yield return ("the account is at", () => GD.Print(_hud.Scrolled));
        yield return Click("wheel over the account", () => screen / 2, MouseButton.WheelDown);
        yield return ("the account is at", () => GD.Print(_hud.Scrolled));
        yield return Click("wheel back", () => screen / 2, MouseButton.WheelUp);
        yield return ("the account is at", () => GD.Print(_hud.Scrolled));
        yield return Key_(Key.Pagedown);
        yield return ("the account is at", () => GD.Print(_hud.Scrolled));
        foreach (var (what, part, down) in new[] { ("take the bar", 0.05f, true), ("draw it to the middle", 0.5f, true), ("draw it to the end", 0.98f, true), ("let go", 0.98f, false), ("move away without it", 0.1f, false) })
        {
            yield return (what, () => Drag(part, down, what is "take the bar" or "let go"));
            yield return ("the account is at", () => GD.Print(_hud.Scrolled));
        }
        _hud.LetGo();

        void Drag(float part, bool down, bool button)
        {
            var bar = _hud.ScrollBar;
            var at = new Vector2(bar.GetCenter().X, bar.Position.Y + bar.Size.Y * part);
            var spot = GetViewport().GetFinalTransform() * at;
            // The real mouse is elsewhere, and the interface asks where it is every frame.
            _hud.PointAt(at);
            if (button) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = spot, GlobalPosition = spot });
        }
        yield return ("on the account", () => GD.Print(_hud.PlaceOf("back").X > 0));
        yield return Key_(Key.Escape);
        yield return Click("what they knew", () => _hud.PlaceOf("account"));
        yield return ("on the account", () => GD.Print(_hud.PlaceOf("back").X > 0));
        yield return Click("back", () => _hud.PlaceOf("back"));
        yield return ("on the account", () => GD.Print(_hud.PlaceOf("back").X > 0));
        var gone = () => { GD.Print("the scene goes"); RemoveChild(_hud); };
        foreach (var key in new[] { true, false })
        {
            yield return ("debrief", () => { _hud.CloseDebrief(); Enter("debrief"); _hud.RetryPressed += gone; });
            yield return ("wait", () => { });
            yield return ("wait", () => { });
            yield return key ? Key_(Key.R) : Click("try again", () => _hud.PlaceOf("retry"));
            yield return ("no error above", () => { _hud.RetryPressed -= gone; AddChild(_hud); });
        }
    }

    private void Listen()
    {
        _hud.ActionChosen += id =>
        {
            GD.Print($"action {id}");
            _hud.Show(_shown = _shown with { Selected = id, Target = id is "snap" or "standard" or "aimed" ? Aim(id) : null });
        };
        _hud.Confirmed += () => { GD.Print("confirmed"); _hud.Pop(_heads["tower"], "−31", PopKind.Damage); };
        _hud.Cancelled += () => { GD.Print("cancelled"); _hud.Show(_shown = _shown with { Selected = null, Target = null }); };
        _hud.EndTurnPressed += () => { GD.Print("end turn"); Enter("others"); };
        _hud.NextTarget += way => GD.Print($"next target {way}");
        _hud.UnitClicked += id => GD.Print($"clicked {id}");
        _hud.UnitHovered += id => GD.Print($"hovered {id}");
        _hud.ReactionAnswered += id => { GD.Print($"answered {id ?? "hold"}"); Enter("others"); };
        _hud.BriefingAccepted += () => { GD.Print("begin"); Enter("orders"); };
        _hud.WayChosen += id => GD.Print($"way {id}, and asked: {_hud.Way}");
        _hud.RetryPressed += () => { GD.Print("retry"); Enter("briefing"); };
        _hud.QuitPressed += () => GetTree().Quit();
        _hud.OptionChanged += (id, value) => GD.Print($"option {id} = {value}");
        _hud.Paused += on => GD.Print($"paused {on}");
    }

    // ---- The moments

    private static readonly SoldierView Reyes = new()
    {
        Id = "reyes", Name = "Reyes", Role = "Leader", Ap = 75, Hp = 58, HpMax = 70, Stance = HudStance.Crouching, Grenades = 1, Smokes = 1,
        Weapon = new WeaponView { Name = "Pulse carbine", Family = WeaponFamily.Energy, Heat = 0.42f, ShotsUntilHot = 3 }, Notice = Notice.Suspected,
    };

    private static readonly SoldierView Voss = new()
    {
        Id = "voss", Name = "Voss", Role = "Marksman", Ap = 100, Hp = 60, HpMax = 60, Stance = HudStance.Standing,
        Weapon = new WeaponView { Name = "Longrifle", Family = WeaponFamily.Kinetic, Rounds = 6, Magazine = 8, Spare = 3 }, Notice = Notice.Hidden,
    };

    private static readonly MissionView Raid = new()
    {
        Title = "Raid", Objective = "Take the data core from the main building", Next = "Then out: gate, fence gap or landing pad",
    };

    private static List<ActionView> Bar(float snap, float standard, float aimed, string? shots = null) => new()
    {
        new() { Id = "snap", Kind = ActionKind.SnapShot, Name = "Snap shot", Cost = 25, Chance = snap, Refusal = shots, Detail = "Quick and rough" },
        new() { Id = "standard", Kind = ActionKind.StandardShot, Name = "Standard shot", Cost = 40, Chance = standard, Refusal = shots, Detail = "Shoulder, breathe, fire" },
        new() { Id = "aimed", Kind = ActionKind.AimedShot, Name = "Aimed shot", Cost = 60, Chance = aimed, Refusal = shots, Detail = "Slow, and the best chance he has" },
        new() { Id = "grenade", Kind = ActionKind.Grenade, Name = "Grenade", Cost = 35, Badge = "1", Detail = "Everyone within 4 m of where it lands" },
        new() { Id = "smoke", Kind = ActionKind.Smoke, Name = "Smoke", Cost = 35, Badge = "1", Detail = "A cloud nobody sees through, for three rounds" },
        new() { Id = "overwatch", Kind = ActionKind.Overwatch, Name = "Overwatch", Cost = 10, Detail = "Watch an arc and fire at whoever crosses it; ends his turn" },
        new() { Id = "ambush", Kind = ActionKind.Ambush, Name = "Set ambush", Cost = 10, Detail = "Hold fire until you give the word, then all fire at once" },
        new() { Id = "stand", Kind = ActionKind.Stand, Name = "Stand up", Cost = 8, Detail = "Faster on his feet, easier to see" },
        new() { Id = "cool", Kind = ActionKind.Cool, Name = "Vent heat", Cost = 30, Detail = "Cools the cell all the way" },
        new() { Id = "call", Kind = ActionKind.CallIn, Name = "Radio", Cost = 8, Refusal = "Nothing new to tell", Detail = "Tell the others where everybody he knows of is" },
    };

    // ---- The three quiet things, with figures as the rules have them

    private static HudState Quietly(HudState s) => s with
    {
        Soldier = s.Soldier! with { Gases = 1, Pistol = new WeaponView { Name = "Silenced pistol", Rounds = 8, Magazine = 8, Spare = 1 } }, Hover = null,
        Enemies = s.Enemies.Select(e => e.Id == "gate1" ? e with { Mind = Mind.Unaware, Sureness = 0, Noticed = null } : e).ToArray(),
        Actions = s.Actions.Concat(new ActionView[]
        {
            new() { Id = "pistol", Kind = ActionKind.Pistol, Name = "Silenced pistol", Paces = new[] { "aimed", "standard", "snap" }, Pace = "aimed", Cost = 50, Badge = "8", Detail = "One hit is enough for a man off his guard. Heard 14 m." },
            new() { Id = "knife", Kind = ActionKind.Knife, Name = "Knife", Cost = 25, Detail = "Sure and silent if he has no idea; from beside him" },
            new() { Id = "gas", Kind = ActionKind.Gas, Name = "Gas", Cost = 30, Badge = "1", Detail = "Fills a room: nobody in it calls or aims, and whoever stays is out cold" },
        }).ToArray(),
    };

    private static KnifeView Stab() => new()
    {
        Id = "gate1", Name = "Sentry", Cost = 25, Chance = 1, Why = "He has no idea of you", Heard = 6, Index = 1, Count = 2, Stir = new(Stir.None, "Nobody we know of would hear it", "his fall is heard 6 m"),
    };

    private static TargetView Silenced() => new()
    {
        Id = "gate1", Name = "Sentry", Mode = "Silenced pistol, aimed", Cost = 50, Chance = 0.79f, Reasons = new[] { new ChanceReason("Range 11 m"), new ChanceReason("5 of the 50 to draw it") }, DamageMin = 9, DamageMax = 11,
        Drops = "One hit is enough: he suspects nothing", Heard = 14, Stir = new(Stir.None, "Nobody we know of would hear it", "heard 14 m, no flash"), Index = 1, Count = 2,
    };

    /// <summary>The six places round somebody: those behind him unseen.</summary>
    private static KnifeSpot[] Around(string id, Vector3 at, int best, int cost) => Enumerable.Range(0, 6).Where(i => i != 5).Select(i =>
    {
        var a = Mathf.DegToRad(i * 60);
        return new KnifeSpot(at + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)), cost + (i - best) * 3, i is 1 or 2 or 3 or 0, i == best);
    }).ToArray();

    private static readonly TurnSlot[] Order =
    {
        new() { Id = "reyes", Name = "Reyes", Role = "Leader", Acting = true },
        new() { Id = "gate1", Name = "Sentry 1", Mark = "S1", Side = HudSide.Theirs, Mind = Mind.Suspicious },
        new() { Id = "kade", Name = "Kade", Role = "Scout" },
        new() { Id = "tower", Name = "Tower watch", Side = HudSide.Theirs, Mind = Mind.Unaware },
        new() { Id = "ito", Name = "Ito", Role = "Gunner", Holding = true },
        new() { Id = "shape", Name = "", Side = HudSide.Theirs, ShapeOnly = true, StartsRound = true },
        new() { Id = "voss", Name = "Voss", Role = "Marksman" },
        new() { Id = "gate2", Name = "Sentry 2", Mark = "S2", Side = HudSide.Theirs },
    };

    private HudState Base() => new()
    {
        Phase = HudPhase.Orders, Round = 3, Soldier = Reyes, Order = Order, EndTurnBanks = 52, Mission = Raid,
        Actions = Bar(0.38f, 0.56f, 0.72f),
        Enemies = new EnemyTag[]
        {
            new() { Id = "tower", At = default, Name = "Tower watch", Knowledge = Knowledge.Mind, Doing = "Looking out", Mind = Mind.Unaware, Sureness = 0f },
            new() { Id = "gate1", At = default, Name = "Sentry", Knowledge = Knowledge.Mind, Doing = "Stopped", Mind = Mind.Suspicious, Sureness = 0.35f, Noticed = "reyes" },
            new() { Id = "gate2", At = default, Name = "Sentry", Knowledge = Knowledge.Doing, Doing = "On guard", SeenByActive = false },
            new() { Id = "shape", At = default, Knowledge = Knowledge.Shape, SeenByActive = false },
        },
        Squad = new SquadTag[]
        {
            new() { Id = "reyes", At = default, Name = "Reyes", Hp = 58, HpMax = 70, Active = true, Notice = Notice.Suspected, By = new[] { "gate1" } },
            new() { Id = "kade", At = default, Name = "Kade", Hp = 60, HpMax = 60, Notice = Notice.Hidden },
            new() { Id = "ito", At = default, Name = "Ito", Hp = 80, HpMax = 80, Notice = Notice.Hidden, Overwatch = true },
            new() { Id = "voss", At = default, Name = "Voss", Hp = 60, HpMax = 60, Notice = Notice.Exposed, By = new[] { "tower" } },
        },
        Markers = new MarkerView[]
        {
            new() { Id = "steps", Kind = MarkerKind.Sound, At = new Vector3(9, 0, -9), Radius = 2.6f, Label = "Footsteps" },
            new() { Id = "seen", Kind = MarkerKind.LastSeen, At = new Vector3(-12, 0, -6.5f), Label = "Patrolman", Age = 2, Freshness = 0.5f },
            new() { Id = "core", Kind = MarkerKind.Objective, At = new Vector3(4.5f, 0, -17), Label = "Data core" },
        },
    };

    private static TargetView Aim(string mode) => new()
    {
        Id = "gate1", Name = "Sentry", Mode = mode switch { "snap" => "Snap shot", "standard" => "Standard shot", _ => "Aimed shot" },
        Cost = mode switch { "snap" => 25, "standard" => 40, _ => 60 }, Chance = mode switch { "snap" => 0.38f, "standard" => 0.56f, _ => 0.72f },
        Reasons = new[]
        {
            new ChanceReason("Range 17 m", 58), new ChanceReason("Low wall hides half of him", -21), new ChanceReason("Standing still", 10),
            new ChanceReason("Aimed", 25),
        },
        DamageMin = 26, DamageMax = 34, Hp = 60, HpMax = 60, HitsToDrop = 2, HitsToDropAtWorst = 3,
        GivesAway = new[] { new GivesAway(GiveawayKind.Light, "The beam points straight at you", true), new GivesAway(GiveawayKind.Quiet, "Hardly heard beyond 12 m", false) },
        Index = 1, Count = 3,
    };

    private HudState Ten()
    {
        var minds = new[] { Mind.Unaware, Mind.Suspicious, Mind.Searching, Mind.KnowsWhere, Mind.Alerted };
        var names = new[] { "Sentry", "Sentry", "Rifleman", "Rifleman", "Officer", "Gunner", "Patrolman", "Patrolman", "Core guard", "Tower watch" };
        var doing = new[] { "On guard", "Taking cover", "Flanking", "Firing", "Calling it in", "Holding", "Coming to look", "Following", null, "Looking out" };
        var ids = new[] { "gate1", "gate2", "r1", "r2", "officer", "gunner", "p1", "p2", "shape", "tower" };
        var mind = new Mind?[] { Mind.KnowsWhere, Mind.KnowsWhere, Mind.Searching, Mind.KnowsWhere, Mind.Alerted, null, Mind.Suspicious, Mind.Unaware, null, Mind.Unaware };
        var sure = new[] { 1f, 1f, 0.6f, 1f, 0.8f, 0, 0.4f, 0.1f, 0, 0f };
        var enemies = ids.Select((id, i) => new EnemyTag
        {
            Id = id, At = default, Name = names[i], Doing = doing[i], Mind = mind[i], Sureness = sure[i], Noticed = mind[i] == Mind.KnowsWhere ? (i == 0 ? "reyes" : "ito") : null,
            Knowledge = id == "shape" ? Knowledge.Shape : mind[i] is null ? Knowledge.Doing : Knowledge.Mind, SeenByActive = i % 3 != 2, Overwatch = i == 5, Health = i == 3 ? 0.45f : 1f,
        }).ToArray();
        return Base() with
        {
            Round = 6, Enemies = enemies, Soldier = Reyes with { Notice = Notice.Noticed }, Mission = Raid with { AlarmRaised = true, ReliefIn = 3 },
            Order = Order.Select(o => enemies.FirstOrDefault(e => e.Id == o.Id) is { } e ? o with { Mind = e.Mind } : o).Concat(new TurnSlot[] { new() { Id = "officer", Name = "Officer", Number = 2, Side = HudSide.Theirs, Mind = Mind.Alerted }, new() { Id = "r1", Name = "Rifleman 12", Mark = "R12", Side = HudSide.Theirs, Mind = Mind.Searching } }).ToArray(),
            Squad = new SquadTag[]
            {
                new() { Id = "reyes", At = default, Name = "Reyes", Hp = 58, HpMax = 70, Active = true, Notice = Notice.Noticed, By = new[] { "gate1" } },
                new() { Id = "kade", At = default, Name = "Kade", Hp = 21, HpMax = 60, Notice = Notice.Hidden },
                new() { Id = "ito", At = default, Name = "Ito", Hp = 44, HpMax = 80, Notice = Notice.Noticed, Overwatch = true, By = new[] { "gate2", "r2" } },
                new() { Id = "voss", At = default, Name = "Voss", Hp = 60, HpMax = 60, Notice = Notice.Suspected, By = new[] { "p1" } },
            },
            Markers = new MarkerView[]
            {
                new() { Id = "think", Kind = MarkerKind.ThinksHere, At = new Vector3(-9, 0, 3.5f), Label = "Rifleman", Whose = "r1", Radius = 1.5f },
                new() { Id = "steps", Kind = MarkerKind.Sound, At = new Vector3(9, 0, -9), Radius = 2.6f, Label = "Footsteps", Age = 1, Freshness = 0.6f },
                new() { Id = "seen", Kind = MarkerKind.LastSeen, At = new Vector3(-12, 0, -6.5f), Label = "Gunner", Age = 1, Freshness = 0.7f },
                new() { Id = "core", Kind = MarkerKind.Objective, At = new Vector3(4.5f, 0, -17), Label = "Data core" },
            },
        };
    }

    private void Enter(string moment)
    {
        _hud.StandIns = true;
        _bunched.Clear();
        _hud.ClosePause(); _hud.CloseBriefing(); _hud.CloseDebrief(); _hud.HoldMore(false); _hud.ClearFeedback();
        var capture = _file is not null || _folder is not null;
        if (capture) _hud.PointAt(new Vector2(-50, -50));
        _away = Vector3.Zero;
        foreach (var piece in _path) piece.QueueFree();
        _path.Clear();
        Single();
        var state = Base();
        var hover = new HexView { At = new Vector3(1, 0, 1), Cost = 35, Strides = 7, Banked = 28, KnownEnemies = 3, CoveredFrom = 2, Cover = CoverGrade.Low, SeenBy = 1, Watchers = new[] { "tower" } };
        switch (moment)
        {
            case "all": state = state with { Order = Everybody, UnknownsMayAct = false }; break;
            case "fall-1": state = Falls(state, "gate1", 0.12f); break;
            case "fall-2": state = Falls(state, "gate1", 0.42f); break;
            case "fall-3": state = Falls(state, "gate1", 0.72f); break;
            case "fall-4": state = Falls(state, "gate1", 0.9f); break;
            case "fall-ours": state = Falls(state, "kade", 0.7f); break;
            case "unknown-acts": state = Four(state, "four") with { Order = Everybody.Skip(4).Concat(Everybody.Take(4)).Select((s, i) => i == 0 ? s with { Acting = true } : s with { Acting = false }).ToArray() }; break;
            case "four" or "four-down" or "four-grow": state = Four(state, moment); break;
            case "step" or "step-seen" or "step-asks" or "step-none": state = Steps(state, moment); break;
            case "hover":
                state = state with { Hover = hover, Preview = new ApPreview(35, 28) };
                Point(new Vector3(1, 0, 1));
                Path(new Vector3(-3.2f, 0, 5.4f), new Vector3(-0.8f, 0, 2.6f), new Vector3(1, 0, 1));
                break;
            case "hover-far":
                state = state with { Hover = hover with { Cost = 90, Strides = 18, Banked = 0, CoveredFrom = 0, SeenBy = 3, Watchers = new[] { "tower", "gate1", "gate2" }, Note = "Too far this turn" }, Preview = new ApPreview(90, 0) };
                Point(new Vector3(8, 0, -3));
                Path(new Vector3(-3.2f, 0, 5.4f), new Vector3(3, 0, 2.6f), new Vector3(8, 0, -3));
                break;
            case "aiming": state = state with { Selected = "aimed", Target = Aim("aimed"), Preview = new ApPreview(60, 10) }; break;
            case "aiming-refused": state = state with { Selected = "standard", Target = Aim("standard") with { Refusal = "The gate house is in the way" } }; break;
            case "refused":
                state = state with { Actions = Bar(0.2f, 0.4f, 0.65f, "No target in view"), Hover = null };
                if (capture) _hud.PointAt(_hud.Screen - new Vector2(_hud.Screen.X / 2f + 174, 60));
                break;
            case "behind":
                // Men behind the panels and under the strip, to see that their tags keep off both.
                state = Ten();
                _away = new Vector3(0.6f, 0, 9.5f);
                break;
            case "overwatch":
                state = state with
                {
                    Soldier = Voss with { Overwatch = true, OverwatchArc = 60, Ap = 40 }, Selected = "overwatch", Order = Order.Skip(6).Concat(Order.Take(2)).ToArray(),
                    Actions = Bar(0.2f, 0.4f, 0.65f, "No target in view"),
                };
                break;
            case "reaction": state = React(false); break;
            case "surprise": state = React(true); break;
            case "others": state = state with { Phase = HudPhase.Others, Order = Order.Skip(1).Select((s, i) => s with { Acting = i == 0 }).ToArray() }; break;
            case "ten": state = Ten(); break;
            case "ten-more": state = Ten(); _hud.HoldMore(true); break;
            case "contact": _hud.Announce(new Banner("CONTACT", "Sentry by the gate house", BannerKind.Alert)); break;
            case "alarm":
                state = Ten();
                _hud.Announce(new Banner("ALARM RAISED", "Relief in three rounds", BannerKind.Grave));
                break;
            case "shot-pending":
                _hud.ShowExchange(new Exchange("Ito", null, true, "Sentry", null, "Standard shot", "", ExchangeResult.Pending));
                break;
            case "shot-hit":
                state = state with { Phase = HudPhase.Others, Order = Order.Skip(1).Select((s, i) => s with { Acting = i == 0 }).ToArray() };
                _hud.ShowExchange(new Exchange("Trooper", null, false, "Reyes", null, "Overwatch, burst of 3", "1 of 3 hit, 13 damage", ExchangeResult.Hit) { ShooterAt = _heads["tower"] + Vector3.Down * 0.6f, TargetAt = _heads["reyes"] + Vector3.Down * 0.6f });
                _hud.Pop(_heads["reyes"], "−13", PopKind.Damage);
                break;
            case "shot-miss": _hud.ShowExchange(new Exchange("Tower watch", null, false, "Kade", null, "Aimed shot", "Missed", ExchangeResult.Miss) { ShooterAt = new Vector3(60, 1, -30), TargetAt = _heads["kade"] + Vector3.Down * 0.6f }); break;
            case "shot-down":
                _hud.ShowExchange(new Exchange("Voss", null, true, "Sentry", null, "Reaction, snap shot", "Killed", ExchangeResult.Down));
                _hud.Announce(new Banner("ALARM RAISED", "Relief in three rounds", BannerKind.Grave));
                break;
            case "shot-unseen":
                _hud.StandIns = false;
                _hud.ShowExchange(new Exchange("Somebody unseen", null, false, "Reyes", null, "From the north-east", "Reyes is down", ExchangeResult.Down) { CameFrom = 45, TargetAt = _heads["reyes"] + Vector3.Down * 0.6f });
                break;
            case "quiet-bar":
                state = Quietly(state) with { Hover = null };
                break;
            case "knife":
                state = Quietly(state) with { Selected = "knife", Preview = new ApPreview(29, 46), Knife = Stab() with { StepsIn = true, Cost = 29, Spots = Around("gate1", new Vector3(-7.4f, 0, -5.2f), 2, 0) } };
                break;
            case "knife-walk":
                state = Quietly(state) with { Selected = "knife", Preview = new ApPreview(38, 37), Knife = Stab() with { Walk = 38, Chance = null, Stir = null, Why = "Sure, if he still has no idea of you then", Spots = Around("gate1", new Vector3(-7.4f, 0, -5.2f), 2, 38) } };
                break;
            case "knife-stares":
                state = Quietly(state) with
                {
                    Selected = "knife", Preview = new ApPreview(25, 50), Moments = new MomentView[] { new("gate1", "Calling it in", 1.6f, 0.64f, true) },
                    Knife = Stab() with { Chance = 0.5f, Why = "He looks at you, and has his hands full", InTime = false, Stir = new(Stir.Look, "Patrolman would hear the struggle", "it is heard 3.5 m, his fall 6 m"), Spots = Around("gate1", new Vector3(-7.4f, 0, -5.2f), 0, 0) },
                };
                break;
            case "knife-refused": state = Quietly(state) with { Selected = "knife", Knife = Stab() with { Refusal = "He is looking straight at him" } }; break;
            case "pistol": state = Quietly(state) with { Selected = "pistol", Preview = new ApPreview(50, 25), Target = Silenced() }; break;
            case "pistol-startled":
                state = Quietly(state) with
                {
                    Selected = "pistol", Preview = new ApPreview(35, 40), Moments = new MomentView[] { new("gate1", "Staring", 1.4f, 0.7f, false) },
                    Target = Silenced() with { Mode = "Silenced pistol, standard", Cost = 35, Chance = 0.68f, InTime = true, Drops = "One hit is enough: he is startled" },
                };
                break;
            case "pistol-fight": state = Quietly(state) with { Selected = "pistol", Preview = new ApPreview(50, 25), Target = Silenced() with { Drops = null, Hp = 26, HpMax = 26, DamageMin = 9, DamageMax = 11, HitsToDrop = 3, Stir = new(Stir.Known, "He would know at once", "heard 14 m, no flash") } }; break;
            case "gas":
                state = Quietly(state) with
                {
                    Selected = "gas", Preview = new ApPreview(30, 45),
                    Gas = new GasView
                    {
                        Cost = 30, Closed = false, GoneRound = 5, Heart = new Vector3(2, 0, -8.5f),
                        Doors = new GasDoor[] { new(new Vector3(2.6f, 0, -6.3f), new Vector3(5.4f, 0, -6.3f), true), new(new Vector3(-3.6f, 0, -10), new Vector3(-3.6f, 0, -8), false) },
                        Inside = new GasRow[] { new("Sentry", false, 0.92f, 0.84f), new("Officer", false, 0.61f, 0.52f, 1) }, Stir = new(Stir.Look, "Tower watch would hear the canister", "8 m, and the coughing as far"),
                    },
                };
                break;
            case "gas-ours":
                state = Quietly(state) with
                {
                    Selected = "gas", Preview = new ApPreview(30, 45),
                    Gas = new GasView { Cost = 30, Thin = true, GoneRound = 4, FallsShort = 0.18f, Heart = new Vector3(4.6f, 0, 5.4f), Inside = new GasRow[] { new("Ito", true, 0.95f, 0), new("Sentry", false, 0.4f, 0) }, Stir = new(Stir.None, "Nobody we know of would hear it") },
                };
                break;
            case "gas-door":
                state = Quietly(state) with
                {
                    Selected = "gas", Preview = new ApPreview(42, 33),
                    Gas = new GasView
                    {
                        Cost = 42, Closed = true, GoneRound = 7, Heart = new Vector3(2, 0, -8.5f), Inside = new GasRow[] { new("Ito", true, 0.4f, 0.31f), new("Sentry", false, 0.92f, 0.84f) },
                        Stir = new(Stir.Look, "Tower watch would hear it", "canister and coughing are heard 8 m"),
                        In = new DoorThrow { Heard = 8, Warning = "One of ours would breathe it", Danger = "Sentry could shoot through it", Unseen = true, Key = "N" },
                    },
                };
                break;
            case "frag-door":
                state = Quietly(state) with { Selected = "grenade", Preview = new ApPreview(57, 18), Blast = new BlastView { Cost = 57, In = new DoorThrow { Heard = 8, Unseen = true, Key = "6" } } };
                break;
            case "smoke-door":
                state = Quietly(state) with { Selected = "smoke", Preview = new ApPreview(42, 33), Smoke = new SmokeView { Cost = 42, ThinsRound = 5, GoneRound = 6, In = new DoorThrow { Heard = 8, Unseen = true, Key = "7" } } };
                break;
            case "tires":
                state = Steps(state, "step") with { Soldier = Reyes with { TiresBy = 20, Ap = 28 } };
                state = state with { Step = state.Step! with { Pace = "Run", Heard = 12, Cost = 6, Asks = "W again: long run, 20 AP fewer next turn" } };
                break;
            case "tired": state = Steps(state, "step") with { Soldier = Reyes with { TiredBy = 20, Ap = 80 } }; break;
            case "door-refused": state = Quietly(state) with { Selected = "gas", Gas = new GasView { Refusal = "Locked", In = new DoorThrow { Key = "N" } } }; break;
            case "gas-refused": state = Quietly(state) with { Selected = "gas", Gas = new GasView { Refusal = "Too far to throw by 6 m" } }; break;
            case "fired-far":
                state = state with { Markers = state.Markers.Where(m => m.Id != "steps").Append(new() { Id = "known-9", Kind = MarkerKind.LastSeen, At = new Vector3(9, 0, -9), Radius = 10, Label = "Rifleman", News = "fired" }).ToArray() };
                break;
            case "shot-past":
                _hud.StandIns = false;
                _hud.ShowExchange(new Exchange("Somebody unseen", null, false, "The squad", null, "Gunfire", "Missed", ExchangeResult.Miss, true) { CameFrom = 45 });
                break;
            case "hover-perhaps":
                state = state with
                {
                    Hover = hover with { Risks = new[] { "In sight of the sentry on the way" }, Perhaps = new PerhapsSeen[] { new("Sentry, if he is looking this way", "gate2"), new("Officer, if still there"), new("Patrolman, if he has turned"), new("Rifleman, if still there"), new("Rifleman, if he has turned") } },
                    Preview = new ApPreview(35, 28),
                };
                Point(new Vector3(1, 0, 1));
                Path(new Vector3(-3.2f, 0, 5.4f), new Vector3(-0.8f, 0, 2.6f), new Vector3(1, 0, 1));
                break;
            case "hover-full":
                state = state with
                {
                    Hover = hover with
                    {
                        Risks = new[] { "Sentry 1 would notice on the way", "Too little left to react" }, Shot = new ShotFrom(0.72f, "sentry 2", "glass first"), Banked = 4,
                        Perhaps = new PerhapsSeen[] { new("Officer, if still there"), new("Patrolman 1, if he is looking this way") },
                    },
                    Preview = new ApPreview(70, 4),
                };
                Point(new Vector3(1, 0, 1));
                Path(new Vector3(-3.2f, 0, 5.4f), new Vector3(-0.8f, 0, 2.6f), new Vector3(1, 0, 1));
                break;
            case "hover-safe":
                state = state with { Hover = hover with { SeenBy = 0, Watchers = Array.Empty<string>(), CoveredFrom = 3, Cover = CoverGrade.High, Shot = new ShotFrom(0, "", "No shot: the energy fence stops it") }, Preview = new ApPreview(35, 28) };
                Point(new Vector3(1, 0, 1));
                Path(new Vector3(-3.2f, 0, 5.4f), new Vector3(-0.8f, 0, 2.6f), new Vector3(1, 0, 1));
                break;
            case "danger":
                state = state with
                {
                    Selected = "overwatch", EndTurnKeepsWhat = "ambush", EndTurnDanger = "Sentry 1 has you in his sights",
                    Actions = state.Actions.Select(a => a.Kind is ActionKind.Overwatch or ActionKind.Grenade or ActionKind.Stand ? a with { Danger = "Sentry 1 has you in his sights" } : a).ToArray(),
                    Mission = Raid with { AlarmRaised = true, ReliefIn = 4, ReliefFrom = "by the south road" },
                    Markers = state.Markers.Append(new MarkerView { Id = "relief", Kind = MarkerKind.Relief, At = new Vector3(60, 0, 40), Label = "Relief" }).ToArray(),
                };
                break;
            case "aiming-blocked": state = state with { Selected = "standard", Target = Aim("standard") with { Chance = 0, WhyNot = "The energy fence stops it", Reasons = new[] { new ChanceReason("Range 17 m") } } }; break;
            case "danger-aiming": state = state with { Selected = "standard", Target = Aim("standard"), EndTurnDanger = "The machine gunner in the barracks has you in his sights" }; break;
            case "blast-ago":
                state = state with
                {
                    Selected = "grenade",
                    Blast = new BlastView { Cost = 35, Leaning = true, Caught = new BlastCatch[] { new("Sentry 1", false, 9, 22, 1f, 0.38f), new("Patrolman 2", false, 0, 17, 0.72f, 0.03f, true) { SeenAgo = 2 }, new("Officer", false, 0, 12, 0.4f, 0, true) } },
                };
                break;
            case "smoke-ago":
                state = state with { Selected = "smoke", Smoke = new SmokeView { Cost = 35, Leaning = true, ThinsRound = 6, GoneRound = 7, Cuts = new SmokeCut[] { new("Reyes", "Tower watch", 0.8f, 0, true), new("Lindqvist", "Patrolman 2", 0.5f, 0, true, true) { SeenAgo = 2 }, new("Ito", "Sentry 2", 0.6f, 0.25f, false) { SeenAgo = 1 } } } };
                break;
            case "few":
                // No grenades and a bipod gun: the numbers keep their actions and the bar closes up.
                state = state with
                {
                    Actions = state.Actions.Where(a => a.Kind is not (ActionKind.Grenade or ActionKind.Smoke or ActionKind.CallIn or ActionKind.Cool or ActionKind.AimedShot))
                        .Append(new ActionView { Id = "burst", Kind = ActionKind.Burst, Name = "Burst", Cost = 55, Badge = "x4" }).Append(new ActionView { Id = "reload", Kind = ActionKind.Reload, Name = "Reload", Cost = 30, Refusal = "The magazine is full" }).ToArray(),
                };
                if (capture) _hud.PointAt(new Vector2(_hud.Screen.X / 2f + 146, _hud.Screen.Y - 60));
                break;
            case "core-other":
                state = state with { Squad = state.Squad.Select(q => q.Id == "ito" ? q with { CarryingCore = true } : q).ToArray() };
                break;
            case "door":
                state = state with
                {
                    Hover = new HexView { At = new Vector3(4, 0, -12.2f), Cost = 12, Does = "Open door", Gain = "The way to the core", Risks = new[] { "Nobody has looked behind the door" }, Thing = _door },
                    Preview = new ApPreview(12, 40), Actions = state.Actions.Append(new ActionView { Id = "door:1", Kind = ActionKind.Door, Name = "Open door", Cost = 4, Detail = "It opens inwards" }).ToArray(),
                };
                Point(new Vector3(4, 1.2f, -12.4f));
                break;
            case "burst":
                state = state with { Selected = "snap", Target = Aim("snap") with { Mode = "Burst", Chance = 0.61f, Rounds = new[] { 0.61f, 0.49f, 0.37f } } };
                break;
            case "blast":
                state = state with
                {
                    Selected = "grenade", Preview = new ApPreview(35, 28),
                    Blast = new BlastView
                    {
                        Cost = 35, FallsShort = 0.04f, GivesAway = new[] { new GivesAway(GiveawayKind.Noise, "Heard by everyone", true) },
                        Caught = new BlastCatch[] { new("Sentry", false, 9, 22, 1f, 0.38f), new("Patrolman", false, 0, 17, 0.72f, 0.03f), new("Officer", false, 0, 12, 0.4f, 0, true) },
                    },
                };
                break;
            case "blast-ours":
                state = state with
                {
                    Selected = "grenade", Preview = new ApPreview(35, 28),
                    Blast = new BlastView
                    {
                        Cost = 35, FallsShort = 0.18f, Warning = "One of ours is too close", GivesAway = new[] { new GivesAway(GiveawayKind.Noise, "Heard by everyone", true) },
                        Caught = new BlastCatch[] { new("Sentry", false, 9, 22, 1f, 0.38f), new("Ito", true, 0, 14, 0.55f, 0.08f) },
                    },
                };
                break;
            case "smoke":
                state = state with
                {
                    Selected = "smoke", Preview = new ApPreview(35, 28),
                    Smoke = new SmokeView
                    {
                        Cost = 35, ThinsRound = 6, GoneRound = 7, FallsShort = 0.22f, GivesAway = new[] { new GivesAway(GiveawayKind.Quiet, "Hardly heard beyond 12 m", false) },
                        Cuts = new SmokeCut[] { new("Ito", "Sentry", 0.6f, 0.25f, false), new("Reyes", "Tower watch", 0.8f, 0, true), new("Reyes", "Sentry", 0.5f, 0, true), new("Voss", "Machine gunner", 0.5f, 0, true, true) },
                    },
                };
                break;
            case "smoke-nobody": state = state with { Selected = "smoke", Smoke = new SmokeView { Cost = 35, ThinsRound = 6, GoneRound = 7 } }; break;
            case "smoke-refused": state = state with { Selected = "smoke", Smoke = new SmokeView { Refusal = "Too far to throw" } }; break;
            case "blast-nobody": state = state with { Selected = "grenade", Blast = new BlastView { Cost = 35, Warning = "It may catch on something and fall short", FallsShort = 0.31f } }; break;
            case "blast-refused": state = state with { Selected = "grenade", Blast = new BlastView { Refusal = "Too far to throw" } }; break;
            case "bunched":
                (_bunched["kade"], _bunched["ito"], _bunched["voss"]) = (new Vector3(-0.8f, 0, 0.9f), new Vector3(0.7f, 0, 1.2f), new Vector3(0.2f, 0, -0.9f));
                break;
            case "round": _hud.Announce(new Banner("ROUND 4")); break;
            case "hits":
                _hud.Pop(_heads["gate1"], "−31", PopKind.Damage);
                _hud.Pop(_heads["tower"], "Miss", PopKind.Miss);
                _hud.Pop(_heads["ito"], "Reaction", PopKind.Note);
                Talk();
                break;
            case "tip": _hud.ShowTip("He is bored, not blind", "A guard takes a while to notice you. The hexagon over his head fills as he gets surer; get out of his sight before it is full."); break;
            case "tip-alarm":
                state = Ten();
                _hud.ShowTip("Points you keep are not lost", "Most of what is left at the end of a turn is saved for reactions while others move.");
                break;
            case "tip-reaction":
                state = React(false);
                _hud.ShowTip("Act during his move", "The bar is his move in seconds. Each answer lands where its line ends: quick ones catch him in the open.");
                break;
            case "log": Talk(); _hud.ToggleLog(); break;
            case "core":
                state = state with { Squad = state.Squad.Select(q => q.Id == "reyes" ? q with { CarryingCore = true } : q).ToArray(), Soldier = Reyes with { CarryingCore = true, Hp = 16, Notice = Notice.Noticed, Ap = 20 }, Mission = Raid with { Objective = "Get out with the core", Next = null, AlarmRaised = true, ReliefIn = 1 } };
                break;
            case "briefing": _hud.OpenBriefing(Brief()); break;
            case "briefing-alike":
                _hud.OpenBriefing(Brief() with
                {
                    Choices = new[] { Brief().Choices[0], SquadChoice.Ask(0) },
                    Squad = new[] { "Reyes", "Kade", "Ito", "Voss" }.Select((n, i) => new SquadMember(n, "Trainee", "Service rifle") { Kit = SquadChoice.TraineeKit, Note = i == 0 ? "leading" : "" }).ToList(),
                });
                break;
            case "briefing-pad": _hud.OpenBriefing(Brief() with { Way = "pad" }); break;
            case "briefing-late": _hud.StandIns = false; _hud.OpenBriefing(Brief()); break;
            case "hover-near":
                _hud.StandIns = false;
                state = state with { Hover = hover, Preview = new ApPreview(35, 28) };
                Point(new Vector3(-5.4f, 0, 2.6f));
                Path(new Vector3(-3.2f, 0, 5.4f), new Vector3(-5.4f, 0, 2.6f));
                break;
            case "pause": _hud.OpenPause(); break;
            case "options": _hud.OpenPause("options"); break;
            case "controls": _hud.OpenPause("controls"); break;
            case "credits": _hud.OpenPause("credits"); break;
            case "debrief": _hud.OpenDebrief(Won()); break;
            case "account": _hud.OpenAccount(Won()); break;
            case "account-end": _hud.OpenAccount(Won(), true); break;
            case "lost": _hud.OpenDebrief(Lost()); break;
        }
        if (moment != "log" && _logOpen) _hud.ToggleLog();
        _logOpen = moment == "log";
        // Only those the squad knows of stand about, as in the game.
        foreach (var (id, parts) in _figures)
            foreach (var part in parts) part.Visible = state.Enemies.Any(e => e.Id == id) || state.Squad.Any(s => s.Id == id);
        _hud.Show(_shown = state);
    }

    private readonly List<Node3D> _path = new();

    /// <summary>A stand-in for the walk and the ring the battle draws on the ground.</summary>
    private void Path(params Vector3[] turns)
    {
        var look = new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.93f, 1f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        for (var i = 1; i < turns.Length; i++)
        {
            var way = turns[i] - turns[i - 1];
            _path.Add(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.07f, 0.01f, way.Length()), Material = look }, Position = (turns[i] + turns[i - 1]) / 2 + Vector3.Up * 0.04f, Rotation = new Vector3(0, Mathf.Atan2(way.X, way.Z), 0) });
        }
        _path.Add(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.4f, OuterRadius = 0.47f, Material = look }, Position = turns[^1] + Vector3.Up * 0.04f, Scale = new Vector3(1, 0.1f, 1) });
        foreach (var piece in _path) AddChild(piece);
    }

    private bool _logOpen;
    private Vector3 _away;

    private void Point(Vector3 at) { if (_file is not null || _folder is not null) _hud.PointAt(_camera.UnprojectPosition(at)); }

    private void Talk()
    {
        foreach (var line in new LogLine[]
        {
            new("Reyes fires, aimed: 72%", LogKind.Ours), new("Sentry hit for 31", LogKind.Ours), new("Sentry calls it in on the radio", LogKind.Theirs),
            new("Tower watch turns towards the beam", LogKind.Theirs), new("Ito reacts: snap shot misses", LogKind.Ours), new("Footsteps by the generator", LogKind.Warning),
        }) _hud.AddLog(line);
    }

    private HudState React(bool surprise)
    {
        var state = Base();
        var path = new[] { new Vector3(-4.2f, 0, -6.6f), new Vector3(-2.2f, 0, -5.4f), new Vector3(0.4f, 0, -4.4f) };
        return state with
        {
            Phase = HudPhase.Reaction, Target = null, Order = Order.Skip(1).Select((s, i) => s with { Acting = i == 0 }).ToArray(),
            Reaction = new ReactionView
            {
                ReactorId = surprise ? "reyes" : "ito", ReactorName = surprise ? "Reyes" : "Ito", ReactorRole = surprise ? "Leader" : "Gunner", Bank = surprise ? 26 : 62,
                Why = surprise ? "Surprise" : "Overwatch", MoverId = "gate1", MoverName = "Sentry", MoverDoing = "runs for the generator",
                MoveTicks = 48, Spans = new[] { new MoveSpan(0, 22, Exposure.Open, "In the open"), new MoveSpan(22, 34, Exposure.Partly, "Low wall"), new MoveSpan(34, 48, Exposure.Hidden, "Behind the wall") },
                Options = surprise
                    ? new ReactionOption[]
                    {
                        new() { Id = "turn", Kind = ActionKind.Crouch, Name = "Get down", Cost = 8, Starts = 5, Lands = 13, Outcome = "Behind the sandbags before he looks", Verdict = Verdict.Good, Suggested = true },
                        new() { Id = "snap", Kind = ActionKind.SnapShot, Name = "Snap shot", Cost = 25, Starts = 5, Lands = 30, Chance = 0.22f, Outcome = "Only his head over the low wall", Verdict = Verdict.Doubtful, LandsAt = path[1] },
                        new() { Id = "call", Kind = ActionKind.CallIn, Name = "Call it in", Cost = 10, Starts = 5, Lands = 15, Outcome = "The others know where he is", Verdict = Verdict.Neutral },
                    }
                    : new ReactionOption[]
                    {
                        new() { Id = "snap", Kind = ActionKind.SnapShot, Name = "Snap shot", Cost = 15, Starts = 0, Lands = 15, Chance = 0.64f, Outcome = "Hits him in the open", Verdict = Verdict.Good, Suggested = true, LandsAt = path[0] },
                        new() { Id = "standard", Kind = ActionKind.StandardShot, Name = "Standard shot", Cost = 28, Starts = 0, Lands = 28, Chance = 0.41f, Outcome = "Half hidden by the low wall", Verdict = Verdict.Doubtful, LandsAt = path[1] },
                        new() { Id = "aimed", Kind = ActionKind.AimedShot, Name = "Aimed shot", Cost = 45, Starts = 0, Lands = 45, Outcome = "", Refusal = "Behind the wall by then", Verdict = Verdict.Bad, LandsAt = path[2] },
                    },
            },
        };
    }

    private static BriefingView Brief() => new()
    {
        Kind = "Raid", Title = "Outpost Kessel", Place = "Dusk, clear, a light wind from the west",
        Situation = "A relay outpost holds a data core we want. The garrison is small, bored and does not expect company. Go in however you like, take the core from the main building and get out again. If the alarm goes, a relief team is a few minutes away.",
        Objectives = new[] { "Take the data core from the main building", "Get everyone out by any of the ways in" },
        Way = "gap",
        WaysIn = new WayIn[]
        {
            new("A", "Front gate", "Short, lit, two sentries", "gate", "Thirty metres of lit road. Fast if both sentries fall at once.", new Vector2[] { new(-6, 29), new(-1, 12), new(-1, -1), new(7, -3), new(8, -8), new(7, -15) }) { Grade = 3, GradeWord = "Hardest" },
            new("B", "Fence gap", "Dark and in nobody’s view, but it is a long crawl and it opens right beside the barracks", "gap", "Nobody watches it, but a noise there wakes the barracks.", new Vector2[] { new(-44, 14), new(-41, -2), new(-34, -4.5f), new(-14, -6), new(-10, -12), new(7, -15) }) { Grade = 1, GradeWord = "Easier" },
            new("C", "Rear wall", "Over the top, by the generator", "rear", "The longest walk, and the shortest way to the core once over.", new Vector2[] { new(-42, -29), new(-20, -31), new(2, -30), new(2, -22), new(7, -15) }) { Grade = 2, GradeWord = "Between" },
            new("D", "Landing pad", "Open ground, nobody looks", "pad", "No fence at all, and nothing to hide behind for forty metres.", new Vector2[] { new(44, 12), new(36, -2), new(20, -8), new(13, -12), new(7, -15) }) { Grade = 1, GradeWord = "Easier" },
        },
        Squad = new SquadMember[] { new("Reyes", "Leader", "Pulse carbine"), new("Kade", "Scout", "Compact SMG"), new("Ito", "Gunner", "Automatic rifle"), new("Voss", "Marksman", "Longrifle") },
        Opposition = new[] { "Two sentries on the gate, one man in the tower", "A patrol of two along the fence", "Others inside; how many is not known" },
        Choices = new[]
        {
            new OptionView("difficulty", "Difficulty", OptionKind.Choice, 1, new[] { "Easy", "Normal", "Hard" }, null, new[]
            {
                "They are slow to notice and shoot badly.", "They notice and shoot as trained soldiers do.", "They are sharp, talk at once and shoot well. The relief is a round nearer.",
            }),
            SquadChoice.Ask(1),
        },
        Plan = new PlanMap(new Rect2(-48, -34, 96, 66), new PlanShape[]
        {
            new(PlanKind.Road, new Vector2[] { new(-6, 32), new(2, 32), new(3, 6), new(-3, 6) }),
            new(PlanKind.Pad, Circle(new Vector2(30, -14), 9), true, "Pad"),
            new(PlanKind.Fence, new Vector2[] { new(-8, 12), new(-34, 12), new(-34, -2), }, false), new(PlanKind.Fence, new Vector2[] { new(-34, -7), new(-34, -26), new(-14, -26) }, false),
            new(PlanKind.Wall, new Vector2[] { new(-14, -26), new(16, -26), new(16, -25), new(-14, -25) }), new(PlanKind.Fence, new Vector2[] { new(16, -26), new(18, -26), new(18, 12), new(4, 12) }, false),
            new(PlanKind.Building, new Vector2[] { new(-6, -20), new(11, -20), new(11, -7), new(3, -7), new(3, -4), new(-6, -4) }, true, "Command block"), new(PlanKind.Room, new Vector2[] { new(3, -20), new(3, -7) }, false),
            new(PlanKind.Building, new Vector2[] { new(-28, -20), new(-15, -20), new(-15, -11), new(-28, -11) }, true, "Barracks"),
            new(PlanKind.Building, new Vector2[] { new(-12, 6), new(-7, 6), new(-7, 11), new(-12, 11) }, true, "Gatehouse"), new(PlanKind.Building, new Vector2[] { new(11, 4), new(15, 4), new(15, 8), new(11, 8) }, true, "Tower"),
            new(PlanKind.Building, new Vector2[] { new(12, -23), new(16, -23), new(16, -19), new(12, -19) }, true, "Generator"), new(PlanKind.Prop, new Vector2[] { new(-24, 0), new(-18, 0), new(-18, 2.4f), new(-24, 2.4f) }), new(PlanKind.Prop, new Vector2[] { new(-22, 4), new(-16, 5), new(-16.4f, 7.4f), new(-22.4f, 6.4f) }),
        }, new PlanMark[]
        {
            new(PlanMarkKind.WayIn, new Vector2(-1, 12), "A"), new(PlanMarkKind.WayIn, new Vector2(-34, -4.5f), "B"), new(PlanMarkKind.WayIn, new Vector2(2, -25.5f), "C"), new(PlanMarkKind.WayIn, new Vector2(20, -8), "D"),
            new(PlanMarkKind.Objective, new Vector2(7, -15), "Core"), new(PlanMarkKind.Start, new Vector2(-14, 27), "You start here"), new(PlanMarkKind.Enemy, new Vector2(-4.5f, 10), ""), new(PlanMarkKind.Enemy, new Vector2(5, 9), ""), new(PlanMarkKind.Enemy, new Vector2(13, 6), ""),
        }),
    };

    private static Vector2[] Circle(Vector2 at, float radius) => Enumerable.Range(0, 32).Select(i => at + Vector2.Right.Rotated(i * Mathf.Tau / 32) * radius).ToArray();

    private static DebriefView Won() => new()
    {
        Account = Night(), Outcome = Outcome.Won, Verdict = "Core taken", Summary = "In by the fence gap, out by the pad. The alarm went in round 6 and the relief came to an empty yard.",
        Statistics = new Statistic[] { new("Rounds", "9"), new("Enemies down", "6 of 11"), new("Rounds unseen", "5"), new("Hits", "14 of 23"), new("Alarm", "Round 6") },
        Squad = new DebriefSoldier[] { new("Reyes", "Leader", true, 38, 70, 7, 4, 2), new("Kade", "Scout", true, 60, 60, 4, 3, 1), new("Ito", "Gunner", true, 21, 80, 9, 4, 1), new("Voss", "Marksman", true, 60, 60, 3, 3, 2) },
    };

    private static AccountRound[] Night()
    {
        AccountLine L(string who, string words, AccountMood mood) => new(who, words, mood);
        return new AccountRound[]
        {
            new(1, "A quiet evening", new[] { L("Sentry Holm", "at the gate, talking to Brandt", AccountMood.Calm), L("Sentry Brandt", "at the gate, back to the road", AccountMood.Calm), L("Tower watch", "looking out to the west", AccountMood.Calm) }),
            new(2, "Nothing to report", new[] { L("Patrolman Dorn", "walking the north fence", AccountMood.Calm) }),
            new(3, "The patrol hears something", new[] { L("Patrolman Dorn", "heard steps beyond the fence gap; stopped to listen", AccountMood.Uneasy), L("Patrolman Aske", "waiting for Dorn", AccountMood.Calm) }),
            new(4, "It was probably an animal", new[] { L("Patrolman Dorn", "going to look by the generators", AccountMood.Uneasy), L("Patrolman Aske", "following ten metres behind, watching the containers because Dorn asked him to, and thinking about supper", AccountMood.Uneasy) }),
            new(5, "Someone is inside the fence", new[] { L("Patrolman Dorn", "saw a shape between the containers", AccountMood.Searching), L("Patrolman Aske", "told by Dorn; covering him", AccountMood.Searching), L("Officer Reuss", "in the command block, knew nothing", AccountMood.Calm) }),
            new(6, "A shot, and the whole post is awake", new[] { L("Patrolman Dorn", "shot by the containers", AccountMood.Down), L("Patrolman Aske", "saw where the beam came from and fired back", AccountMood.Fighting), L("Sentry Holm", "ran for the alarm panel", AccountMood.Searching), L("Sentry Brandt", "took cover facing the wrong way", AccountMood.Searching), L("Officer Reuss", "called the relief", AccountMood.Searching), L("Tower watch", "turned the light on the yard", AccountMood.Searching) }),
            new(7, "They search the wrong side of the yard", new[] { L("Trooper Vik", "out of the barracks, to the vehicles", AccountMood.Searching), L("Trooper Lund", "with Vik", AccountMood.Searching), L("Patrolman Aske", "lost sight of them; still shooting at the containers", AccountMood.Fighting) }),
            new(8, "The core is gone", new[] { L("Core guard", "shot at the door", AccountMood.Down), L("Officer Reuss", "heard the door and turned; saw one of them leave by the back", AccountMood.Fighting), L("Trooper Vik", "sent to the rear wall", AccountMood.Searching) }),
            new(9, "The relief comes to an empty yard", new[] { L("Relief leader", "in by the gate, nobody to shoot at", AccountMood.Searching), L("Officer Reuss", "still guarding the back door", AccountMood.Uneasy) }),
        };
    }

    private static DebriefView Lost() => new()
    {
        Outcome = Outcome.Lost, Verdict = "Nobody came back", Summary = "The gate held. Two went down in the open before the rest reached cover.",
        Statistics = new Statistic[] { new("Rounds", "7"), new("Enemies down", "3"), new("Rounds unseen", "1"), new("Hits", "8 of 21"), new("Alarm", "Round 2") },
        Squad = new DebriefSoldier[] { new("Reyes", "Leader", false, 0, 70, 7, 2, 1), new("Kade", "Scout", false, 0, 60, 4, 1, 0), new("Ito", "Gunner", false, 0, 80, 9, 4, 2), new("Voss", "Marksman", false, 0, 60, 1, 1, 0) },
    };

    // ---- The backdrop: enough of a place at dusk for tags to have something to hang on and glass something to blur

    private void Box(Vector3 middle, Vector3 size, Color colour, float turn = 0, float glow = 0)
    {
        var look = new StandardMaterial3D { AlbedoColor = colour, Roughness = 0.85f };
        if (glow > 0) { look.EmissionEnabled = true; look.Emission = colour; look.EmissionEnergyMultiplier = glow; }
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size, Material = look }, Position = middle, RotationDegrees = new Vector3(0, turn, 0) });
    }

    private void Lamp(Vector3 at, Color colour, float range)
    {
        Box(at, new Vector3(0.35f, 0.12f, 0.35f), colour, 0, 5);
        Box(new Vector3(at.X, at.Y / 2, at.Z), new Vector3(0.1f, at.Y, 0.1f), new Color(0.15f, 0.16f, 0.17f));
        AddChild(new OmniLight3D { Position = at + Vector3.Down * 0.4f, LightColor = colour, OmniRange = range, LightEnergy = 3.2f, ShadowEnabled = true });
    }

    private void BuildPlace()
    {
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Bright ? new Color(0.72f, 0.78f, 0.84f) : new Color(0.34f, 0.33f, 0.4f), AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.42f, 0.55f, 0.8f), AmbientLightEnergy = Bright ? 1.3f : 0.75f, TonemapMode = Godot.Environment.ToneMapper.Aces, SsaoEnabled = true,
                FogEnabled = true, FogLightColor = new Color(0.4f, 0.37f, 0.42f), FogDensity = 0.007f,
            },
        });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-16, -62, 0), LightColor = Bright ? new Color(1f, 0.95f, 0.86f) : new Color(1f, 0.74f, 0.52f), LightEnergy = Bright ? 2.6f : 1.0f, ShadowEnabled = true });

        var concrete = new Color(0.4f, 0.4f, 0.39f);
        Box(new Vector3(0, -0.5f, -10), new Vector3(160, 1, 160), new Color(0.27f, 0.25f, 0.2f));
        Box(new Vector3(-0.5f, 0.01f, 0), new Vector3(7, 0.02f, 60), new Color(0.23f, 0.23f, 0.235f));
        Box(new Vector3(4, 2.4f, -17), new Vector3(16, 4.8f, 9), concrete);
        Box(new Vector3(4, 5f, -17), new Vector3(16.8f, 0.4f, 9.8f), new Color(0.24f, 0.26f, 0.28f));
        Box(new Vector3(8, 5.9f, -18), new Vector3(4, 1.4f, 3), new Color(0.3f, 0.32f, 0.33f));
        Box(new Vector3(4, 1.3f, -12.46f), new Vector3(1.8f, 2.6f, 0.1f), new Color(0.9f, 0.7f, 0.4f), 0, 1.3f);
        for (var i = 0; i < 4; i++) Box(new Vector3(-2.4f + i * 4.2f, 3.3f, -12.46f), new Vector3(1.6f, 0.7f, 0.1f), new Color(0.95f, 0.8f, 0.55f), 0, 1.6f);
        Box(new Vector3(-17, 1.8f, -14), new Vector3(11, 3.6f, 7), new Color(0.35f, 0.37f, 0.34f), 12);
        Box(new Vector3(-5.4f, 1.4f, -3), new Vector3(3, 2.8f, 3), concrete);
        Box(new Vector3(-9.6f, 0.55f, -2), new Vector3(5, 1.1f, 0.4f), concrete); Box(new Vector3(5.5f, 0.55f, -2.4f), new Vector3(5, 1.1f, 0.4f), concrete, 8);
        // the tower
        foreach (var (x, z) in new[] { (12f, -5f), (14.4f, -5f), (12f, -7.4f), (14.4f, -7.4f) }) Box(new Vector3(x, 3, z), new Vector3(0.25f, 6, 0.25f), new Color(0.22f, 0.24f, 0.25f));
        Box(new Vector3(13.2f, 6.1f, -6.2f), new Vector3(3.2f, 0.25f, 3.2f), new Color(0.25f, 0.27f, 0.28f)); Box(new Vector3(13.2f, 6.7f, -4.7f), new Vector3(3.2f, 1f, 0.12f), new Color(0.25f, 0.27f, 0.28f));
        Box(new Vector3(-0.8f, 0.7f, -6), new Vector3(2.6f, 1.4f, 1.3f), new Color(0.36f, 0.33f, 0.22f), 20); Box(new Vector3(9, 0.6f, 1), new Vector3(1.2f, 1.2f, 1.2f), new Color(0.3f, 0.26f, 0.17f), 32);
        Box(new Vector3(-3.4f, 0.5f, 4.4f), new Vector3(3, 1f, 0.7f), new Color(0.42f, 0.38f, 0.28f), -8); Box(new Vector3(5.8f, 0.5f, 6), new Vector3(2.4f, 1f, 0.8f), new Color(0.42f, 0.38f, 0.28f), 14);
        for (var i = 0; i < 9; i++) if (i != 4) Box(new Vector3(-34 + i * 8.3f, 1.2f, -1.6f), new Vector3(8.2f, 0.06f, 0.06f), new Color(0.3f, 0.32f, 0.33f));
        for (var i = 0; i < 18; i++) if (i is not (8 or 9)) Box(new Vector3(-38 + i * 4.15f, 1.1f, -1.6f), new Vector3(0.09f, 2.2f, 0.09f), new Color(0.3f, 0.32f, 0.33f));
        Lamp(new Vector3(-3.2f, 4.6f, -1.2f), new Color(1f, 0.8f, 0.52f), 13); Lamp(new Vector3(-10, 4.6f, -10), new Color(1f, 0.8f, 0.52f), 13); Lamp(new Vector3(13.6f, 4.6f, -12), new Color(0.75f, 0.88f, 1f), 13);

        _camera = new Camera3D { Position = new Vector3(-3.5f, 14.5f, 19.5f), Fov = 45, Current = true, Far = 300 };
        AddChild(_camera);
        _camera.LookAt(new Vector3(0.2f, 0.5f, -5.6f), Vector3.Up);
    }

    private void Man(string id, Vector3 at, bool theirs, bool low = false)
    {
        var tall = low ? 1.25f : 1.8f;
        var cloth = theirs ? new Color(0.33f, 0.27f, 0.24f) : new Color(0.2f, 0.26f, 0.29f);
        void Part(Mesh mesh, Vector3 offset, Color colour) { ((PrimitiveMesh)mesh).Material = new StandardMaterial3D { AlbedoColor = colour, Roughness = 0.8f }; var node = new MeshInstance3D { Mesh = mesh, Position = at + offset }; AddChild(node); if (!_figures.TryGetValue(id, out var all)) _figures[id] = all = new List<Node3D>(); all.Add(node); }
        Part(new CapsuleMesh { Radius = 0.24f, Height = tall - 0.28f }, new Vector3(0, (tall - 0.28f) / 2, 0), cloth);
        Part(new SphereMesh { Radius = 0.14f, Height = 0.29f }, new Vector3(0, tall - 0.15f, 0), cloth.Lightened(0.15f));
        Part(new BoxMesh { Size = new Vector3(0.07f, 0.1f, 0.8f) }, new Vector3(0.2f, tall * 0.7f, theirs ? 0.35f : -0.35f), new Color(0.1f, 0.1f, 0.1f));
        _heads[id] = at + new Vector3(0, tall, 0);
    }

    private void BuildPeople()
    {
        Man("reyes", new Vector3(-3.2f, 0, 5.4f), false, true); Man("ito", new Vector3(5.6f, 0, 7.1f), false, true); Man("kade", new Vector3(-11.5f, 0, 4.2f), false, true); Man("voss", new Vector3(1.6f, 0, 10.2f), false);
        Man("gate1", new Vector3(-7.4f, 0, -5.2f), true); Man("gate2", new Vector3(5f, 0, -3.8f), true); Man("tower", new Vector3(13.2f, 6.2f, -6f), true); Man("shape", new Vector3(-13.6f, 0, -8.8f), true);
        Man("r1", new Vector3(-1.4f, 0, -7.6f), true); Man("r2", new Vector3(3.4f, 0, -5.2f), true); Man("officer", new Vector3(1.8f, 0, -10.8f), true); Man("gunner", new Vector3(8.4f, 0, -7.6f), true);
        Man("p1", new Vector3(-17.4f, 0, -4.2f), true); Man("p2", new Vector3(-18.8f, 0, -5.2f), true);
    }
}
