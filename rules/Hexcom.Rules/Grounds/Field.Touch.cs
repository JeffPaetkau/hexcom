using System;
using System.Linq;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Grounds;

// What a hand can reach from where somebody stands: an arm's length from the middle of him, and nothing in between.
public sealed partial class Field
{
    /// <summary>How high above his feet he reaches out. He reaches over whatever is lower.</summary>
    private const double HandHeight = 1.1;

    /// <summary>
    /// How far somebody in a hex has to reach for a door or a pane, metres from the middle of him to the nearest part of it that nothing stands before. The leaves slide into the
    /// wall, so that it is the same whether it is open or shut. Infinite if he cannot get at any of it from there.
    /// </summary>
    public double ToTouch(string openingId, Hex from)
    {
        var box = _openings[openingId];
        var feet = Stand(from);
        var least = double.PositiveInfinity;
        for (var i = -8; i <= 8; i++)
        {
            var along = box.HalfLength * i / 8;
            Point at = new(box.Centre.X + along * box.Ux, box.Centre.Z + along * box.Uz);
            var far = feet.Plan.DistanceTo(at);
            if (far < least && !Blocked(feet, at, b => b.Id == box.Id)) least = far;
        }

        return least;
    }

    /// <summary>He stands beside the frame of it there, and not before the opening.</summary>
    public bool BesideFrame(string openingId, Hex from)
    {
        var (box, at) = (_openings[openingId], Stand(from).Plan);
        return Math.Abs((at.X - box.Centre.X) * box.Ux + (at.Z - box.Centre.Z) * box.Uz) > box.HalfLength;
    }

    /// <summary>How far he has to reach for a thing with a place of its own, a switch or a panel: to the near side of whatever it is that stands there.</summary>
    public double ToTouch(Point thing, Hex from)
    {
        var feet = Stand(from);
        var stands = _boxes.Where(b => b.Kind == BoxKind.Prop && b.Distance(thing) < 0.05).ToList();
        if (Blocked(feet, thing, b => stands.Contains(b) || b.Distance(thing) < 0.05)) return double.PositiveInfinity;
        return stands.Select(b => b.Distance(feet.Plan)).Append(feet.Plan.DistanceTo(thing)).Min();
    }

    private bool Blocked(Spot feet, Point to, Func<Box, bool> itself)
        => Between(feet, new Spot(to.X, feet.Y, to.Z), 0).Any(b => !b.Gone && b.Matter != Matter.Field && !itself(b)
            && BaseOf(b, (feet.X + to.X) / 2, (feet.Z + to.Z) / 2) + b.Height > feet.Y + HandHeight);
}
