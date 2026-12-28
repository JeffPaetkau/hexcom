using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// The rooms of the buildings as a plan has them: which room a point is in, which others are looked into from there, where people walk in them, and how much
/// of the light a floor gets in its corners. All of it is read off the walls, so a building that is moved or altered needs nothing told here.
/// </summary>
/// <remarks>
/// A lamp is paid for in every pixel it reaches, and it throws no shadow, so one behind a wall costs as much as the one overhead and shines where it should not.
/// Hence only the rooms the eye can see into are lit: from the room it is in, through whatever stands open, and through that again.
/// </remarks>
internal sealed class RoomPlan
{
    /// <summary>Out of doors, which is a room like the others to whoever looks in at a window.</summary>
    public const int Outside = 0;

    private const double Cell = 0.15, Far = 34;

    /// <summary>A way through or a pane. A door's name if it is one: it is looked through only while it stands open.</summary>
    private sealed record Gap(Point A, Point B, string? Door, int P, int Q, bool Walked)
    {
        public Point Middle => new((A.X + B.X) / 2, (A.Z + B.Z) / 2);
    }

    /// <summary>One building laid out in squares: the room each belongs to (or none), how much it is walked on, how open it lies, how much of the yard is trodden into it.</summary>
    public sealed class Sheet
    {
        public required string Building { get; init; }
        public required Point Origin { get; init; }
        public required float Turn { get; init; }
        public required List<(float U0, float V0, float U1, float V1)> Areas { get; init; }
        public required double U0 { get; init; }
        public required double V0 { get; init; }
        public required int Across { get; init; }
        public required int Down { get; init; }
        public required int[] Room { get; init; }
        public required float[] Worn { get; init; }
        public required float[] Open { get; init; }
        public required float[] Dust { get; init; }

        public Point At(int k) => new(U0 + (k % Across + 0.5) * Cell, V0 + (k / Across + 0.5) * Cell);

        public int Of(Point local)
        {
            int i = (int)Math.Floor((local.X - U0) / Cell), j = (int)Math.Floor((local.Z - V0) / Cell);
            return i < 0 || j < 0 || i >= Across || j >= Down ? -1 : j * Across + i;
        }

        public Point Local(Point world) { var (u, v) = Plan.ToLocal(Origin, Turn, world); return new(u, v); }
    }

    private readonly Site _site;
    private readonly List<Gap> _gaps = new();
    private readonly HashSet<int> _seen = new();
    private readonly List<(int Room, double Lo, double Hi)> _views = new();
    private int _rooms;

    public List<Sheet> Sheets { get; } = new();

    public RoomPlan(Site site)
    {
        _site = site;
        foreach (var building in site.Buildings) Sheets.Add(LayOut(building));
        foreach (var building in site.Buildings) Gaps(building);
        foreach (var sheet in Sheets) Tread(sheet);
    }

    // Asking -------------------------------------------------------------------------------------------------------------------------

    /// <summary>The room a point is in, or <see cref="Outside"/>; in a doorway or a wall, the nearest.</summary>
    public int At(Point p) => Near(p).DefaultIfEmpty(Outside).First();

    /// <summary>How far it is from a point to the furthest corner of its room.</summary>
    public double Reach(Point p)
    {
        var room = At(p);
        var best = 0.0;
        foreach (var sheet in Sheets)
        {
            var q = sheet.Local(p);
            if (room == Outside || !sheet.Room.Contains(room)) continue;
            for (var k = 0; k < sheet.Room.Length; k++) if (sheet.Room[k] == room) best = Math.Max(best, sheet.At(k).DistanceTo(q));
        }
        return best;
    }

    /// <summary>The rooms that are seen from a point at a man's height. The set is used again at the next asking.</summary>
    public IReadOnlySet<int> SeenFrom(Point eye, Func<string, bool> open)
    {
        _seen.Clear();
        _views.Clear();
        var from = Near(eye).Distinct().ToList();
        if (from.Count == 0) from.Add(Outside);
        foreach (var room in from)
        {
            _seen.Add(room);
            Look(eye, room, double.NegativeInfinity, double.PositiveInfinity, null, 0, open);
        }
        return _seen;
    }

    /// <summary>Whether any of the country is seen from where <see cref="SeenFrom"/> was last asked, that point being within doors.</summary>
    public bool LooksOut => _seen.Contains(Outside);

    /// <summary>Whether something out there, so far round its middle, is seen from the point last asked about.</summary>
    public bool Shows(Point eye, Point middle, double round)
    {
        var away = middle.DistanceTo(eye);
        if (away <= round) return LooksOut;
        return Within(Outside, Math.Atan2(middle.Z - eye.Z, middle.X - eye.X), Math.Asin(round / away) + 0.03);
    }

    /// <summary>
    /// Whether a room, looked into from the point last asked about, is looked into in this direction, give or take so much. The room one is in is all round one.
    /// Directions are angles from east towards south.
    /// </summary>
    public bool Within(int room, double to, double half)
    {
        if (!_seen.Contains(room)) return false;
        var through = false;
        foreach (var (into, lo, hi) in _views)
        {
            if (into != room) continue;
            through = true;
            if (double.IsInfinity(lo) || double.IsInfinity(hi)) return true;
            if (Math.Abs(Math.IEEERemainder(to - (lo + hi) / 2, Math.Tau)) < half + (hi - lo) / 2) return true;
        }
        return !through;
    }

    /// <summary>Through every gap of a room that lies within the angle one still looks through, and on from there.</summary>
    private void Look(Point eye, int room, double lo, double hi, Gap? through, int depth, Func<string, bool> open)
    {
        foreach (var gap in _gaps)
        {
            if (gap == through || gap.P != room && gap.Q != room || gap.Door is { } door && !open(door)) continue;
            var middle = gap.Middle;
            var near = Plan.DistanceTo(gap.A, gap.B, eye);
            if (near > Far) continue;
            double a = lo, b = hi;
            if (near > 0.35)
            {
                // Only from the side one is on: P is where the normal points.
                double dx = gap.B.X - gap.A.X, dz = gap.B.Z - gap.A.Z, side = dx * (eye.Z - gap.A.Z) - dz * (eye.X - gap.A.X);
                if (side > 0 != (gap.P == room)) continue;
                double centre = Math.Atan2(middle.Z - eye.Z, middle.X - eye.X);
                if (!double.IsInfinity(lo)) centre = (lo + hi) / 2 + Math.IEEERemainder(centre - (lo + hi) / 2, Math.Tau);
                double p = centre + Math.IEEERemainder(Math.Atan2(gap.A.Z - eye.Z, gap.A.X - eye.X) - centre, Math.Tau), q = centre + Math.IEEERemainder(Math.Atan2(gap.B.Z - eye.Z, gap.B.X - eye.X) - centre, Math.Tau);
                (a, b) = (Math.Max(lo, Math.Min(p, q)), Math.Min(hi, Math.Max(p, q)));
                if (a >= b) continue;
            }
            var next = gap.P == room ? gap.Q : gap.P;
            _seen.Add(next);
            _views.Add((next, a, b));
            if (depth < 3) Look(eye, next, a, b, gap, depth + 1, open);
        }
    }

    private IEnumerable<int> Near(Point p)
    {
        foreach (var sheet in Sheets)
        {
            var q = sheet.Local(p);
            if (sheet.Of(q) is var k and >= 0 && sheet.Room[k] > 0) { yield return sheet.Room[k]; yield break; }
            if (!Plan.Inside(_site.Buildings.First(b => b.Id == sheet.Building).Outline, p)) continue;
            for (var i = 0; i < 8; i++)
                if (sheet.Of(new Point(q.X + 0.32 * Math.Cos(i * Math.PI / 4), q.Z + 0.32 * Math.Sin(i * Math.PI / 4))) is var n and >= 0 && sheet.Room[n] > 0) yield return sheet.Room[n];
        }
    }

    // Laying it out --------------------------------------------------------------------------------------------------------------------

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private Sheet LayOut(Building building)
    {
        var (origin, turn, areas) = Roofs.Cells(building);
        double u0 = areas.Min(a => a.U0), v0 = areas.Min(a => a.V0);
        int across = (int)Math.Ceiling((areas.Max(a => a.U1) - u0) / Cell), down = (int)Math.Ceiling((areas.Max(a => a.V1) - v0) / Cell);
        var sheet = new Sheet
        {
            Building = building.Id, Origin = origin, Turn = turn, Areas = areas, U0 = u0, V0 = v0, Across = across, Down = down,
            Room = new int[across * down], Worn = new float[across * down], Open = new float[across * down], Dust = new float[across * down],
        };
        for (var k = 0; k < sheet.Room.Length; k++)
        {
            var at = sheet.At(k);
            sheet.Room[k] = -1;
            sheet.Open[k] = 1;
            foreach (var a in areas) if (at.X > a.U0 && at.X < a.U1 && at.Z > a.V0 && at.Z < a.V1) sheet.Room[k] = 0;
        }
        // Each wall and each thing is asked only about the squares near it. Lintels count as walls: a room ends at its doors.
        const double dim = 0.60;
        foreach (var w in _site.Walls)
        {
            if (w.Building != building.Id) continue;
            Point a = sheet.Local(w.A), b = sheet.Local(w.B);
            double half = w.Thickness / 2, dx = b.X - a.X, dz = b.Z - a.Z, square = dx * dx + dz * dz;
            Near(Math.Min(a.X, b.X), Math.Min(a.Z, b.Z), Math.Max(a.X, b.X), Math.Max(a.Z, b.Z), half + dim, (k, x, z) =>
            {
                var t = Math.Clamp(((x - a.X) * dx + (z - a.Z) * dz) / square, 0, 1);
                double ex = x - a.X - dx * t, ez = z - a.Z - dz * t, d = Math.Sqrt(ex * ex + ez * ez);
                if (d < Math.Max(half, 0.11)) sheet.Room[k] = -1;
                if (w.Foot == 0) sheet.Open[k] = Math.Min(sheet.Open[k], (float)Math.Clamp((d - half) / dim, 0, 1));
            });
        }
        foreach (var p in _site.Props)
        {
            if (!Plan.Inside(building.Outline, p.Centre)) continue;
            var at = sheet.Local(p.Centre);
            double turned = (p.TurnDegrees - turn) * Math.PI / 180, cos = Math.Cos(turned), sin = Math.Sin(turned), far = Math.Sqrt(p.Width * p.Width + p.Depth * p.Depth) / 2;
            // Under a table there is still some light.
            var under = p.Look is "table" or "desk" ? 0.16 : 0;
            Near(at.X, at.Z, at.X, at.Z, far + dim, (k, x, z) =>
            {
                double u = x - at.X, v = z - at.Z, a = Math.Max(0, Math.Abs(u * cos + v * sin) - p.Width / 2), c = Math.Max(0, Math.Abs(v * cos - u * sin) - p.Depth / 2);
                sheet.Open[k] = Math.Min(sheet.Open[k], (float)Math.Clamp((Math.Sqrt(a * a + c * c) + under) / dim, 0, 1));
            });
        }
        void Near(double x0, double z0, double x1, double z1, double round, Action<int, double, double> tell)
        {
            int i0 = Math.Max(0, (int)((x0 - round - u0) / Cell)), i1 = Math.Min(across - 1, (int)((x1 + round - u0) / Cell)), j0 = Math.Max(0, (int)((z0 - round - v0) / Cell)), j1 = Math.Min(down - 1, (int)((z1 + round - v0) / Cell));
            for (var j = j0; j <= j1; j++) for (var i = i0; i <= i1; i++) tell(j * across + i, u0 + (i + 0.5) * Cell, v0 + (j + 0.5) * Cell);
        }
        var queue = new Queue<int>();
        for (var k = 0; k < sheet.Room.Length; k++)
        {
            if (sheet.Room[k] != 0) continue;
            sheet.Room[k] = ++_rooms;
            queue.Enqueue(k);
            while (queue.TryDequeue(out var here))
            {
                int i = here % across, j = here / across;
                if (i > 0) Reach(here - 1);
                if (i < across - 1) Reach(here + 1);
                if (j > 0) Reach(here - across);
                if (j < down - 1) Reach(here + across);
            }
            void Reach(int n) { if (sheet.Room[n] == 0) { sheet.Room[n] = _rooms; queue.Enqueue(n); } }
        }
        return sheet;
    }

    /// <summary>The square of a room nearest to a point, of those that lie at least so open; or less than nought.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static int Nearest(Sheet s, int room, Point to, float open)
    {
        var best = -1;
        var least = double.MaxValue;
        for (var k = 0; k < s.Room.Length; k++)
        {
            if (s.Room[k] != room || s.Open[k] < open) continue;
            double x = s.U0 + (k % s.Across + 0.5) * Cell - to.X, z = s.V0 + (k / s.Across + 0.5) * Cell - to.Z, d = x * x + z * z;
            if (d < least) (best, least) = (k, d);
        }
        return best;
    }

    private void Gaps(Building building)
    {
        foreach (var w in _site.Walls.Where(w => w.Building == building.Id))
        {
            var door = _site.Doors.FirstOrDefault(d => w.Id == d.Id + "-lintel");
            if (door is null && !w.Id.Contains("-arch-") && w.Matter != Matter.Glass) continue;
            double l = w.A.DistanceTo(w.B), nx = -(w.B.Z - w.A.Z) / l, nz = (w.B.X - w.A.X) / l;
            int Beyond(double s) => At(new Point((w.A.X + w.B.X) / 2 + nx * s, (w.A.Z + w.B.Z) / 2 + nz * s));
            _gaps.Add(new Gap(w.A, w.B, door?.Id, Beyond(0.45), Beyond(-0.45), w.Matter != Matter.Glass));
        }
    }

    // Walking it ----------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Wears the floor where people go: from every way into a room by the shortest path to every other and to each thing that stands in it, not too near the
    /// walls. What comes in on boots is lost within a few strides of the door.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Tread(Sheet s)
    {
        int n = s.Room.Length;
        var cost = new float[n];
        var from = new int[n];
        var tread = new float[n];
        var heap = new PriorityQueue<int, float>();
        var props = _site.Props.Where(p => Plan.Inside(_site.Buildings.First(b => b.Id == s.Building).Outline, p.Centre)).Select(p => (P: p, At: s.Local(p.Centre))).ToList();
        foreach (var gap in _gaps.Where(g => g.Walked))
        foreach (var room in new[] { gap.P, gap.Q })
        {
            if (room == Outside || !s.Room.Contains(room)) continue;
            int Start(Gap g) => Nearest(s, room, s.Local(g.Middle), 0);
            var start = Start(gap);
            Array.Fill(cost, float.MaxValue);
            cost[start] = 0;
            from[start] = -1;
            heap.Clear();
            heap.Enqueue(start, 0);
            while (heap.TryDequeue(out var here, out var paid))
            {
                if (paid > cost[here]) continue;
                int i = here % s.Across, j = here / s.Across;
                for (var dj = -1; dj <= 1; dj++)
                for (var di = -1; di <= 1; di++)
                {
                    if (i + di < 0 || j + dj < 0 || i + di >= s.Across || j + dj >= s.Down) continue;
                    var next = here + dj * s.Across + di;
                    if (next == here || s.Room[next] != room) continue;
                    var step = (di == 0 || dj == 0 ? 1f : 1.414f) * (1 + 6 * (1 - s.Open[next]) * (1 - s.Open[next]) + (s.Open[next] < 0.02f ? 60 : 0));
                    if (paid + step >= cost[next]) continue;
                    cost[next] = paid + step;
                    from[next] = here;
                    heap.Enqueue(next, paid + step);
                }
            }
            if (gap.P == Outside || gap.Q == Outside)
                for (var k = 0; k < n; k++) if (cost[k] < 1e6f) s.Dust[k] = Math.Max(s.Dust[k], MathF.Exp(-cost[k] * (float)Cell / 2.6f));
            var ends = _gaps.Where(g => g.Walked && g != gap && (g.P == room || g.Q == room)).Select(g => (Start(g), 1f)).ToList();
            foreach (var (p, at) in props)
            {
                var beside = Nearest(s, room, at, 0.45f);
                if (beside >= 0 && s.At(beside).DistanceTo(at) < Math.Max(p.Width, p.Depth) / 2 + 0.9) ends.Add((beside, 0.55f));
            }
            foreach (var (end, often) in ends)
                for (var k = end; k >= 0 && cost[k] < float.MaxValue; k = from[k]) tread[k] += often;
        }
        // A path is as wide as a man and nobody keeps to it.
        const int round = 4;
        for (var k = 0; k < n; k++)
        {
            if (tread[k] == 0) continue;
            int i = k % s.Across, j = k / s.Across;
            for (var dj = -round; dj <= round; dj++)
            for (var di = -round; di <= round; di++)
                if (i + di >= 0 && j + dj >= 0 && i + di < s.Across && j + dj < s.Down) s.Worn[k + dj * s.Across + di] += Math.Min(tread[k], 3) * 0.10f * MathF.Exp(-(di * di + dj * dj) / 5f);
        }
        for (var k = 0; k < n; k++) s.Worn[k] = 1 - MathF.Exp(-s.Worn[k]);
    }

    // Drawing it ----------------------------------------------------------------------------------------------------------------------

    /// <summary>A building's floor in a node of its own, with what the plan knows of it as a picture: red worn, green open, blue dust.</summary>
    public static MeshInstance3D Floor(Sheet s, ShaderMaterial material, float y)
    {
        var bytes = new byte[s.Room.Length * 4];
        for (var k = 0; k < s.Room.Length; k++)
        {
            bytes[k * 4] = (byte)(255 * Math.Clamp(s.Worn[k], 0, 1));
            bytes[k * 4 + 1] = (byte)(255 * s.Open[k]);
            bytes[k * 4 + 2] = (byte)(255 * Math.Clamp(s.Dust[k], 0, 1));
            bytes[k * 4 + 3] = 255;
        }
        material.SetShaderParameter("plan_map", ImageTexture.CreateFromImage(Image.CreateFromData(s.Across, s.Down, false, Image.Format.Rgba8, bytes)));
        var v = new List<Vector3>();
        var uv = new List<Vector2>();
        var index = new List<int>();
        foreach (var (u0, v0, u1, v1) in s.Areas)
        {
            var first = v.Count;
            foreach (var (u, w) in new[] { (u0, v0), (u1, v0), (u1, v1), (u0, v1) })
            {
                v.Add(new Vector3(u, y, w));
                uv.Add(new Vector2((float)((u - s.U0) / (s.Across * Cell)), (float)((w - s.V0) / (s.Down * Cell))));
            }
            index.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }
        var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = v.ToArray();
        a[(int)Mesh.ArrayType.Normal] = Enumerable.Repeat(Vector3.Up, v.Count).ToArray();
        a[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        a[(int)Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        mesh.SurfaceSetMaterial(0, material);
        return new MeshInstance3D
        {
            Name = $"floor_{s.Building}", Mesh = mesh, Layers = SiteView.IndoorLayer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Transform = new Transform3D(new Basis(Vector3.Up, -Mathf.DegToRad(s.Turn)), new Vector3((float)s.Origin.X, 0, (float)s.Origin.Z)),
        };
    }
}
