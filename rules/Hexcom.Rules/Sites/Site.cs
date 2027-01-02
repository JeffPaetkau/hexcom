using System;
using System.Collections.Generic;

namespace Hexcom.Rules.Sites;

/// <summary>A spot on the plan, metres. X east, Z south, as in the hexes and the picture.</summary>
public readonly record struct Point(double X, double Z)
{
    public double DistanceTo(Point other) => Math.Sqrt((X - other.X) * (X - other.X) + (Z - other.Z) * (Z - other.Z));
}

/// <summary>What a wall or a prop is made of, as far as eyes, bullets and beams care.</summary>
public enum Matter
{
    /// <summary>Concrete, thick plate, earth: stops everything.</summary>
    Solid,

    /// <summary>Sheet metal, crates, thin partitions: hides, stops energy, and a kinetic round may come through weakened.</summary>
    Light,

    /// <summary>Armoured glass: seen through, stops rounds and beams until broken.</summary>
    Glass,

    /// <summary>Mesh fence, railings: seen and shot through, not walked through.</summary>
    Mesh,

    /// <summary>An energy fence: seen through, shimmering, passed by nothing while it has power.</summary>
    Field,
}

/// <summary>
/// A straight run of wall between two points, at any angle, standing on the ground. Low ones are vaulted, high ones are not.
/// A window is a low wall with glass above it: two walls on one line, the second with a raised foot.
/// <paramref name="Foot"/> is where its bottom is above the ground and <paramref name="Height"/> is the wall's own height from there up, so glass
/// over a one-metre sill has a foot of 1 and a height of 1.1, and its top is at 2.1: <see cref="Top"/>.
/// </summary>
public sealed record Wall(string Id, Point A, Point B, double Height, Matter Matter = Matter.Solid, double Thickness = 0.3, double Foot = 0, string? Building = null)
{
    /// <summary>Where its top is, metres above the ground.</summary>
    public double Top => Foot + Height;
}

/// <summary>An opening that can be shut, hung on the line between two points. A shut door is a wall of its matter.</summary>
public sealed record Door(string Id, Point A, Point B, double Height = 2.4, Matter Matter = Matter.Solid, bool Open = false, bool Locked = false, string? Building = null);

/// <summary>
/// A thing standing about: a crate, a barrier, a vehicle, a generator. A box on the plan, turned by any angle. <paramref name="Look"/>
/// names what the picture draws; the rules care only for the box. Everything that turns, turns clockwise seen from above, as a compass does:
/// at 0 the width runs east and the depth south; at 90 the width runs south. <see cref="Plan"/> does the sums. A prop whose centre is
/// inside a deck stands on the deck.
/// </summary>
public sealed record Prop(string Id, string Look, Point Centre, double Width, double Depth, double Height, double TurnDegrees = 0, Matter Matter = Matter.Solid)
{
    /// <summary>It is as round as a tank, and as wide as it is deep: lines and people go by where the corners of its box would be.</summary>
    public bool Round { get; init; }
}

/// <summary>A flat surface above the ground that people stand on, reached by its ladders or stairs. Nobody stands under it.</summary>
public sealed record Deck(string Id, Point Centre, double Width, double Depth, double Height, double TurnDegrees = 0);

/// <summary>A way between two levels. A ladder is slow and hands are busy; stairs are a steep walk.</summary>
public sealed record Climb(string Id, Point Foot, Point Head, bool Ladder = true);

/// <summary>A building's outline and roof, for the picture to lift off and for the rules to know indoors. Its walls and doors carry its id.</summary>
public sealed record Building(string Id, string Name, IReadOnlyList<Point> Outline, double RoofHeight);

/// <summary>The sums everybody shares about boxes turned on the plan, so the rules and the picture put a crate in the same place.</summary>
public static class Plan
{
    /// <summary>A point given in a box's own axes (along its width, along its depth) as a point on the plan.</summary>
    public static Point ToWorld(Point centre, double turnDegrees, double along, double across)
    {
        var (sin, cos) = Math.SinCos(turnDegrees * Math.PI / 180);
        return new Point(centre.X + along * cos - across * sin, centre.Z + along * sin + across * cos);
    }

    /// <summary>A point on the plan in a box's own axes.</summary>
    public static (double Along, double Across) ToLocal(Point centre, double turnDegrees, Point p)
    {
        var (sin, cos) = Math.SinCos(turnDegrees * Math.PI / 180);
        double dx = p.X - centre.X, dz = p.Z - centre.Z;
        return (dx * cos + dz * sin, -dx * sin + dz * cos);
    }

    /// <summary>The four corners of a turned box, in order round it.</summary>
    public static Point[] Corners(Point centre, double width, double depth, double turnDegrees) => new[]
    {
        ToWorld(centre, turnDegrees, -width / 2, -depth / 2), ToWorld(centre, turnDegrees, width / 2, -depth / 2),
        ToWorld(centre, turnDegrees, width / 2, depth / 2), ToWorld(centre, turnDegrees, -width / 2, depth / 2),
    };

    /// <summary>Whether a point is inside an outline.</summary>
    public static bool Inside(IReadOnlyList<Point> outline, Point p)
    {
        var inside = false;
        for (int i = 0, j = outline.Count - 1; i < outline.Count; j = i++)
        {
            Point a = outline[i], b = outline[j];
            if (a.Z > p.Z != b.Z > p.Z && p.X < (b.X - a.X) * (p.Z - a.Z) / (b.Z - a.Z) + a.X) inside = !inside;
        }
        return inside;
    }

    /// <summary>How far a point is from the stretch between two others.</summary>
    public static double DistanceTo(Point a, Point b, Point p)
    {
        double dx = b.X - a.X, dz = b.Z - a.Z, length2 = dx * dx + dz * dz;
        var t = length2 < 1e-12 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Z - a.Z) * dz) / length2, 0, 1);
        return p.DistanceTo(new Point(a.X + dx * t, a.Z + dz * t));
    }
}

/// <summary>What a named place is for.</summary>
public enum PlaceKind
{
    /// <summary>Where the squad starts.</summary>
    Start,

    /// <summary>Where the squad leaves.</summary>
    Exit,

    /// <summary>The thing the mission is about.</summary>
    Objective,

    /// <summary>Somewhere a guard stands, facing <see cref="Place.FacingDegrees"/>.</summary>
    Post,

    /// <summary>One stop on a patrol; <see cref="Place.Group"/> names the route and the order in the list is the order walked.</summary>
    Patrol,

    /// <summary>Somewhere off-duty people sit about.</summary>
    Rest,

    /// <summary>An alarm panel.</summary>
    Alarm,

    /// <summary>Where a relief team arrives.</summary>
    Relief,

    /// <summary>The generator switch: thrown, it takes down the energy fence, the alarm and the lamps.</summary>
    Power,
}

/// <summary>A named place. Bearings are compass degrees, 0 north, clockwise.</summary>
public sealed record Place(string Id, PlaceKind Kind, Point At, double Radius = 1, double FacingDegrees = 0, string? Group = null, string? Name = null);

/// <summary>A lamp: what the picture lights and, later, what the dark is measured from.</summary>
public sealed record Lamp(string Id, Point At, double Height, double Reach, string Colour = "white");

/// <summary>
/// Everything about a battlefield that is not a person: the ground and what stands on it, in metres, with no hexes. The hexes are laid
/// over it by whoever needs them, so the ground can be drawn and authored in natural shapes.
/// </summary>
public sealed record Site(
    string Name,
    IGround Ground,
    IReadOnlyList<Wall> Walls,
    IReadOnlyList<Door> Doors,
    IReadOnlyList<Prop> Props,
    IReadOnlyList<Deck> Decks,
    IReadOnlyList<Climb> Climbs,
    IReadOnlyList<Building> Buildings,
    IReadOnlyList<Place> Places,
    IReadOnlyList<Lamp> Lamps,
    Point SouthWest,
    Point NorthEast);
