using System;
using System.Collections.Generic;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.Play;

/// <summary>The walls and the things standing about, as boxes: for bodies that should not be drawn inside them.</summary>
public sealed class Solids
{
    private const float Cell = 4f, Around = 0.6f;

    /// <summary>Seen from above a rectangle, <c>Along</c> its half length on the way it runs; from <c>Low</c> to <c>High</c> in the world.</summary>
    private readonly record struct Box(Vector2 Middle, Vector2 Way, float Along, float Across, float Low, float High, string Name = "", bool Pane = false);

    private readonly Dictionary<(int, int), List<Box>> _cells = new();
    private readonly SiteView _site;

    /// <param name="fences">Whether what can be seen through counts too: mesh, glass and the energy fence.</param>
    public Solids(SiteView site, bool fences = false)
    {
        _site = site;
        foreach (var w in site.Site.Walls)
        {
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
            Add(new Box(middle, new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)), (float)o.Width / 2f, (float)o.Depth / 2f, ground, ground + (float)o.Height, o.Id));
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
                if (box.High < at.Y + 0.3f || box.Low > at.Y + 1.5f) continue;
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

    /// <summary>The same with the name of what it is that is nearest, or that he is deepest in.</summary>
    public (float Depth, string Name) Inside(Vector3 at, bool panes = true)
    {
        var deepest = -Around;
        var name = "";
        if (!_cells.TryGetValue((Mathf.FloorToInt(at.X / Cell), Mathf.FloorToInt(at.Z / Cell)), out var here)) return (deepest, name);
        foreach (var box in here)
        {
            if (box.Pane && !panes) continue;
            var off = new Vector2(at.X, at.Z) - box.Middle;
            var depth = Math.Min(box.Along - Math.Abs(off.Dot(box.Way)), box.Across - Math.Abs(off.Cross(box.Way)));
            depth = Math.Min(depth, Math.Min(box.High - at.Y, at.Y - box.Low + 0.3f));
            if (depth > deepest) (deepest, name) = (depth, box.Name);
        }
        return (deepest, name);
    }
}
