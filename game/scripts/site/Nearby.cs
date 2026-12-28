using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// What stands near a spot, looked up by the square the spot is in. A hundred thousand stones and tufts each ask how far off the nearest wall is, and nearly
/// all of them lie where there is none: to ask every wall every time was most of what the building of the outpost took.
/// </summary>
internal sealed class Nearby<T>
{
    private const double Square = 2, Half = 100;
    private const int Side = (int)(2 * Half / Square);
    private readonly T[][] _in = new T[Side * Side][];

    /// <param name="bounds">The middle of a thing and how far it goes from there along X and along Z.</param>
    /// <param name="reach">A thing is left out only where it is further off than this.</param>
    public Nearby(IEnumerable<T> things, Func<T, (Point Middle, double X, double Z)> bounds, double reach)
    {
        var lists = new List<T>?[_in.Length];
        foreach (var thing in things)
        {
            var (at, x, z) = bounds(thing);
            for (var j = Of(at.Z - z - reach); j <= Of(at.Z + z + reach); j++)
            for (var i = Of(at.X - x - reach); i <= Of(at.X + x + reach); i++) (lists[j * Side + i] ??= new()).Add(thing);
        }
        for (var k = 0; k < _in.Length; k++) _in[k] = lists[k]?.ToArray() ?? Array.Empty<T>();
    }

    public T[] At(Point p) => _in[Of(p.Z) * Side + Of(p.X)];

    private static int Of(double v) => Math.Clamp((int)Math.Floor((v + Half) / Square), 0, Side - 1);
}
