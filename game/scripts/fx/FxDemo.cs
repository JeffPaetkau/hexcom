using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>
/// A small lit yard that shows any mark or effect alone. No rules and no site: just boxes, walls at odd angles, a slope and steps.
/// </summary>
/// <remarks>
/// <code>
/// godot --path game --windowed --position 7700,760 --fixed-fps 120 res://scenes/FxDemo.tscn -- --shot out.png --show reachA --at 0.05
/// </code>
/// <c>--show</c> takes several names with commas between; run without it for the list. <c>--at</c> is seconds after the show starts.
/// <c>--focus x,z --zoom metres --pitch degrees --yaw degrees</c> place the camera. Without <c>--shot</c> the keys 1 to 9 pick what to
/// show and Space plays it again.
/// </remarks>
public partial class FxDemo : Node3D
{
    private readonly List<Barrier> _barriers = new();
    private Marks _marks = null!;
    private Effects _effects = null!;
    private Sound _sound = null!;
    private Camera3D _camera = null!;
    private Vector3 _eye;
    private Basis _look;

    private string? _shot;
    private string[] _show = Array.Empty<string>();
    private float _at = 0.8f, _clock;
    private int _warm;
    private bool _started, _done, _time;
    private int _frame;
    private readonly List<double> _on = new(), _off = new();

    public override void _Ready()
    {
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--bake-noise") >= 0)
        {
            _done = true;
            Baked.Bake();
            GetTree().Quit();
            return;
        }
        _shot = Value("--shot");
        _show = (Value("--show") ?? "reachA").Split(',', StringSplitOptions.RemoveEmptyEntries);
        _at = Number("--at") ?? _at;
        _warm = _shot is null ? 2 : 20;

        var window = GetWindow();
        DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, _shot is not null);
        window.Mode = Window.ModeEnum.Windowed;
        window.Size = new Vector2I(1600, 900);

        _time = Array.IndexOf(OS.GetCmdlineUserArgs(), "--time") >= 0;
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), _time);

        BuildYard();
        BuildLight();

        AddChild(_marks = new Marks { Name = "Marks", Immediate = _shot is not null });
        AddChild(_sound = new Sound { Name = "Sound" });
        AddChild(_effects = new Effects { Name = "Effects", Sound = _sound, GroundAt = GroundAt });

        var focus = Pair("--focus") ?? Vector2.Zero;
        float pitch = Mathf.DegToRad(Number("--pitch") ?? 52f), yaw = Mathf.DegToRad(Number("--yaw") ?? 0f), back = Number("--zoom") ?? 34f;
        var target = new Vector3(focus.X, GroundAt(focus.X, focus.Y), focus.Y);
        _camera = new Camera3D { Fov = 50f, Near = 0.3f, Far = 2000f, Current = true };
        AddChild(_camera);
        _eye = target + new Vector3(-Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch)) * back;
        _camera.LookAtFromPosition(_eye, target);
        _look = _camera.Basis;
    }

    public override void _Process(double delta)
    {
        if (_done) return;
        var shake = _effects.Shake;
        _camera.Transform = new Transform3D(_look * new Basis(Vector3.Back, shake.RollRadians), _eye + _look * shake.Offset);

        if (_warm-- > 0) return;
        if (!_started)
        {
            _started = true;
            _clock = 0f;
            foreach (var name in _show) Play(name);
            return;
        }
        _clock += (float)delta;
        if (_time) Measure();
        if (_shot is not null && _clock >= _at) Shoot();
    }

    /// <summary>With <c>--time</c>: what the marks and effects on screen cost the graphics card, by drawing every other half second without them.</summary>
    private void Measure()
    {
        var frame = _frame++;
        var with = frame / 30 % 2 == 0;
        _marks.Visible = _effects.Visible = with;
        if (frame % 30 > 8) (with ? _on : _off).Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(GetViewport().GetViewportRid()));
    }

    private static double Middle(List<double> times) { times.Sort(); return times.Count == 0 ? 0 : times[times.Count / 2]; }

    private async void Shoot()
    {
        _done = true;
        if (_time) GD.Print($"gpu {Middle(_on):0.00} ms with, {Middle(_off):0.00} ms without");
        _marks.Visible = _effects.Visible = true;
        _effects.ProcessMode = ProcessModeEnum.Disabled;
        _marks.ProcessMode = ProcessModeEnum.Disabled;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        var error = image.SavePng(_shot);
        GD.Print(error == Error.Ok ? $"captured {image.GetWidth()}x{image.GetHeight()} to {_shot}" : $"capture failed: {error}");
        image.Dispose();

        // The engine now and then trips over C# leftovers collected while it shuts down; collect them first.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GetTree().Quit(error == Error.Ok ? 0 : 1);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        string[] names = { "reachA", "reachB", "reachC", "plan", "fight", "rifle", "energy", "grenade", "impacts" };
        if (key.Keycode is >= Key.Key1 and <= Key.Key9) { _marks.HideAll(); _show = new[] { names[(int)(key.Keycode - Key.Key1)] }; foreach (var n in _show) Play(n); }
        else if (key.Keycode == Key.Space) foreach (var n in _show) Play(n);
        else if (key.Keycode == Key.Escape) GetTree().Quit();
    }

    // ---- what can be shown -----------------------------------------------------------------------------------------------------

    private static readonly Vector2 Soldier = new(1.5f, 4.5f);

    private void Play(string name)
    {
        var here = Stand(Soldier);
        switch (name)
        {
            case "reachA": Reach(ReachStyle.Edge); break;
            case "reachB": Reach(ReachStyle.Contours); break;
            case "reachC": Reach(ReachStyle.Pool); break;
            case "active": _marks.ShowActive(here); break;
            case "cursor": _marks.ShowCursor(Stand(new Vector2(-4.7f, 5f)), CursorKind.Move); break;
            case "cursors":
                _marks.ShowCursor(Stand(new Vector2(-4.7f, 5f)), CursorKind.Attack);
                break;
            case "path": Path(new Vector2(-9.5f, -3.5f)); break;
            case "ghost": _marks.ShowGhost(Stand(new Vector2(-9.5f, -3.5f)), 60f); break;
            case "crouch": _marks.ShowGhost(Stand(new Vector2(-9.5f, -3.5f)), 60f, true); break;
            case "plan": Reach(_marks.Style); Play("active"); Play("path"); Play("ghost"); break;
            case "overwatch": Cone("a", here, -20f, 60f, MarkSide.Ours); break;
            case "overwatch120": Cone("a", here, -20f, 120f, MarkSide.Ours); break;
            case "overwatch180": Cone("a", here, -20f, 180f, MarkSide.Ours); break;
            case "theirs": Cone("b", Stand(new Vector2(12.5f, 2f)), 285f, 120f, MarkSide.Theirs); break;
            case "sight": Sights(); break;
            case "noise": _marks.ShowNoise(here, 7f); break;
            case "ripple": _marks.Ripple(here, 12f); break;
            case "contacts":
                _marks.ShowContact("1", ContactMark.LastSeen, Stand(new Vector2(4f, 0f)), 0f, 0.8f);
                _marks.ShowContact("2", ContactMark.Movement, Stand(new Vector2(-3f, 9f)), 1.5f);
                _marks.ShowContact("3", ContactMark.Sound, Stand(new Vector2(7f, 8f)), 3f, 0.6f);
                _marks.ShowContact("4", ContactMark.Believed, Stand(new Vector2(0.5f, 6.5f)));
                _marks.ShowContact("5", ContactMark.LastSeen, Stand(new Vector2(-10f, 4f)), 2f, 0.2f);
                break;
            case "absent":
                // Eight known men out of sight, from just lost to long ago, every other one only heard: also what they cost, with --time.
                for (var i = 0; i < 8; i++) _marks.ShowContact($"{i}", ContactMark.LastSeen, Stand(new Vector2(-10.5f + 3f * i, 4.5f + (i % 2) * 2f)), i % 2 * 2f, Mathf.Pow(0.82f, i));
                break;
            case "beacons":
                _marks.ShowBeacon("exit", BeaconKind.Exit, Stand(new Vector2(-10f, 7f)), 2.6f);
                _marks.ShowBeacon("core", BeaconKind.Objective, Stand(new Vector2(6f, -5.5f)), 1.3f);
                break;
            case "throw": _marks.ShowThrow(here + Vector3.Up * 1.5f, Stand(new Vector2(-6f, 0f)), 3.5f); break;
            case "fight": foreach (var part in new[] { "active", "sight", "theirs", "contacts" }) Play(part); break;
            default:
                if (!Effect(name)) GD.Print($"nothing called {name}");
                break;
        }
    }

    private bool Effect(string name)
    {
        // Shooter by the crates; targets on walls, boxes and the ground around the yard.
        Vector3 Muzzle(float x, float z) => new(x, GroundAt(x, z) + 1.42f, z);
        var gun = Muzzle(-0.6f, 7.4f);
        var wall = new Vector3(4.6f, 1.5f, -2.62f);
        var wallNormal = new Vector3(-Mathf.Sin(Mathf.DegToRad(17f)), 0f, Mathf.Cos(Mathf.DegToRad(17f)));
        Vector3 Near(Vector3 at, float by) => at + new Vector3((float)GD.RandRange(-by, by), (float)GD.RandRange(-by, by), 0f);

        switch (name)
        {
            case "rifle": _ = _effects.Fire(Gun.Rifle, gun, new[] { new Landing(Near(wall, 0.4f), Surface.Concrete, wallNormal), new Landing(Near(wall, 0.4f), Surface.Concrete, wallNormal), new Landing(Near(wall, 0.4f), Surface.Concrete, wallNormal), new Landing(Near(wall, 0.4f), Surface.Concrete, wallNormal) }); break;
            case "smg": _ = _effects.Fire(Gun.Smg, gun, new[] { new Landing(new Vector3(4.2f, 0.8f, 5.9f), Surface.Metal, new Vector3(-0.4f, 0f, 0.9f)), new Landing(new Vector3(4.4f, 0.9f, 5.9f), Surface.Metal, new Vector3(-0.4f, 0f, 0.9f)), new Landing(new Vector3(3.2f, 0.05f, 5.4f), Surface.Dirt, Vector3.Up) }); break;
            case "marksman": _ = _effects.Fire(Gun.Marksman, gun, new[] { new Landing(wall, Surface.Armour, wallNormal) }); break;
            case "carbine": _ = _effects.Fire(Gun.EnergyCarbine, gun, new[] { new Landing(Near(wall, 0.3f), Surface.Concrete, wallNormal), new Landing(Near(wall, 0.3f), Surface.Concrete, wallNormal), new Landing(Near(wall, 0.3f), Surface.Concrete, wallNormal) }); break;
            case "energy": _ = _effects.Fire(Gun.EnergyRifle, gun, new[] { new Landing(wall, Surface.Concrete, wallNormal) }); break;
            case "enemy": _ = _effects.Fire(Gun.EnergyRifle, Muzzle(11f, 3.4f), new[] { new Landing(new Vector3(-3f, 1f, 5.7f), Surface.Metal, new Vector3(0.9f, 0f, -0.2f)) }, MarkSide.Theirs); break;
            case "explode": _ = _effects.Explode(Stand(new Vector2(-1f, 3f)), 3.5f); break;
            case "grenade": _ = _effects.Grenade(gun, Stand(new Vector2(-6f, 4f)), 3.5f); break;
            case "impacts":
                var x = -4.5f;
                foreach (var surface in Enum.GetValues<Surface>())
                {
                    _effects.Impact(surface, new Vector3(x, surface == Surface.Dirt ? GroundAt(x, 3f) : 1.1f, 3f), surface == Surface.Dirt ? Vector3.Up : new Vector3(0.3f, 0f, 1f));
                    x += 1.4f;
                }
                break;
            case "glass": _effects.BreakGlass(new Vector3(0f, 1.6f, 3f), Vector3.Back, 1.4f, 1.0f, new Vector3(0.5f, 0f, 1f)); break;
            case "field": _effects.FlareField(new Vector3(0f, 1.3f, 3f), Vector3.Back); break;
            case "smoke": var barrel = new Node3D { Position = new Vector3(0f, 1.4f, 3f) }; AddChild(barrel); _effects.BarrelSmoke(barrel); break;
            case "cloud": case "cloudOld": case "cloudThin": case "cloudGone": case "cloudIn": case "cloudAim": case "cloudBy": case "gas": case "gasIn":
                // Half-metre squares within three metres that a straight line from the middle reaches, as the rules would tell it.
                var burst = Stand(name is "cloudIn" or "gasIn" ? new Vector2(5.5f, -5.4f) : name == "cloudBy" ? new Vector2(-5f, 3.2f) : new Vector2(1.5f, 2.5f));
                bool Over(float px, float pz)
                {
                    var square = new Vector2(Mathf.Floor((px - burst.X) * 2f) / 2f + 0.25f, Mathf.Floor((pz - burst.Z) * 2f) / 2f + 0.25f);
                    if (square.Length() > 3f) return false;
                    foreach (var wall in _barriers)
                        if (wall.Thickness > 0.2f && Geometry2D.SegmentIntersectsSegment(new Vector2(burst.X, burst.Z), new Vector2(burst.X, burst.Z) + square, wall.A, wall.B).VariantType != Variant.Type.Nil) return false;
                    return true;
                }
                if (name == "cloudAim") { _marks.ShowSmoke("aim", burst, 3f, Over); _marks.ShowThrow(gun, burst, 0f); _marks.ShowLandings(new[] { (burst, 0.6f, false), (burst + Vector3.Right, 0.25f, false), (burst + Vector3.Back * 2f, 0.15f, true) }, harmless: true); break; }
                foreach (var (mx, mz) in new[] { (0.6f, 1.2f), (-1.8f, -0.4f), (4.2f, 0.5f) })
                    AddChild(new MeshInstance3D { Mesh = new CapsuleMesh { Radius = 0.28f, Height = 1.8f }, Position = burst + new Vector3(mx, 0.9f, mz), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.18f, 0.15f) } });
                _effects.SetSmoke("s", burst, 3f, 2.6f, Over, thin: false, grown: name is not ("cloud" or "cloudIn" or "cloudBy" or "gas" or "gasIn"), gas: name.StartsWith("gas"));
                if (name == "cloudThin") _effects.ThinSmoke("s");
                if (name == "cloudGone") _effects.ClearSmoke("s");
                break;
            case "smokeGrenade": _ = _effects.SmokeGrenade(gun, Stand(new Vector2(-6f, 4f))); break;
            case "alarm": _effects.SetAlarm("a", new Vector3(7.6f, 3.2f, -1.4f), true); break;
            case "dropship": _ = _effects.DropShipDust(Stand(new Vector2(0f, 6f)), 5f); break;
            case "stains":
                for (var i = 0; i < 5; i++) _effects.Impact(new[] { Surface.Concrete, Surface.Metal, Surface.Dirt, Surface.Glass, Surface.Concrete }[i], new Vector3(1f + i * 0.5f, 0.03f, 3f), Vector3.Up, i == 4 ? Gun.EnergyRifle : Gun.Rifle);
                break;
            case "sounds": Tour(); break;
            case "step": _effects.Dust(Stand(new Vector2(-3f, 3f))); break;
            default: return false;
        }
        return true;
    }

    /// <summary>Every sound in turn, to hear them, or to see that none is missing.</summary>
    private async void Tour()
    {
        _sound.Start("wind", Loop.Wind);
        _sound.Start("generator", Loop.Generator, new Vector3(6f, 1f, 6f));
        _sound.SetMood(Mood.Calm);
        foreach (var cue in Enum.GetValues<Cue>())
        {
            GD.Print($"hear {cue}");
            if (cue == Cue.Tick) _sound.Play(cue); else _sound.PlayAt(cue, new Vector3(0f, 1f, 3f));
            if (cue == Cue.HitConcrete) _sound.SetMood(Mood.Combat);
            if (cue == Cue.DoorOpen) _sound.Start("siren", Loop.AlarmSiren, new Vector3(7f, 3f, -2f));
            if (cue == Cue.Sheet) _sound.Stop("siren", 2f);
            await ToSignal(GetTree().CreateTimer(0.7), SceneTreeTimer.SignalName.Timeout);
        }
        foreach (var gun in Enum.GetValues<Gun>()) _sound.Shot(gun, new Vector3(0f, 1.4f, 3f), new Vector3(0f, 1.2f, 30f));
        _sound.SetMood(Mood.Silent);
    }

    private void Sights()
    {
        var eye = Stand(new Vector2(-9.5f, -3.5f)) + Vector3.Up * 1.65f;
        Vector3 At(float x, float z) => Stand(new Vector2(x, z)) + Vector3.Up * 1.3f;
        _marks.ShowGhost(eye - Vector3.Up * 1.65f, 90f);
        _marks.ShowSightLines(new[]
        {
            new SightLine(eye, At(-1f, -9f), SightKind.Clear),
            new SightLine(At(-1f, -9f), eye, SightKind.Clear, MarkSide.Theirs),
            new SightLine(eye, At(-3f, 7f), SightKind.Partly),
            new SightLine(At(-3f, 7f), eye, SightKind.Clear, MarkSide.Theirs),
            new SightLine(eye, At(8f, -5f), SightKind.Blocked, MarkSide.Ours, eye.Lerp(At(8f, -5f), 0.66f)),
        });
    }

    private void Cone(string id, Vector3 apex, float facing, float wide, MarkSide side)
        => _marks.ShowOverwatch(id, apex, Marks.Arc(apex, facing, wide, 18f, _barriers), side, 2.4f);

    // ---- a stand-in for the rules, only good enough to feed the marks ------------------------------------------------------------

    private const float Column = 0.8660254f;
    private static Vector2 Centre(int q, int r) => new(q * Column, r + q / 2f);

    private static (int, int) HexAt(Vector2 at)
    {
        var q = Mathf.RoundToInt(at.X / Column);
        return (q, Mathf.RoundToInt(at.Y - q / 2f));
    }

    private Vector3 Stand(Vector2 at)
    {
        var (q, r) = HexAt(at);
        var c = Centre(q, r);
        return new Vector3(c.X, GroundAt(c.X, c.Y), c.Y);
    }

    private Dictionary<(int, int), (float Cost, (int, int) From)> Walk(Vector2 from, float most)
    {
        var steps = new List<(int, int, float)>();
        for (var q = -3; q <= 3; q++)
            for (var r = -4; r <= 4; r++)
            {
                var far = Centre(q, r).Length();
                if (far is > 0.5f and < 2.7f) steps.Add((q, r, far));
            }

        var start = HexAt(from);
        var found = new Dictionary<(int, int), (float Cost, (int, int) From)> { [start] = (0f, start) };
        var queue = new PriorityQueue<(int, int), float>();
        queue.Enqueue(start, 0f);
        while (queue.TryDequeue(out var hex, out var cost))
        {
            if (cost > found[hex].Cost + 1e-4f) continue;
            var a = Centre(hex.Item1, hex.Item2);
            foreach (var (dq, dr, far) in steps)
            {
                var next = (hex.Item1 + dq, hex.Item2 + dr);
                var b = Centre(next.Item1, next.Item2);
                var total = cost + far * 5f * (1f + 0.9f * Math.Abs(GroundAt(b.X, b.Y) - GroundAt(a.X, a.Y)) / far);
                if (total > most || (found.TryGetValue(next, out var had) && had.Cost <= total) || Blocked(a, b)) continue;
                found[next] = (total, hex);
                queue.Enqueue(next, total);
            }
        }
        return found;
    }

    private bool Blocked(Vector2 a, Vector2 b)
    {
        if (Math.Abs(GroundAt(a.X, a.Y) - GroundAt(b.X, b.Y)) > 0.75f * a.DistanceTo(b)) return true;
        foreach (var wall in _barriers)
        {
            if (Geometry.Distance(b, wall.A, wall.B) < 0.32f + wall.Thickness / 2f) return true;
            if (Geometry2D.SegmentIntersectsSegment(a, b, wall.A, wall.B).VariantType != Variant.Type.Nil) return true;
        }
        return false;
    }

    private static ReachBand Band(float cost) => cost <= 45f ? ReachBand.Aimed : cost <= 68f ? ReachBand.Snap : ReachBand.Spent;

    private void Reach(ReachStyle style)
    {
        var cells = new List<ReachCell>();
        foreach (var (hex, step) in Walk(Soldier, 90f))
        {
            var c = Centre(hex.Item1, hex.Item2);
            cells.Add(new ReachCell(new Vector3(c.X, GroundAt(c.X, c.Y), c.Y), step.Cost, Band(step.Cost)));
        }
        _marks.Style = style;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 0; i < 3; i++)
        {
            watch.Restart();
            _marks.ShowReach(cells, _barriers, Stand(Soldier));
        }
        GD.Print($"reach of {cells.Count} hexes in {watch.Elapsed.TotalMilliseconds:0.0} ms");
        _marks.ShowActive(Stand(Soldier));
    }

    private void Path(Vector2 to)
    {
        var walked = Walk(Soldier, 120f);
        var hex = HexAt(to);
        if (!walked.ContainsKey(hex)) { GD.Print("no way there"); return; }
        var stops = new List<PathStop>();
        while (true)
        {
            var c = Centre(hex.Item1, hex.Item2);
            stops.Add(new PathStop(new Vector3(c.X, GroundAt(c.X, c.Y), c.Y), Band(walked[hex].Cost)));
            if (walked[hex].From == hex) break;
            // Strides here may be two hexes long; the real ones come one by one.
            var next = walked[hex].From;
            var m = (c + Centre(next.Item1, next.Item2)) / 2f;
            if (c.DistanceTo(m) > 0.8f) stops.Add(new PathStop(new Vector3(m.X, GroundAt(m.X, m.Y), m.Y), Band((walked[hex].Cost + walked[next].Cost) / 2f)));
            hex = next;
        }
        stops.Reverse();
        _marks.ShowPath(stops);
    }

    // ---- the yard ----------------------------------------------------------------------------------------------------------------

    /// <summary>A bank up to the west, a raised pad with steps in the north-west, and slight unevenness elsewhere.</summary>
    private static float GroundAt(float x, float z)
    {
        if (OnPad(x, z)) return 0.9f;
        if (x is > -5.2f and < -3.2f && z is > -11f and < -7f) return Mathf.Clamp(Mathf.Ceil((-3.2f - x) / 0.5f) * 0.225f, 0f, 0.9f);
        var bank = Mathf.SmoothStep(-7f, -13f, x + 0.25f * z) * 2.4f;
        var rough = 0.05f * Mathf.Sin(x * 0.7f + z * 0.3f) + 0.04f * Mathf.Sin(z * 0.9f - x * 0.2f);
        return bank + rough * (x > 0f ? 0f : Math.Min(1f, -x / 3f));
    }

    private static bool OnPad(float x, float z) => x is >= -9.5f and <= -5.2f && z is >= -13f and <= -6.5f;

    private void BuildYard()
    {
        var dirt = Matter(new Color(0.20f, 0.175f, 0.15f), 0.98f, 0.35f, 0.8f);
        var concrete = Matter(new Color(0.50f, 0.49f, 0.47f), 0.9f, 0.5f, 0.35f);
        var plaster = Matter(new Color(0.44f, 0.44f, 0.45f), 0.85f, 0.4f, 0.4f);
        var metal = Matter(new Color(0.20f, 0.26f, 0.27f), 0.45f, 0.9f, 0.3f);
        metal.Metallic = 0.7f;

        // The ground as a fine sheet over the height function; the pad and steps poke through as boxes.
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        const int side = 160;
        const float step = 0.5f;
        float Sheet(float x, float z) => OnPad(x, z) || (x is > -5.2f and < -3.2f && z is > -11f and < -7f) ? -0.1f : GroundAt(x, z);
        for (var i = 0; i <= side; i++)
            for (var j = 0; j <= side; j++)
            {
                float x = (i - side / 2) * step, z = (j - side / 2) * step;
                tool.SetUV(new Vector2(x, z) / 4f);
                tool.AddVertex(new Vector3(x, Sheet(x, z), z));
            }
        for (var i = 0; i < side; i++)
            for (var j = 0; j < side; j++)
            {
                var n = i * (side + 1) + j;
                foreach (var k in new[] { n, n + side + 1, n + 1, n + 1, n + side + 1, n + side + 2 }) tool.AddIndex(k);
            }
        tool.GenerateNormals();
        tool.GenerateTangents();
        AddChild(new MeshInstance3D { Mesh = tool.Commit(), MaterialOverride = dirt });

        // A pale concrete apron over the east half, turned a little.
        Box(new Vector3(9f, 0f, 1f), new Vector3(18f, 0.06f, 30f), 8f, concrete);
        Box(new Vector3(-7.35f, 0.2f, -9.75f), new Vector3(4.3f, 1.4f, 6.5f), 0f, concrete);
        for (var i = 0; i < 4; i++) Box(new Vector3(-5.2f + 0.25f + i * 0.5f, 0.45f - 0.1125f * (i + 1) - 0.1f, -9f), new Vector3(0.5f, 0.9f - 0.225f * i + 0.2f, 4f), 0f, concrete);
        foreach (var edge in Barrier.Box(new Vector2(-7.35f, -9.75f), 4.3f, 6.5f)) if (edge.A.X < -5.3f || edge.B.X < -5.3f) _barriers.Add(edge);
        _barriers.Add(new Barrier(new Vector2(-5.2f, -7f), new Vector2(-5.2f, -6.5f), 0.02f));
        _barriers.Add(new Barrier(new Vector2(-5.2f, -11f), new Vector2(-5.2f, -13f), 0.02f));
        _barriers.Add(new Barrier(new Vector2(-5.2f, -7f), new Vector2(-3.2f, -7f), 0.02f));
        _barriers.Add(new Barrier(new Vector2(-5.2f, -11f), new Vector2(-3.2f, -11f), 0.02f));

        // A room at an odd angle with a door left open in its south side, and one inner wall.
        var turn = Mathf.DegToRad(17f);
        Vector2 R(float x, float z) => new Vector2(7f, -5f) + new Vector2(x, z).Rotated(turn);
        Wall(R(-4.5f, -3.5f), R(4.5f, -3.5f), 2.8f, plaster);
        Wall(R(4.5f, -3.5f), R(4.5f, 3.5f), 2.8f, plaster);
        Wall(R(-4.5f, -3.5f), R(-4.5f, 3.5f), 2.8f, plaster);
        Wall(R(-4.5f, 3.5f), R(-1.0f, 3.5f), 2.8f, plaster);
        Wall(R(0.4f, 3.5f), R(4.5f, 3.5f), 2.8f, plaster);
        Wall(R(1.2f, -3.5f), R(1.2f, 0.8f), 2.8f, plaster);

        // Loose walls in the yard and things to hide behind.
        Wall(new Vector2(-6.5f, 1.8f), new Vector2(-1.6f, -0.6f), 2.2f, plaster);
        Wall(new Vector2(-1.4f, 9.5f), new Vector2(2.4f, 10.7f), 1.0f, concrete);
        Prop(new Vector2(4.6f, 5.2f), 1.6f, 1.2f, 1.2f, 24f, metal);
        Prop(new Vector2(-3.2f, 5.4f), 1.1f, 1.1f, 1.0f, -12f, metal);
        Prop(new Vector2(-2.2f, 6.4f), 1.1f, 1.1f, 1.1f, 31f, metal);
        Prop(new Vector2(9.8f, 6.6f), 4.4f, 2.0f, 1.9f, -33f, metal);
    }

    private void BuildLight()
    {
        var sky = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.20f, 0.27f, 0.46f), SkyHorizonColor = new Color(0.62f, 0.40f, 0.30f),
            GroundHorizonColor = new Color(0.40f, 0.28f, 0.24f), GroundBottomColor = new Color(0.05f, 0.05f, 0.07f), SkyCurve = 0.12f,
        };
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = sky },
                AmbientLightSource = Godot.Environment.AmbientSource.Sky, AmbientLightEnergy = 2.2f,
                TonemapMode = Godot.Environment.ToneMapper.Agx, TonemapExposure = 1.1f,
                GlowEnabled = true, GlowIntensity = 0.55f, GlowHdrThreshold = 1.0f, GlowBloom = 0.02f,
                SsaoEnabled = true, SsaoIntensity = 1.6f,
            },
        });
        AddChild(new DirectionalLight3D
        {
            LightColor = new Color(1f, 0.76f, 0.56f), LightEnergy = 1.9f, ShadowEnabled = true,
            DirectionalShadowMaxDistance = 90f, RotationDegrees = new Vector3(-21f, 118f, 0f),
        });
    }

    private static StandardMaterial3D Matter(Color tint, float rough, float bump, float scale)
    {
        var noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex, Frequency = 0.012f, FractalOctaves = 5, Seed = 3 };
        var ramp = new Gradient { Offsets = new[] { 0f, 1f }, Colors = new[] { tint.Darkened(0.16f), tint.Lightened(0.06f) } };
        return new StandardMaterial3D
        {
            AlbedoTexture = new NoiseTexture2D { Noise = noise, Seamless = true, ColorRamp = ramp, Width = 512, Height = 512 },
            NormalEnabled = true, NormalScale = bump,
            NormalTexture = new NoiseTexture2D { Noise = noise, Seamless = true, AsNormalMap = true, BumpStrength = 5f, Width = 512, Height = 512 },
            Roughness = rough, Uv1Triplanar = true, Uv1WorldTriplanar = true, Uv1Scale = Vector3.One * scale,
        };
    }

    private void Box(Vector3 centre, Vector3 size, float turnDegrees, Material matter)
        => AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = matter, Position = centre, RotationDegrees = new Vector3(0f, -turnDegrees, 0f) });

    private void Prop(Vector2 at, float width, float depth, float height, float turnDegrees, Material matter)
    {
        Box(new Vector3(at.X, height / 2f, at.Y), new Vector3(width, height, depth), turnDegrees, matter);
        _barriers.AddRange(Barrier.Box(at, width, depth, turnDegrees));
    }

    private void Wall(Vector2 a, Vector2 b, float height, Material matter)
    {
        var middle = (a + b) / 2f;
        Box(new Vector3(middle.X, height / 2f - 0.1f, middle.Y), new Vector3(a.DistanceTo(b) + 0.3f, height + 0.2f, 0.3f), Mathf.RadToDeg((b - a).Angle()), matter);
        _barriers.Add(new Barrier(a, b, 0.3f));
    }

    // ---- flags --------------------------------------------------------------------------------------------------------------------

    private static string? Value(string flag)
    {
        var args = OS.GetCmdlineUserArgs();
        var at = Array.IndexOf(args, flag);
        return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
    }

    private static float? Number(string flag) => float.TryParse(Value(flag), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;

    private static Vector2? Pair(string flag)
    {
        var parts = Value(flag)?.Split(',');
        return parts is { Length: 2 } && float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
            && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y) ? new Vector2(x, y) : null;
    }
}
