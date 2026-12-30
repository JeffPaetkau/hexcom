using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Grounds;

/// <summary>One piece of a walk that keeps to no hexes.</summary>
/// <param name="Metres">How far he goes in it, on the plan.</param>
/// <param name="Price">What the ground asks for that, before his own rates and his pace.</param>
internal readonly record struct Piece(Where To, double Metres, double Price);

/// <summary>What stands in the way of somebody walked by hand.</summary>
internal enum Blocks { Nothing, Something, ShutDoor, LowThing, Steep, Somebody }

// Walking without hexes: anywhere there is room for his shoulders, along walls and round whoever stands there. Doors that are shut, low walls, ladders and
// stairs are for the ways from hex to hex.
public sealed partial class Field
{
    /// <summary>The longest piece walked in a straight line: between two of them he is looked at, and slides on along what he touches.</summary>
    public const double LongestPiece = 0.25;

    /// <summary>Less headway than this share of a piece is standing still.</summary>
    private const double LeastHeadway = 0.1;

    /// <summary>
    /// A piece of a walk from a place toward a bearing. Where a wall or a man is in the way he slides along it, and goes less far for it; the pieces after
    /// this one bring him round. Null if he gets nowhere, and then why.
    /// </summary>
    /// <param name="bodies">Who stands or lies about, and how near he may come to the middle of each.</param>
    /// <param name="taken">Hexes that count as somebody else's: he is reckoned to be in the next one.</param>
    internal Piece? Glide(Where from, double bearing, double metres, IReadOnlyList<(Spot At, double Room)> bodies, Func<Hex, bool> taken, out Blocks blocks)
    {
        var a = Stand(from).Plan;
        var level = Stand(from).Y;
        var deck = DeckAt(a);
        var (bx, bz) = Bearing.Vector(bearing);
        var near = Near(a, level);
        blocks = Blocks.Nothing;

        // Straight on, sliding; and at a corner or a post met head on, a little to one side or the other.
        foreach (var off in new[] { 0, 25, -25, 50, -50 })
        {
            var (dx, dz) = off == 0 ? (bx, bz) : Bearing.Vector(bearing + off);
            var p = new Point(a.X + dx * metres, a.Z + dz * metres);
            var stopped = Blocks.Nothing;
            for (var again = 0; again < 6 && Pushed(ref p, ref stopped); again++) { }
            if (blocks == Blocks.Nothing) blocks = stopped;

            // An edge he has nearly passed pushes him on as well as out. Drawn back to his piece's length he would be too near to it again, by a hair: so out and back
            // by turns, until it is only a hair that he goes too far, and pays for.
            for (var again = 0; again < 8 && a.DistanceTo(p) is var far && far > metres * 1.02; again++)
            {
                p = new Point(a.X + (p.X - a.X) * metres / far, a.Z + (p.Z - a.Z) * metres / far);
                Pushed(ref p, ref stopped);
            }

            double gone = a.DistanceTo(p), headway = (p.X - a.X) * bx + (p.Z - a.Z) * bz;
            if (gone > metres * 1.1) continue;
            if (headway < metres * (off == 0 ? LeastHeadway : 0.4) || !Room(p)) continue;
            if (p.X < _minX || p.X > _maxX || p.Z < _minZ || p.Z > _maxZ) continue;

            var on = DeckAt(p);
            var y = on >= 0 ? _decks[on].Level : _heights.At(p.X, p.Z);
            var rise = y - level;
            if (on != deck ? Math.Abs(rise) > Prices.StepOver : on < 0 && Math.Abs(rise) / gone > Math.Max(Prices.MaxGrade, _heights.GradeAt(a.X, a.Z)))
            {
                blocks = Blocks.Steep;
                continue;
            }

            var spot = new Spot(p.X, y, p.Z);
            if (Counts(spot, taken) is not { } hex) continue;
            var metre = on < 0 && Site.Ground.SurfaceAt(p.X, p.Z) == Surface.Paved ? Prices.PavedMetre : Prices.Metre;
            return new Piece(new Where(hex, spot), gone, metre * gone + (on >= 0 && on == deck ? 0 : rise > 0 ? Prices.Up * rise : Prices.Down * -rise));
        }

        if (blocks == Blocks.Nothing) blocks = Blocks.Something;
        return null;

        // Out of the nearest thing he is too near to, straight away from it. True if there was one.
        bool Pushed(ref Point p, ref Blocks stopped)
        {
            var moved = false;
            foreach (var (box, room) in near)
            {
                if (box.Distance(p) >= room - 1e-7) continue;
                if (stopped == Blocks.Nothing) stopped = box.Kind == BoxKind.Door ? Blocks.ShutDoor : BaseOf(box, p.X, p.Z) + box.Height - level <= Prices.VaultHeight ? Blocks.LowThing : Blocks.Something;
                p = box.Outside(p, room);
                moved = true;
            }

            foreach (var (at, room) in bodies)
            {
                if (Math.Abs(at.Y - level) > 1.5) continue;
                var least = Math.Min(room, a.DistanceTo(at.Plan));
                double x = p.X - at.X, z = p.Z - at.Z, away = Math.Sqrt(x * x + z * z);
                if (away >= least - 1e-7) continue;
                if (stopped == Blocks.Nothing) stopped = Blocks.Somebody;
                (x, z) = away < 1e-6 ? (-bx, -bz) : (x / away, z / away);
                p = new Point(at.X + x * least, at.Z + z * least);
                moved = true;
            }

            return moved;
        }

        bool Room(Point p)
            => near.All(n => n.Box.Distance(p) >= n.Room - 1e-4) && bodies.All(b => Math.Abs(b.At.Y - level) > 1.5 || b.At.Plan.DistanceTo(p) >= Math.Min(b.Room, a.DistanceTo(b.At.Plan)) - 1e-4);
    }

    /// <summary>Whatever he could touch within a piece, and how near to it he may come: no nearer than he is already, if that is too near.</summary>
    private List<(Box Box, double Room)> Near(Point at, double level)
    {
        var near = new List<(Box, double)>();
        foreach (var box in _cells[CellX(at.X) + CellZ(at.Z) * _cellsX] ?? Enumerable.Empty<Box>())
            if (!box.Gone && box.Distance(at) is var away && away < LongestPiece + 0.4 && Clear(box, at, level) is { } clear) near.Add((box, Math.Min(clear, away)));
        return near;
    }

    /// <summary>The hex somebody on a spot counts as being in: his own or one beside it, with nothing between him and where one stands there.</summary>
    private Hex? Counts(Spot spot, Func<Hex, bool> taken)
    {
        var own = spot.Plan.Hex();
        if (Good(own)) return own;
        Hex? best = null;
        var least = 1.2;
        foreach (var d in Hex.Directions)
            if (Add(own, d) is var hex && Stand(hex).Plan.DistanceTo(spot.Plan) is var away && away < least && Good(hex)) (best, least) = (hex, away);
        return best;

        bool Good(Hex hex) => CanStand(hex) && !taken(hex) && Math.Abs(Stand(hex).Y - spot.Y) < 1 && Open(spot, Stand(hex), 0);
    }

    /// <summary>Whether somebody could walk straight from one spot to another, with so much between his middle and whatever stands beside the way.</summary>
    internal bool Open(Spot a, Spot b, double margin)
    {
        _stamp++;
        for (var i = CellX(Math.Min(a.X, b.X)); i <= CellX(Math.Max(a.X, b.X)); i++)
        for (var j = CellZ(Math.Min(a.Z, b.Z)); j <= CellZ(Math.Max(a.Z, b.Z)); j++)
        foreach (var box in _cells[i + j * _cellsX] ?? Enumerable.Empty<Box>())
        {
            if (box.Stamp == _stamp) continue;
            box.Stamp = _stamp;
            if (!box.Gone && Clear(box, new Point((a.X + b.X) / 2, (a.Z + b.Z) / 2), Math.Min(a.Y, b.Y)) is not null && box.Crosses(a.X, a.Z, b.X, b.Z, margin, out _, out _)) return false;
        }

        return true;
    }

    /// <summary>How much nearer to something than he should somebody's middle is; 0 where he has all the room he wants.</summary>
    internal double Cramped(Spot feet)
        => (_cells[CellX(feet.X) + CellZ(feet.Z) * _cellsX] ?? Enumerable.Empty<Box>()).Where(b => !b.Gone).Select(b => (Clear(b, feet.Plan, feet.Y) ?? 0) - b.Distance(feet.Plan)).Append(0).Max();

    /// <summary>A shut door that a piece of a walk would run into.</summary>
    internal string? ShutAcross(Spot a, Spot b)
        => _openings.Values.FirstOrDefault(d => d is { Kind: BoxKind.Door, Gone: false } && d.Crosses(a.X, a.Z, b.X, b.Z, 0.05, out _, out _))?.Id;
}
