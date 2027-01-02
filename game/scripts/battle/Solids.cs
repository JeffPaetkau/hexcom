using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Fx;
using Hexcom.Game.SiteParts;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.Play;

/// <summary>The walls and the things standing about, as boxes: for bodies that should not be drawn inside them, and for what a sound has to get past.</summary>
public sealed class Solids : IRoom
{
    private const float Cell = 4f, Around = 0.6f;

    /// <summary>Seen from above a rectangle, <c>Along</c> its half length on the way it runs; from <c>Low</c> to <c>High</c> in the world.</summary>
    /// <param name="Whole">A piece of furniture from end to end: for what has to get past it. What a body comes up against are its pieces.</param>
    /// <param name="Piece">One of those, as it is drawn: the slab of a table, its benches, the screen on a desk.</param>
    /// <param name="Flat">So low that it is in the way of nothing but a hand that wants to lie there.</param>
    private sealed record Box(Vector2 Middle, Vector2 Way, float Along, float Across, float Low, float High, string Name = "", bool Pane = false, string? Door = null, bool Whole = false, bool Piece = false, bool Flat = false)
    {
        public int Asked;
    }

    private readonly Dictionary<(int, int), List<Box>> _cells = new();
    private readonly List<(string Id, Vector2[] Outline, Rect2 Round, float Top)> _buildings = new();
    private readonly List<(Vector3 Middle, string Id, bool Pane, Vector2 A, Vector2 B, string? Of)> _holes = new();
    private readonly SiteView _site;
    private int _asking;

    /// <param name="fences">Whether what can be seen through counts too: mesh, glass and the energy fence.</param>
    public Solids(SiteView site, bool fences = false)
    {
        _site = site;
        foreach (var w in site.Site.Walls)
        {
            if (w.Matter == Matter.Glass) Hole(w.Id, w.A.ToVector(), w.B.ToVector(), (float)(w.Foot + w.Top) / 2f, true);
            if (!fences && w.Matter is not (Matter.Solid or Matter.Light)) continue;
            Vector2 a = w.A.ToVector(), b = w.B.ToVector(), middle = (a + b) / 2f;
            var ground = site.GroundAt(middle.X, middle.Y);
            Add(new Box(middle, a.IsEqualApprox(b) ? Vector2.Right : (b - a).Normalized(), a.DistanceTo(b) / 2f, (float)w.Thickness / 2f, ground + (float)w.Foot, ground + (float)w.Top, w.Id, w.Matter == Matter.Glass));
        }
        foreach (var o in site.Site.Props)
        {
            var middle = o.Centre.ToVector();
            var ground = site.HeightAt(middle.X, middle.Y);
            var turn = Mathf.DegToRad((float)o.TurnDegrees);
            var pieces = o.Look is "table" or "desk" or "console" or "holotable" or "counter" or "couch" or "bunk";
            Add(new Box(middle, new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)), (float)o.Width / 2f, (float)o.Depth / 2f, ground, ground + (float)o.Height, o.Id, Whole: pieces));
            if (!pieces) continue;
            var kit = new Kit { Solid = new() };
            Parts.Draw(kit, o, ground);
            foreach (var (frame, at, size) in kit.Solid) Piece(o.Id, frame, at, size);
        }
        foreach (var d in site.Site.Doors)
        {
            Vector2 a = d.A.ToVector(), b = d.B.ToVector(), middle = (a + b) / 2f;
            var ground = site.GroundAt(middle.X, middle.Y);
            Add(new Box(middle, (b - a).Normalized(), a.DistanceTo(b) / 2f, 0.05f, ground, ground + (float)d.Height, Door: d.Id));
            if (d.Building is not null) Hole(d.Id, a, b, 1.5f, false);
        }
        foreach (var building in site.Site.Buildings)
        {
            var outline = building.Outline.Select(p => p.ToVector()).ToArray();
            var round = new Rect2(outline[0], Vector2.Zero);
            foreach (var corner in outline) round = round.Expand(corner);
            _buildings.Add((building.Id, outline, round, site.GroundAt(round.GetCenter().X, round.GetCenter().Y) + (float)building.RoofHeight));
        }
        // What lies between a room and the open air, and not between two rooms.
        for (var i = 0; i < _holes.Count; i++)
        {
            var hole = _holes[i];
            var out_ = new Vector3((hole.B - hole.A).Y, 0f, -(hole.B - hole.A).X).Normalized() * 0.8f;
            var (one, other) = (((IRoom)this).Inside(hole.Middle + out_), ((IRoom)this).Inside(hole.Middle - out_));
            _holes[i] = hole with { Of = one is null ^ other is null ? one ?? other : null };
        }
    }

    /// <summary>One box of a piece of furniture, as upright as it will go.</summary>
    private void Piece(string name, Transform3D frame, Vector3 at, Vector3 size)
    {
        var x = frame.Basis.X;
        var way = new Vector2(x.X, x.Z).Normalized();
        Vector3 middle = frame * at, least = Vector3.Inf, most = -Vector3.Inf;
        for (var i = 0; i < 8; i++)
        {
            var off = frame.Basis * (size / 2 * new Vector3(i % 2 * 2 - 1, i / 2 % 2 * 2 - 1, i / 4 * 2 - 1));
            var own = new Vector3(new Vector2(off.X, off.Z).Dot(way), off.Y, way.Cross(new Vector2(off.X, off.Z)));
            (least, most) = (least.Min(own), most.Max(own));
        }
        var half = (most - least) / 2;
        // Handles, slots and seams are only paint to somebody who leans there.
        if (Math.Max(half.X, half.Z) < 0.03f || Math.Min(half.X, half.Z) < 0.012f) return;
        Add(new Box(new Vector2(middle.X, middle.Z), way, half.X, half.Z, middle.Y - half.Y, middle.Y + half.Y, name, Piece: true, Flat: half.Y < 0.013f));
    }

    public float Ground(Vector3 at) => _site.HeightAt(at.X, at.Z);

    private void Add(Box box)
    {
        var x = Math.Abs(box.Way.X) * box.Along + Math.Abs(box.Way.Y) * box.Across + Around;
        var z = Math.Abs(box.Way.Y) * box.Along + Math.Abs(box.Way.X) * box.Across + Around;
        for (var i = Mathf.FloorToInt((box.Middle.X - x) / Cell); i <= Mathf.FloorToInt((box.Middle.X + x) / Cell); i++)
            for (var j = Mathf.FloorToInt((box.Middle.Y - z) / Cell); j <= Mathf.FloorToInt((box.Middle.Y + z) / Cell); j++)
            {
                if (!_cells.TryGetValue((i, j), out var here)) _cells[(i, j)] = here = new();
                here.Add(box);
            }
    }

    /// <summary>What stands about a place, for a body to fall against; an open door is not there.</summary>
    public IReadOnlyList<Hexcom.Game.Soldiers.Block> Near(Vector3 at)
    {
        var near = new List<Hexcom.Game.Soldiers.Block>();
        _asking++;
        for (var i = -1; i <= 1; i++)
            for (var j = -1; j <= 1; j++)
            {
                if (!_cells.TryGetValue((Mathf.FloorToInt((at.X + i * 2f) / Cell), Mathf.FloorToInt((at.Z + j * 2f) / Cell)), out var here)) continue;
                foreach (var box in here)
                {
                    if (box.Asked == _asking) continue;
                    box.Asked = _asking;
                    if (box.Piece || box.Door is { } door && _site.DoorOpen(door)) continue;
                    near.Add(new(box.Middle, box.Way, box.Along, box.Across, box.Low, box.High));
                }
            }
        return near;
    }

    /// <summary>
    /// How far the nearest wall is from a place on the ground, or whatever else is too high to climb over: up to half a metre, further off it is only more than
    /// that. Doors are left out, open or shut: at a shut one he is to come to a stand and not to be led off it.
    /// </summary>
    public float ToWall(Vector3 at)
    {
        var nearest = 0.6f;
        if (!_cells.TryGetValue((Mathf.FloorToInt(at.X / Cell), Mathf.FloorToInt(at.Z / Cell)), out var here)) return nearest;
        foreach (var box in here)
        {
            if (box.Piece || box.Door is not null || box.High < at.Y + 1.25f || box.Low > at.Y + 1.7f) continue;
            var off = new Vector2(at.X, at.Z) - box.Middle;
            nearest = Math.Min(nearest, new Vector2(Mathf.Max(0, Math.Abs(off.Dot(box.Way)) - box.Along), Mathf.Max(0, Math.Abs(box.Way.Cross(off)) - box.Across)).Length());
        }
        return nearest;
    }

    /// <summary>The furthest anybody is drawn from the place he belongs to for the sake of a wall.</summary>
    private const float Most = 0.25f;

    /// <summary>
    /// What to add to a place on the ground to have this much room round it, no more than a quarter of a metre: off a wall straight away from it, out
    /// of a corner along its middle, and between two walls to the middle of the way. Nothing where that would take him off the floor he is on.
    /// </summary>
    public Vector3 Away(Vector3 at, float room)
    {
        if (!_cells.TryGetValue((Mathf.FloorToInt(at.X / Cell), Mathf.FloorToInt(at.Z / Cell)), out var here)) return Vector3.Zero;
        Vector2 start = new(at.X, at.Z), now = start;
        for (var turn = 0; turn < 10; turn++)
        {
            var push = Vector2.Zero;
            foreach (var box in here)
            {
                if (box.Whole || box.Flat || box.Door is not null || box.High < at.Y + 0.3f || box.Low > at.Y + 1.5f) continue;
                var off = now - box.Middle;
                Vector2 across = new(box.Way.Y, -box.Way.X), own = new(off.Dot(box.Way), off.Dot(across));
                var near = new Vector2(Mathf.Clamp(own.X, -box.Along, box.Along), Mathf.Clamp(own.Y, -box.Across, box.Across));
                var gap = own - near;
                var far = gap.Length();
                if (far >= room) continue;
                if (far < 1e-4f)
                {
                    // Inside it: out by the nearer side.
                    var sideways = box.Along - Math.Abs(own.X) < box.Across - Math.Abs(own.Y);
                    gap = sideways ? new Vector2(own.X < 0 ? -1 : 1, 0) : new Vector2(0, own.Y < 0 ? -1 : 1);
                    far = -Math.Min(box.Along - Math.Abs(own.X), box.Across - Math.Abs(own.Y));
                }
                else gap /= far;
                push += (box.Way * gap.X + across * gap.Y) * (room - far);
            }
            if (push.LengthSquared() < 1e-6f) break;
            now += push * 0.4f;
        }
        var by = (now - start).LimitLength(Most);
        if (by.LengthSquared() < 1e-6f || Math.Abs(_site.HeightAt(at.X + by.X, at.Z + by.Y) - _site.HeightAt(at.X, at.Z)) > 0.12f) return Vector3.Zero;
        return new Vector3(by.X, 0, by.Y);
    }

    /// <summary>How deep a place is inside something, metres; below zero, about how far the nearest thing is, no further than it matters.</summary>
    public float Depth(Vector3 at) => Inside(at).Depth;

    /// <summary>How much higher a hand must be there to be on top of what stands there and not in it.</summary>
    public float Lift(Vector3 at, float steep)
    {
        var most = 0f;
        if (!_cells.TryGetValue((Mathf.FloorToInt(at.X / Cell), Mathf.FloorToInt(at.Z / Cell)), out var here)) return most;
        foreach (var box in here)
            if (!box.Whole && box.Door is null && !box.Pane && box.High > at.Y && box.High < at.Y + 0.5f) most = Math.Max(most, new Hexcom.Game.Soldiers.Block(box.Middle, box.Way, box.Along, box.Across, box.Low, box.High).Lift(at, steep));
        return most;
    }

    /// <summary>The same with doors that are shut, for whoever takes cover by one.</summary>
    public float Shelter(Vector3 at) => Inside(at, doors: true).Depth;

    /// <summary>The same with the name of what it is that is nearest, or that he is deepest in.</summary>
    public (float Depth, string Name) Inside(Vector3 at, bool panes = true, bool doors = false)
    {
        var deepest = -Around;
        var name = "";
        if (!_cells.TryGetValue((Mathf.FloorToInt(at.X / Cell), Mathf.FloorToInt(at.Z / Cell)), out var here)) return (deepest, name);
        foreach (var box in here)
        {
            if (box.Whole || box.Flat || box.Door is { } door && (!doors || _site.DoorOpen(door)) || (box.Pane && !panes)) continue;
            var off = new Vector2(at.X, at.Z) - box.Middle;
            var depth = Math.Min(box.Along - Math.Abs(off.Dot(box.Way)), box.Across - Math.Abs(off.Cross(box.Way)));
            depth = Math.Min(depth, Math.Min(box.High - at.Y, at.Y - box.Low + (box.Piece && box.Low > 1.3f ? 0 : 0.3f)));
            if (depth > deepest) (deepest, name) = (depth, box.Name);
        }
        return (deepest, name);
    }

    /// <summary>For a man with time on his hands: the nearest edge under a roof that he can sit down on, lean against or lean on, from where he stands.</summary>
    /// <param name="yaw">The way he has to face: he does not turn his back on it.</param>
    public Hexcom.Game.Soldiers.Seat? Seat(Vector3 at, float yaw)
    {
        if (((IRoom)this).Inside(at) is null || !_cells.TryGetValue((Mathf.FloorToInt(at.X / Cell), Mathf.FloorToInt(at.Z / Cell)), out var here)) return null;
        return Hexcom.Game.Soldiers.Seat.Near(at, yaw, here.Where(b => !b.Whole && b.Door is null && !b.Pane)
            .Select(b => (new Hexcom.Game.Soldiers.Block(b.Middle, b.Way, b.Along, b.Across, b.Low, b.High), b.Name.StartsWith("bunk", StringComparison.Ordinal))));
    }

    string? IRoom.Inside(Vector3 at)
    {
        var flat = new Vector2(at.X, at.Z);
        foreach (var (id, outline, round, top) in _buildings)
            if (at.Y < top && round.HasPoint(flat) && Geometry2D.IsPointInPolygon(flat, outline)) return id;
        return null;
    }

    /// <summary>Over a roof stand parapets, vents and aerials that are no boxes here: so high.</summary>
    private const float Clutter = 1.3f;

    /// <summary>Whether a line goes through a roof or close over one, and whose; <paramref name="but"/> is one that is off.</summary>
    public string? Roof(Vector3 a, Vector3 b, string? but = null)
    {
        foreach (var (id, outline, round, top) in _buildings)
        {
            if (id == but) continue;
            // The piece of it that is as high as the roof with what stands on it, and then from above.
            var (low, high) = (top - 0.15f, top + Clutter);
            var (from, to) = (0f, 1f);
            var rise = b.Y - a.Y;
            if (Math.Abs(rise) < 1e-4f) { if (a.Y < low || a.Y > high) continue; }
            else
            {
                var (p, q) = ((low - a.Y) / rise, (high - a.Y) / rise);
                (from, to) = (Math.Max(0f, Math.Min(p, q)), Math.Min(1f, Math.Max(p, q)));
                if (from >= to) continue;
            }
            Vector3 c = a.Lerp(b, from), d = a.Lerp(b, to);
            Vector2 start = new(c.X, c.Z), end = new(d.X, d.Z);
            if (!round.Grow(0.1f).Intersects(new Rect2(start, Vector2.Zero).Expand(end).Grow(0.05f))) continue;
            if (Geometry2D.IsPointInPolygon(start, outline) || Geometry2D.IsPointInPolygon(end, outline)) return id;
            for (var i = 0; i < outline.Length; i++)
                if (Geometry2D.SegmentIntersectsSegment(start, end, outline[i], outline[(i + 1) % outline.Length]).VariantType != Variant.Type.Nil) return id;
        }
        return null;
    }

    /// <summary>Whether a line goes through the top of an outer wall, which stands a little over its roof and is no box: with the roof off it is there all the same.</summary>
    public bool Parapet(Vector3 a, Vector3 b, float room)
    {
        Vector2 start = new(a.X, a.Z), end = new(b.X, b.Z);
        foreach (var (_, outline, round, top) in _buildings)
        {
            if (Math.Max(a.Y, b.Y) < top - 0.8f || Math.Min(a.Y, b.Y) > top + 1f || !round.Grow(0.5f).Intersects(new Rect2(start, Vector2.Zero).Expand(end).Grow(0.05f))) continue;
            for (var i = 0; i < outline.Length; i++)
                if (Geometry2D.GetClosestPointsBetweenSegments(start, end, outline[i], outline[(i + 1) % outline.Length]) is { Length: 2 } near && near[0].DistanceTo(near[1]) < room) return true;
        }
        return false;
    }

    public int Between(Vector3 a, Vector3 b)
    {
        // What it comes from often stands against a wall, and that wall is not in the way.
        var way = b - a;
        var length = way.Length();
        if (length < 1f) return 0;
        a += way / length * 0.4f;
        b -= way / length * 0.4f;
        var count = 0;
        Along(a, b, box => { if (Enters(box, a, b - a) is not null) count++; return false; });
        return count;
    }

    private void Hole(string id, Vector2 a, Vector2 b, float high, bool pane)
        => _holes.Add((new Vector3((a.X + b.X) / 2f, _site.GroundAt((a.X + b.X) / 2f, (a.Y + b.Y) / 2f) + high, (a.Y + b.Y) / 2f), id, pane, a, b, null));

    public bool Glazed(Vector3 a, Vector3 b)
    {
        foreach (var hole in _holes)
            if (hole.Pane && Geometry2D.SegmentIntersectsSegment(new(a.X, a.Z), new(b.X, b.Z), hole.A, hole.B).VariantType != Variant.Type.Nil && _site.GlassWhole(hole.Id)) return true;
        return false;
    }

    /// <summary>As <see cref="Between"/>, but what comes in by a door comes over a table too: only what reaches to the ceiling, or nearly.</summary>
    private int High(Vector3 a, Vector3 b)
    {
        var way = b - a;
        if (way.Length() < 1f) return 0;
        (a, b) = (a + way.Normalized() * 0.4f, b - way.Normalized() * 0.4f);
        var count = 0;
        Along(a, b, box => { if (box.High - box.Low > 1.7f && Enters(box, a, b - a) is not null) count++; return false; });
        return count;
    }

    public (Vector3 At, float Metres, int Walls)? Hole(Vector3 ear)
    {
        (Vector3, float, int)? best = null;
        var least = float.MaxValue;
        var home = ((IRoom)this).Inside(ear);
        foreach (var hole in _holes)
        {
            if (home is null || hole.Of != home || (hole.Pane ? _site.GlassWhole(hole.Id) : !_site.DoorOpen(hole.Id))) continue;
            var (metres, walls) = (ear.DistanceTo(hole.Middle), High(hole.Middle, ear));
            if (metres + walls * 5f >= least) continue;
            least = metres + walls * 5f;
            best = (hole.Middle, metres, walls);
        }
        return best;
    }

    public (Vector3 At, float Metres, int Walls)? Gap(Vector3 a, Vector3 b)
    {
        (Vector3, float, int)? best = null;
        var (least, straight) = (float.MaxValue, a.DistanceTo(b));
        foreach (var hole in _holes)
        {
            var metres = a.DistanceTo(hole.Middle) + hole.Middle.DistanceTo(b);
            // Far round is no way at all, and what cannot beat the best need not be asked.
            if (metres > straight + 14f || metres - straight >= least || (hole.Pane ? _site.GlassWhole(hole.Id) : !_site.DoorOpen(hole.Id))) continue;
            var walls = High(a, hole.Middle) + High(hole.Middle, b);
            if (metres - straight + walls * 8f >= least) continue;
            least = metres - straight + walls * 8f;
            best = (hole.Middle, metres, walls);
        }
        return best;
    }

    public float Wall(Vector3 from, Vector3 way, float most)
    {
        var nearest = 1f;
        Along(from, from + way * most, box =>
        {
            if (box.High - box.Low > 1.7f && Enters(box, from, way * most) is { } share) nearest = Math.Min(nearest, share);
            return nearest < 1f;
        });
        return nearest * most;
    }

    /// <summary>How far along a way the first solid thing is, metres; null if there is none so near. A door that stands open is none.</summary>
    public float? First(Vector3 from, Vector3 way, float most)
    {
        var nearest = 1f;
        Along(from, from + way * most, box =>
        {
            if (Enters(box, from, way * most) is { } share) nearest = Math.Min(nearest, share);
            // They come cell by cell and not in order: as soon as one is met, all that begin before it have been.
            return false;
        });
        return nearest < 1f ? nearest * most : null;
    }

    /// <summary>Every box near a line, once each, from one end to the other until somebody has had enough.</summary>
    private void Along(Vector3 a, Vector3 b, Func<Box, bool> each)
    {
        _asking++;
        var steps = Math.Max(1, Mathf.CeilToInt(a.DistanceTo(b) / (Cell * 0.45f)));
        for (var i = 0; i <= steps; i++)
        {
            var p = a.Lerp(b, i / (float)steps);
            if (!_cells.TryGetValue((Mathf.FloorToInt(p.X / Cell), Mathf.FloorToInt(p.Z / Cell)), out var here)) continue;
            var enough = false;
            foreach (var box in here)
            {
                if (box.Asked == _asking) continue;
                box.Asked = _asking;
                if (box.Piece || box.Door is { } door && _site.DoorOpen(door)) continue;
                enough |= each(box);
            }
            if (enough) return;
        }
    }

    /// <summary>How far along a line it goes into a box, 0 to 1; null if it never does.</summary>
    private static float? Enters(Box box, Vector3 from, Vector3 way)
    {
        float first = 0f, last = 1f;
        bool Slab(float at, float go, float low, float high)
        {
            if (Math.Abs(go) < 1e-5f) return at >= low && at <= high;
            var (p, q) = ((low - at) / go, (high - at) / go);
            first = Math.Max(first, Math.Min(p, q));
            last = Math.Min(last, Math.Max(p, q));
            return first <= last;
        }
        var off = new Vector2(from.X, from.Z) - box.Middle;
        var flat = new Vector2(way.X, way.Z);
        return Slab(off.Dot(box.Way), flat.Dot(box.Way), -box.Along, box.Along) && Slab(box.Way.Cross(off), box.Way.Cross(flat), -box.Across, box.Across)
            && Slab(from.Y, way.Y, box.Low, box.High) ? first : null;
    }
}
