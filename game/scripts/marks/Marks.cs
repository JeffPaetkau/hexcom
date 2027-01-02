using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>
/// Everything drawn on the ground to plan with. Knows no rules: places and enums in, light on the ground out. Marks are projected onto
/// whatever is there, so slopes, steps and decks need no care from the caller; walls, props and people more than a hand above the
/// ground are left alone.
/// </summary>
/// <remarks>
/// Heights matter: give every place its ground height. Calling a Show again moves or changes the mark, so it can be called every frame
/// the mouse moves; only <see cref="ShowReach"/> should wait for a real change. Do not alter the lists given to it afterwards. Everything eases in and out.
/// </remarks>
public partial class Marks : Node3D
{
    // The palette. Ours is cool and theirs is warm, amber is a price or a doubt; all of it as grey as chalk and rust, for these are notes on a photograph and not lamps in it.
    public static readonly Color Aimed = new(0.68f, 0.86f, 0.92f);
    public static readonly Color Snap = new(0.86f, 0.89f, 0.88f);
    public static readonly Color Spent = new(0.90f, 0.70f, 0.44f);
    public static readonly Color Theirs = new(0.88f, 0.42f, 0.32f);
    public static readonly Color Neutral = new(0.88f, 0.90f, 0.91f);
    public static readonly Color Gold = new(0.90f, 0.78f, 0.52f);
    public static readonly Color Way = new(0.68f, 0.86f, 0.71f);

    private enum Kind { Cursor, Active, Ripple, Noise, LastSeen, Movement, Heard, Believed, Zone, Blast, Stand }

    private readonly List<Projector> _all = new();
    private readonly Dictionary<string, Projector> _cones = new(), _contacts = new();
    private readonly Dictionary<string, (Projector Ring, Projector Shaft)> _beacons = new();
    private readonly List<Projector> _ripples = new();

    private Projector? _reach, _cursor, _active, _path, _noise, _blast, _stand, _figure, _sights, _throw;
    private ReachStyle _style;
    private float _reveal = 1f;
    private Task<ReachField?>? _building;

    // Those overtaken by a newer one as well: they are still at work.
    private readonly List<Task> _running = new();

    /// <summary>A reach or a range is being worked out on another thread. It makes pictures there, so the game must not close down meanwhile.</summary>
    public bool Working => _running.Exists(t => !t.IsCompleted);

    // Something may be begun in the very frame the game is left in. The engine closes down after this, and whoever makes a picture then takes it all down.
    public override void _ExitTree()
    {
        try { Task.WaitAll(_running.ToArray(), 3000); }
        catch (AggregateException) { }
    }

    // For pictures: --reach a, b or c after the -- wins over whatever the settings say.
    private static readonly ReachStyle? Asked = Array.IndexOf(OS.GetCmdlineUserArgs(), "--reach") is var at and >= 0 && at + 1 < OS.GetCmdlineUserArgs().Length
        ? OS.GetCmdlineUserArgs()[at + 1].ToLowerInvariant() switch { "a" => ReachStyle.Edge, "b" => ReachStyle.Contours, "c" => ReachStyle.Pool, _ => null }
        : null;

    /// <summary>How the reach is drawn. May be changed while it is shown.</summary>
    public ReachStyle Style
    {
        get => _style;
        set { _style = Asked ?? value; _reach?.Set("style", (int)_style); }
    }

    /// <summary>Multiplies the light of every mark, for scenes much brighter or darker than dusk.</summary>
    public float Brightness { get; set; } = 1f;

    /// <summary>Seen with one of ours, from behind his head: lines keep one width on the screen, and no pale figure stands where he would, only the ring on the ground.</summary>
    public bool FromHim { get; set; }

    /// <summary>The body shown where the soldier will stand, feet at the origin facing north (-Z). Null for a plain figure of light.</summary>
    public Mesh? GhostFigure { get; set; }

    /// <summary>Wait for the reach to be worked out instead of putting it up when ready. For pictures.</summary>
    public bool Immediate { get; set; }

    /// <summary>Points between the fine lines of <see cref="ReachStyle.Contours"/>.</summary>
    public float ContourInterval { get; set; } = 10f;

    // ---- reach --------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Show how far the soldier at <paramref name="from"/> can go. The barriers are whatever cannot be walked through: walls, shut doors,
    /// fences, and props as <see cref="Barrier.Box"/>. A hex left out of the cells is left out of the picture, even one alone in the middle.
    /// </summary>
    public void ShowReach(IReadOnlyList<ReachCell> cells, IReadOnlyList<Barrier> barriers, Vector3 from)
    {
        // Some tens of milliseconds of arithmetic, so it is done aside and put up a frame or two later.
        _building = Task.Run(() => ReachField.Build(cells, barriers, from));
        _running.RemoveAll(t => t.IsCompleted);
        _running.Add(_building);
        if (Immediate) { _building.Wait(); PutUpReach(); }
    }

    private void PutUpReach()
    {
        if (_building is not { IsCompleted: true } done) return;
        _building = null;
        if (done.IsFaulted) GD.PushError(done.Exception!.ToString());
        if (!done.IsCompletedSuccessfully || done.Result is not { } field) { _reach?.Fade(); return; }

        _reach ??= Add(new Projector("mark_reach", 0));
        _reach.Set("fields", ImageTexture.CreateFromImage(field.Distances.Picture()));
        _reach.Set("levels", ImageTexture.CreateFromImage(field.Heights.Picture()));
        _reach.Set("area", Corner(field.Area));
        _reach.Set("dearest", field.DearestCost);
        _reach.Set("interval", ContourInterval);
        _reach.Set("style", (int)_style);
        Cover(_reach, field.Area, field.Lowest, field.Highest);
        _reveal = 0f;
        _reach.Set(Param.Reveal, 0f);
        _reach.Show();
    }

    public void HideReach() { _building = null; _reach?.Fade(); }

    // ---- the soldier's own marks ---------------------------------------------------------------------------------------------

    public void ShowCursor(Vector3 at, CursorKind kind = CursorKind.Neutral)
    {
        _cursor ??= Add(new Projector("mark_ground", 6));
        _cursor.Rate = 20f;
        var tint = kind switch { CursorKind.Move => Aimed, CursorKind.Attack => Theirs, CursorKind.Refused => new Color(0.62f, 0.62f, 0.66f), _ => Neutral };
        Round(_cursor, Kind.Cursor, at, kind == CursorKind.Attack ? 0.56f : 0.44f, tint, 1.0f);
    }

    public void HideCursor() => _cursor?.Fade();

    public void ShowActive(Vector3 at, MarkSide side = MarkSide.Ours)
    {
        _active ??= Add(new Projector("mark_ground", 5));
        Round(_active, Kind.Active, at, 0.5f, Of(side), 1.0f);
    }

    public void HideActive() => _active?.Fade();

    /// <summary>
    /// Show the way from the first stop to the last. The stops may zigzag from hex to hex: the line is drawn as somebody would walk it, never
    /// more than about 0.4 m from a stop. Each stop's band says what is left to bank there.
    /// </summary>
    public void ShowPath(IReadOnlyList<PathStop> stops)
    {
        if (stops.Count < 2) { HidePath(); return; }

        var way = Curve.Through(stops);
        _path ??= Add(new Projector("mark_path", 2));
        _path.Rate = 16f;
        Lay(_path, way);
    }

    private static void Lay(Projector mark, Curve way)
    {
        var low = new Vector2(float.MaxValue, float.MaxValue);
        var high = -low;
        float lowest = float.MaxValue, highest = float.MinValue;
        foreach (var p in way.Points)
        {
            var plan = new Vector2(p.X, p.Z);
            low = low.Min(plan); high = high.Max(plan);
            lowest = Math.Min(lowest, p.Y); highest = Math.Max(highest, p.Y);
        }
        low -= Vector2.One * 0.9f; high += Vector2.One * 0.9f;

        var size = high - low;
        var perMetre = Math.Min(10f, 640f / Math.Max(size.X, size.Y));
        int width = Mathf.CeilToInt(size.X * perMetre) + 1, height = Mathf.CeilToInt(size.Y * perMetre) + 1;
        var texel = 1f / perMetre;
        var data = way.Rasterise(low, width, height, texel);
        var area = new Rect2(low - Vector2.One * texel / 2f, new Vector2(width, height) * texel);

        mark.Set("field", ImageTexture.CreateFromImage(Image.CreateFromData(width, height, false, Image.Format.Rgbaf, MemoryMarshal.AsBytes(data.AsSpan()))));
        mark.Set("area", Corner(area));
        mark.Set("whole", way.Length);
        mark.Set("snap_from", way.SnapFrom);
        mark.Set("spent_from", way.SpentFrom);
        Cover(mark, area, lowest, highest);
        mark.Show();
    }

    public void HidePath() => _path?.Fade();

    /// <summary>
    /// A way too long for this turn: thin, broken and grey, with a small cross where it turns away from the straight line. It is there to be understood,
    /// not to be ordered, and must never be taken for <see cref="ShowPath"/>.
    /// </summary>
    public void ShowFar(IReadOnlyList<Vector3> places, Vector3? turning)
    {
        if (places.Count < 2) { HideFar(); return; }
        var ribbon = new Ribbon();
        ribbon.Line(Curve.Through(places.Select(p => new PathStop(p, ReachBand.Aimed)).ToList()).Points.Select(p => p + Vector3.Up * 0.06f).ToList(), FarGrey, 1f, 0f);
        if (turning is { } at)
            foreach (var arm in new[] { new Vector3(0.3f, 0f, 0.3f), new Vector3(0.3f, 0f, -0.3f) }) ribbon.Line(at + Vector3.Up * 0.12f - arm, at + Vector3.Up * 0.12f + arm, FarGrey, 0f, 0f);
        _far ??= Add(new Projector("mark_line", 1, new ArrayMesh()));
        _far.Set("half_width", 0.02f);
        _far.Set("slack", 0.25f);
        _far.Set("behind", 0.3f);
        _far.Mesh = ribbon.Build();
        _far.GlobalTransform = Transform3D.Identity;
        _far.Show();
    }

    public void HideFar() => _far?.Fade();

    private static readonly Color FarGrey = new(0.80f, 0.82f, 0.82f, 0.45f);
    private Projector? _far;

    /// <summary>Show where the soldier would stand and face. Compass degrees, 0 north, clockwise.</summary>
    public void ShowGhost(Vector3 at, float facingDegrees, bool crouched = false)
    {
        _stand ??= Add(new Projector("mark_ground", 4));
        _stand.Set("turn", Mathf.DegToRad(facingDegrees));
        Round(_stand, Kind.Stand, at, 0.46f, Aimed, 1.4f);

        _figure ??= Add(new Projector("mark_ghost", 1, Figure.Standing));
        _figure.Mesh = GhostFigure ?? (crouched ? Figure.Crouching : Figure.Standing);
        _figure.Set(Param.Tint, Aimed);
        _figure.GlobalTransform = new Transform3D(new Basis(Vector3.Up, -Mathf.DegToRad(facingDegrees)), at);
        if (FromHim) _figure.Fade();
        else _figure.Show();
    }

    public void HideGhost() { _stand?.Fade(); _figure?.Fade(); }

    // ---- fighting ------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Show the ground an arc covers, as an outline on the plan (x, z) already clipped by the walls. Theirs is hatched.
    /// Give one already held a weight of about 0.35, so it does not compete with the one being planned or with the reach.
    /// <see cref="Arc"/> makes a plain outline if there is none to hand.
    /// </summary>
    public void ShowOverwatch(string id, Vector3 apex, IReadOnlyList<Vector2> outline, MarkSide side = MarkSide.Ours, float up = 1.5f, float down = 1.5f, float weight = 1f)
        => ShowOverwatch(id, apex, () => outline, side, up, down, weight);

    /// <summary>The same with its outline worked out on another thread, as its picture is: it is up a frame or two later, and nothing waits for it.</summary>
    public void ShowOverwatch(string id, Vector3 apex, Func<IReadOnlyList<Vector2>> outline, MarkSide side = MarkSide.Ours, float up = 1.5f, float down = 1.5f, float weight = 1f)
    {
        Func<Cone?> make = () => Drawn(apex, outline());
        Action<Cone> dress = cone => PutUpCone(id, cone, apex, side, up, down, weight);
        // One at a time for each: while the cursor turns an arc only the latest matters.
        if (_drawing.TryGetValue(id, out var busy) && !Immediate) _drawing[id] = busy with { Next = (make, dress) };
        else Draw(id, make, dress);
    }

    /// <summary>What an arc looks like: how far each spot is inside its edge.</summary>
    private sealed record Cone(float[] Data, int Width, int Height, Rect2 Area, float Furthest);

    private readonly Dictionary<string, (Task<Cone?> Work, Action<Cone> Dress, (Func<Cone?>, Action<Cone>)? Next)> _drawing = new();

    private void Draw(string id, Func<Cone?> make, Action<Cone> dress)
    {
        var work = Task.Run(make);
        _running.RemoveAll(t => t.IsCompleted);
        _running.Add(work);
        _drawing[id] = (work, dress, null);
        if (!Immediate) return;
        work.Wait();
        PutUpCones();
    }

    private void PutUpCones()
    {
        if (_drawing.Count == 0) return;
        foreach (var id in new List<string>(_drawing.Keys))
        {
            var (work, dress, next) = _drawing[id];
            if (!work.IsCompleted) continue;
            _drawing.Remove(id);
            if (work.IsFaulted) GD.PushError($"An arc could not be drawn: {work.Exception?.InnerException}");
            else if (work.Result is { } cone) dress(cone);
            else if (_cones.TryGetValue(id, out var old)) old.Fade();
            if (next is var (make, then)) Draw(id, make, then);
        }
    }

    private static Cone? Drawn(Vector3 apex, IReadOnlyList<Vector2> outline)
    {
        if (outline.Count < 3) return null;

        var low = outline[0];
        var high = outline[0];
        var furthest = 1f;
        foreach (var p in outline)
        {
            low = low.Min(p); high = high.Max(p);
            furthest = Math.Max(furthest, p.DistanceTo(new Vector2(apex.X, apex.Z)));
        }
        low -= Vector2.One; high += Vector2.One;
        var size = high - low;
        var perMetre = Math.Min(8f, 512f / Math.Max(size.X, size.Y));
        int width = Mathf.CeilToInt(size.X * perMetre) + 1, height = Mathf.CeilToInt(size.Y * perMetre) + 1;
        var texel = 1f / perMetre;
        var data = Outline.FromPolygon(outline, low, width, height, texel);
        return new Cone(data, width, height, new Rect2(low - Vector2.One * texel / 2f, new Vector2(width, height) * texel), furthest);
    }

    private void PutUpCone(string id, Cone drawn, Vector3 apex, MarkSide side, float up, float down, float weight)
    {
        var area = drawn.Area;
        if (!_cones.TryGetValue(id, out var cone)) _cones[id] = cone = Add(new Projector("mark_cone", 1));
        cone.Set("field", ImageTexture.CreateFromImage(Image.CreateFromData(drawn.Width, drawn.Height, false, Image.Format.Rf, MemoryMarshal.AsBytes(drawn.Data.AsSpan()))));
        cone.Set("area", Corner(area));
        cone.Set("weight", weight);
        cone.Set("apex", apex);
        cone.Set("furthest", drawn.Furthest);
        cone.Set(Param.Tint, side == MarkSide.Theirs ? Theirs : side == MarkSide.Ours ? Aimed : Neutral);
        cone.Set("hatched", side == MarkSide.Theirs ? 1f : 0f);
        cone.Set("heights", new Vector2(apex.Y - down, apex.Y + up));
        Cover(cone, area, apex.Y - down, apex.Y + up);
        cone.Show();
    }

    /// <summary>
    /// Show the ground smoke covers, or would cover if thrown there: a pale hatched patch that stops where the smoke does. The question is
    /// whether there is smoke over a point (x, z). For a throw being planned, give <see cref="ShowThrow"/> no blast.
    /// </summary>
    public void ShowSmoke(string id, Vector3 centre, float radius, Func<float, float, bool> over, float weight = 1f) => ShowPatch(id, centre, SmokeShape.Of(centre, radius, over), weight);

    private void ShowPatch(string id, Vector3 centre, SmokeShape shape, float weight)
    {
        if (!_patches.TryGetValue(id, out var patch)) _patches[id] = patch = Add(new Projector("mark_cone", 2));
        patch.Set("field", ImageTexture.CreateFromImage(Image.CreateFromData(shape.Side, shape.Side, false, Image.Format.Rf, MemoryMarshal.AsBytes(shape.Inside.AsSpan()))));
        patch.Set("area", Corner(shape.Area));
        patch.Set("plain", 1f);
        patch.Set("weight", weight);
        patch.Set("hatched", 1f);
        patch.Set("apex", centre);
        patch.Set(Param.Tint, SmokePale);
        patch.Set("heights", new Vector2(centre.Y - 1.3f, centre.Y + 1.3f));
        Cover(patch, shape.Area, centre.Y - 1.3f, centre.Y + 1.3f);
        patch.Show();
    }

    /// <summary>
    /// A way out, as the ground one can leave from: a wash with a firm edge wherever <paramref name="over"/> says so, on whatever slope it lies. The same
    /// for as long as the raid lasts, so it is made once.
    /// </summary>
    public void ShowWayOut(string id, Vector3 centre, float radius, Func<float, float, bool> over)
    {
        if (_patches.TryGetValue(id, out var patch)) { patch.Show(); return; }
        var shape = SmokeShape.Of(centre, radius, over, 0.35f);
        ShowPatch(id, centre, shape, 1f);
        patch = _patches[id];
        patch.Set("hatched", 0f);
        patch.Set(Param.Tint, Way);
        patch.Set("heights", new Vector2(centre.Y - 5f, centre.Y + 5f));
        Cover(patch, shape.Area, centre.Y - 5f, centre.Y + 5f);
    }

    /// <summary>The floor gas would fill: a wash with one firm edge, as a way out has, in the colour of the gas. In the open it is thin and so is the wash.</summary>
    public void ShowGas(string id, Vector3 centre, float radius, Func<float, float, bool> over, bool thin)
    {
        ShowPatch(id, centre, SmokeShape.Of(centre, radius, over), thin ? 0.6f : 1.2f);
        _patches[id].Set("hatched", 0f);
        _patches[id].Set(Param.Tint, GasSallow);
    }

    private static readonly Color GasSallow = new(0.80f, 0.82f, 0.36f);

    public void HideSmoke(string id) { if (_patches.TryGetValue(id, out var patch)) patch.Fade(); }

    private static readonly Color SmokePale = new(0.86f, 0.90f, 0.94f);
    private readonly Dictionary<string, Projector> _patches = new();

    public void HideOverwatch(string id)
    {
        _drawing.Remove(id);
        if (_cones.TryGetValue(id, out var cone)) cone.Fade();
    }

    /// <summary>
    /// An arc's outline with straight walls taken out of it: apex, how wide, how far, and what stops the eye. For demonstrations and for
    /// callers without a sight query of their own.
    /// </summary>
    public static List<Vector2> Arc(Vector3 apex, float facingDegrees, float widthDegrees, float reach, IReadOnlyList<Barrier> barriers)
    {
        var from = new Vector2(apex.X, apex.Z);
        var outline = new List<Vector2> { from };
        var steps = (int)(widthDegrees * 3f);
        for (var i = 0; i <= steps; i++)
        {
            var bearing = Mathf.DegToRad(facingDegrees - widthDegrees / 2f + widthDegrees * i / steps);
            var ahead = new Vector2(Mathf.Sin(bearing), -Mathf.Cos(bearing));
            var far = reach;
            foreach (var wall in barriers)
            {
                var e = wall.B - wall.A;
                var cross = ahead.Cross(e);
                if (Math.Abs(cross) < 1e-6f) continue;
                var f = wall.A - from;
                var t = f.Cross(e) / cross;
                var s = f.Cross(ahead) / cross;
                if (t > 0f && s is >= 0f and <= 1f) far = Math.Min(far, Math.Max(0f, t - wall.Thickness / 2f));
            }
            outline.Add(from + ahead * far);
        }
        return outline;
    }

    /// <summary>
    /// Lines through the air between a place and those who matter to it. Ours are cool, theirs hot, and light runs along each from the eye that looks. Clear is unbroken,
    /// partly covered is dashed, blocked is a thin dotted trace that stops at a cross.
    /// </summary>
    public void ShowSightLines(IReadOnlyList<SightLine> lines)
    {
        if (lines.Count == 0) { HideSightLines(); return; }

        var ribbon = new Ribbon();
        foreach (var sight in lines)
        {
            Vector3 from = sight.From, to = sight.To, them = sight.Side == MarkSide.Theirs ? from : to;
            var tint = Of(sight.Side);
            switch (sight.Kind)
            {
                case SightKind.Clear:
                    ribbon.Line(from, to, tint, 0f, 1f);
                    ribbon.Ring(them, sight.Side == MarkSide.Theirs ? 0.22f : 0.15f, tint);
                    break;
                case SightKind.Partly:
                    ribbon.Line(from, to, tint with { A = 0.85f }, 1f, 1f);
                    ribbon.Ring(them, sight.Side == MarkSide.Theirs ? 0.22f : 0.15f, tint with { A = 0.6f });
                    break;
                default:
                    var stop = sight.BlockedAt ?? from.Lerp(to, 0.5f);
                    ribbon.Line(from, stop, tint with { A = 0.40f }, 2f, 0f);
                    ribbon.Cross(stop, 0.16f, tint with { A = 0.85f });
                    break;
            }
        }

        _sights ??= Add(new Projector("mark_line", 7, new ArrayMesh()));
        _sights.Rate = 20f;
        _sights.Set("half_width", 0.006f);
        _sights.Set("least", 0.6f);
        _sights.Mesh = ribbon.Build();
        _sights.GlobalTransform = Transform3D.Identity;
        _sights.Show();
    }

    public void HideSightLines() => _sights?.Fade();

    private static readonly Color Bright = new(1f, 0.80f, 0.38f);
    private static readonly Color Blocked = new(0.96f, 0.24f, 0.18f);

    /// <summary>For checks: the throw as it was drawn last.</summary>
    internal (Vector3 From, Vector3 To, float Peak) Thrown { get; private set; }

    /// <summary>Show a throw from the hand to the ground, and what it would hurt there. No blast, no ring: smoke hurts nobody.</summary>
    /// <param name="stopped">What it runs into on the way: there the arc ends, with a cross.</param>
    /// <param name="near">Seen from close behind him who throws: wider and brighter.</param>
    public void ShowThrow(Vector3 from, Vector3 to, float blast, bool allowed = true, float peak = Lob.Usual, Vector3? stopped = null, bool near = false)
    {
        Thrown = (from, to, peak);
        var tint = allowed ? near ? Bright : Spent : near ? Blocked : new Color(0.62f, 0.62f, 0.66f);
        var ribbon = new Ribbon();
        var points = new List<Vector3>();
        var whole = new Vector2(to.X - from.X, to.Z - from.Z).Length();
        var until = stopped is { } end_ && whole > 0.1f ? Mathf.Clamp(new Vector2(end_.X - from.X, end_.Z - from.Z).Length() / whole, 0.05f, 1f) : 1f;
        for (var i = 0; i <= 40; i++) points.Add(Lob.At(from, to, i / 40f * until, peak));
        ribbon.Line(points, tint, allowed || near ? 1f : 2f, near ? 1f : 0.5f);
        if (stopped is not null)
        {
            var end = points[^1];
            var across = (to - from).Cross(Vector3.Up).Normalized() * 0.18f;
            foreach (var side in new[] { across + Vector3.Up * 0.18f, across - Vector3.Up * 0.18f }) ribbon.Line(new List<Vector3> { end - side, end + side }, tint, 1f, 1f);
        }

        _throw ??= Add(new Projector("mark_line", 7, new ArrayMesh()));
        _throw.Set("half_width", near ? 0.05f : 0.03f);
        _throw.Stout = near ? 3.5f : 1f;
        _throw.Mesh = ribbon.Build();
        _throw.GlobalTransform = Transform3D.Identity;
        _throw.Show();

        if (blast <= 0f) { _blast?.Fade(); return; }
        _blast ??= Add(new Projector("mark_ground", 3));
        Round(_blast, Kind.Blast, to, blast, allowed ? new Color(0.90f, 0.50f, 0.32f) : tint, blast + 0.6f, 1.2f);
    }

    /// <summary>
    /// Everywhere a grenade may come down: a small hexagon at each, the larger the likelier, and in amber where it would fall short.
    /// <paramref name="harmless"/> is for smoke: pale like <see cref="ShowSmoke"/> and not red, for red means that it hurts.
    /// </summary>
    public void ShowLandings(IReadOnlyList<(Vector3 At, float Chance, bool Short)>? places, bool harmless = false)
    {
        if (places is null || places.Count == 0)
        {
            _landings?.Fade();
            return;
        }
        var ribbon = new Ribbon();
        var most = places.Max(p => p.Chance);
        foreach (var (at, chance, falls) in places)
        {
            var share = Mathf.Sqrt(chance / most);
            var size = 0.2f + 0.3f * share;
            var points = new Vector3[7];
            for (var i = 0; i < 7; i++) points[i] = at + new Vector3(Mathf.Cos(i * Mathf.Pi / 3), 0.05f, Mathf.Sin(i * Mathf.Pi / 3)) * new Vector3(size, 1, size);
            ribbon.Line(points, (falls ? new Color(0.90f, 0.66f, 0.32f) : harmless ? SmokePale : new Color(0.90f, 0.40f, 0.28f)) with { A = 0.6f + 0.4f * share }, 0f, 0.5f);
        }
        _landings ??= Add(new Projector("mark_line", 7, new ArrayMesh()));
        _landings.Set("half_width", 0.035f);
        _landings.Set("slack", 0.35f);
        _landings.Mesh = ribbon.Build();
        _landings.GlobalTransform = Transform3D.Identity;
        _landings.Show();
    }

    private Projector? _landings;

    public void HideThrow() { _throw?.Fade(); _blast?.Fade(); _landings?.Fade(); }

    // ---- what is heard and guessed -------------------------------------------------------------------------------------------

    /// <summary>A noise running out over the ground, once.</summary>
    public void Ripple(Vector3 at, float radius, MarkSide side = MarkSide.Neutral)
    {
        var ripple = _ripples.Find(r => r.Out && !r.Visible);
        if (ripple is null) _ripples.Add(ripple = Add(new Projector("mark_ground", 3)));
        ripple.Age = 0f;
        ripple.Lasts = 0.5f + Mathf.Sqrt(Math.Min(radius, 40f)) * 0.22f;
        ripple.Rate = 100f;
        ripple.Set(Param.Phase, 0f);
        Round(ripple, Kind.Ripple, at, radius, Of(side), radius + 0.5f, 2.5f);
    }

    /// <summary>How far a noise would carry, for as long as it is being thought about.</summary>
    public void ShowNoise(Vector3 at, float radius)
    {
        _noise ??= Add(new Projector("mark_ground", 1));
        Round(_noise, Kind.Noise, at, radius, new Color(0.88f, 0.80f, 0.62f), radius + 0.6f, 2.5f);
    }

    public void HideNoise() => _noise?.Fade();

    /// <summary>
    /// A sign for somebody not in sight. <paramref name="blur"/> is how far off it may be in metres; <paramref name="freshness"/> runs from 1,
    /// just now, to 0, stale, and empties the ring like a clock.
    /// </summary>
    public void ShowContact(string id, ContactMark kind, Vector3 at, float blur = 0f, float freshness = 1f, MarkSide? side = null, bool crouched = false)
    {
        if (kind == ContactMark.LastSeen) ShowAbsent(id, at, freshness, crouched);
        else if (_absent.TryGetValue(id, out var gone)) gone.Fade();
        if (!_contacts.TryGetValue(id, out var sign)) _contacts[id] = sign = Add(new Projector("mark_ground", 4));
        var tint = side is { } s ? Of(s) : kind is ContactMark.Movement or ContactMark.Sound ? Spent : kind == ContactMark.LastSeen ? Gone : Theirs;
        sign.Set("freshness", Mathf.Clamp(freshness, 0f, 1f));
        sign.Set("blur", blur);
        Round(sign, Kind.LastSeen + (int)kind, at, 0.5f, tint, Math.Max(1.6f, blur + 0.5f), blur > 0.6f ? 1.5f : 0.45f);
    }

    public void HideContact(string id)
    {
        if (_contacts.TryGetValue(id, out var sign)) sign.Fade();
        if (_absent.TryGetValue(id, out var figure)) figure.Fade();
    }

    /// <summary>
    /// Somebody known who is not in sight: the veil of a soldier as he is thought to stand or crouch, turned to the viewer whichever way that is, since nobody knows which way he
    /// faces now. It comes up about as fast as his own figure goes, and glides when news puts him elsewhere, so that he is seen to be the same man.
    /// </summary>
    private void ShowAbsent(string id, Vector3 at, float freshness, bool crouched)
    {
        if (!_absent.TryGetValue(id, out var figure))
        {
            _absent[id] = figure = Add(new Projector("mark_absent", 3, Upright));
            figure.Rate = 3.5f;
            figure.Set(Param.Tint, Gone);
        }
        if ((crouched ? ManCrouching : Man) is { } picture)
        {
            figure.Set("picture", picture);
            figure.Set("shows", ManShows);
            figure.Set(Param.Tint, Veiled);
        }
        if (figure.Out) figure.GlobalPosition = at;
        _bound[id] = at;
        figure.Set("freshness", Mathf.Clamp(freshness, 0f, 1f));
        figure.Show();
    }

    private readonly Dictionary<string, Projector> _absent = new();

    /// <summary>Where each figure is on its way to.</summary>
    private readonly Dictionary<string, Vector3> _bound = new();

    private static readonly Color Gone = new(0.88f, 0.64f, 0.56f), Veiled = new(0.66f, 0.55f, 0.52f);

    /// <summary>Pictures of a soldier standing and crouching for whoever is not in sight, and how much they show: metres across and up, and from the lower edge to his boots.</summary>
    public Texture2D? Man { get; set; }
    public Texture2D? ManCrouching { get; set; }
    public Vector3 ManShows { get; set; }

    /// <summary>The shader turns it to the viewer, so it may take up as much room one way as the other.</summary>
    private static readonly QuadMesh Upright = new() { Size = new Vector2(1.3f, 2.15f), CenterOffset = Vector3.Up, CustomAabb = new Aabb(new Vector3(-0.8f, -0.1f, -0.8f), new Vector3(1.6f, 2.3f, 1.6f)) };

    // ---- places to go --------------------------------------------------------------------------------------------------------

    /// <summary>A place that matters: a zone on the ground and the faintest column over it, to be found from across the map.</summary>
    public void ShowBeacon(string id, BeaconKind kind, Vector3 at, float radius)
    {
        if (!_beacons.TryGetValue(id, out var beacon))
            _beacons[id] = beacon = (Add(new Projector("mark_ground", 1)), Add(new Projector("mark_shaft", 1, Shaft)));

        var tint = kind switch { BeaconKind.Exit => Way, BeaconKind.Objective => Gold, _ => Theirs };
        Round(beacon.Ring, Kind.Zone, at, radius, tint, radius + 0.6f, 1.2f);
        beacon.Shaft.Set(Param.Tint, tint);
        var height = kind == BeaconKind.Exit ? 5f : 7f;
        beacon.Shaft.GlobalTransform = new Transform3D(Basis.FromScale(new Vector3(radius, height, radius)), at + Vector3.Up * height / 2f);
        beacon.Shaft.Show();
    }

    public void HideBeacon(string id)
    {
        if (!_beacons.TryGetValue(id, out var beacon)) return;
        beacon.Ring.Fade();
        beacon.Shaft.Fade();
    }

    // ---- all of them ---------------------------------------------------------------------------------------------------------

    /// <summary>Everything to do with planning a move, at once. Contacts, beacons and overwatch stay.</summary>
    public void HidePlanning() { HideReach(); HideFar(); HideRange(); HideCursor(); HidePath(); HideGhost(); HideSightLines(); HideThrow(); HideNoise(); HideGrid(); }

    public void HideAll() { HideRange(); _drawing.Clear(); foreach (var mark in _all) mark.Fade(); }

    public override void _Ready()
    {
        // Read every shader now, so the first hover does not wait for one.
        foreach (var name in new[] { "mark_reach", "mark_ground", "mark_path", "mark_cone", "mark_line", "mark_shaft", "mark_ghost", "mark_absent", "mark_range", "mark_grid", "mark_hexes", "mark_unit", "mark_shield" }) Projector.Load(name);
    }

    public override void _Process(double delta)
    {
        using var part = Stalls.Of("marks");
        using (Stalls.Of("marks.reach")) { PutUpReach(); PutUpGrid(); }
        using (Stalls.Of("marks.arcs")) PutUpCones();
        using (Stalls.Of("marks.range")) TakeRange();
        SlideRange((float)delta);
        foreach (var mark in _all)
            using (Stalls.Of("mark." + mark.Kind)) mark.Tick((float)delta, Brightness, FromHim ? Mathf.Max(0.7f, GetTree().Root.Size.Y * GetViewport().Scaling3DScale / 1080f) : 0f);
        foreach (var (id, to) in _bound)
            if (_absent[id] is { Visible: true } figure && figure.GlobalPosition != to)
                figure.GlobalPosition = figure.GlobalPosition.DistanceTo(to) < 0.02f ? to : figure.GlobalPosition.Lerp(to, 1f - Mathf.Exp(-9f * (float)delta));
        if (_reveal < 1f && _reach is not null)
        {
            _reveal = Mathf.MoveToward(_reveal, 1f, (float)delta * 3.5f);
            _reach.Set(Param.Reveal, _reveal);
        }
    }

    private static readonly CylinderMesh Shaft = new() { TopRadius = 1f, BottomRadius = 1f, Height = 1f, CapTop = false, CapBottom = false, RadialSegments = 48, Rings = 1 };

    private Projector Add(Projector mark)
    {
        _all.Add(mark);
        AddChild(mark);
        return mark;
    }

    private static Color Of(MarkSide side) => side switch { MarkSide.Ours => Aimed, MarkSide.Theirs => Theirs, _ => Neutral };

    private static Vector4 Corner(Rect2 area) => new(area.Position.X, area.Position.Y, area.Size.X, area.Size.Y);

    private static void Cover(Projector mark, Rect2 area, float lowest, float highest)
    {
        var centre = area.GetCenter();
        mark.Cover(new Vector3(centre.X, (lowest + highest) / 2f, centre.Y), new Vector3(area.Size.X, highest - lowest + 4f, area.Size.Y));
    }

    private static void Round(Projector mark, Kind kind, Vector3 at, float radius, Color tint, float half, float up = 0.45f)
    {
        mark.Set(Param.Kind, (int)kind);
        mark.Set(Param.Centre, at);
        mark.Set(Param.Radius, radius);
        mark.Set(Param.Tint, tint);
        mark.Set(Param.ReachUp, up);
        mark.Cover(at, new Vector3(half * 2f, up * 2f + 0.4f, half * 2f));
        mark.Show();
    }
}
