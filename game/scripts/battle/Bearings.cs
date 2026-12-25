using Godot;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.Play;

/// <summary>Between the rules' numbers and the picture's.</summary>
public static class Bearings
{
    public static Vector3 ToVector(this Spot spot) => new((float)spot.X, (float)spot.Y, (float)spot.Z);

    public static Vector2 ToVector(this Point point) => new((float)point.X, (float)point.Z);

    /// <summary>The compass bearing from one point to another on the plan, or a fallback when they are the same.</summary>
    public static float From(Vector3 from, Vector3 to, float otherwise = 0f)
    {
        float dx = to.X - from.X, dz = to.Z - from.Z;
        return dx * dx + dz * dz < 1e-5f ? otherwise : Mathf.PosMod(Mathf.RadToDeg(Mathf.Atan2(dx, -dz)), 360f);
    }

    /// <summary>The shortest way round from one bearing to another, -180 to 180.</summary>
    public static float Difference(float from, float to) => Mathf.PosMod(to - from + 540f, 360f) - 180f;

    public static Vector3 Ahead(float bearing)
    {
        var a = Mathf.DegToRad(bearing);
        return new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a));
    }

    /// <summary>"north-east", for a sentence.</summary>
    public static string Words(float bearing) => ((int)Mathf.Round(Mathf.PosMod(bearing, 360f) / 45f) % 8) switch
    {
        0 => "north", 1 => "north-east", 2 => "east", 3 => "south-east", 4 => "south", 5 => "south-west", 6 => "west", _ => "north-west",
    };
}
