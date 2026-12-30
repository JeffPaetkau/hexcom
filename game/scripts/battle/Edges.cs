using System;

namespace Hexcom.Game.Play;

/// <summary>
/// Leads whoever is walked by hand past an edge he would touch: a door frame, the end of a wall, the corner of a house. The rules only know of it when he is
/// against it, and push him out of it, half as fast and fifty degrees aside; a man sees it coming and has gone round it. Only the way he goes is changed, never
/// where he looks, and only if his own way is free again behind the edge: whoever goes at a wall means the wall.
/// </summary>
public sealed class Edges
{
    /// <summary>How far ahead he sees it coming, metres.</summary>
    private const double Sees = 1.6;

    /// <summary>The most he is led aside, degrees, and the most by which that takes him off his line, metres: half a metre past the edge he does not mean the opening.</summary>
    private const double Most = 35, MostOff = 0.85;

    /// <summary>Begun it is brought to its end: he comes round to it bit by bit, and what is left to do then is a little more than it would have been at once.</summary>
    private const double Begun = 10, BegunOff = 0.2;

    /// <summary>What he keeps from it: a little more than the rules ask for, or he would scrape along it all the same.</summary>
    private const double Room = 0.335;

    /// <summary>So far behind the edge he takes up his own way, and so much of that has to be free.</summary>
    private const double Past = 0.3, Free = 0.6;

    /// <summary>He comes round to it by so many degrees a metre, and back a little sooner.</summary>
    private const double Bends = 64, Returns = 90;

    private const double Stride = 0.05;

    private double _now;

    /// <summary>He sets out anew.</summary>
    public void Forget() => _now = 0;

    /// <summary>How far he is led aside just now, degrees.</summary>
    public double Now => _now;

    /// <summary>The bearing for the next piece of a walk.</summary>
    /// <param name="gap">How far the nearest wall is from a place, metres; more than <see cref="Room"/> may be said as anything more.</param>
    public double Lead(double x, double z, double bearing, double piece, Func<double, double, double> gap)
    {
        var goal = Goal(x, z, bearing, gap, _now);
        var by = (Math.Abs(goal) > Math.Abs(_now) || goal * _now < 0 ? Bends : Returns) * piece;
        _now += Math.Clamp(goal - _now, -by, by);
        return ((bearing + _now) % 360 + 360) % 360;
    }

    private static double Goal(double x, double z, double bearing, Func<double, double, double> gap, double now)
    {
        // Along a wall he is as near to it as he may be: that is no edge.
        var room = Math.Min(Room, gap(x, z) - 0.004);
        if (Meets(x, z, bearing, Sees) is not { } hit) return 0;
        for (var by = 1.0; by <= Most + Begun; by++)
            foreach (var side in new[] { by, -by })
            {
                if (by > Most && side * now <= 0) continue;
                var angle = side * Math.PI / 180;
                var far = hit / Math.Cos(angle) + Past;
                if (far * Math.Abs(Math.Sin(angle)) > MostOff + (side * now > 0 ? BegunOff : 0) || Meets(x, z, bearing + side, far) is not null) continue;
                var (dx, dz) = Way(bearing + side);
                if (Meets(x + dx * far, z + dz * far, bearing, Free) is null) return side;
            }
        return 0;

        // How far he gets that way before something is nearer to him than it should be.
        double? Meets(double fromX, double fromZ, double way, double far)
        {
            var (dx, dz) = Way(way);
            for (var t = Stride; t <= far + 1e-9; t += Stride)
                if (gap(fromX + dx * t, fromZ + dz * t) < room) return t - Stride;
            return null;
        }

        static (double X, double Z) Way(double degrees) => (Math.Sin(degrees * Math.PI / 180), -Math.Cos(degrees * Math.PI / 180));
    }
}
