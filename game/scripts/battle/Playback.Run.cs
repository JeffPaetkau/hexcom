using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Soldiers;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;

namespace Hexcom.Game.Play;

// The line somebody runs over the hexes of his way: round where they bend, and at each of them when the rules have him there.
public sealed partial class Playback
{
    private sealed record Way(RunLine Line, List<Stepped> Steps);

    private readonly Dictionary<int, Way> _ways = new();

    /// <summary>What nobody runs through, fences too. Null without figures to run.</summary>
    public Solids? Barriers { get; init; }

    /// <summary>The line this step is a piece of, and which.</summary>
    private (RunLine Line, int Piece)? WayOf(Stepped s)
    {
        if (Barriers is not { } solids) return null;
        if (_ways.TryGetValue(s.Soldier, out var on) && on.Steps.IndexOf(s) is >= 0 and var at) return (on.Line, at);
        using var part = Stalls.Of("play.way");
        var steps = new List<Stepped> { s };
        foreach (var next in _waiting.OfType<Stepped>().Where(w => w.Soldier == s.Soldier))
        {
            if (next.FromSpot != steps[^1].ToSpot) break;
            steps.Add(next);
        }
        var hexes = steps.Select(p => p.FromSpot.ToVector()).Append(steps[^1].ToSpot.ToVector()).ToList();
        bool Fixed(int i) => i > 0 && steps[i - 1].Kind is not (StepKind.Walk or StepKind.Stairs) || i < steps.Count && steps[i].Kind is not (StepKind.Walk or StepKind.Stairs);
        var way = _ways[s.Soldier] = new Way(new RunLine(hexes, solids.Depth, solids.Away, Fixed), steps);
        return (way.Line, 0);
    }
}
