using System;

namespace Hexcom.Game.Motion;

/// <summary>
/// One thing at a time. A man does not hitch his rifle while he shifts his weight and rolls his neck: whoever moves takes a turn, and
/// everyone else waits until it is over and a little longer. Breathing, sway, eyes and fingers never ask.
/// </summary>
public sealed class Turns(Random random)
{
    private double _free;

    public bool Free(double t) => t >= _free;

    public void Take(double t, float seconds) => _free = Math.Max(_free, t + seconds + random.Range(0.8f, 3f));
}

/// <summary>Something told to happen at a moment, instead of left to chance: which layer's movement, and which of its named variants.</summary>
public sealed record Cue
{
    public float At { get; init; }
    public string Do { get; init; } = "";
    public string? Which { get; init; }
}
