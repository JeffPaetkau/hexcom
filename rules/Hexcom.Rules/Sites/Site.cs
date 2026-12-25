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
/// </summary>
public sealed record Wall(string Id, Point A, Point B, double Height, Matter Matter = Matter.Solid, double Thickness = 0.3, double Foot = 0, string? Building = null);

/// <summary>An opening that can be shut, hung on the line between two points. A shut door is a wall of its matter.</summary>
public sealed record Door(string Id, Point A, Point B, double Height = 2.4, Matter Matter = Matter.Solid, bool Open = false, bool Locked = false, string? Building = null);

/// <summary>
/// A thing standing about: a crate, a barrier, a vehicle, a generator. A box on the plan, turned by any angle. <paramref name="Look"/>
/// names what the picture draws; the rules care only for the box.
/// </summary>
public sealed record Prop(string Id, string Look, Point Centre, double Width, double Depth, double Height, double TurnDegrees = 0, Matter Matter = Matter.Solid);

/// <summary>A flat surface above the ground that people stand on, reached by its ladders or stairs. Nobody stands under it.</summary>
public sealed record Deck(string Id, Point Centre, double Width, double Depth, double Height, double TurnDegrees = 0);

/// <summary>A way between two levels. A ladder is slow and hands are busy; stairs are a steep walk.</summary>
public sealed record Climb(string Id, Point Foot, Point Head, bool Ladder = true);

/// <summary>A building's outline and roof, for the picture to lift off and for the rules to know indoors. Its walls and doors carry its id.</summary>
public sealed record Building(string Id, string Name, IReadOnlyList<Point> Outline, double RoofHeight);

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
