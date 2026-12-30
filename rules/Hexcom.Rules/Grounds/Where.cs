using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Grounds;

/// <summary>
/// Where somebody is. The guards, and all that is remembered and pointed at, go by hexes, and a hex turns into this by itself: he stands where one stands in
/// it. One of ours who is walked by hand may stop anywhere, and then the hex is only the one he counts as being in, and sight, shots and distances go by
/// the spot his feet are on.
/// </summary>
/// <param name="Free">Where his feet are, if that is not the place one stands on in that hex.</param>
/// <param name="Head">Where he holds his eyes, if he has been told to lean out: he looks and shoots from there and nowhere else, and shows his head there.</param>
public readonly record struct Where(Hex Hex, Spot? Free = null, Spot? Head = null)
{
    /// <summary>It is no hex's own place and posture, so nothing about it is worth remembering for long.</summary>
    internal bool Loose => Free is not null || Head is not null;

    public static implicit operator Where(Hex hex) => new(hex);

    /// <summary>On the plan: the spot, or the middle of the hex, by which bearings and strides between hexes are reckoned.</summary>
    public Point Plan => Free?.Plan ?? Hex.Point();

    public override string ToString() => Free is { } at ? $"{Hex} at {at.X:0.00}, {at.Z:0.00}" : Hex.ToString();
}
