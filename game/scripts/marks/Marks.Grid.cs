using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules;

namespace Hexcom.Game.Fx;

public partial class Marks
{
    // As muted as the rest, but these two have to be told apart at a glance: XCOM's blue and yellow, in chalk and brass.
    public static readonly Color Fires = new(0.56f, 0.80f, 0.90f);
    public static readonly Color Arrives = new(0.95f, 0.80f, 0.52f);

    // Loud beside the others, for it is the one thing on the ground that says no.
    public static readonly Color Flanked = new(1f, 0.72f, 0.08f);

    private GridView _grid = new();
    private Projector? _hexes, _pointer, _walk, _hurdles, _shields, _aim, _struck, _units;
    private readonly MultiMesh _rings = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, UseColors = true, Mesh = new BoxMesh { Size = new Vector3(1.48f, 0.6f, 1.48f) } };
    private Task<GridField?>? _gridding;

    /// <summary>Draw the grid as it is at this moment; see <see cref="GridView"/>. Null takes all of it away.</summary>
    public void ShowGrid(GridView? view)
    {
        var (was, now) = (_grid, view ?? new GridView());
        _grid = now;
        if (!ReferenceEquals(was.Reach, now.Reach) || !Same(was.Zones, now.Zones))
        {
            // Some milliseconds of arithmetic, so it is done aside and put up a frame or two later.
            _gridding = Task.Run(() => GridField.Build(now.Reach, now.Zones));
            _running.RemoveAll(t => t.IsCompleted);
            _running.Add(_gridding);
            if (Immediate) { _gridding.Wait(); PutUpGrid(); }
        }
        if (was.Pointer != now.Pointer || !Same(was.Cover, now.Cover)) PutUpPointer(now);
        if (!Same(was.Path, now.Path) || !ReferenceEquals(was.Reach, now.Reach)) PutUpWalk(now);
        if (!Same(was.Cover, now.Cover) || was.Pointer?.Place.Hex != now.Pointer?.Place.Hex) PutUpShields(now);
        if (!Same(was.Units, now.Units)) PutUpUnits(now.Units);
        if (was.Aim != now.Aim) PutUpAim(now.Aim);
        if (!ReferenceEquals(was.Blast, now.Blast)) PutUpBlast(now.Blast);
    }

    public void HideGrid() => ShowGrid(null);

    private static bool Same<T>(IReadOnlyList<T> a, IReadOnlyList<T> b) => ReferenceEquals(a, b) || a.Count == 0 && b.Count == 0;

    /// <summary>How strong the thin lines round every hex are, 0 to 1. The borders, the wash and whatever else has to be known do not go by it.</summary>
    public float GridLines
    {
        set
        {
            if (_lines == value) return;
            _lines = value;
            _hexes?.Set("lines", value);
        }
    }

    private float _lines = 0.5f;

    private void PutUpGrid()
    {
        if (_gridding is not { IsCompleted: true } done) return;
        _gridding = null;
        if (done.IsFaulted) GD.PushError(done.Exception!.ToString());
        if (!done.IsCompletedSuccessfully || done.Result is not { } field) { _hexes?.Fade(); return; }

        _hexes ??= Add(new Projector("mark_grid", -2));
        _hexes.Set("lines", _lines);
        _hexes.Set("hexes", ImageTexture.CreateFromImage(field.Hexes.Picture()));
        _hexes.Set("window", field.Window.Shape);
        _hexes.Set("inside", ImageTexture.CreateFromImage(field.Inside.Picture()));
        _hexes.Set("open", ImageTexture.CreateFromImage(field.Open.Picture()));
        _hexes.Set("area", Corner(field.Area));
        Cover(_hexes, field.Area, field.Lowest, field.Highest);
        _hexes.Show();
    }

    private void PutUpPointer(GridView view)
    {
        if (view.Pointer is not { } pointer) { _pointer?.Fade(); return; }
        _pointer ??= Add(new Projector("mark_hexes", 6));
        _pointer.Rate = 20f;
        var tint = pointer.Kind switch { PointerKind.Move => new Color(0.86f, 0.95f, 1f), PointerKind.Attack => Theirs, PointerKind.Refused => new Color(0.62f, 0.62f, 0.66f), _ => Neutral };
        if (pointer.Kind is PointerKind.Move or PointerKind.Look && view.Cover.Any(c => c.Flanked && c.Place.Hex == pointer.Place.Hex)) tint = Flanked;
        Some(_pointer, [pointer.Place], tint, pointer.Place.At, 0f);
        _pointer.Set("edge", 0.032f);
        _pointer.Set("fill", 0.13f);
        _pointer.Set("barred", pointer.Kind == PointerKind.Refused);
    }

    private void PutUpBlast(BlastArea? blast)
    {
        if (blast is null) { _struck?.Fade(); return; }
        _struck ??= Add(new Projector("mark_hexes", 3));
        Some(_struck, blast.Hexes, blast.HitsOurs ? Theirs : new Color(0.93f, 0.56f, 0.30f), blast.At, blast.Radius);
        _struck.Set("edge", 0.022f);
        _struck.Set("fill", 0.15f);
    }

    /// <summary>A few hexes, and a circle round them if it has a radius.</summary>
    private static void Some(Projector mark, IReadOnlyList<GridHex> hexes, Color tint, Vector3 centre, float radius)
    {
        var window = HexWindow.Round(hexes.Select(h => h.Hex).Append(Hex.At(centre.X, centre.Z)), 1);
        var dots = new float[window.Columns * window.Rows * 4];
        foreach (var hex in hexes) (dots[window.At(hex.Hex) * 4], dots[window.At(hex.Hex) * 4 + 1]) = (hex.Y, 1f);
        mark.Set("hexes", ImageTexture.CreateFromImage(Drawing.Of(window.Columns, window.Rows, dots).Picture()));
        mark.Set("window", window.Shape);
        mark.Set(Param.Tint, tint);
        mark.Set(Param.Centre, centre);
        mark.Set(Param.Radius, radius);

        var low = new Vector2(centre.X, centre.Z) - Vector2.One * (radius + 0.2f);
        var high = new Vector2(centre.X, centre.Z) + Vector2.One * (radius + 0.2f);
        float lowest = centre.Y, highest = centre.Y;
        foreach (var hex in hexes)
        {
            var at = new Vector2(hex.At.X, hex.At.Z);
            (low, high, lowest, highest) = (low.Min(at - Vector2.One * 0.6f), high.Max(at + Vector2.One * 0.6f), Math.Min(lowest, hex.Y), Math.Max(highest, hex.Y));
        }
        Cover(mark, new Rect2(low, high - low), lowest, highest);
        mark.Show();
    }

    private void PutUpWalk(GridView view)
    {
        var steps = view.Path;
        if (steps.Count < 2) { _walk?.Fade(); _hurdles?.Fade(); return; }

        var fires = view.Reach?.Hexes.Where(h => h.Class == ReachClass.Fires).Select(h => h.Place.Hex).ToHashSet();
        var way = Curve.Through(steps.Select(s => new PathStop(s.Place.At, fires?.Contains(s.Place.Hex) != false ? ReachBand.Aimed : ReachBand.Spent)).ToList());
        _walk ??= Add(new Projector("mark_path", 2));
        _walk.Rate = 16f;
        _walk.Set("aimed", Fires);
        _walk.Set("spent", Arrives);
        Lay(_walk, way);

        // What stands in the way: an arch over what he vaults, a frame where he opens a door, a line up a ladder.
        var ribbon = new Ribbon();
        var any = false;
        for (var i = 1; i < steps.Count; i++)
        {
            if (steps[i].By == StepBy.Walk) continue;
            any = true;
            Vector3 a = steps[i - 1].Place.At, b = steps[i].Place.At;
            var tint = fires?.Contains(steps[i].Place.Hex) != false ? Fires : Arrives;
            var run = b - a;
            var across = new Vector3(-run.Z, 0f, run.X).Normalized();
            switch (steps[i].By)
            {
                case StepBy.Vault:
                    var top = Math.Max(a.Y, b.Y) + (steps[i].Over > 0f ? steps[i].Over : 1f) + 0.28f;
                    var arch = new List<Vector3>();
                    for (var k = 0; k <= 16; k++)
                    {
                        var t = k / 16f;
                        var flat = a.Lerp(b, 0.08f + 0.84f * t);
                        arch.Add(flat with { Y = Mathf.Lerp(flat.Y + 0.05f, top, 1f - Mathf.Pow(Math.Abs(2f * t - 1f), 2.6f)) });
                    }
                    ribbon.Line(arch, tint, 0f, 0f);
                    foreach (var side in new[] { -1f, 1f }) ribbon.Line(arch[^1], arch[^1] - run.Normalized() * 0.14f + across * side * 0.14f + Vector3.Up * 0.16f, tint, 0f, 0f);
                    break;
                case StepBy.Door:
                    var middle = (a + b) / 2f + Vector3.Up * 0.04f;
                    var (left, right) = (middle - across * 0.42f, middle + across * 0.42f);
                    ribbon.Line(new[] { left, left + Vector3.Up * 1.95f, right + Vector3.Up * 1.95f, right }, tint, 0f, 0f);
                    break;
                case StepBy.Ladder:
                    var (low, high) = a.Y < b.Y ? (a, b) : (b, a);
                    var foot = low + (high - low) with { Y = 0f } * 0.5f;
                    var rise = high.Y - low.Y + 0.25f;
                    foreach (var side in new[] { -0.17f, 0.17f }) ribbon.Line(foot + across * side, foot + across * side + Vector3.Up * rise, tint, 0f, 0f);
                    for (var y = 0.3f; y < rise; y += 0.4f) ribbon.Line(foot - across * 0.17f + Vector3.Up * y, foot + across * 0.17f + Vector3.Up * y, tint, 0f, 0f);
                    break;
            }
        }
        if (!any) { _hurdles?.Fade(); return; }
        _hurdles ??= Add(new Projector("mark_line", 3, new ArrayMesh()));
        _hurdles.Rate = 16f;
        _hurdles.Set("half_width", 0.032f);
        _hurdles.Set("behind", 0.45f);
        _hurdles.Mesh = ribbon.Build();
        _hurdles.Show();
    }

    private void PutUpShields(GridView view)
    {
        if (view.Cover.Count == 0) { _shields?.Fade(); return; }
        var pointed = view.Pointer?.Place.Hex;
        List<Vector3> at = new(), out_ = new();
        List<Vector2> corner = new();
        List<Color> what = new();
        List<int> index = new();
        foreach (var side in view.Cover.OrderBy(c => c.Place.Hex == pointed))
        {
            if (side.Height == CoverHeight.None) continue;
            var next = new GridHex(side.Place.Hex.Neighbour(side.Side), side.Place.Y);
            var ahead = (next.At - side.Place.At).Normalized();
            var chosen = side.Place.Hex == pointed;
            // A bar on the ground, and on the hex pointed at a plate over it. Plates round its neighbours as well would be a thicket.
            for (var plate = 0; plate <= (chosen ? 1 : 0); plate++)
            {
                var first = at.Count;
                for (var i = 0; i < 4; i++)
                {
                    at.Add(side.Place.At);
                    out_.Add(ahead);
                    corner.Add(new Vector2(i is 0 or 3 ? -1f : 1f, i < 2 ? 0f : 1f));
                    what.Add(new Color(side.Height switch { CoverHeight.Full => 1f, CoverHeight.Half => 0.5f, _ => 0f }, side.Flanked ? 1f : 0f, chosen ? 1f : 0f, plate));
                }
                index.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
            }
        }
        if (at.Count == 0) { _shields?.Fade(); return; }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = at.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = out_.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = corner.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = what.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        _shields ??= Add(new Projector("mark_shield", 8, mesh) { ExtraCullMargin = 1.5f });
        _shields.Rate = 16f;
        _shields.Mesh = mesh;
        _shields.Show();
    }

    private void PutUpUnits(IReadOnlyList<GridUnit> units)
    {
        if (units.Count == 0) { _units?.Fade(); return; }
        if (_rings.InstanceCount < units.Count) _rings.InstanceCount = units.Count + 8;
        _rings.VisibleInstanceCount = units.Count;
        for (var i = 0; i < units.Count; i++)
        {
            var one = units[i];
            _rings.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, -Mathf.DegToRad(one.Facing ?? 0f)), one.At ?? one.Place.At));
            var look = (one.Kind, one.Level) switch
            {
                (UnitKind.Ours, _) => Fires with { A = 0.60f },
                (UnitKind.Chosen, _) => new Color(0.80f, 0.93f, 1f, 1.1f),
                (_, NoticeLevel.Alerted) => new Color(0.95f, 0.22f, 0.14f),
                (_, NoticeLevel.Suspicious) => new Color(0.96f, 0.50f, 0.20f, 0.9f),
                _ => new Color(0.80f, 0.36f, 0.30f, 0.6f),
            };
            // Less than nothing says that there is an arrowhead.
            _rings.SetInstanceCustomData(i, one.Facing is null ? look : look with { A = -look.A });
            _rings.SetInstanceColor(i, one.Next is { } next ? new Color(0.5f + 0.5f * Mathf.Sin(Mathf.DegToRad(next)), 0.5f - 0.5f * Mathf.Cos(Mathf.DegToRad(next)), 1f) : Colors.Black);
        }
        // Under the borders, which it must not break; and both under the smoke.
        if (_units is null)
        {
            _units = Add(new Projector("mark_unit", -3));
            _units.Mesh = null;
            _units.AddChild(new MultiMeshInstance3D { Multimesh = _rings, MaterialOverride = _units.Look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-150f, -40f, -150f, 300f, 80f, 300f) });
        }
        _units.Show();
    }

    private void PutUpAim(AimLine? aim)
    {
        if (aim is null) { _aim?.Fade(); return; }
        var ribbon = new Ribbon();
        var tint = aim.Clear ? Theirs : Blocked;
        var end = aim.StoppedAt ?? aim.To;
        ribbon.Line(aim.From, end, tint, aim.Clear ? 0f : 1f, aim.Clear ? 0.5f : 0f);
        if (aim.StoppedAt is not null)
        {
            ribbon.Cross(end, 0.14f, Theirs);
            ribbon.Line(end, aim.To, tint with { A = 0.5f }, 2f, 0f);
        }
        _aim ??= Add(new Projector("mark_line", 7, new ArrayMesh()));
        _aim.Rate = 16f;
        _aim.Set("half_width", 0.034f);
        _aim.Set("behind", 0.3f);
        _aim.Set("broken", true);
        _aim.Mesh = ribbon.Build();
        _aim.Show();
    }
}
