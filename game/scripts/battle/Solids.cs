using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Fx;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.Play;

/// <summary>The walls and the things standing about, as boxes: for bodies that should not be drawn inside them, and for what a sound has to get past.</summary>
public sealed class Solids : IRoom
{
    private const float Cell = 4f, Around = 0.6f;

    /// <summary>Seen from above a rectangle, <c>Along</c> its half length on the way it runs; from <c>Low</c> to <c>High</c> in the world.</summary>
    private sealed record Box(Vector2 Middle, Vector2 Way, float Along, float Across, float Low, float High, string? Door = null)
    {
        public int Asked;
    }

    private readonly Dictionary<(int, int), List<Box>> _cells = new();
    private readonly List<(string Id, Vector2[] Outline, Rect2 Round, float Top)> _buildings = new();
    private readonly SiteView _site;
    private int _asking;

    public Solids(SiteView site)
    {
        _site = site;
        foreach (var w in site.Site.Walls)
        {
            if (w.Matter is not (Matter.Solid or Matter.Light)) continue;
            Vector2 a = w.A.ToVector(), b = w.B.ToVector(), middle = (a + b) / 2f;
            var ground = site.GroundAt(middle.X, middle.Y);
            Add(new Box(middle, a.IsEqualApprox(b) ? Vector2.Right : (b - a).Normalized(), a.DistanceTo(b) / 2f, (float)w.Thickness / 2f, ground + (float)w.Foot, ground + (float)w.Top));
        }
        foreach (var o in site.Site.Props)
        {
            var middle = o.Centre.ToVector();
            var ground = site.HeightAt(middle.X, middle.Y);
            var turn = Mathf.DegToRad((float)o.TurnDegrees);
            Add(new Box(middle, new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)), (float)o.Width / 2f, (float)o.Depth / 2f, ground, ground + (float)o.Height));
        }
        foreach (var d in site.Site.Doors)
        {
            Vector2 a = d.A.ToVector(), b = d.B.ToVector(), middle = (a + b) / 2f;
            var ground = site.GroundAt(middle.X, middle.Y);
            Add(new Box(middle, (b - a).Normalized(), a.DistanceTo(b) / 2f, 0.05f, ground, ground + (float)d.Height, d.Id));
        }
        foreach (var building in site.Site.Buildings)
        {
            var outline = building.Outline.Select(p => p.ToVector()).ToArray();
            var round = new Rect2(outline[0], Vector2.Zero);
            foreach (var corner in outline) round = round.Expand(corner);
            _buildings.Add((building.Id, outline, round, site.GroundAt(round.GetCenter().X, round.GetCenter().Y) + (float)building.RoofHeight));
        }
    }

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

    /// <summary>How deep a place is inside something, metres; below zero, about how far the nearest thing is, no further than it matters.</summary>
    public float Depth(Vector3 at)
    {
        var deepest = -Around;
        if (!_cells.TryGetValue((Mathf.FloorToInt(at.X / Cell), Mathf.FloorToInt(at.Z / Cell)), out var here)) return deepest;
        foreach (var box in here)
        {
            if (box.Door is not null) continue;
            var off = new Vector2(at.X, at.Z) - box.Middle;
            var depth = Math.Min(box.Along - Math.Abs(off.Dot(box.Way)), box.Across - Math.Abs(off.Cross(box.Way)));
            deepest = Math.Max(deepest, Math.Min(depth, Math.Min(box.High - at.Y, at.Y - box.Low + 0.3f)));
        }
        return deepest;
    }

    public string? Inside(Vector3 at)
    {
        var flat = new Vector2(at.X, at.Z);
        foreach (var (id, outline, round, top) in _buildings)
            if (at.Y < top && round.HasPoint(flat) && Geometry2D.IsPointInPolygon(flat, outline)) return id;
        return null;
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
                if (box.Door is { } door && _site.DoorOpen(door)) continue;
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
