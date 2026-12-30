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
        var all = Openings(site);
        var left = all.FirstOrDefault(o => o.Corner && o.Free.Dot(new(-o.Through.Y, o.Through.X)) > 0);
        var right = all.FirstOrDefault(o => o.Corner && o.Free.Dot(new(-o.Through.Y, o.Through.X)) < 0);
        return all.Where(o => !o.Corner).Take(many - 2).Concat(new[] { left, right }.OfType<Opening>()).ToList();
    }

    private static IReadOnlyList<Opening> Openings(Site site)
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
        var doors = site.Doors.Where(d => d is { Locked: false, Building: not null }).Select(d =>
        {
            var (a, b) = (d.A.ToVector(), d.B.ToVector());
            var along = (b - a).Normalized();
            return new Opening(d.Id, (a + b) / 2, new(-along.Y, along.X), along, false);
        }).Where(o => Room(o, false));
        return doors.Concat(corners).ToList();
    }

    /// <summary>The doors of the test stand open: opening them is not what is measured.</summary>
    private static Site Opened(Site site) => ForTheTest(site, 4).Select(o => o.Id).ToHashSet() is var open ? (OS.GetCmdlineUserArgs().Contains("--narrow") ? Narrowed(site) : site) with { Doors = site.Doors.Select(d => open.Contains(d.Id) ? d with { Open = true } : d).ToList() } : site;

    /// <summary>
    /// The outpost has no passage where two cannot get by each other and one has to go out of his place for it. For the test the corridor has one of 1.1 m, and an
    /// opening of 0.95 m across it.
    /// </summary>
    private static Site Narrowed(Site site)
    {
        var (middle, along) = InTheCorridor(site);
        var aside = new Vector2(-along.Y, along.X);
        Hexcom.Rules.Sites.Point At(float x, float y) => new(middle.X + along.X * x + aside.X * y, middle.Y + along.Y * x + aside.Y * y);
        return site with
        {
            Walls = site.Walls.Concat(new Wall[]
            {
                new("test-lane", At(0.8f, 0.3f), At(3.4f, 0.3f), 2.6, Thickness: 0.2),
                new("test-gap-a", At(-5, -0.95f), At(-5, -0.475f), 2.6, Thickness: 0.25), new("test-gap-b", At(-5, 0.475f), At(-5, 0.95f), 2.6, Thickness: 0.25),
            }).ToList(),
        };
    }

    /// <summary>The middle of the main building's corridor by its second door, and the way it runs.</summary>
    public static (Vector2 Middle, Vector2 Along) InTheCorridor(Site site)
    {
        var lane = new[] { "main-store", "main-core" }.Select(id => site.Doors.First(d => d.Id == id)).Select(d => (d.A.ToVector() + d.B.ToVector()) / 2).ToArray();
        var along = (lane[1] - lane[0]).Normalized();
        return (lane[1] + new Vector2(-along.Y, along.X), along);
    }

    private static IReadOnlyList<RosterEntry> BeforeDoors(Site site, IReadOnlyList<RosterEntry> all)
    {
        if (OS.GetCmdlineUserArgs().Contains("--peek")) return BeforeLookouts(site, all);
        var ours = all.Where(e => e.Side == Side.Player).ToList();
        var far = all.First(e => e.Side == Side.Hostile && !e.Relief) with { At = new(site.NorthEast.X - 2, site.NorthEast.Z + 2), Assignment = new() };
        if (OS.GetCmdlineUserArgs().Contains("--friends") && ForTheTest(site, 3) is [var door, ..])
        {
            // The first before the second in the main building's corridor, the third before the fourth, who stands in a doorway.
            var way = Mathf.PosMod(Mathf.RadToDeg(Mathf.Atan2(door.Through.X, -door.Through.Y)), 360);
            Hexcom.Rules.Sites.Point Before(float by) => new(door.Middle.X + door.Through.X * by, door.Middle.Y + door.Through.Y * by);
            var (middle, along) = InTheCorridor(site);
            var east = Mathf.PosMod(Mathf.RadToDeg(Mathf.Atan2(along.X, -along.Y)), 360);
            Hexcom.Rules.Sites.Point Hall(float by) => new(middle.X + along.X * by, middle.Y + along.Y * by);
            var stand = OS.GetCmdlineUserArgs().Contains("--narrow") ? new[] { (Hall(-0.6f), east), (Hall(4.6f), east), (Hall(-6.8f), east), (Hall(-3.4f), east) } : new[] { (Hall(-0.4f), east), (Hall(1.9f), east), (Before(-1.8f), way), (Before(0), way) };
            return stand.Zip(ours, (p, e) => e with { At = p.Item1, Facing = p.Item2 }).Append(far).ToList();
        }
        var places = ForTheTest(site, ours.Count);
        var placed = ours.Take(places.Count).Select((e, i) =>
        {
            var at = places[i].Middle - places[i].Through * 1.7f + places[i].Free * (places[i].Corner ? 0.5f : 0);
            return e with { At = new Hexcom.Rules.Sites.Point(at.X, at.Y), Facing = Mathf.PosMod(Mathf.RadToDeg(Mathf.Atan2(places[i].Through.X, -places[i].Through.Y)), 360) };
        });
        return placed.Append(all.First(e => e.Side == Side.Hostile && !e.Relief) with { At = new(site.NorthEast.X - 2, site.NorthEast.Z + 2), Assignment = new() }).ToList();
    }
}
