using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>
/// A place with nobody in it: the wind comes and goes, and with it what it moves. A sheet of roofing lifts and settles, a mesh fence leans on its posts, and now and
/// then a radio talks to itself behind a wall. Long silences between: it is noticed when it happens, not heard as a loop.
/// </summary>
public sealed class Ambience
{
    /// <summary>Where the loose roofing is, where the mesh runs, and where a set is left on.</summary>
    public required IReadOnlyList<Vector3> Sheets { get; init; }
    public required IReadOnlyList<Vector3> Fences { get; init; }
    public required IReadOnlyList<Vector3> Radios { get; init; }

    private double _time = GD.Randf() * 200.0, _sheet = 6, _fence = 3, _radio = 12;

    /// <summary>How hard it blows, 0 to 1.</summary>
    public float Gust { get; private set; } = 0.4f;

    internal void Tick(Sound sound, float delta)
    {
        _time += delta;
        // Slow swells that never quite line up again.
        var t = (float)_time;
        Gust = Math.Clamp(0.45f + 0.28f * Mathf.Sin(t * 0.31f) + 0.2f * Mathf.Sin(t * 0.173f + 1f) + 0.16f * Mathf.Sin(t * 0.83f + 2f) * Mathf.Sin(t * 0.11f), 0f, 1f);

        // It takes a gust to move anything.
        var strong = Mathf.SmoothStep(0.45f, 0.9f, Gust);
        if (Sheets.Count > 0 && (_sheet -= delta * (0.15f + strong)) < 0)
        {
            sound.PlayAt(Cue.Sheet, Any(Sheets), Mathf.Lerp(-10f, 0f, strong));
            _sheet = GD.RandRange(4.0, 14.0);
        }
        if (Fences.Count > 0 && (_fence -= delta * strong) < 0)
        {
            sound.PlayAt(Cue.ChainLink, Any(Fences), Mathf.Lerp(-8f, 0f, strong));
            _fence = GD.RandRange(1.5, 7.0);
        }
        if (Radios.Count > 0 && (_radio -= delta) < 0)
        {
            sound.PlayAt(Cue.RadioTheirs, Any(Radios), -4f);
            _radio = GD.RandRange(18.0, 55.0);
        }
    }

    private static Vector3 Any(IReadOnlyList<Vector3> places) => places[(int)(GD.Randi() % (uint)places.Count)];
}
