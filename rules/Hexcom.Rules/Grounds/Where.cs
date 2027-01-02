using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Grounds;

/// <summary>Where somebody is and holds his head. A hex turns into this by itself: he stands where one stands in it, and looks from there.</summary>
/// <param name="Head">Where he holds his eyes, if he has been told to lean out: he looks and shoots from there and nowhere else, and shows his head there.</param>
public readonly record struct Where(Hex Hex, Spot? Head = null)
{
    /// <summary>It is no ordinary posture, so nothing about it is worth remembering for long.</summary>
    internal bool Loose => Head is not null;

    public static implicit operator Where(Hex hex) => new(hex);

    /// <summary>On the plan: the middle of the hex, by which bearings and strides between hexes are reckoned.</summary>
    public Point Plan => Hex.Point();

    public override string ToString() => Hex.ToString();
}
