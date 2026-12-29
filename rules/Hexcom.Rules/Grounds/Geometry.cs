using System;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Grounds;

/// <summary>A point in the air: X east, Y up, Z south, metres. The picture's axes.</summary>
public readonly record struct Spot(double X, double Y, double Z)
{
    public Point Plan => new(X, Z);

    public double DistanceTo(Spot o)
        => Math.Sqrt((X - o.X) * (X - o.X) + (Y - o.Y) * (Y - o.Y) + (Z - o.Z) * (Z - o.Z));

    /// <summary>The point a share of the way from here to another; past one is beyond it.</summary>
    public Spot Towards(Spot o, double share) => new(X + (o.X - X) * share, Y + (o.Y - Y) * share, Z + (o.Z - Z) * share);
}

/// <summary>Compass bearings in degrees: 0 north (-Z), 90 east, clockwise, as a <see cref="Place"/> has them.</summary>
public static class Bearing
{
    private static readonly string[] Names = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

    public static double Wrap(double degrees)
    {
        var d = degrees % 360;
        return d < 0 ? d + 360 : d;
    }

    /// <summary>The bearing from one point to another, or null when they are the same point.</summary>
    public static double? Of(Point from, Point to)
    {
        double dx = to.X - from.X, dz = to.Z - from.Z;
        if (dx * dx + dz * dz < 1e-9) return null;
        return Wrap(Math.Atan2(dx, -dz) * 180 / Math.PI);
    }

    /// <summary>The bearing from one hex to another: a multiple of 60 between neighbours.</summary>
    public static double? Of(Hex from, Hex to) => Of(from.Point(), to.Point());

    /// <summary>The same between two places where somebody is.</summary>
    public static double? Of(Where from, Where to) => Of(from.Plan, to.Plan);

    /// <summary>How far apart two bearings are, 0 to 180.</summary>
    public static double Apart(double a, double b)
    {
        var d = Math.Abs(Wrap(a) - Wrap(b));
        return d > 180 ? 360 - d : d;
    }

    /// <summary>The unit step a bearing points along.</summary>
    public static (double X, double Z) Vector(double degrees)
    {
        var a = degrees * Math.PI / 180;
        return (Math.Sin(a), -Math.Cos(a));
    }

    public static string Name(double degrees) => Names[(int)Math.Round(Wrap(degrees) / 45) % 8];
}

public static class HexPoints
{
    /// <summary>The centre of a hex on the plan.</summary>
    public static Point Point(this Hex hex)
    {
        var (x, z) = hex.Centre;
        return new Point(x, z);
    }

    /// <summary>The hex a point on the plan is in.</summary>
    public static Hex Hex(this Point point) => Rules.Hex.At(point.X, point.Z);
}
