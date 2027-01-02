using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Grounds;

/// <summary>How much of somebody is hidden towards one side, to the nearest quarter. A low thing over the whole side is half, for what is above it shows.</summary>
public enum Cover : byte { None, Quarter, Half, ThreeQuarters, Full }

/// <summary>The cover of the six sides of a hex, in the order of <see cref="Hex.Directions"/>.</summary>
public readonly record struct HexCover
{
    private readonly uint _sides;

    internal HexCover(ReadOnlySpan<Cover> sides, int tall, int doors)
    {
        _sides = (uint)tall << 18 | (uint)doors << 24;
        for (var i = 0; i < 6; i++) _sides |= (uint)sides[i] << (3 * i);
    }

    public Cover this[int side] => (Cover)(_sides >> (3 * side) & 7);

    /// <summary>Whether most of what stands on that side is higher than he can look over. The cover does not tell: half may be a low wall, or the corner of a high one.</summary>
    public bool Tall(int side) => (_sides >> (18 + side) & 1) != 0;

    /// <summary>Whether a doorway takes up at least half of that side, however the door stands. It is no cover: it protects him until somebody opens it.</summary>
    public bool Door(int side) => (_sides >> (24 + side) & 1) != 0;

    /// <summary>He would stand right in front of a door.</summary>
    public bool BeforeDoor => _sides >> 24 != 0;

    /// <summary>Whether there is anything at all to get behind.</summary>
    public bool Any => (_sides & 0x3FFFF) != 0;

    public Cover Best => this[Strongest];

    /// <summary>The side that gives the most, the first of them if several give as much.</summary>
    public int Strongest
    {
        get
        {
            var best = 0;
            for (var i = 1; i < 6; i++) if (this[i] > this[best]) best = i;
            return best;
        }
    }

    public override string ToString()
    {
        var cover = this;
        return string.Concat(Enumerable.Range(0, 6).Select(i => cover[i] == Cover.None ? '.' : (char)('0' + (int)cover[i])));
    }
}

public static class CoverWords
{
    /// <summary>"Half cover", for whoever says it in words.</summary>
    public static string Name(this Cover cover) => cover switch
    {
        Cover.Quarter => "Quarter cover", Cover.Half => "Half cover", Cover.ThreeQuarters => "Three quarters cover", Cover.Full => "Full cover", _ => "No cover",
    };
}

/// <summary>How near and how high a thing has to be to count as cover.</summary>
internal static class CoverSizes
{
    /// <summary>What is lower than this hides nobody, metres.</summary>
    internal const double Least = 0.6;

    /// <summary>The highest thing that counts half: what a crouching man can still look over.</summary>
    internal const double Low = Leaning.Highest;

    /// <summary>
    /// How far from where he stands the nearest of it may be. A wall may run through the middle of the next hex and that hex belong to the other side of it: then this is
    /// the nearest he gets, and it has to count.
    /// </summary>
    internal const double Reach = 1.25;

    /// <summary>
    /// How far out it is looked for along a line, since a wall that runs past him slantwise is met further off than it is near. From the first to the second it comes to count for
    /// nothing, and not all at once.
    /// </summary>
    internal const double Before = 1.5, Beyond = 2.2;

    /// <summary>The lines looked along, side by side, from so far on his left to so far on his right: he and the room he moves in, a little less than the breadth of his hex.</summary>
    internal const int Lines = 9;
    internal const double Beside = 0.35;

    /// <summary>A shooter within arm's reach has to have the thing squarely between them: two who could touch each other past the corner of a crate are not covered by it. From here on that is no matter.</summary>
    internal const double Near = 1.8, Far = 3;
}

// Cover as the player counts it: by the side of the hex. It is made of the same walls and things that lines and rounds meet with, whatever angle they stand at.
public sealed partial class Field
{
    /// <summary>Every hex once asked about, until something opens, shuts or breaks.</summary>
    private readonly HexCover?[] _covers;

    /// <summary>What stands by the hex last asked about: a shot is reckoned so often that a new list each time would cost more than the sum.</summary>
    private readonly (Box Box, bool Tall)[] _standBy = new (Box, bool)[24];

    /// <summary>
    /// What each side of a hex offers whoever stands in it, as things are now: what it is worth against somebody straight out over the middle of it. Glass and mesh are no cover, for rounds go through them; nor is the energy fence, which
    /// stops them all: nobody can be shot at through it in the first place. A doorway counts as open however the door stands.
    /// </summary>
    public HexCover CoverOf(Hex hex)
    {
        if (IndexOf(hex) is not (>= 0 and var i) || !At(i, hex).Ok) return default;
        return _supposing ? FindCover(hex) : _covers[i] ??= FindCover(hex);
    }

    /// <summary>
    /// What somebody in a hex has against a shot from a place: how much of him is hidden that very way. Over the middle of a side that is what the side gives. Somebody who looks
    /// along his wall, or has come round it, finds nothing.
    /// </summary>
    /// <param name="side">The side towards that place, or -1 if he has nothing against it.</param>
    public Cover CoverAgainst(Hex hex, Point from, out int side)
    {
        side = -1;
        if (IndexOf(hex) is not (>= 0 and var i) || !At(i, hex).Ok) return Cover.None;
        var feet = Stand(hex);
        double dx = from.X - feet.X, dz = from.Z - feet.Z, metres = Math.Sqrt(dx * dx + dz * dz);
        if (metres < 1e-6 || _cells[CellX(feet.X) + CellZ(feet.Z) * _cellsX] is not { } boxes) return Cover.None;

        var near = 0;
        foreach (var box in boxes) if (near < _standBy.Length && Gives(box, feet) is { } tall) _standBy[near++] = (box, tall);
        if (near == 0) return Cover.None;
        var cover = Hidden(_standBy.AsSpan(0, near), feet, dx / metres, dz / metres, metres, out _);
        if (cover == Cover.None) return Cover.None;

        var angle = Math.Atan2(dz, dx) * 180 / Math.PI;
        side = (int)((angle + 360) / 60) % 6;
        return cover;
    }

    private HexCover FindCover(Hex hex)
    {
        var feet = Stand(hex);
        List<(Box Box, bool Tall)> near = new(), ways = new();
        foreach (var box in _cells[CellX(feet.X) + CellZ(feet.Z) * _cellsX] ?? Enumerable.Empty<Box>())
            if (Gives(box, feet) is { } tall) near.Add((box, tall));
            else if (box.Kind == BoxKind.Door && box.Distance(feet.Plan) <= CoverSizes.Reach) ways.Add((box, true));
        if (near.Count + ways.Count == 0) return default;

        Span<Cover> sides = stackalloc Cover[6];
        int talls = 0, doors = 0;
        var (all, doorways) = (near.ToArray(), ways.ToArray());
        for (var side = 0; side < 6; side++)
        {
            var a = (60 * side + 30) * Math.PI / 180;
            sides[side] = Hidden(all, feet, Math.Cos(a), Math.Sin(a), double.MaxValue, out var tall);
            if (tall && sides[side] != Cover.None) talls |= 1 << side;
            if (doorways.Length > 0 && Hidden(doorways, feet, Math.Cos(a), Math.Sin(a), double.MaxValue, out _) >= Cover.Half) doors |= 1 << side;
        }

        return new HexCover(sides, talls, doors);
    }

    /// <summary>How much of him what is near hides one way, from somebody so far off: the share of the lines that meet something, a low thing counting half, to the nearest quarter.</summary>
    private static Cover Hidden(ReadOnlySpan<(Box Box, bool Tall)> near, Spot feet, double ux, double uz, double metres, out bool tall)
    {
        var reach = Math.Min(CoverSizes.Beyond, metres - 0.3);
        double met = 0, hidden = 0;
        for (var line = 0; line < CoverSizes.Lines; line++)
        {
            var beside = CoverSizes.Beside * (2.0 * line / (CoverSizes.Lines - 1) - 1);
            double x = feet.X - beside * uz, z = feet.Z + beside * ux, most = 0, hides = 0;
            foreach (var (box, isTall) in near)
            {
                if (!box.Crosses(x, z, x + reach * ux, z + reach * uz, 0, out var enter, out _)) continue;
                var counts = Math.Clamp((CoverSizes.Beyond - enter * reach) / (CoverSizes.Beyond - CoverSizes.Before), 0, 1);
                most = Math.Max(most, counts);
                hides = Math.Max(hides, isTall ? counts : counts / 2);
            }

            met += most;
            hidden += hides;
        }

        tall = hidden > 0.75 * met;
        if (met <= 0) return Cover.None;
        var share = met / CoverSizes.Lines;
        var lost = 0.85 * Math.Clamp((CoverSizes.Far - metres) / (CoverSizes.Far - CoverSizes.Near), 0, 1);
        return (Cover)(int)Math.Round(4 * Math.Max(0, (share - lost) / (1 - lost)) * hidden / met, MidpointRounding.AwayFromZero);
    }

    /// <summary>Whether a thing close behind which he stands is taller than he can look over, or null if it is no cover at all.</summary>
    private bool? Gives(Box box, Spot feet)
    {
        if (box.Gone || box.Kind == BoxKind.Door || box.Matter is not (Matter.Solid or Matter.Light) || box.Distance(feet.Plan) > CoverSizes.Reach) return null;
        var bottom = BaseOf(box, feet.X, feet.Z) - feet.Y;
        var top = bottom + box.Height;
        return bottom > CoverSizes.Least || top < CoverSizes.Least ? null : top > CoverSizes.Low;
    }
}
