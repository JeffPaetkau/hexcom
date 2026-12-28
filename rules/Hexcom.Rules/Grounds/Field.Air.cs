using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Grounds;

/// <summary>
/// Smoke standing over the ground: which half-metre squares of it, up to a height, and how thick. It does not move. Where it reached is worked
/// out once, when it bursts, by letting it spread between the walls.
/// </summary>
public sealed class Cloud
{
    internal const double Square = 0.5;

    private readonly double[,] _floor;
    private readonly double _x0, _z0;

    internal Cloud(int id, Spot centre, double radius, double height, double density, double[,] floor, double x0, double z0, IReadOnlyList<Hex> covers)
    {
        (Id, Centre, Radius, Height, Density, _floor, _x0, _z0, Covers) = (id, centre, radius, height, density, floor, x0, z0, covers);
    }

    public int Id { get; }

    public Spot Centre { get; }

    public double Radius { get; }

    /// <summary>How high it stands, metres.</summary>
    public double Height { get; }

    /// <summary>1 when thick; a metre of thinner smoke hides so much less.</summary>
    public double Density { get; }

    /// <summary>The hexes somebody could stand in and be in it.</summary>
    public IReadOnlyList<Hex> Covers { get; }

    /// <summary>Whether there is smoke over a point on the plan: walls bound it, so indoors it is no circle.</summary>
    public bool Over(Point at) => Floor(at.X, at.Z) is not double.NaN;

    internal Cloud With(int id, double density) => new(id, Centre, Radius, Height, density, _floor, _x0, _z0, Covers);

    private double Floor(double x, double z)
    {
        int i = (int)Math.Floor((x - _x0) / Square), j = (int)Math.Floor((z - _z0) / Square);
        return i < 0 || j < 0 || i >= _floor.GetLength(0) || j >= _floor.GetLength(1) ? double.NaN : _floor[i, j];
    }

    internal bool Holds(Spot at) => Floor(at.X, at.Z) is var floor && at.Y >= floor - 0.3 && at.Y <= floor + Height;

    /// <summary>Metres of thick smoke, or as good as, that a line goes through.</summary>
    internal double Metres(Spot from, Spot to)
    {
        double dx = to.X - from.X, dy = to.Y - from.Y, dz = to.Z - from.Z;
        double fx = from.X - Centre.X, fz = from.Z - Centre.Z, reach = Radius + Square;
        double a = dx * dx + dz * dz, c = fx * fx + fz * fz - reach * reach;
        double t0 = 0, t1 = 1;
        if (a < 1e-9)
        {
            if (c > 0) return 0;
        }
        else
        {
            var b = fx * dx + fz * dz;
            var root = b * b - a * c;
            if (root <= 0) return 0;
            root = Math.Sqrt(root);
            t0 = Math.Max(0, (-b - root) / a);
            t1 = Math.Min(1, (-b + root) / a);
            if (t0 >= t1) return 0;
        }

        var length = Math.Sqrt(a + dy * dy) * (t1 - t0);
        var pieces = Math.Max(1, (int)Math.Ceiling(length / 0.2));
        var inside = 0;
        for (var i = 0; i < pieces; i++)
        {
            var t = t0 + (t1 - t0) * (i + 0.5) / pieces;
            if (Holds(new Spot(from.X + dx * t, from.Y + dy * t, from.Z + dz * t))) inside++;
        }

        return length * inside / pieces * Density;
    }
}

// What hangs in the air. The walls' share of every look is remembered apart from the smoke's, so a cloud that comes or goes costs nothing but
// the few looks that pass near it.
public sealed partial class Field
{
    private readonly List<Cloud> _clouds = new();
    private readonly Dictionary<long, float> _airs = new();

    /// <summary>The smoke there is, or on a side's own field the smoke it knows of.</summary>
    public IReadOnlyList<Cloud> Clouds => _clouds;

    /// <summary>Metres of thick smoke that hide a man altogether.</summary>
    internal double SmokeHides { get; init; } = 2;

    internal void SetCloud(Cloud cloud)
    {
        _clouds.RemoveAll(c => c.Id == cloud.Id);
        _clouds.Add(cloud);
        AirChanged();
    }

    internal void ClearCloud(int id)
    {
        if (_clouds.RemoveAll(c => c.Id == id) > 0) AirChanged();
    }

    private void AirChanged()
    {
        Version++;
        _airs.Clear();
    }

    /// <summary>The share of a look the smoke lets through, 0 to 1, with one more cloud that is only being thought of.</summary>
    internal double Clear(Spot eye, Spot chest, Cloud? andThis = null)
    {
        var metres = andThis?.Metres(eye, chest) ?? 0;
        foreach (var cloud in _clouds) metres += cloud.Metres(eye, chest);
        return Math.Max(0, 1 - metres / SmokeHides);
    }

    /// <summary>
    /// Where smoke let off in a hex would stand: every square it can get to within its radius without going through a wall, a shut door or a pane.
    /// It goes over anything a man can look over.
    /// </summary>
    /// <param name="most">The most ground it takes, square metres: what is nearest first.</param>
    internal Cloud Fill(Hex burst, double radius, double height, double most = double.MaxValue)
    {
        var centre = Stand(burst);
        var onDeck = OnDeck(burst);
        var side = 2 * ((int)Math.Ceiling(radius / Cloud.Square) + 1);
        double x0 = centre.X - side * Cloud.Square / 2, z0 = centre.Z - side * Cloud.Square / 2;
        var floor = new double[side, side];
        for (var i = 0; i < side; i++)
        for (var j = 0; j < side; j++) floor[i, j] = double.NaN;

        var next = new Queue<(int I, int J, double Gone)>();
        floor[side / 2, side / 2] = Level(side / 2, side / 2);
        next.Enqueue((side / 2, side / 2, 0));
        var taken = 1;
        while (taken * Cloud.Square * Cloud.Square < most && next.TryDequeue(out var from))
        {
            var here = Over(from.I, from.J);
            foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int i = from.I + di, j = from.J + dj;
                var gone = from.Gone + Cloud.Square;
                if (i < 0 || j < 0 || i >= side || j >= side || !double.IsNaN(floor[i, j]) || gone > radius * 1.6) continue;
                double x = x0 + (i + 0.5) * Cloud.Square, z = z0 + (j + 0.5) * Cloud.Square;
                if (Math.Sqrt((x - centre.X) * (x - centre.X) + (z - centre.Z) * (z - centre.Z)) > radius) continue;

                floor[i, j] = Level(i, j);
                if (Fly(here, Over(i, j), null, stopsOnGlass: true).Struck is Struck.Nothing or Struck.Ground)
                {
                    next.Enqueue((i, j, gone));
                    taken++;
                }
                else floor[i, j] = double.NaN;
            }
        }

        var cloud = new Cloud(-1, centre, radius, height, 1, floor, x0, z0, Array.Empty<Hex>());
        var covers = new List<Hex>();
        var middle = burst;
        var reach = (int)Math.Ceiling(radius) + 1;
        for (var dq = -reach; dq <= reach; dq++)
        for (var dr = Math.Max(-reach, -dq - reach); dr <= Math.Min(reach, -dq + reach); dr++)
        {
            var hex = new Hex(middle.Q + dq, middle.R + dr);
            if (CanStand(hex) && cloud.Holds(Stand(hex) with { Y = Stand(hex).Y + 1 })) covers.Add(hex);
        }

        return new Cloud(-1, centre, radius, height, 1, floor, x0, z0, covers);

        double Level(int i, int j)
        {
            double x = x0 + (i + 0.5) * Cloud.Square, z = z0 + (j + 0.5) * Cloud.Square;
            return onDeck && DeckAt(new Point(x, z)) is >= 0 and var deck ? _decks[deck].Level : _heights.At(x, z);
        }

        Spot Over(int i, int j) => new(x0 + (i + 0.5) * Cloud.Square, floor[i, j] + 1.6, z0 + (j + 0.5) * Cloud.Square);
    }
}
