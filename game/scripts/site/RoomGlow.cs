using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// How light it is within doors, point by point: what falls in at the windows and at doors that stand open, what a screen or the map table gives, and how much of the lamps gets there past
/// walls and furniture (the engine's lamps throw no shadow). A map over all the houses, fifteen centimetres to a point, read by everything built (room_glow.gdshaderinc). It is worked out
/// beside the game while the site is built and again when a door has moved, and costs the card nothing.
/// </summary>
internal sealed class RoomGlow
{
    private const float Cell = 0.15f, Ceiling = 3.2f;
    private static readonly Vector3 Sky = new(0.80f, 0.90f, 1.02f), Yard = new(1.20f, 1.04f, 0.82f), Table = new(0.42f, 0.80f, 0.92f), Screen = new(0.34f, 0.62f, 0.78f);

    /// <summary>A door opens in the middle of a fight, and the game wants the other cores.</summary>
    private static readonly ParallelOptions Few = new() { MaxDegreeOfParallelism = 2 };

    private readonly Site _site;
    private readonly int _across, _down;
    private readonly Vector2 _from;
    private readonly float[] _top, _things;
    private readonly int[] _room;
    private readonly (Point At, double Reach)[] _lamps;
    private ImageTexture? _shown;
    private Task<Image>? _work;
    private HashSet<string> _open = new();
    private bool _stale, _power = true;
    private float _day = 1;

    public RoomGlow(Site site, RoomPlan plan)
    {
        _site = site;
        var all = site.Buildings.SelectMany(b => b.Outline).ToList();
        _from = new Vector2((float)all.Min(p => p.X) - 0.6f, (float)all.Min(p => p.Z) - 0.6f);
        _across = (int)((all.Max(p => p.X) + 0.6 - _from.X) / Cell) + 1;
        _down = (int)((all.Max(p => p.Z) + 0.6 - _from.Y) / Cell) + 1;
        (_top, _things, _room) = (new float[_across * _down], new float[_across * _down], new int[_across * _down]);
        _lamps = site.Lamps.Where(l => l.Id.StartsWith("in-")).Select(l => (l.At, plan.Reach(l.At) * 1.25 + 0.3)).ToArray();
        for (var k = 0; k < _room.Length; k++) _room[k] = site.Buildings.Any(b => Plan.Inside(b.Outline, At(k))) ? 1 : 0;
        foreach (var p in site.Props.Where(p => p.Height > 0.5))
            Stand(_things, p.Centre, (p.Width + p.Depth) / 2, q => Plan.ToLocal(p.Centre, p.TurnDegrees, q) is var (u, v) && Math.Abs(u) < p.Width / 2 && Math.Abs(v) < p.Depth / 2, (float)p.Height);
        foreach (var w in site.Walls.Where(w => w.Building is not null && w.Foot < 1 && w.Matter != Matter.Glass)) Stand(_top, w, (float)w.Top, w.Thickness);
        _work = Begin(_open = site.Doors.Where(d => d.Open).Select(d => d.Id).ToHashSet());
    }

    private Point At(int k) => new(_from.X + (k % _across + 0.5) * Cell, _from.Y + (k / _across + 0.5) * Cell);
    private int Of(float x, float z) => Math.Clamp((int)((z - _from.Y) / Cell), 0, _down - 1) * _across + Math.Clamp((int)((x - _from.X) / Cell), 0, _across - 1);

    private void Stand(float[] into, Wall w, float height, double thick) => Stand(into, w.A, w.B, height, thick);
    private void Stand(float[] into, Point a, Point b, float height, double thick)
        => Stand(into, new Point((a.X + b.X) / 2, (a.Z + b.Z) / 2), a.DistanceTo(b) / 2 + 0.3, q => Plan.DistanceTo(a, b, q) < Math.Max(thick / 2, Cell * 0.6), height);

    private void Stand(float[] into, Point middle, double round, Func<Point, bool> covers, float height)
    {
        int i0 = Math.Max(0, (int)((middle.X - round - _from.X) / Cell)), i1 = Math.Min(_across - 1, (int)((middle.X + round - _from.X) / Cell)), j0 = Math.Max(0, (int)((middle.Z - round - _from.Y) / Cell)), j1 = Math.Min(_down - 1, (int)((middle.Z + round - _from.Y) / Cell));
        for (var j = j0; j <= j1; j++) for (var i = i0; i <= i1; i++) if (covers(At(j * _across + i))) into[j * _across + i] = Math.Max(into[j * _across + i], height);
    }

    /// <summary>To be told each frame how things stand; most of the time there is nothing to do.</summary>
    /// <param name="open">Those that do, or nothing if none has moved.</param>
    /// <param name="power">Without it no screen gives any light.</param>
    /// <param name="day">How strong the sun is, by that of the raid's own hour.</param>
    public void Carry(IEnumerable<string>? open, bool power, float day)
    {
        if (power != _power || !Mathf.IsEqualApprox(day, _day)) (_power, _day, _stale) = (power, day, true);
        if (open?.ToHashSet() is { } now && !now.SetEquals(_open)) (_open, _stale) = (now, true);
        if (_work is { IsCompleted: false }) return;
        if (_work is not null) Show(_work.Result);
        _work = null;
        if (_stale) _work = Begin(_open);
        _stale = false;
    }

    /// <summary>The first of it, waited for.</summary>
    public void Tell()
    {
        if (_work is not null) Show(_work.Result);
        _work = null;
    }

    private void Show(Image map)
    {
        if (_shown is null)
        {
            RenderingServer.GlobalShaderParameterSet("room_map", _shown = ImageTexture.CreateFromImage(map));
            RenderingServer.GlobalShaderParameterSet("room_from", _from);
            RenderingServer.GlobalShaderParameterSet("room_size", new Vector2(_across, _down) * Cell);
        }
        else _shown.Update(map);
    }

    private Task<Image> Begin(IEnumerable<string> open)
    {
        var stands = open.ToHashSet();
        var (power, day) = (_power, _day);
        return Task.Run(() => Work(stands, power, day));
    }

    private Image Work(HashSet<string> open, bool power, float day)
    {
        var top = (float[])_top.Clone();
        foreach (var d in _site.Doors.Where(d => !open.Contains(d.Id))) Stand(top, d.A, d.B, Ceiling, 0.15);
        for (var k = 0; k < top.Length; k++) top[k] = Math.Max(top[k], _things[k]);

        // What gives light: where, how strong in all, which way it looks (or every way), how far along it is spread.
        var sources = new List<(Vector3 At, Vector3 Light, Vector3 Way, Vector3 Along, float Far)>();
        Vector3 Flat(Point p, float y = 0) => new((float)p.X, y, (float)p.Z);
        void Opening(Point a, Point b, float foot, float height, Vector3 light)
        {
            var (from, to) = (Flat(a), Flat(b));
            var n = new Vector3(to.Z - from.Z, 0, from.X - to.X).Normalized();
            bool Within(Vector3 p) => _room[Of(p.X, p.Z)] == 1;
            Vector3 middle = (from + to) / 2, in_ = middle + n * 0.5f, out_ = middle - n * 0.5f;
            if (Within(in_) == Within(out_)) return;      // from room to room: what there is comes through by itself
            if (!Within(in_)) n = -n;
            sources.Add((middle + Vector3.Up * (foot + height * 0.55f) + n * 0.1f, light * (day * from.DistanceTo(to) * height), n, (to - from) * 0.42f, 9));
        }
        foreach (var w in _site.Walls.Where(w => w.Matter == Matter.Glass && w.Building is not null)) Opening(w.A, w.B, (float)w.Foot, (float)w.Height, Sky.Lerp(Yard, 0.35f) * 4.5f);
        foreach (var d in _site.Doors.Where(d => open.Contains(d.Id))) Opening(d.A, d.B, 0, (float)d.Height, Sky.Lerp(Yard, 0.6f) * 4.5f);
        if (power) foreach (var p in _site.Props)
        {
            var turn = Mathf.DegToRad((float)p.TurnDegrees);
            Vector3 along = new(Mathf.Cos(turn), 0, Mathf.Sin(turn)), front = new(-Mathf.Sin(turn), 0, Mathf.Cos(turn));
            if (p.Look == "holotable") sources.Add((Flat(p.Centre, (float)p.Height + 1.5f), Table * 9f, Vector3.Zero, along * 0.5f, 5f));
            if (p.Look == "console") sources.Add((Flat(p.Centre, (float)p.Height + 0.15f) + front * (float)(p.Depth / 2 + 0.05), Screen * (3.2f * (float)p.Width), front, along * (float)p.Width * 0.4f, 3.5f));
        }

        var (glow, lit) = (new Vector3[top.Length], new float[top.Length]);
        Parallel.For(0, _down, Few, j =>
        {
            for (var i = 0; i < _across; i++)
            {
                var k = j * _across + i;
                lit[k] = -1;
                if (_room[k] == 0 || top[k] > _things[k] + 0.01f) continue;
                var at = Flat(At(k), _things[k] + 0.1f);
                var sum = Vector3.Zero;
                foreach (var (from, light, way, along, far) in sources)
                {
                    var away = at - from;
                    var off = away.Length();
                    if (off > far) continue;
                    var facing = way == Vector3.Zero ? 0.7f : away.Dot(way) / off;
                    if (facing <= 0) continue;
                    var seen = 0;
                    for (var s = -2; s <= 2; s++) if (Free(top, from + along * (s / 2f), at)) seen++;
                    if (seen > 0) sum += light * (seen / 5f * facing / (Mathf.Pi * (off * off + 0.35f)) * Mathf.SmoothStep(far, far * 0.6f, off));
                }
                glow[k] = sum;
                // Of the lamps that reach here through walls and all, how much does so honestly: each is a long flat one, so a shadow has a soft edge.
                float whole = 0, got = 0, under = 0;
                foreach (var (lamp, reach) in _lamps)
                {
                    var off = (float)lamp.DistanceTo(At(k));
                    if (off > reach) continue;
                    var much = Mathf.Pow(1 - off / (float)reach, 1.1f) + 0.02f;
                    whole += much;
                    under = Math.Max(under, Mathf.Exp(-off * off / 4.5f));
                    for (var s = 0; s < 8; s++) if (Free(top, Flat(lamp, 2.55f) + new Vector3(0.55f * Mathf.Cos(s * 0.785f), 0, 0.55f * Mathf.Sin(s * 0.785f)), at)) got += much / 8;
                }
                // The engine spreads a lamp evenly through the room; from above it is the pool under it that tells of a lamp.
                lit[k] = whole > 0 ? got / whole * (0.80f + 0.65f * under) : 0;
            }
        });

        // Soft, but not through a wall; and a wall's own points have what lies beside them, for whoever reads the map from its face.
        for (var pass = 0; pass < 4; pass++)
        {
            var (g, l) = ((Vector3[])glow.Clone(), (float[])lit.Clone());
            Parallel.For(1, _down - 1, Few, j =>
            {
                for (var i = 1; i < _across - 1; i++)
                {
                    var k = j * _across + i;
                    if (pass < 2 && l[k] < 0) continue;
                    if (pass >= 2 && l[k] >= 0) continue;
                    var (sum, of, n) = (Vector3.Zero, 0f, 0);
                    for (var q = -1; q <= 1; q++) for (var p = -1; p <= 1; p++) if (l[k + q * _across + p] is >= 0 and var a) { sum += g[k + q * _across + p]; of += a; n++; }
                    if (n > 0) (glow[k], lit[k]) = (sum / n, of / n);
                }
            });
        }

        var made = new float[top.Length * 4];
        for (var k = 0; k < top.Length; k++) (made[k * 4], made[k * 4 + 1], made[k * 4 + 2], made[k * 4 + 3]) = (glow[k].X, glow[k].Y, glow[k].Z, lit[k] < 0 ? 1 : lit[k]);
        var image = Image.CreateFromData(_across, _down, false, Image.Format.Rgbaf, System.Runtime.InteropServices.MemoryMarshal.AsBytes(made.AsSpan()).ToArray());
        image.Convert(Image.Format.Rgbah);
        return image;
    }

    /// <summary>Whether nothing stands as high as the line between two places.</summary>
    private bool Free(float[] top, Vector3 from, Vector3 to)
    {
        var way = to - from;
        var steps = Mathf.CeilToInt(new Vector2(way.X, way.Z).Length() / Cell);
        for (var s = 2; s < steps; s++)
        {
            var p = from + way * ((float)s / steps);
            if (top[Of(p.X, p.Z)] > p.Y) return false;
        }
        return true;
    }
}
