using System;
using Godot;

namespace Hexcom.Game.Play;

/// <summary>
/// What the picture makes of a shot from somebody the squad does not see: the last few metres before it lands, from anywhere within the eighth of the
/// horizon that is known. It is made of nothing but that wind and the wall it hit, so however closely somebody looks, there is no more in it.
/// </summary>
/// <param name="Bearing">The way it seems to have come from, as seen from where it ended.</param>
/// <param name="Reach">How many metres of it are drawn; 0 if there is no way in from there.</param>
public readonly record struct Unseen(Vector3 To, float Bearing, float Climb, float Reach)
{
    public const float Eighth = 45f, Longest = 5.5f;

    /// <summary>No flatter to a wall than this, or it would seem to come out of it.</summary>
    private const float Slant = 80f;

    public Vector3 Way => Bearings.Ahead(Bearing) * Mathf.Cos(Climb) + Vector3.Up * Mathf.Sin(Climb);

    public Vector3 From => To + Way * Reach;

    /// <summary>Whether a bearing is one of those it may be drawn from.</summary>
    public static bool May(float bearing, float wind, float? face)
        => Apart(bearing, wind) <= Eighth / 2f && (face is not { } f || Apart(bearing, f) < Slant);

    public static float Apart(float a, float b) => Mathf.Abs(Mathf.PosMod(a - b + 180f, 360f) - 180f);

    /// <param name="wind">One of the eight.</param>
    /// <param name="face">The way the wall faces that it hit.</param>
    /// <param name="as_">A bearing to keep to if it will do: the rounds of a burst come one way.</param>
    /// <param name="room">How far it is from a place to the next wall that way, at most so much.</param>
    public static Unseen Of(float wind, Vector3 to, float? face, float? as_, Random dice, Func<Vector3, Vector3, float, float> room)
    {
        var climb = Mathf.DegToRad(4f * dice.NextSingle());
        for (var i = 0; i < 24; i++)
        {
            var bearing = i == 0 && as_ is { } same ? same : wind + Eighth * (dice.NextSingle() - 0.5f);
            if (!May(bearing, wind, face)) continue;
            var off = face is { } f ? Bearings.Ahead(f) * 0.3f : Vector3.Zero;
            var reach = room(to + off, Bearings.Ahead(bearing), Longest);
            return new Unseen(to, Mathf.PosMod(bearing, 360f), climb, reach < 1f ? 0f : Mathf.Min(reach, Longest) - 0.2f);
        }
        return new Unseen(to, face ?? wind, climb, 0f);
    }
}
