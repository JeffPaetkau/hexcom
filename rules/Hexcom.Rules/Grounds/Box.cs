using System;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Grounds;

internal enum BoxKind
{
    Wall,
    Door,
    Prop,
}

/// <summary>A wall, a door or a prop as the rules see it: an upright box at any angle, standing on the ground or on a deck.</summary>
internal sealed class Box
{
    public required BoxKind Kind { get; init; }
    public required string Id { get; init; }
    public required int Order { get; init; }
    public required Point Centre { get; init; }

    /// <summary>The unit vector along its length.</summary>
    public required double Ux { get; init; }

    public required double Uz { get; init; }
    public required double HalfLength { get; init; }
    public required double HalfThickness { get; init; }
    public required double Foot { get; init; }
    public required double Height { get; init; }
    public required Matter Matter { get; init; }

    /// <summary>The level it stands on if that is a deck or a prop's own spot; null to follow the ground along its length.</summary>
    public double? Base { get; init; }

    /// <summary>A circle on the plan, as wide as it is long.</summary>
    public bool Round { get; init; }

    public bool Locked { get; set; }

    /// <summary>An open door or a broken pane is not there.</summary>
    public bool Gone { get; set; }

    /// <summary>The two leaves with a gap between them, if it is a door that stands a crack open: that is what lines meet with then.</summary>
    public Box[]? Ajar { get; private set; }

    public void SetAjar(bool ajar)
    {
        if (ajar == Ajar is not null) return;
        Ajar = ajar ? new[] { Leaf(-1), Leaf(1) } : null;

        Box Leaf(int end)
        {
            var half = (HalfLength - Field.Gap / 2) / 2;
            var by = end * (HalfLength - half);
            return new Box
            {
                Kind = Kind, Id = Id, Order = Order, Centre = new Point(Centre.X + by * Ux, Centre.Z + by * Uz), Ux = Ux, Uz = Uz, HalfLength = half, HalfThickness = Math.Min(HalfThickness, Field.LeafHalf),
                Foot = Foot, Height = Height, Matter = Matter, Base = Base,
            };
        }
    }

    /// <summary>Which query last looked at it, so that a box in several cells is looked at once.</summary>
    public int Stamp;

    public double Distance(Point p)
    {
        double dx = p.X - Centre.X, dz = p.Z - Centre.Z;
        if (Round) return Math.Max(0, Math.Sqrt(dx * dx + dz * dz) - HalfLength);
        var a = Math.Max(0, Math.Abs(dx * Ux + dz * Uz) - HalfLength);
        var b = Math.Max(0, Math.Abs(dz * Ux - dx * Uz) - HalfThickness);
        return Math.Sqrt(a * a + b * b);
    }

    /// <summary>The nearest point to one that is so far away from the box.</summary>
    public Point Outside(Point p, double room)
    {
        double dx = p.X - Centre.X, dz = p.Z - Centre.Z, along = dx * Ux + dz * Uz, across = dz * Ux - dx * Uz;
        if (Round && Math.Sqrt(dx * dx + dz * dz) is > 1e-9 and var off) return new Point(Centre.X + dx / off * (HalfLength + room), Centre.Z + dz / off * (HalfLength + room));
        double a = Math.Clamp(along, -HalfLength, HalfLength), b = Math.Clamp(across, -HalfThickness, HalfThickness);
        double x = along - a, z = across - b, away = Math.Sqrt(x * x + z * z);
        if (away > 1e-9) (a, b) = (a + x / away * room, b + z / away * room);
        else if (HalfLength - Math.Abs(along) < HalfThickness - Math.Abs(across)) a = Math.CopySign(HalfLength + room, along);
        else b = Math.CopySign(HalfThickness + room, across);
        return new Point(Centre.X + a * Ux - b * Uz, Centre.Z + a * Uz + b * Ux);
    }

    /// <summary>The shares of the way from one point to another between which the line is inside the box, grown all round by a margin.</summary>
    public bool Crosses(double x0, double z0, double x1, double z1, double margin, out double enter, out double leave)
    {
        enter = 0;
        leave = 1;
        double ox = x0 - Centre.X, oz = z0 - Centre.Z, dx = x1 - x0, dz = z1 - z0;
        if (Round)
        {
            // Where the line is within the circle: a square equation in the share of the way.
            double by = dx * dx + dz * dz, radius = HalfLength + margin, half = ox * dx + oz * dz, past = ox * ox + oz * oz - radius * radius;
            if (by < 1e-18) return past < 0;
            var root = half * half - by * past;
            if (root <= 0) return false;
            root = Math.Sqrt(root);
            (enter, leave) = (Math.Max(0, (-half - root) / by), Math.Min(1, (-half + root) / by));
            return enter < leave;
        }

        return Slab(ox * Ux + oz * Uz, dx * Ux + dz * Uz, HalfLength + margin, ref enter, ref leave)
            && Slab(oz * Ux - ox * Uz, dz * Ux - dx * Uz, HalfThickness + margin, ref enter, ref leave);
    }

    private static bool Slab(double from, double by, double half, ref double enter, ref double leave)
    {
        if (Math.Abs(by) < 1e-12) return Math.Abs(from) < half;

        double a = (-half - from) / by, b = (half - from) / by;
        if (a > b) (a, b) = (b, a);
        if (a > enter) enter = a;
        if (b < leave) leave = b;
        return enter < leave;
    }
}
