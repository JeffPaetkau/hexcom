using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Hexcom.Game.SiteParts;
using Hexcom.Game.Soldiers;
using Hexcom.Rules.Sites;

namespace Hexcom.Game;

/// <summary>
/// The outpost on its own, to be walked round and judged. Keys: R lifts the roofs, L the alarm, O the doors, G breaks glass, C takes the core.
/// </summary>
/// <remarks>
/// For pictures, after <c>--</c>: <c>--shot out.png</c>, <c>--focus x,z</c>, <c>--yaw</c>, <c>--pitch</c>, <c>--zoom</c>; or a free camera with
/// <c>--eye x,y,z --at x,y,z --fov 40</c>. <c>--above --off fog --size 2048x1288</c> is the briefing's picture from straight above, to be taken again when anything moves. <c>--open main,barracks</c> takes roofs off, <c>--doors</c> opens doors, <c>--open-door</c>, <c>--lock</c> and <c>--smash</c> do so to those named, <c>--sink</c> takes every frame of the walls going down, <c>--alarm</c>, <c>--break</c>, <c>--taken</c>,
/// <c>--people</c> stands dummies at the places, <c>--foes</c> their soldiers beside every pod, <c>--size 1920x1080</c>. <c>--bench</c> draws at 3840 by 2160 with FSR at 0.67 off the screen and prints frame times. <c>--bake folder</c> paints the ground again from the scanned textures, to be done whenever anything in the outpost has moved; <c>--pack folder</c> and <c>--sky file</c> boil down the scanned models and the sky. <c>--batch file</c> takes a picture for each line of arguments in a file.
/// </remarks>
public partial class SiteDemo : Node3D
{
    private SiteView _view = null!;
    private TacticalCamera _camera = null!;
    private Camera3D? _free;
    private Node _host = null!;
    private readonly Queue<string[]> _batch = new();
    private string[] _args = Array.Empty<string>();
    private int _frame;
    private bool _alarm, _roofs, _doors;
    private SubViewport? _bench;
    private readonly List<double> _gpu = new(), _cpu = new();

    private string? Value(string name)
    {
        var i = Array.IndexOf(_args, name);
        return i >= 0 && i + 1 < _args.Length ? _args[i + 1] : null;
    }

    private bool Has(string name) => Array.IndexOf(_args, name) >= 0;

    private static float[] Numbers(string text) => text.Split(',').Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();

    public override void _Ready()
    {
        _args = OS.GetCmdlineUserArgs();
        var picture = Value("--shot") is not null || Has("--bench") || Has("--batch");
        if (picture)
        {
            var window = GetWindow();
            window.Mode = Window.ModeEnum.Windowed;
            var size = (Value("--size") ?? "1920x1080").Split('x').Select(int.Parse).ToArray();
            window.Size = new Vector2I(size[0], size[1]);
            window.SetFlag(Window.Flags.NoFocus, true);
            // As the raid is best drawn: smoothed over time, which steadies wires and the grain of shadows; several samples a pixel do neither.
            GetViewport().UseTaa = true;
            GetViewport().Msaa3D = Viewport.Msaa.Disabled;
        }

        if (Tools()) return;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var site = Outpost.Build();
        _view = new SiteView(site);
        GD.Print($"built in {clock.ElapsedMilliseconds} ms");

        Node host = this;
        if (Has("--bench"))
        {
            var look = Value("--look") ?? "";
            var second = look.Contains("fsr2");
            _bench = new SubViewport { Size = new Vector2I(3840, 2160), Scaling3DMode = second ? Viewport.Scaling3DModeEnum.Fsr2 : Viewport.Scaling3DModeEnum.Fsr, Scaling3DScale = Value("--scale") is { } sc ? Numbers(sc)[0] : 0.67f, FsrSharpness = second ? 0.6f : 0.2f, Msaa3D = second || look.Contains("taa") ? Viewport.Msaa.Disabled : Viewport.Msaa.Msaa2X, UseTaa = look.Contains("taa"), RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
            AddChild(_bench);
            host = _bench;
            GetViewport().Disable3D = true;
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            RenderingServer.ViewportSetMeasureRenderTime(_bench.GetViewportRid(), true);
        }
        host.AddChild(_view);
        _camera = new TacticalCamera();
        host.AddChild(_camera);
        _camera.ControlsEnabled = !picture;

        _host = host;
        // What costs what: --off ssao,glow,sun,spots,fog,msaa
        var off = (Value("--off") ?? "").Split(',');
        if ((Value("--look") ?? "").Contains("ssao")) _view.Air.SsaoEnabled = true;
        if ((Value("--look") ?? "").Contains("ssil")) _view.Air.SsilEnabled = true;
        if (off.Contains("ssao")) _view.Air.SsaoEnabled = false;
        if (off.Contains("glow")) _view.Air.GlowEnabled = false;
        if (off.Contains("fog")) _view.Air.FogEnabled = false;
        if (off.Contains("sun")) _view.Sun.ShadowEnabled = false;
        if (off.Contains("spots")) foreach (var spot in _view.FindChildren("*", "SpotLight3D", true, false)) ((SpotLight3D)spot).ShadowEnabled = false;
        if (off.Contains("msaa") && _bench is not null) _bench.Msaa3D = Viewport.Msaa.Disabled;
        foreach (var name in off.Where(o => o.StartsWith("node:"))) foreach (var node in _view.GetChildren().OfType<Node3D>().Where(n => n.Name.ToString().StartsWith(name[5..]))) node.Visible = false;
        if (Value("--batch") is { } list) foreach (var line in System.IO.File.ReadAllLines(list)) if (line.Trim().Length > 0) _batch.Enqueue(line.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (_batch.Count > 0) _args = _batch.Dequeue();
        Set();
        if (Has("--trials")) StartTrials();
        if (OS.GetCmdlineUserArgs().Contains("--people")) People(host, site);
        if (OS.GetCmdlineUserArgs().Contains("--foes")) Foes(host, site);
        if (Value2("--men") is { } men) Men(host, men);
    }

    /// <summary>The workshop: making the files the site is drawn from. Runs without a window (<c>--headless</c>).</summary>
    private bool Tools()
    {
        var into = ProjectSettings.GlobalizePath("res://assets/site");
        if (Value("--pack") is { } models) Scans.Pack(models, into);
        else if (Value("--sky") is { } sky) SkyLight.Pack(sky, into);
        else if (Value("--bake") is { } scans) GroundPaint.Bake(Outpost.Build(), into, scans, Value("--side") is { } side ? int.Parse(side) : 4096);
        else return false;
        SetProcess(false);
        GetTree().Quit();
        return true;
    }

    /// <summary>Put the camera and the site as the arguments ask.</summary>
    private void Set()
    {
        var site = _view.Site;
        if (Value("--focus") is { } focus) _camera.Set(focus: new Vector2(Numbers(focus)[0], Numbers(focus)[1]));
        _camera.Set(yawDegrees: Numbers(Value("--yaw") ?? "0")[0], pitchDegrees: Numbers(Value("--pitch") ?? "55")[0], distance: Numbers(Value("--zoom") ?? "40")[0]);
        _camera.Settle();
        _free?.QueueFree();
        _free = null;
        if (Value("--eye") is { } eye)
        {
            var (e, a) = (Numbers(eye), Numbers(Value("--at") ?? "0,1,0"));
            // Heights over the ground there, as a man's eyes are, and not over the yard.
            if (Has("--stand")) (e[1], a[1]) = (e[1] + _view.HeightAt(e[0], e[2]), a[1] + _view.HeightAt(a[0], a[2]));
            _free = new Camera3D { Fov = Value("--fov") is { } f ? Numbers(f)[0] : 45, Near = 0.1f, Far = 9000 };
            _host.AddChild(_free);
            _free.LookAtFromPosition(new Vector3(e[0], e[1], e[2]), new Vector3(a[0], a[1], a[2]), Vector3.Up);
            _free.Current = true;
            if (Value("--focus-at") is { } sharp) { var at = Numbers(sharp); new Play.ShotFocus(at[0], at.Length > 1 ? at[1] : 1.2f, at.Length > 2 ? at[2] : 0.08f).Set(_free); }
        }

        if (Has("--above"))
        {
            var ground = Play.Papers.OnPhoto(site);
            _free = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = ground.Size.Y, Near = 1f, Far = 400 };
            _host.AddChild(_free);
            var middle = ground.GetCenter();
            _free.LookAtFromPosition(new Vector3(middle.X, 150, middle.Y), new Vector3(middle.X, 0, middle.Y), Vector3.Forward);
            _free.Current = true;
        }

        foreach (var b in site.Buildings) _view.ShowInterior(b.Id, false);
        foreach (var id in (Value("--open") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)) _view.ShowInterior(id, true);
        if (Has("--doors")) foreach (var door in site.Doors) _view.SetDoor(door.Id, true, false);
        if (Has("--shut")) foreach (var door in site.Doors) _view.SetDoor(door.Id, false, false);
        _view.SetAlarm(Has("--alarm"));
        if (Has("--break")) foreach (var glass in site.Walls.Where(w => w.Matter == Matter.Glass)) _view.BreakGlass(glass.Id);
        if (Has("--taken")) _view.SetCoreTaken(true);
        if (Value("--hover") is { } hover) { _view.HoverDoor(hover); _view.HoverPlace(hover); }
        foreach (var id in (Value("--lock") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)) _view.SetLock(id, true);
        foreach (var id in (Value("--open-door") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)) _view.SetDoor(id, true, false);
        foreach (var id in (Value("--smash") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)) _view.BreakGlass(id);
        if (Value("--leaf") is { } leaf) _view.CutLeaf = Numbers(leaf)[0];
        _view.SetPower(!Has("--dark"));
        _view.Settle();
        foreach (var one in (Value("--set") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries)) Try(one);
    }

    /// <summary>Anything of the sun or the air, tried by its name in the engine: <c>--set "sun.shadow_blur=1;air.ssao_enabled=true;quality.sun=3;sun.at=246,30"</c>. It stays for the pictures after it.</summary>
    private void Try(string one)
    {
        var (name, text) = (one[..one.IndexOf('=')], one[(one.IndexOf('=') + 1)..]);
        if (name == "quality.sun") { RenderingServer.DirectionalSoftShadowFilterSetQuality((RenderingServer.ShadowQuality)int.Parse(text)); return; }
        if (name == "quality.atlas") { RenderingServer.DirectionalShadowAtlasSetSize(int.Parse(text), true); return; }
        if (name == "quality.ssao") { RenderingServer.EnvironmentSetSsaoQuality((RenderingServer.EnvironmentSsaoQuality)int.Parse(text), true, 0.5f, 2, 50, 300); return; }
        if (name == "quality.ssil") { RenderingServer.EnvironmentSetSsilQuality((RenderingServer.EnvironmentSsilQuality)int.Parse(text), true, 0.5f, 4, 50, 300); return; }
        if (name == "focus")
        {
            if (_free is null) return;
            var at = Numbers(text);
            if (at[0] > 0) new Play.ShotFocus(at[0], at[1], at[2]).Set(_free); else Play.ShotFocus.Clear(_free);
            return;
        }
        if (name == "masts")
        {
            foreach (var old in _view.GetChildren().OfType<SpotLight3D>().Where(s => s.Name.ToString().StartsWith("flood")).ToList()) old.QueueFree();
            foreach (var lamp in _view.Site.Lamps.Where(l => l.Id.StartsWith("mast")))
            {
                var flood = new SpotLight3D { Name = "flood", LightColor = new Color(1f, 0.86f, 0.66f), LightEnergy = Numbers(text)[0], SpotRange = 24, SpotAngle = 62, SpotAttenuation = 0.9f, SpotAngleAttenuation = 0.6f, ShadowEnabled = true, ShadowBlur = 1.5f };
                _view.AddChild(flood);
                var at = new Vector3((float)lamp.At.X, _view.HeightAt((float)lamp.At.X, (float)lamp.At.Z) + (float)lamp.Height, (float)lamp.At.Z);
                // Beside the mast, over the yard: from its middle the mast itself would shade a strip of it.
                var side = new Vector3(-at.X, 0, -at.Z).Normalized();
                flood.LookAtFromPosition(at + side * 1.0f - Vector3.Up * 0.5f, at + side * 1.5f - Vector3.Up * 2.5f, Vector3.Forward);
            }
            return;
        }
        if (name.StartsWith("node.")) { foreach (var node in _view.GetChildren().OfType<Node3D>().Where(n => n.Name.ToString().StartsWith(name[5..]))) node.Visible = text == "true"; return; }
        if (name == "quality.gihalf") { RenderingServer.GISetUseHalfResolution(text == "true"); return; }
        if (name == "voxel")
        {
            if (_voxel is null)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                _voxel = new VoxelGI { Size = new Vector3(64, 12, 56), Position = new Vector3(4, 4, 0), Subdiv = (VoxelGI.SubdivEnum)int.Parse(text) };
                _host.AddChild(_voxel);
                _voxel.Bake(_view);
                GD.Print($"voxels baked in {clock.ElapsedMilliseconds} ms, {_voxel.Data is not null}");
            }
            _voxel.Visible = text != "-1";
            return;
        }
        if (name == "sun.at")
        {
            var (b, h) = (Mathf.DegToRad(Numbers(text)[0]), Mathf.DegToRad(Numbers(text)[1]));
            _view.Sun.LookAtFromPosition(new Vector3(Mathf.Sin(b) * Mathf.Cos(h), Mathf.Sin(h), -Mathf.Cos(b) * Mathf.Cos(h)) * 50, Vector3.Zero, Vector3.Up);
            _view.Air.SkyRotation = new Vector3(0, -(b - Mathf.DegToRad(216.2f)), 0);
            var way = _view.Sun.GlobalPosition.Normalized();
            Bounce.Tell(Bounce.Work(_view.Site, way, GD.Load<Texture2D>("res://assets/site/ground_tone.png").GetImage()), way, _view.Sun.LightColor, _view.Sun.LightEnergy, _view.Air.AmbientLightEnergy);
            return;
        }
        GodotObject on = name.StartsWith("sun.") ? _view.Sun : _view.Air;
        name = name[4..];
        on.Set(name, text switch { "true" => true, "false" => false, _ when text.Contains(',') => new Color(Numbers(text)[0], Numbers(text)[1], Numbers(text)[2]), _ when on.Get(name).VariantType == Variant.Type.Int => int.Parse(text), _ => Numbers(text)[0] });
    }

    private VoxelGI? _voxel;

    private static string? Value2(string name) { var all = OS.GetCmdlineUserArgs(); var i = Array.IndexOf(all, name); return i >= 0 && i + 1 < all.Length ? all[i + 1] : null; }

    /// <summary>Soldiers of both sides, to judge by how they stand off the ground: <c>--men "us,x,z,facing them,x,z,facing"</c>, by spaces.</summary>
    private void Men(Node host, string list)
    {
        var n = 0;
        foreach (var one in list.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var part = one.Split(',');
            var at = Numbers(string.Join(',', part[1..4]));
            var look = part[0] == "us" ? SoldierLook.Squad(new[] { SoldierRole.Leader, SoldierRole.Gunner, SoldierRole.Scout, SoldierRole.Marksman }[n % 4]) : SoldierLook.Enemy(new[] { SoldierRole.Sentry, SoldierRole.Patrolman, SoldierRole.Sergeant }[n % 3]);
            var man = Soldier.Create(look with { Seed = n++ });
            host.AddChild(man);
            man.PlaceAt(new Vector3(at[0], _view.HeightAt(at[0], at[1]), at[1]), at[2]);
            if (part.Length > 4) _ = man.SetStance(SoldierStance.Crouched);
        }
    }

    /// <summary>Plain figures of the right size at the places, to judge scale and contrast by.</summary>
    /// <summary>Real soldiers of theirs on every side of each pod and machine: whatever is painted, they must stand off it.</summary>
    private void Foes(Node host, Site site)
    {
        var n = 0;
        foreach (var prop in site.Props.Where(p => p.Look is "container" or "container-stack" or "carrier" or "rover" or "crate-tall" or "wreck" or "generator"))
            foreach (var (u, v) in new[] { (0.22, 1.0), (-0.22, -1.0), (1.0, 0.0) })
            {
                var at = Plan.ToWorld(prop.Centre, prop.TurnDegrees, u == 1 ? prop.Width / 2 + 0.7 : u * prop.Width, v * (prop.Depth / 2 + 0.65));
                var man = Soldier.Create(SoldierLook.Enemy(new[] { SoldierRole.Sentry, SoldierRole.Trooper, SoldierRole.Sergeant }[n % 3]) with { Seed = n });
                host.AddChild(man);
                man.PlaceAt(new Vector3((float)at.X, _view.HeightAt((float)at.X, (float)at.Z), (float)at.Z), n++ * 77 % 360);
            }
    }

    private void People(Node host, Site site)
    {
        // The squad in pale kit, the garrison nearly black: both have to stand off the ground.
        Color squad = new(0.60f, 0.59f, 0.54f), garrison = new(0.13f, 0.12f, 0.125f);
        var extra = new[] { (-10.0, 9.0), (2.0, 6.5), (15.5, -2.0), (-15.0, -9.5), (29.0, -9.0), (-31.0, 14.0), (11.0, 21.5), (4.0, -12.5) }.Select((at, i) => new Place($"extra-{i}", PlaceKind.Start, new Point(at.Item1, at.Item2), 1, i * 47));
        foreach (var place in site.Places.Where(p => p.Kind is PlaceKind.Post or PlaceKind.Patrol or PlaceKind.Rest or PlaceKind.Start).Concat(extra))
        {
            var skin = new StandardMaterial3D { AlbedoColor = place.Kind == PlaceKind.Start ? squad : garrison, Roughness = 0.7f };
            var man = new Node3D { Position = new Vector3((float)place.At.X, _view.HeightAt((float)place.At.X, (float)place.At.Z), (float)place.At.Z), RotationDegrees = new Vector3(0, -(float)place.FacingDegrees, 0) };
            void Limb(Vector3 at, float r, float h, Vector3 tilt = default) => man.AddChild(new MeshInstance3D { Mesh = new CapsuleMesh { Radius = r, Height = h }, Position = at, RotationDegrees = tilt, MaterialOverride = skin });
            Limb(new Vector3(-0.12f, 0.42f, 0), 0.10f, 0.86f);
            Limb(new Vector3(0.12f, 0.42f, 0), 0.10f, 0.86f);
            Limb(new Vector3(0, 1.12f, 0), 0.20f, 0.72f);
            Limb(new Vector3(0, 1.64f, 0), 0.13f, 0.30f);
            Limb(new Vector3(0.1f, 1.22f, -0.28f), 0.04f, 0.8f, new Vector3(90, 12, 0));
            host.AddChild(man);
        }
    }

    /// <summary>One thing off at a time, round and round in one run, so that whatever else the machine is doing falls on all of them alike.</summary>
    private List<(string Name, Action<bool> Switch, List<double> Times)>? _trials;

    private readonly ShaderMaterial _nothing = new() { Shader = new Shader { Code = "shader_type spatial; render_mode unshaded; void vertex() { VERTEX = vec3(0.0); }" } };

    private void StartTrials()
    {
        List<Node> All(string type) => _view.FindChildren("*", type, true, false).ToList();
        void Show(IEnumerable<Node> nodes, bool on) { foreach (var n in nodes) ((Node3D)n).Visible = on; }
        var spots = All("SpotLight3D").Cast<SpotLight3D>().Where(s => s.Visible && s.GetParent() == _view).ToList();
        var shadowed = spots.Where(s => s.ShadowEnabled).ToList();
        var omnis = All("OmniLight3D").Cast<OmniLight3D>().Where(o => o.Visible).ToList();
        IEnumerable<Node> Named(string start) => _view.GetChildren().Where(n => n.Name.ToString().StartsWith(start));
        _trials = new()
        {
            ("everything", _ => { }, new()),
            ("no glow", on => _view.Air.GlowEnabled = on, new()),
            ("no sun shadow", on => _view.Sun.ShadowEnabled = on, new()),
            ("no lamp shadows", on => { foreach (var s in shadowed) s.ShadowEnabled = on; }, new()),
            ("no spots", on => Show(spots, on), new()),
            ("no omnis", on => Show(omnis, on), new()),
            ("no msaa", on => _bench!.Msaa3D = on ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Disabled, new()),
            ("no ground", on => Show(Named("ground"), on), new()),
            ("no scrub or stones", on => Show(Named("s").Where(n => n.Name.ToString()[1] is 'c' or 't'), on), new()),
            ("no turf", on => Show(Named("turf"), on), new()),
            ("no grit", on => Show(Named("grit"), on), new()),
            ("no fences", on => Show(Named("fence"), on), new()),
            ("no beams", on => Show(Named("beam"), on), new()),
            ("no yard", on => Show(Named("yard"), on), new()),
            ("no room lamps", on => _view.Mute = on ? null : "in-", new()),
            ("no daylight in", on => _view.Mute = on ? null : "day-", new()),
            ("no wear on walls", on => { foreach (var m in _view.Within) m.SetShaderParameter("weather", on ? 0.12f : 1f); }, new()),
            ("no marks in rooms", on => { foreach (var part in _view.GetChildren().OfType<MeshInstance3D>().Where(p => p.Name.ToString().EndsWith("_in") || p.Name.ToString().StartsWith("room_"))) if (part.Mesh.GetSurfaceCount() > 1) part.SetSurfaceOverrideMaterial(1, on ? null : _nothing); }, new()),
            ("no floors", on => Show(Named("floor"), on), new()),
            ("no rooms at all", on => Show(_view.GetChildren().Where(n => n.Name.ToString().EndsWith("_in") || n.Name.ToString().StartsWith("room_")), on), new()),
            ("no outdoors", on => Show(Named("ground").Concat(Named("yard")).Concat(Named("fence")).Concat(Named("s")).Where(n => n is VisualInstance3D), on), new()),
            ("no panes", on => Show(Named("glass"), on), new()),
            ("no site", on => _view.Visible = on, new()),
        };
        _trials[0].Switch(false);
    }

    private void Trial()
    {
        const int each = 26, skip = 10, rounds = 4;
        var step = _frame / each;
        var (_, change, times) = _trials![step % _trials.Count];
        if (_frame % each == skip) times.Add(0);
        if (_frame % each == 0) change(false);
        if (_frame % each > skip) times.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(_bench!.GetViewportRid()));
        if (_frame % each == each - 1) change(true);
        if (_frame < each * _trials.Count * rounds) return;
        var whole = Middle(_trials[0].Times);
        foreach (var t in _trials) GD.Print($"{t.Name,-20} {Middle(t.Times),6:F2} ms  saves {whole - Middle(t.Times),6:F2}");
        GetTree().Quit();
        static double Middle(List<double> v) { var s = v.Where(x => x > 0).OrderBy(x => x).ToList(); return s[s.Count / 4]; }
    }

    public override void _Process(double delta)
    {
        _frame++;
        if (_trials is not null)
        {
            Trial();
            return;
        }
        if (_bench is not null)
        {
            if (_frame > 60)
            {
                _gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(_bench.GetViewportRid()));
                _cpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(_bench.GetViewportRid()));
            }
            if (_frame < 210) return;
            _gpu.Sort();
            _cpu.Sort();
            GD.Print($"{System.IO.Path.GetFileNameWithoutExtension(Value("--shot") ?? "")} 3840x2160, {_bench!.Scaling3DMode} {_bench.Scaling3DScale:F2}: GPU median {_gpu[_gpu.Count / 2]:F2} ms, 90% {_gpu[_gpu.Count * 9 / 10]:F2} ms; CPU draw {_cpu[_cpu.Count / 2]:F2} ms; "
                + $"{RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} draws, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1000}k triangles, "
                + $"{RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576} MB video memory");
            if (Value("--shot") is { } kept && Has("--keep")) _bench.GetTexture().GetImage().SavePng(kept);
            if (_batch.Count > 0)
            {
                _args = _batch.Dequeue();
                _frame = 0;
                _gpu.Clear();
                _cpu.Clear();
                Set();
                return;
            }
            GetTree().Quit();
            return;
        }
        if (Value("--shot") is not { } path || _frame < 24) return;
        if (Has("--sink"))
        {
            // Every frame while the walls come down round what is open: with --fixed-fps 60.
            var opened = (Value("--open") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
            if (_frame is 24 or 50) foreach (var id in opened) _view.ShowInterior(id, _frame == 50);
            if (_frame >= 48 && _frame < 74) GetViewport().GetTexture().GetImage().SavePng(path.Replace(".png", $"_{_frame - 48:00}.png"));
            if (_frame == 76) GetTree().Quit();
            return;
        }
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"wrote {path}");
        if (_batch.Count > 0)
        {
            _args = _batch.Dequeue();
            _frame = 0;
            Set();
            return;
        }
        SetProcess(false);
        GetTree().Quit();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.Keycode)
        {
            case Key.Escape: GetTree().Quit(); break;
            case Key.R: _roofs = !_roofs; foreach (var b in _view.Site.Buildings) _view.ShowInterior(b.Id, _roofs); break;
            case Key.L: _view.SetAlarm(_alarm = !_alarm); break;
            case Key.O: _doors = !_doors; foreach (var d in _view.Site.Doors) _view.SetDoor(d.Id, _doors); break;
            case Key.G: foreach (var w in _view.Site.Walls.Where(w => w.Matter == Matter.Glass)) _view.BreakGlass(w.Id); break;
            case Key.C: _view.SetCoreTaken(true); break;
        }
    }
}
