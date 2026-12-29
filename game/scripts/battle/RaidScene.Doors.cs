using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Side = Hexcom.Rules.Side;

namespace Hexcom.Game.Play;

// For --free-test --doors: each of ours stands before a door of his own, and the only guard is a long way off, so that nothing but the door is measured.
public partial class RaidScene
{
    /// <summary>A doorway, or the corner of a house: there <see cref="Free"/> is the way along the wall and past its end.</summary>
    public sealed record Opening(string Id, Vector2 Middle, Vector2 Through, Vector2 Free, bool Corner);

    /// <summary>Doorways and two corners, one for either hand, with room about them.</summary>
    public static IReadOnlyList<Opening> ForTheTest(Site site, int many)
    {
        var field = new Field(site);
        bool Stands(Vector2 p) => field.CanStand(new Hexcom.Rules.Sites.Point(p.X, p.Y).Hex());
        bool Room(Opening o, bool corner)
            => (corner ? new[] { (-1.7f, 0.1f), (-1.7f, 0.9f), (0f, 0.9f), (1.2f, 0.9f), (1.2f, 0.4f), (-2.3f, 0.2f) } : new[] { (-1.7f, 0f), (1.7f, 0f), (-1.6f, 0.7f), (1.6f, 0.7f), (-1.6f, -0.7f), (1.6f, -0.7f), (-1.2f, 1.1f), (1.2f, 1.1f), (-1.2f, -1.1f), (1.2f, -1.1f) })
                .All(at => Stands(o.Middle + o.Through * at.Item1 + o.Free * at.Item2));

        var corners = (from b in site.Buildings
                       let line = b.Outline.Select(p => p.ToVector()).ToList()
                       from i in Enumerable.Range(0, line.Count)
                       from back in new[] { false, true }
                       let c = line[i]
                       let wall = line[(i + (back ? line.Count - 1 : 1)) % line.Count]
                       let free = (c - wall).Normalized()
                       let inward = (line[(i + (back ? 1 : line.Count - 1)) % line.Count] - c).Normalized()
                       // Past an outward corner: he comes at the wall's face, and beyond it is the open again.
                       select new Opening($"{b.Id} {i}", c, inward, free, true)).Where(o => Room(o, true)).ToList();
        var left = corners.FirstOrDefault(o => o.Free.Dot(new(-o.Through.Y, o.Through.X)) > 0);
        var right = corners.FirstOrDefault(o => o.Free.Dot(new(-o.Through.Y, o.Through.X)) < 0);
        var doors = site.Doors.Where(d => d is { Locked: false, Building: not null }).Select(d =>
        {
            var (a, b) = (d.A.ToVector(), d.B.ToVector());
            var along = (b - a).Normalized();
            return new Opening(d.Id, (a + b) / 2, new(-along.Y, along.X), along, false);
        }).Where(o => Room(o, false)).Take(many - 2);
        return doors.Concat(new[] { left, right }.OfType<Opening>()).ToList();
    }

    /// <summary>The doors of the test stand open: opening them is not what is measured.</summary>
    private static Site Opened(Site site) => ForTheTest(site, 4).Select(o => o.Id).ToHashSet() is var open ? site with { Doors = site.Doors.Select(d => open.Contains(d.Id) ? d with { Open = true } : d).ToList() } : site;

    private static IReadOnlyList<RosterEntry> BeforeDoors(Site site, IReadOnlyList<RosterEntry> all)
    {
        var ours = all.Where(e => e.Side == Side.Player).ToList();
        var places = ForTheTest(site, ours.Count);
        var placed = ours.Take(places.Count).Select((e, i) =>
        {
            var at = places[i].Middle - places[i].Through * 1.7f + places[i].Free * (places[i].Corner ? 0.5f : 0);
            return e with { At = new Hexcom.Rules.Sites.Point(at.X, at.Y), Facing = Mathf.PosMod(Mathf.RadToDeg(Mathf.Atan2(places[i].Through.X, -places[i].Through.Y)), 360) };
        });
        return placed.Append(all.First(e => e.Side == Side.Hostile && !e.Relief) with { At = new(site.NorthEast.X - 2, site.NorthEast.Z + 2), Assignment = new() }).ToList();
    }
}
