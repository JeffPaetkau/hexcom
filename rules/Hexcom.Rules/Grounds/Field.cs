using System;
using System.Collections.Generic;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Grounds;

/// <summary>The hexes laid over a <see cref="Site"/>.</summary>
public sealed class Field
{
    internal Field(Site site) => Site = site;

    public Site Site { get; }

    public bool CanStand(Hex hex) => throw new NotImplementedException();

    /// <summary>Where a soldier's feet are when he stands in a hex: the centre, or a little off it to keep clear of a wall.</summary>
    public Spot Stand(Hex hex) => throw new NotImplementedException();

    public bool IsOpen(string doorId) => throw new NotImplementedException();

    /// <summary>The building a hex is inside, if any.</summary>
    public Building? BuildingAt(Hex hex) => throw new NotImplementedException();
}
