using System.Collections.Generic;
using Godot;
using Hexcom.Rules;
using Hexcom.Rules.Grounds;

namespace Hexcom.Game.Play;

/// <summary>
/// Where the feet go in every hex, copied once at the start. The rules' own field fills its answers in as it is asked and must not be
/// asked while the referee is at work, which is just when the picture needs them.
/// </summary>
public sealed class Footing
{
    private readonly Dictionary<Hex, Vector3> _spots = new();
    private readonly SiteView _site;
    private readonly Field _field;

    /// <summary>What each side of a hex offers. This alone may be asked at any time: every hex it is asked of has its place already, and two who ask at once write the same down.</summary>
    public HexCover CoverOf(Hex hex) => _field.CoverOf(hex);

    public Footing(Field field, SiteView site)
    {
        (_site, _field) = (site, field);
        foreach (var hex in field.Standable())
        {
            var spot = field.Stand(hex).ToVector();
            // The rules read heights off a metre grid and the land is drawn on one of half a metre: a few centimetres, and boots sink in it.
            var drawn = site.HeightAt(spot.X, spot.Z);
            _spots[hex] = Mathf.Abs(drawn - spot.Y) < 0.3f ? spot with { Y = drawn } : spot;
        }
    }

    /// <summary>Where one of ours stands: on his hex.</summary>
    public Vector3 At(OwnState own) => At(own.Hex);

    public Vector3 At(Rules.Battles.Soldier soldier) => At(soldier.Hex);

    /// <summary>On the ground as it is drawn, like the hexes' own places.</summary>
    public Vector3 Sunk(Vector3 spot)
    {
        var drawn = _site.HeightAt(spot.X, spot.Z);
        return Mathf.Abs(drawn - spot.Y) < 0.3f ? spot with { Y = drawn } : spot;
    }

    public Vector3 At(Hex hex)
    {
        if (_spots.TryGetValue(hex, out var spot)) return spot;
        var (x, z) = hex.Centre;
        return new Vector3((float)x, _site.GroundAt((float)x, (float)z), (float)z);
    }
}
