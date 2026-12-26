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

    public Footing(Field field, SiteView site)
    {
        _site = site;
        foreach (var hex in field.Standable()) _spots[hex] = field.Stand(hex).ToVector();
    }

    public Vector3 At(Hex hex)
    {
        if (_spots.TryGetValue(hex, out var spot)) return spot;
        var (x, z) = hex.Centre;
        return new Vector3((float)x, _site.GroundAt((float)x, (float)z), (float)z);
    }
}
