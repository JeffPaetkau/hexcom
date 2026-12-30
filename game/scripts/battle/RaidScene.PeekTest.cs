using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Side = Hexcom.Rules.Side;

namespace Hexcom.Game.Play;

// For --free-test --doors --peek: one of ours beside a corner on his right, one beside one on his left, one before a shut door and one with nothing near him.
// Round the first corner and behind the door stands a guard with his back to them.
public partial class RaidScene
{
    /// <summary>Where one of them looks out, which way he faces for it, and where a guard stands who is only seen when he does.</summary>
    public sealed record Lookout(string Id, Vector2 At, Vector2 Faces, Vector2 Guard, bool Right, bool Door);

    public static IReadOnlyList<Lookout> ToLookFrom(Site site)
    {
        var all = Openings(site);
        // Not both at the same corner of the same house: they would stand in each other's way.
        var right = all.First(o => o.Corner && o.Free.Dot(new(-o.Through.Y, o.Through.X)) > 0);
        var left = all.First(o => o.Corner && o.Free.Dot(new(-o.Through.Y, o.Through.X)) < 0 && o.Middle.DistanceTo(right.Middle) > 5);
        var corners = new[] { right, left }.Select(o => new Lookout(o.Id, o.Middle - o.Free * 0.3f - o.Through * 0.45f, o.Through, o.Middle + o.Through * 5f + o.Free * 0.8f,
            o.Free.Dot(new(-o.Through.Y, o.Through.X)) > 0, false)).ToList();
        var doors = all.Where(o => !o.Corner).Select(o => new Lookout(o.Id, o.Middle - o.Through * 0.62f, o.Through, o.Middle + o.Through * 3f, true, true));
        return corners.Concat(doors.Take(1)).ToList();
    }

    /// <summary>A place with nothing in the way for more than twenty metres, three metres broad, and which way that is.</summary>
    private static (Vector2 At, Vector2 Way)? Roomy(Site site)
    {
        var field = new Hexcom.Rules.Grounds.Field(site);
        bool Free(Vector2 p) => field.CanStand(new Hexcom.Rules.Sites.Point(p.X, p.Y).Hex()) && !site.Buildings.Any(b => Plan.Inside(b.Outline, new Hexcom.Rules.Sites.Point(p.X, p.Y)));
        for (var x = (float)site.SouthWest.X + 3; x < site.NorthEast.X - 3; x += 2)
            for (var z = (float)Mathf.Min(site.SouthWest.Z, site.NorthEast.Z) + 3; z < Mathf.Max(site.SouthWest.Z, site.NorthEast.Z) - 3; z += 2)
                for (var a = 0; a < 12; a++)
                {
                    Vector2 at = new((float)x, (float)z), way = Vector2.FromAngle(a * Mathf.Tau / 12);
                    if (Enumerable.Range(0, 24).All(m => new[] { -1.5f, 0, 1.5f }.All(s => Free(at + way * m + way.Orthogonal() * s)))) return (at, way);
                }
        return null;
    }

    private static IReadOnlyList<RosterEntry> BeforeLookouts(Site site, IReadOnlyList<RosterEntry> all)
    {
        var (ours, theirs, places) = (all.Where(e => e.Side == Side.Player).ToList(), all.Where(e => e.Side == Side.Hostile && !e.Relief).ToList(), ToLookFrom(site));
        RosterEntry Put(RosterEntry e, Vector2 at, Vector2 faces)
            => e with { At = new Hexcom.Rules.Sites.Point(at.X, at.Y), Facing = Mathf.PosMod(Mathf.RadToDeg(Mathf.Atan2(faces.X, -faces.Y)), 360) };
        var placed = places.Zip(ours, (p, e) => Put(e, p.At, p.Faces)).ToList();
        if (ours.Count > places.Count) placed.Add(Put(ours[places.Count], places[0].At - places[0].Faces * 7, -places[0].Faces));
        if (OS.GetCmdlineUserArgs().Contains("--throws")) placed = placed.Select(e => e with { Grenades = 3 }).ToList();
        // For the throws he stands where there is room for twenty metres.
        if (OS.GetCmdlineUserArgs().Contains("--throws") && Roomy(site) is var (free, way)) 
        {
            placed[^1] = Put(placed[^1], free, way);
            // The first of them before him, to be had in the ring.
            placed[0] = Put(placed[0], free + way * 14, way);
        }
        placed.AddRange(new[] { places[0], places[^1] }.Zip(theirs, (p, e) => Put(e, p.Guard, p.Faces) with { Assignment = new() }));
        return placed;
    }
}
