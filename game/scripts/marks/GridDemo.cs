using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Hexcom.Game.Fx;
using Hexcom.Game.Soldiers;
using Hexcom.Rules;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Game;

/// <summary>The grid on the ground of the real site, with staged people: who can go where, what covers and what a guard would notice is made up here by rough means, and not by the rules.</summary>
/// <remarks>
/// <code>bash run.sh 80 res://scenes/GridDemo.tscn --shot out --views yard,hall --size 3840x2160</code>
/// The views are named in <see cref="Views"/>; <c>door-45-30-12</c> is one seen from elsewhere: yaw, pitch, metres. <c>--clean</c> leaves the grid out, <c>--part 0.2,0.2,0.5,0.5</c> keeps a piece of the picture at its full size,
/// <c>--slide 8</c> takes so many pictures while the camera drifts (<c>--drift</c> metres a frame), <c>--time</c> measures the card with and without, <c>--without zones,cover…</c> leaves parts out, <c>--far 15</c> is how far the camera stands, <c>--lines 1</c> how strong the thin lines are.
/// </remarks>
public partial class GridDemo : Node3D
{
    private sealed record Stage(double X, double Z, double ToX, double ToZ, float Yaw, double FocusX, double FocusZ)
    {
        public (double X, double Z, float Facing)[] Guards { get; init; } = [];
        public (double X, double Z)[] Mates { get; init; } = [];
        public string Open { get; init; } = "";
        public bool Dark { get; init; }
        public float Pitch { get; init; } = 50f;
        public float Distance { get; init; } = 26f;
        public (double X, double Z)? Blast { get; init; }
        public bool Shoots { get; init; }
        public (double X, double Z)? Smoke { get; init; }
        public bool Over { get; init; }
        public bool Marked { get; init; }
        public (double X, double Z)? Out { get; init; }

        /// <summary>A door to stand before, on the side where the building is; the places above do not count then.</summary>
        public string? Door { get; init; }
    }

    private static readonly Dictionary<string, Stage> Views = new()
    {
        // Sand and things to hide behind, with a guard who looks across it.
        ["yard"] = new(-7, 12, -5.5, 5.5, 20, -4, 7) { Guards = [(4, -1, 200)], Mates = [(-9, 13), (4.6, 4.5)] },
        ["sand"] = new(-30, 24, -27, 17, 0, -28, 20) { Mates = [(-31, 26)] },
        ["slope"] = new(34, 20, 37, 15, 330, 31, 17) { Mates = [(30, 14)], Guards = [(28.5, 13.5, 90)] },
        ["hall"] = new(4, 0, 4, -10, 0, 4, -7) { Open = "main", Guards = [(9, -14, 250)] },
        ["dark"] = new(1, -15.5, 8, -10, 0, 4, -12) { Open = "main", Guards = [(9, -14, 250)], Dark = true },
        // The shot goes behind the barracks; smoke lies over the grid.
        ["roof"] = new(-12, 1, -12, 1, 0, -21, 1) { Guards = [(-31, -1, 90)], Shoots = true, Distance = 32 },
        ["smoke"] = new(-7, 12, -5.5, 5.5, 20, -4, 7) { Mates = [(-9, 13), (-4, 10)], Smoke = (-3, 8) },
        // Three who know more and more, each looking another way.
        ["guards"] = new(-7, 12, -7, 12, 20, -3, 5) { Guards = [(-5, 3, 300), (-1, 4, 90), (2, 2, 200)] },
        ["marks"] = new(-7, 9, -7, 5, 20, -5, 7) { Distance = 8, Pitch = 45, Marked = true },
        // Somebody gets over whatever low thing is nearest to the place.
        ["vault"] = new(-7, 7, -7, 5, 20, -6, 6.5) { Distance = 14, Over = true },
        // In the command block, before its shut front door. What covers him there has to be plain from everywhere.
        ["door"] = new(0, 0, 0, 0, 180, 0, 0) { Open = "main", Door = "main-front" },
        // A way out round the place he looks at, half of it in sight of the guard.
        ["leave"] = new(-7, 12, -5.5, 8.5, 20, -4, 7) { Guards = [(4, -1, 200)], Mates = [(-9, 13)], Out = (-3, 7) },
        ["throw"] = new(-7, 12, -7, 12, 20, -3, 5) { Guards = [(1, 1, 200)], Mates = [(-9, 13)], Blast = (0, 1) },
        ["shot"] = new(-7, 12, -7, 12, 20, -3, 5) { Guards = [(1, 1, 200)], Mates = [(-9, 13)], Shoots = true },
    };

    private readonly Queue<string> _views = new();
    private readonly List<Node> _people = new();
    private readonly List<double> _with = new(), _without = new();
    private SubViewport _screen = null!;
    private SiteView _view = null!;
    private Field _field = null!;
    private Marks _marks = null!;
    private Camera3D _camera = null!;
    private Effects _effects = null!;
    private GridView _shown = new();
    private string _name = "";
    private int _frame;
    private Vector3 _eye;

    /// <summary>A view by its name, or seen from elsewhere: <c>door-45-30-12</c> is with a yaw of 45, 30 degrees steep and from 12 m.</summary>
    private Stage Staged(string name)
    {
        var words = name.Split('-');
        var stage = Views[words[0]];
        if (words.Length == 4) stage = stage with { Yaw = int.Parse(words[1]), Pitch = int.Parse(words[2]), Distance = int.Parse(words[3]) };
        if (stage.Door is not { } id) return stage;
        var door = _view.Site.Doors.First(d => d.Id == id);
        var inside = _view.Site.Buildings.First(b => b.Id == stage.Open).Outline.Aggregate(Vector2.Zero, (sum, p) => sum + new Vector2((float)p.X, (float)p.Z) / 6f);
        var middle = new Vector2((float)(door.A.X + door.B.X), (float)(door.A.Z + door.B.Z)) / 2f;
        var along = new Vector2((float)(door.B.X - door.A.X), (float)(door.B.Z - door.A.Z)).Normalized();
        var off = along.Orthogonal();
        if (off.Dot(inside - middle) < 0f) off = -off;
        Vector2 to = middle + off * 0.6f, from = to + along * 2f, mate = to - along * 1.6f;
        return stage with { X = from.X, Z = from.Y, ToX = to.X, ToZ = to.Y, FocusX = to.X, FocusZ = to.Y, Mates = [(mate.X, mate.Y)] };
    }

    private static string? Value(string name) => OS.GetCmdlineUserArgs() is var a && Array.IndexOf(a, name) is >= 0 and var i && i + 1 < a.Length ? a[i + 1] : null;

    private static bool Has(string name) => OS.GetCmdlineUserArgs().Contains(name);

    public override void _Ready()
    {
        var size = (Value("--size") ?? "1920x1080").Split('x').Select(int.Parse).ToArray();
        // As in the raid: what the card cannot fill in time is drawn smaller and scaled up.
        var share = size[1] > 1700 ? 0.55f : 1f;
        _screen = new SubViewport
        {
            Size = new Vector2I(size[0], size[1]), UseTaa = true, Scaling3DScale = share, RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            Scaling3DMode = share < 1f ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear,
        };
        AddChild(_screen);
        GetViewport().Disable3D = true;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        RenderingServer.ViewportSetMeasureRenderTime(_screen.GetViewportRid(), true);

        var site = Outpost.Build();
        _view = new SiteView(site);
        _field = new Field(site);
        _marks = new Marks { Immediate = true, Brightness = 1.7f };
        _effects = new Effects { GroundAt = _view.HeightAt };
        _camera = new Camera3D { Fov = TacticalCamera.FieldOfView, Near = 0.3f, Far = 9000f };
        foreach (var node in new Node[] { _view, _marks, _effects, _camera }) _screen.AddChild(node);
        foreach (var name in (Value("--views") ?? "yard").Split(',')) _views.Enqueue(name);
        Next();
    }

    private void Next()
    {
        _name = _views.Dequeue();
        _frame = 0;
        foreach (var one in _people) one.QueueFree();
        _people.Clear();
        var stage = Staged(_name);
        if (Value("--far") is { } far) stage = stage with { Distance = float.Parse(far, CultureInfo.InvariantCulture) };
        if (stage.Over)
        {
            var (from, to) = _field.Standable().Where(h => Hex.At(stage.X, stage.Z).DistanceTo(h) < 12).SelectMany(h => _field.StepsFrom(h).Where(s => s.Kind == StepKind.Vault).Select(s => (From: h, s.To)))
                .MinBy(p => Hex.At(stage.X, stage.Z).DistanceTo(p.From));
            var ((ax, az), (bx, bz)) = (from.Centre, to.Centre);
            stage = stage with { X = 2 * ax - bx, Z = 2 * az - bz, ToX = bx, ToZ = bz, FocusX = ax, FocusZ = az };
        }
        foreach (var building in _view.Site.Buildings) _view.ShowInterior(building.Id, stage.Open.Split(',').Contains(building.Id));
        _view.SetPower(!stage.Dark);
        _view.Settle();

        var focus = new Vector3((float)stage.FocusX, _view.GroundAt((float)stage.FocusX, (float)stage.FocusZ), (float)stage.FocusZ);
        float yaw = Mathf.DegToRad(stage.Yaw), pitch = Mathf.DegToRad(stage.Pitch);
        _eye = focus + new Vector3(-Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch)) * stage.Distance;
        _camera.LookAtFromPosition(_eye, focus);
        _camera.Current = true;

        Put(SoldierLook.Squad(SoldierRole.Leader), Free(stage.X, stage.Z), 0f);
        foreach (var (x, z) in stage.Mates) Put(SoldierLook.Squad(SoldierRole.Scout), Free(x, z), 40f);
        foreach (var (x, z, facing) in stage.Guards) Put(SoldierLook.Enemy(SoldierRole.Sentry), Free(x, z), facing);
        if (stage.Marked) Mark(focus);
        if (stage.Smoke is { } cloud) _effects.SetSmoke("s", Place(Free(cloud.X, cloud.Z)).At, 3f, 2.2f, (x, z) => new Vector2(x - (float)cloud.X, z - (float)cloud.Z).Length() < 3f, grown: true);
        else _effects.ClearAllSmoke();
        if (Value("--lines") is { } lines) _marks.GridLines = float.Parse(lines, CultureInfo.InvariantCulture);
        _shown = Has("--clean") || stage.Marked ? new GridView() : Fill(stage);
        _marks.ShowGrid(_shown);
        GD.Print($"{_name}: {_shown.Reach?.Hexes.Count} hexes, {_shown.Path.Count} steps, {_shown.Cover.Count} sides, {_shown.Zones.Count} noticed");
    }

    private void Put(SoldierLook look, Hex hex, float facing)
    {
        var man = Soldier.Create(look);
        _screen.AddChild(man);
        man.PlaceAt(Place(hex).At, facing);
        man.SetThrough(look.Faction == Faction.Squad ? new Color(0.70f, 0.86f, 0.94f, 0.55f) : new Color(0.95f, 0.40f, 0.30f, 0.60f));
        _people.Add(man);
    }

    /// <summary>Somebody has walked across the sand, been shot at behind the block, and a grenade has gone off.</summary>
    private void Mark(Vector3 focus)
    {
        for (var i = 0; i < 60; i++)
        {
            var at = focus + new Vector3(-4f + i * 0.36f % 11f, 0f, 1.6f + i / 30 * 0.8f + (i % 2 == 0 ? 0.09f : -0.09f));
            _effects.Tread(at with { Y = _view.HeightAt(at.X, at.Z) }, 90f);
        }
        for (var i = 0; i < 14; i++)
        {
            var from = focus + new Vector3(-1.5f + i * 0.2f, 0.45f + i % 4 * 0.13f, 4f);
            for (var far = 0f; far < 8f; far += 0.02f)
                if (Top(from.X, from.Z - far) > from.Y - focus.Y) { _effects.Impact(Fx.Surface.Concrete, from + Vector3.Forward * far, Vector3.Back); break; }
        }
        _effects.Explode(focus + new Vector3(3f, 0f, 0.5f) is var burst ? burst with { Y = _view.HeightAt(burst.X, burst.Z) } : default, 4f);
    }

    private Hex Free(double x, double z) => _field.Nearest(new Point(x, z)) ?? Hex.At(x, z);

    private GridHex Place(Hex hex) => new(hex, (float)_field.Stand(hex).Y);

    // ---- made up ---------------------------------------------------------------------------------------------------------------

    private GridView Fill(Stage stage)
    {
        const double fires = 8, all = 16;
        var without = (Value("--without") ?? "").Split(',');
        var me = Free(stage.X, stage.Z);
        var taken = stage.Mates.Select(m => Free(m.X, m.Z)).Concat(stage.Guards.Select(g => Free(g.X, g.Z))).ToHashSet();
        var guards = stage.Guards.Select(g => (At: Free(g.X, g.Z), g.Facing)).ToList();

        var cost = new Dictionary<Hex, (double Cost, Hex From, StepKind Kind)> { [me] = (0, me, StepKind.Walk) };
        var queue = new PriorityQueue<Hex, double>();
        queue.Enqueue(me, 0);
        while (queue.TryDequeue(out var hex, out var spent))
        {
            if (spent > cost[hex].Cost + 1e-9) continue;
            foreach (var step in _field.StepsFrom(hex))
            {
                var (ax, az) = hex.Centre;
                var (bx, bz) = step.To.Centre;
                var total = spent + Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz)) + (step.Kind is StepKind.Vault or StepKind.Doorway && !stage.Over ? 1.5 : 0);
                if (total > all + 4.5 || taken.Contains(step.To) || cost.TryGetValue(step.To, out var old) && old.Cost <= total) continue;
                cost[step.To] = (total, hex, step.Kind);
                queue.Enqueue(step.To, total);
            }
        }

        var to = Free(stage.ToX, stage.ToZ);
        var path = new List<GridStep>();
        for (var at = to; cost.TryGetValue(at, out var way); at = way.From)
        {
            path.Insert(0, new GridStep(Place(at), way.Kind switch { StepKind.Vault => StepBy.Vault, StepKind.Ladder => StepBy.Ladder, StepKind.Doorway => StepBy.Door, _ => StepBy.Walk },
                way.Kind == StepKind.Vault ? (float)Between(at, way.From) : 0f));
            if (at == me) break;
        }

        var cover = new List<CoverSide>();
        // As in the raid: round it only where one step leads.
        foreach (var hex in _field.StepsFrom(to).Where(s => s.Kind == StepKind.Walk && cost.ContainsKey(s.To)).Select(s => s.To).Distinct().Prepend(to))
        {
            var sides = Enumerable.Range(0, 6).Select(i => (int)_field.CoverOf(hex)[i]).ToArray();
            var flanked = guards.Any(g =>
            {
                if (!Sees(g.At, hex, 1.5)) return false;
                var (hx, hz) = hex.Centre;
                var (gx, gz) = g.At.Centre;
                var towards = Enumerable.Range(0, 6).MaxBy(i => hex.Neighbour(i).Centre is var n ? (n.X - hx) * (gx - hx) + (n.Z - hz) * (gz - hz) : 0);
                return sides[towards] == 0;
            });
            for (var i = 0; i < 6; i++) if (sides[i] != 0) cover.Add(new CoverSide(Place(hex), i, sides[i], flanked));
            if (flanked && hex == to) cover.Add(new CoverSide(Place(hex), 0, 0, true));
        }

        var zones = new List<NoticedHex>();
        foreach (var guard in guards)
        {
            var (gx, gz) = guard.At.Centre;
            foreach (var hex in _field.Standable().Where(h => h.DistanceTo(guard.At) <= 25))
            {
                var (x, z) = hex.Centre;
                var metres = Math.Sqrt((x - gx) * (x - gx) + (z - gz) * (z - gz));
                var off = Math.Abs(Mathf.Wrap((float)(Math.Atan2(x - gx, gz - z) * 180 / Math.PI) - guard.Facing, -180f, 180f));
                if (metres > 3 && (off > 60 || metres > 25) || hex == guard.At || !Sees(guard.At, hex, 1.5)) continue;
                zones.Add(new NoticedHex(Place(hex), metres <= 12 ? NoticeLevel.Alerted : NoticeLevel.Suspicious));
            }
        }

        var hexes = cost.Where(c => c.Value.Cost <= all).Select(c => new ReachHex(Place(c.Key), c.Value.Cost <= fires ? ReachClass.Fires : ReachClass.Arrives)).ToList();
        var view = new GridView
        {
            Units = stage.Mates.Select(m => new GridUnit(Place(Free(m.X, m.Z)), UnitKind.Ours)).Append(new GridUnit(Place(me), UnitKind.Chosen))
                .Concat(guards.Select((g, i) => new GridUnit(Place(g.At), UnitKind.Theirs, i == 0 ? null : (NoticeLevel)(i % 2), Facing: g.Facing, Next: i == 0 ? null : g.Facing + 75f * i))).ToList(),
            Reach = without.Contains("reach") ? null : new GridReach(hexes, cost.Where(c => c.Value.Cost > all).Select(c => Place(c.Key)).Concat(taken.Select(Place)).ToList()),
            Zones = without.Contains("zones") ? [] : zones,
            Leaves = stage.Out is { } out_ ? hexes.Select(r => r.Place).Where(p => p.Hex.DistanceTo(Hex.At(out_.X, out_.Z)) <= 4).ToList() : [],
            Cover = without.Contains("cover") ? [] : cover,
            Path = without.Contains("path") ? [] : path,
            Pointer = without.Contains("pointer") ? null : new GridPointer(Place(to)),
        };
        if (stage.Blast is { } blast)
        {
            var burst = Free(blast.X, blast.Z);
            return view with
            {
                Path = [], Cover = [], Pointer = null, Zones = [],
                Blast = new BlastArea(Place(burst).At, 4f, _field.Standable().Where(h => h.DistanceTo(burst) <= 5 && Place(h).At.DistanceTo(Place(burst).At) <= 4f && Sees(burst, h, 0.5)).Select(Place).ToList()),
            };
        }
        if (stage.Shoots)
            return view with { Path = [], Cover = [], Zones = [], Pointer = new GridPointer(Place(guards[0].At), PointerKind.Attack), Aim = new AimLine(Place(me).At + Vector3.Up * 1.45f, Place(guards[0].At).At + Vector3.Up * 1.2f) };
        return view;
    }

    /// <summary>How high the highest thing is that stands between the middles of two hexes, above the ground of the first.</summary>
    private double Between(Hex from, Hex to)
    {
        var (ax, az) = from.Centre;
        var (bx, bz) = to.Centre;
        var most = 0.0;
        for (var i = 1; i <= 6; i++) most = Math.Max(most, Top(ax + (bx - ax) * i / 7, az + (bz - az) * i / 7));
        return most;
    }

    private bool Sees(Hex from, Hex to, double height)
    {
        var (ax, az) = from.Centre;
        var (bx, bz) = to.Centre;
        var steps = Math.Max(2, from.DistanceTo(to) * 4);
        for (var i = 2; i < steps - 1; i++) if (Top(ax + (bx - ax) * i / steps, az + (bz - az) * i / steps) > height) return false;
        return true;
    }

    private double Top(double x, double z)
    {
        var most = 0.0;
        foreach (var w in _view.Site.Walls) if (w.Matter != Matter.Glass && w.Foot < 1 && Off(w.A, w.B) < w.Thickness / 2) most = Math.Max(most, w.Height);
        foreach (var d in _view.Site.Doors) if (Off(d.A, d.B) < 0.1) most = Math.Max(most, d.Height);
        foreach (var p in _view.Site.Props)
        {
            var turn = p.TurnDegrees * Math.PI / 180;
            double dx = x - p.Centre.X, dz = z - p.Centre.Z;
            if (Math.Abs(dx * Math.Cos(turn) + dz * Math.Sin(turn)) < p.Width / 2 && Math.Abs(dz * Math.Cos(turn) - dx * Math.Sin(turn)) < p.Depth / 2) most = Math.Max(most, p.Height);
        }
        return most;

        double Off(Point a, Point b)
        {
            double ux = b.X - a.X, uz = b.Z - a.Z, t = Math.Clamp(((x - a.X) * ux + (z - a.Z) * uz) / (ux * ux + uz * uz), 0, 1);
            return Math.Sqrt(Math.Pow(x - a.X - t * ux, 2) + Math.Pow(z - a.Z - t * uz, 2));
        }
    }

    // ---- pictures --------------------------------------------------------------------------------------------------------------

    public override void _Process(double delta)
    {
        _frame++;
        var ready = Views[_name.Split('-')[0]].Marked ? 1000 : 30;
        if (Has("--time") && _measuring) { Measure(); return; }
        var slide = int.Parse(Value("--slide") ?? "0");
        if (slide > 0 && _frame > ready) _camera.GlobalPosition = _eye + _camera.GlobalBasis.X * float.Parse(Value("--drift") ?? "0.02", CultureInfo.InvariantCulture) * (_frame - ready);
        if (_frame < ready) return;
        if (slide > 0 ? _frame < ready + 10 : _frame > ready) return;
        Keep(slide > 0 ? $"{_name}_{_frame - ready - 10:00}" : _name);
        if (slide > 0 && _frame < ready + 10 + slide) return;
        if (_views.Count > 0) Next();
        else if (Has("--time")) (_measuring, _frame) = (true, 0);
        else GetTree().Quit();
    }

    private bool _measuring;
    private Marks? _other;

    private void Keep(string name)
    {
        var picture = _screen.GetTexture().GetImage();
        if (Value("--part") is { } part)
        {
            var p = part.Split(',').Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
            picture = picture.GetRegion(new Rect2I((int)(p[0] * picture.GetWidth()), (int)(p[1] * picture.GetHeight()), (int)(p[2] * picture.GetWidth()), (int)(p[3] * picture.GetHeight())));
        }
        picture.SaveJpg($"{Value("--shot")}_{name}.jpg", 0.93f);
    }

    /// <summary>The grid on and off by turns, so that whatever else the card does falls on both alike.</summary>
    private void Measure()
    {
        const int each = 30;
        // Any mark at all has the engine keep the depth and the normals: that is paid for already, and not by the grid.
        if (_other is null) { _screen.AddChild(_other = new Marks()); _other.ShowGhost(_shown.Pointer?.Place.At ?? Vector3.Zero, 0f); }
        if (_frame % each == 0) _marks.Visible = _frame / each % 2 == 0;
        if (_frame % each > 8 && _frame > 60) (_marks.Visible ? _with : _without).Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(_screen.GetViewportRid()));
        if (_frame < each * 20) return;
        _with.Sort();
        _without.Sort();
        GD.Print($"{_name} {_screen.Size}: card {_with[_with.Count / 2]:F2} ms with the grid, {_without[_without.Count / 2]:F2} without");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 0; i < 20; i++) GridField.Build(_shown.Reach, _shown.Zones, _shown.Leaves);
        GD.Print($"its field: {clock.Elapsed.TotalMilliseconds / 20:F1} ms on another thread");
        GetTree().Quit();
    }
}
