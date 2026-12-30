using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Battles;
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

    private static IReadOnlyList<RosterEntry> BeforeLookouts(Site site, IReadOnlyList<RosterEntry> all)
    {
        var (ours, theirs, places) = (all.Where(e => e.Side == Side.Player).ToList(), all.Where(e => e.Side == Side.Hostile && !e.Relief).ToList(), ToLookFrom(site));
        RosterEntry Put(RosterEntry e, Vector2 at, Vector2 faces)
            => e with { At = new Hexcom.Rules.Sites.Point(at.X, at.Y), Facing = Mathf.PosMod(Mathf.RadToDeg(Mathf.Atan2(faces.X, -faces.Y)), 360) };
        var placed = places.Zip(ours, (p, e) => Put(e, p.At, p.Faces)).ToList();
        if (ours.Count > places.Count) placed.Add(Put(ours[places.Count], places[0].At - places[0].Faces * 7, -places[0].Faces));
        placed.AddRange(new[] { places[0], places[^1] }.Zip(theirs, (p, e) => Put(e, p.Guard, p.Faces) with { Assignment = new() }));
        return placed;
    }
}
