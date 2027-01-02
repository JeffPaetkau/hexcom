using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Grounds;

/// <summary>What people who work here call the bits of it, so that a reason reads like something said.</summary>
internal sealed class Landmarks
{
    private readonly Field _field;
    private readonly Dictionary<Hex, string> _known = new();

    public Landmarks(Field field) => _field = field;

    public string Of(Hex hex)
    {
        if (_known.TryGetValue(hex, out var name)) return name;
        return _known[hex] = Find(hex);
    }

    /// <summary>The same as the way to somewhere rather than the place itself.</summary>
    public string Via(Hex hex) => Of(hex) is var w && w.StartsWith("in the ", StringComparison.Ordinal) ? "through the " + w[7..] : w;

    /// <summary>What a prop is called where its look says something else than the figure drawn for it.</summary>
    private static string Called(string look) => look switch
    {
        "carrier" => "walker", "rover" => "skiff", "dish" => "relay", "container" => "freight pod", "drum" => "cable coil", "drums" => "flasks",
        _ => look,
    };

    /// <summary>What a line of sight ran into, as the place somebody has gone: "behind the freight pod".</summary>
    public static string Behind(Field field, Impact hit)
    {
        if (hit.Struck == Struck.Ground) return "behind the rise";
        if (field.Site.Props.FirstOrDefault(p => p.Id == hit.Id) is { } prop) return "behind the " + Called(prop.Look.Split('-')[0]);
        if (field.Site.Doors.Any(d => d.Id == hit.Id)) return "behind the door";
        if (field.Site.Decks.FirstOrDefault(d => d.Id == hit.Id) is { } deck) return "behind the " + deck.Id;
        // A thin wall within a house is not the house: whoever stands on the other side of it is not behind the building.
        if (field.Site.Walls.FirstOrDefault(w => w.Id == hit.Id) is { Building: not null, Matter: Matter.Light }) return "behind the inside wall";
        var house = field.Site.Walls.FirstOrDefault(w => w.Id == hit.Id)?.Building ?? hit.Id;
        return field.Site.Buildings.FirstOrDefault(b => b.Id == house) is { } building ? "behind the " + building.Name.ToLowerInvariant()
            : hit.Id?.StartsWith("fence", StringComparison.Ordinal) == true ? "behind the fence" : "behind the wall";
    }

    private string Find(Hex hex)
    {
        if (_field.BuildingAt(hex) is { } b) return "in the " + b.Name.ToLowerInvariant();

        var p = hex.Point();
        var best = (Words: "", Away: 9.0);
        void Try(string words, double away) { if (away < best.Away) best = (words, away); }

        foreach (var w in _field.Site.Walls)
        {
            var words = w.Building is not null ? null
                : w.Id.StartsWith("fence", StringComparison.Ordinal) ? "by the fence"
                : w.Id.StartsWith("wall-rear", StringComparison.Ordinal) ? "by the rear wall"
                : w.Id.StartsWith("blast", StringComparison.Ordinal) ? "by the blast wall" : null;
            if (words is not null) Try(words, Plan.DistanceTo(w.A, w.B, p) + 1);
        }

        foreach (var d in _field.Site.Doors.Where(d => d.Building is null)) Try("at the gate", Plan.DistanceTo(d.A, d.B, p) - 1.5);
        foreach (var deck in _field.Site.Decks) if (_field.OnDeck(hex)) Try($"on the {deck.Id}", deck.Centre.DistanceTo(p) - 5);
        foreach (var prop in _field.Site.Props.Where(o => _field.BuildingAt(o.Centre.Hex()) is null))
            Try("by the " + Called(prop.Look.Split('-')[0]), prop.Centre.DistanceTo(p) - Math.Min(prop.Width, prop.Depth) / 2);
        if (best.Words.Length > 0) return best.Words;

        foreach (var house in _field.Site.Buildings)
        {
            var middle = new Point(house.Outline.Average(o => o.X), house.Outline.Average(o => o.Z));
            if (middle.DistanceTo(p) < 22 && best.Words.Length == 0)
                best = ($"{Bearing.Name(Bearing.Of(middle, p) ?? 0)} of the {house.Name.ToLowerInvariant()}", 0);
        }

        return best.Words.Length > 0 ? best.Words : "out in the open";
    }
}
