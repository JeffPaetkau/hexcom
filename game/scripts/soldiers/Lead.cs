using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>How fast somebody led by hand may go who has a corner before him: nobody turns about at full speed, he brakes, turns and sets off again.</summary>
public static class Lead
{
    /// <summary>How hard he brakes for a corner, m/s².</summary>
    private const float Brakes = 13f;

    /// <param name="off">By how much the way turns there, degrees.</param>
    /// <param name="metres">How far it still is.</param>
    public static float Corner(float off, float metres, float most)
    {
        var there = Mathf.Lerp(most, 0.35f, Mathf.SmoothStep(40f, 150f, Mathf.Abs(off)));
        return Mathf.Sqrt(there * there + 2 * Brakes * Mathf.Max(0, metres));
    }

    /// <summary>The same for the whole of the way that is known.</summary>
    /// <param name="ahead">The way of each piece, and how far it is to its beginning; the first is the one he is on.</param>
    public static float Allows(IEnumerable<(Vector3 Way, float Metres)> ahead, float most)
    {
        var (was, can) = (Vector3.Zero, most);
        foreach (var (way, metres) in ahead)
        {
            var now = way with { Y = 0 };
            if (now.LengthSquared() < 1e-8f) continue;
            if (was != Vector3.Zero) can = Mathf.Min(can, Corner(Mathf.RadToDeg(was.AngleTo(now)), metres, most));
            was = now;
        }
        return can;
    }
}
