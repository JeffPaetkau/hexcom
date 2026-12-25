using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game;

/// <summary>
/// The outpost on its own, to be walked round and judged. Keys: R lifts the roofs, L the alarm, O the doors, G breaks glass, C takes the core.
/// </summary>
/// <remarks>
/// For pictures, after <c>--</c>: <c>--shot out.png</c>, <c>--focus x,z</c>, <c>--yaw</c>, <c>--pitch</c>, <c>--zoom</c>; or a free camera with
/// <c>--eye x,y,z --at x,y,z --fov 40</c>. <c>--open main,barracks</c> takes roofs off, <c>--doors</c> opens doors, <c>--alarm</c>, <c>--break</c>, <c>--taken</c>,
/// <c>--people</c> stands dummies at the places, <c>--size 1920x1080</c>. <c>--bench</c> draws at 3840 by 2160 with FSR at 0.67 off the screen and prints frame times. <c>--batch file</c> takes a picture for each line of arguments in a file.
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
        }

        var clock = System.Diagnostics.Stopwatch.StartNew();
        var site = Outpost.Build();
        _view = new SiteView(site);
        GD.Print($"built in {clock.ElapsedMilliseconds} ms");

        Node host = this;
        if (Has("--bench"))
        {
            _bench = new SubViewport { Size = new Vector2I(3840, 2160), Scaling3DMode = Viewport.Scaling3DModeEnum.Fsr, Scaling3DScale = 0.67f, Msaa3D = Viewport.Msaa.Msaa2X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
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
        if (Value("--batch") is { } list) foreach (var line in System.IO.File.ReadAllLines(list)) if (line.Trim().Length > 0) _batch.Enqueue(line.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (_batch.Count > 0) _args = _batch.Dequeue();
        Set();
        if (OS.GetCmdlineUserArgs().Contains("--people")) People(host, site);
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
            _free = new Camera3D { Fov = Value("--fov") is { } f ? Numbers(f)[0] : 45, Near = 0.1f, Far = 9000 };
            _host.AddChild(_free);
            _free.LookAtFromPosition(new Vector3(e[0], e[1], e[2]), new Vector3(a[0], a[1], a[2]), Vector3.Up);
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
        _view.SetPower(!Has("--dark"));
        _view.Settle();
    }

    /// <summary>Plain figures of the right size at the places, to judge scale and contrast by.</summary>
    private void People(Node host, Site site)
    {
        var skins = new[] { new Color(0.20f, 0.24f, 0.22f), new Color(0.36f, 0.15f, 0.12f), new Color(0.30f, 0.33f, 0.38f) };
        foreach (var place in site.Places.Where(p => p.Kind is PlaceKind.Post or PlaceKind.Patrol or PlaceKind.Rest or PlaceKind.Start))
        {
            var skin = new StandardMaterial3D { AlbedoColor = skins[(int)place.Kind % 3], Roughness = 0.7f };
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

    public override void _Process(double delta)
    {
        _frame++;
        if (_bench is not null)
        {
            if (_frame > 60)
            {
                _gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(_bench.GetViewportRid()));
                _cpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(_bench.GetViewportRid()));
            }
            if (_frame < 260) return;
            _gpu.Sort();
            _cpu.Sort();
            GD.Print($"3840x2160, FSR 0.67: GPU median {_gpu[_gpu.Count / 2]:F2} ms, 90% {_gpu[_gpu.Count * 9 / 10]:F2} ms; CPU draw {_cpu[_cpu.Count / 2]:F2} ms; "
                + $"{RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} draws, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1000}k triangles, "
                + $"{RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576} MB video memory");
            _bench.GetTexture().GetImage().SavePng(Value("--shot") ?? "bench.png");
            GetTree().Quit();
            return;
        }
        if (Value("--shot") is not { } path || _frame < 24) return;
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
