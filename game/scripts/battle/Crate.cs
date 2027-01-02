using System;
using System.Linq;
using Godot;
using Hexcom.Game.Interface;
using Hexcom.Rules;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.Play;

/// <summary>The box round a thing that can be used, to outline it and to tell when it is pointed at: a door, the core, the switch, an alarm panel.</summary>
public sealed record Crate(Vector3 Foot, Vector2 Along, float Half, float Deep, float Low, float High)
{
    public Vector3[] Corners
    {
        get
        {
            var (along, across) = (new Vector3(Along.X, 0, Along.Y), new Vector3(-Along.Y, 0, Along.X));
            return (from l in new[] { -Half, Half } from d in new[] { -Deep, Deep } from h in new[] { Low, High } select Foot + along * l + across * d + Vector3.Up * h).ToArray();
        }
    }

    /// <summary>How far along a ray it is met, or null.</summary>
    public float? Met(Vector3 origin, Vector3 direction)
    {
        var from = origin - Foot;
        Span<float> start = stackalloc[] { from.X * Along.X + from.Z * Along.Y, from.Y, -from.X * Along.Y + from.Z * Along.X };
        Span<float> way = stackalloc[] { direction.X * Along.X + direction.Z * Along.Y, direction.Y, -direction.X * Along.Y + direction.Z * Along.X };
        Span<float> low = stackalloc[] { -Half, Low, -Deep };
        Span<float> high = stackalloc[] { Half, High, Deep };
        float near = 0f, far = float.MaxValue;
        for (var i = 0; i < 3; i++)
        {
            if (Math.Abs(way[i]) < 1e-6f)
            {
                if (start[i] < low[i] || start[i] > high[i]) return null;
                continue;
            }
            var (a, b) = ((low[i] - start[i]) / way[i], (high[i] - start[i]) / way[i]);
            near = Math.Max(near, Math.Min(a, b));
            far = Math.Min(far, Math.Max(a, b));
        }
        return near <= far ? near : null;
    }

    public static Crate? OfDoor(Site site, string id, Func<Hex, Vector3> ground)
    {
        if (site.Doors.FirstOrDefault(d => d.Id == id) is not { } door) return null;
        Vector2 a = door.A.ToVector(), b = door.B.ToVector();
        return new Crate(On((a + b) / 2f, ground), (b - a).Normalized(), a.DistanceTo(b) / 2f + 0.05f, 0.1f, 0f, (float)door.Height + 0.05f);
    }

    public static Crate? OfPane(Site site, string id, Func<Hex, Vector3> ground)
    {
        if (site.Walls.FirstOrDefault(w => w.Id == id) is not { } pane) return null;
        Vector2 a = pane.A.ToVector(), b = pane.B.ToVector();
        return new Crate(On((a + b) / 2f, ground), (b - a).Normalized(), a.DistanceTo(b) / 2f, 0.08f, (float)pane.Foot, (float)pane.Top);
    }

    public static Crate? OfPlace(Site site, string id, Func<Hex, Vector3> ground)
    {
        if (site.Places.FirstOrDefault(p => p.Id == id) is not { Kind: PlaceKind.Objective or PlaceKind.Power or PlaceKind.Alarm } place) return null;
        var at = place.At.ToVector();
        var look = place.Kind switch { PlaceKind.Objective => "core", PlaceKind.Power => "switchgear", _ => null };
        if (look is not null && site.Props.Where(p => p.Look == look).MinBy(p => p.Centre.ToVector().DistanceTo(at)) is { } prop)
            return new Crate(On(prop.Centre.ToVector(), ground), Vector2.Right.Rotated(Mathf.DegToRad((float)prop.TurnDegrees)), (float)prop.Width / 2f + 0.05f, (float)prop.Depth / 2f + 0.05f, 0f, (float)prop.Height + 0.05f);
        // A panel on the wall before him.
        return new Crate(On(at + Vector2.Up.Rotated(Mathf.DegToRad((float)place.FacingDegrees)) * 0.6f, ground), Vector2.Right, 0.3f, 0.3f, 0.95f, 1.8f);
    }

    private static Vector3 On(Vector2 at, Func<Hex, Vector3> ground) => new(at.X, ground(Hex.At(at.X, at.Y)).Y, at.Y);
}
