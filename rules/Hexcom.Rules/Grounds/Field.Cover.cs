using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Grounds;

/// <summary>What one side of a hex gives whoever stands in it.</summary>
public enum Cover : byte
{
    None,

    /// <summary>Something to crouch behind and shoot over.</summary>
    Half,

    /// <summary>Something nobody looks over.</summary>
    Full,
}

/// <summary>The cover of the six sides of a hex, in the order of <see cref="Hex.Directions"/>.</summary>
public readonly record struct HexCover
{
    private readonly ushort _sides;

    internal HexCover(ReadOnlySpan<Cover> sides)
    {
        for (var i = 0; i < 6; i++) _sides |= (ushort)((int)sides[i] << (2 * i));
    }

    public Cover this[int side] => (Cover)(_sides >> (2 * side) & 3);

    /// <summary>Whether there is anything at all to get behind.</summary>
    public bool Any => _sides != 0;

    public Cover Best => (_sides & 0xAAA) != 0 ? Cover.Full : _sides != 0 ? Cover.Half : Cover.None;

    /// <summary>The better of two sides, or the one if they are the same.</summary>
    public Cover Better(int side, int other) => (Cover)Math.Max((int)this[side], (int)this[other]);

    public override string ToString()
    {
        var cover = this;
        return string.Concat(Enumerable.Range(0, 6).Select(i => cover[i] switch { Cover.Full => 'F', Cover.Half => 'h', _ => '.' }));
    }
}

/// <summary>How near and how high a thing has to be to count as cover.</summary>
internal static class CoverSizes
{
    /// <summary>What is lower than this hides nobody, metres.</summary>
    internal const double Least = 0.6;

    /// <summary>The highest thing that is half cover: what a crouching man can still look over.</summary>
    internal const double Half = Leaning.Highest;

    /// <summary>
    /// How far from where he stands. A wall may run through the middle of the next hex and that hex belong to the other side of it: then this is
    /// the nearest he gets, and it has to count.
    /// </summary>
    internal const double Reach = 1.25;

    /// <summary>The share of a side that has to be taken up. Less than half, so that a crate that stands across the corner between two sides is not lost between them.</summary>
    internal const double Share = 0.4;

    /// <summary>How far along the way to a shooter the thing has to come between them for it to be any use against him.</summary>
    internal const double Before = 2;

    /// <summary>A shooter nearer than this has to have the thing squarely between them: two who could touch each other past the corner of a crate are not covered by it.</summary>
    internal const double Near = 2.5;

    /// <summary>Somebody within so many degrees of the corner between two sides stands between them, and the better one counts.</summary>
    internal const double Between = 10;
}

// Cover as the player counts it: by the side of the hex. It is made of the same walls and things that lines and rounds meet with, whatever angle they stand at.
public sealed partial class Field
{
    /// <summary>
    /// The lines out over a side, each as degrees off straight out and metres beside him: a bundle as broad as he is, for a gap between two walls
    /// he only just fits into is open in front of him, and lines from one point would meet the walls.
    /// </summary>
    private static readonly (double Turn, double Beside)[] Bundle =
        (from turn in new[] { -20, -10, 0, 10, 20 } from beside in new[] { -0.2, 0, 0.2 } select ((double)turn, beside)).ToArray();

    /// <summary>Every hex once asked about, until something opens, shuts or breaks.</summary>
    private readonly HexCover?[] _covers;

    /// <summary>
    /// What each side of a hex offers whoever stands in it, as things are now. Glass and mesh are no cover, for rounds go through them; nor is the energy fence, which
    /// stops them all: nobody can be shot at through it in the first place.
    /// </summary>
    public HexCover CoverOf(Hex hex)
    {
        if (IndexOf(hex) is not (>= 0 and var i) || !At(i, hex).Ok) return default;
        return _supposing ? FindCover(hex) : _covers[i] ??= FindCover(hex);
    }

    /// <summary>
    /// What somebody in a hex has against a shot from a place: what the side towards it gives, or the better of two if it lies between them. But nothing if the shooter
    /// looks along his wall, or has come round to his side of it: of a side that is half turned away the shields alone would not say so.
    /// </summary>
    /// <param name="side">The side that counts, or -1 if he has nothing against that place.</param>
    public Cover CoverAgainst(Hex hex, Point from, out int side)
    {
        side = -1;
        if (CoverOf(hex) is not { Any: true } cover) return Cover.None;
        var feet = Stand(hex);
        double dx = from.X - feet.X, dz = from.Z - feet.Z, metres = Math.Sqrt(dx * dx + dz * dz);
        if (metres < 1e-6) return Cover.None;

        var angle = Math.Atan2(dz, dx) * 180 / Math.PI;
        if (angle < 0) angle += 360;
        var toward = (int)(angle / 60) % 6;
        var into = angle - 60 * toward;
        var other = into < CoverSizes.Between ? (toward + 5) % 6 : into > 60 - CoverSizes.Between ? (toward + 1) % 6 : toward;
        var best = cover[other] > cover[toward] ? other : toward;
        if (cover[best] == Cover.None) return Cover.None;

        // Something has to come between the two, and the other is not a point either.
        var most = Cover.None;
        var reach = Math.Min(CoverSizes.Before, metres - 0.3);
        double ux = dx / metres, uz = dz / metres;
        foreach (var box in _cells[CellX(feet.X) + CellZ(feet.Z) * _cellsX]!)
        {
            var gives = Gives(box, feet);
            if (gives <= most) continue;
            var crossed = 0;
            foreach (var beside in new[] { 0, -0.2, 0.2 })
            {
                double x = feet.X - beside * uz, z = feet.Z + beside * ux;
                if (box.Crosses(x, z, x + reach * ux, z + reach * uz, 0, out _, out _)) crossed++;
            }

            if (crossed >= (metres < CoverSizes.Near ? 3 : 1)) most = gives;
        }

        if (most == Cover.None) return Cover.None;
        side = best;
        return most < cover[best] ? most : cover[best];
    }

    private HexCover FindCover(Hex hex)
    {
        var feet = Stand(hex);
        List<(Box Box, Cover Gives)>? near = null;
        foreach (var box in _cells[CellX(feet.X) + CellZ(feet.Z) * _cellsX] ?? Enumerable.Empty<Box>())
            if (Gives(box, feet) is > Cover.None and var gives) (near ??= new()).Add((box, gives));
        if (near is null) return default;

        Span<Cover> sides = stackalloc Cover[6];
        for (var side = 0; side < 6; side++)
        {
            int some = 0, full = 0;
            foreach (var (turn, beside) in Bundle)
            {
                var a = (60 * side + 30 + turn) * Math.PI / 180;
                double dx = Math.Cos(a), dz = Math.Sin(a), x = feet.X - beside * dz, z = feet.Z + beside * dx;
                var best = Cover.None;
                foreach (var (box, gives) in near)
                    if (gives > best && box.Crosses(x, z, x + CoverSizes.Reach * dx, z + CoverSizes.Reach * dz, 0, out _, out _)) best = gives;
                if (best > Cover.None) some++;
                if (best == Cover.Full) full++;
            }

            var enough = CoverSizes.Share * Bundle.Length;
            sides[side] = full >= enough ? Cover.Full : some >= enough ? Cover.Half : Cover.None;
        }

        return new HexCover(sides);
    }

    /// <summary>What a thing would be to somebody close behind it.</summary>
    private Cover Gives(Box box, Spot feet)
    {
        if (box.Gone || box.Matter is not (Matter.Solid or Matter.Light) || box.Distance(feet.Plan) > CoverSizes.Reach) return Cover.None;
        var bottom = BaseOf(box, feet.X, feet.Z) - feet.Y;
        var top = bottom + box.Height;
        return bottom > CoverSizes.Least || top < CoverSizes.Least ? Cover.None : top <= CoverSizes.Half ? Cover.Half : Cover.Full;
    }
}
