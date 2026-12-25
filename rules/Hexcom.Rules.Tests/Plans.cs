using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Tests;

/// <summary>Flat ground of one surface, or whatever a test wants to say about it.</summary>
public sealed class Flat : IGround
{
    private readonly Func<double, double, double> _height;

    public Flat(Func<double, double, double>? height = null) => _height = height ?? ((_, _) => 0);

    public double Height(double x, double z) => _height(x, z);

    public Surface SurfaceAt(double x, double z) => Surface.Open;
}

/// <summary>Small battlefields drawn by hand.</summary>
public static class Plans
{
    public static Site Empty(double half = 30, params Wall[] walls) => new(
        "Test", new Flat(), walls, Array.Empty<Door>(), Array.Empty<Prop>(), Array.Empty<Deck>(), Array.Empty<Climb>(), Array.Empty<Building>(),
        Array.Empty<Place>(), Array.Empty<Lamp>(), new Point(-half, half), new Point(half, -half));

    /// <summary>A plan drawn straight, then turned and shifted as a whole.</summary>
    public static Func<double, double, Point> Turned(double degrees, double dx, double dz)
    {
        var a = degrees * Math.PI / 180;
        return (x, z) => new Point(x * Math.Cos(a) - z * Math.Sin(a) + dx, x * Math.Sin(a) + z * Math.Cos(a) + dz);
    }

    public static readonly Walker Plain = new(1, 8, false);

    internal static Ways Walk(this Field field, Hex from, double budget = 100000)
        => field.Explore(from, budget, Plain, Array.Empty<Hex>(), Array.Empty<Hex>());
}
