using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Fx;

// How much one sees through what hangs in the air: for a lens that is to be put where something can be seen.
public sealed partial class Effects
{
    /// <summary>Where a bang has thrown up earth, when, and how large it was.</summary>
    private readonly List<(Vector3 At, float When, float Size)> _dust = new();

    /// <summary>A bang's dust is as thick as it gets for so long, and has gone after so long, seconds.</summary>
    private const float Hangs = 2.5f, Gone = 9f;

    private void Raise(Vector3 at, float size)
    {
        _dust.RemoveAll(d => _now - d.When > Gone);
        _dust.Add((at + Vector3.Up * size, _now, size));
    }

    /// <summary>How much of what is at the other end is lost in smoke, gas and the dust of bangs: 0 nothing, 1 all of it.</summary>
    /// <param name="soon">As it is about to be: what has just gone off is still rising.</param>
    public float Haze(Vector3 from, Vector3 to, bool soon = false)
    {
        if (_dust.Count == 0 && _smokes.Count == 0 && _smokesGoing.Count == 0) return 0;
        var far = from.DistanceTo(to);
        var steps = Math.Clamp(Mathf.CeilToInt(far / 0.4f), 1, 120);
        var depth = 0f;
        for (var i = 0; i < steps; i++)
        {
            var p = from.Lerp(to, (i + 0.5f) / steps);
            var thick = 0f;
            foreach (var (at, when, size) in _dust)
                if (at.DistanceTo(p) is var off && off < 4.2f * size) thick += 0.7f * (soon ? 1f : Mathf.Min(1f, (_now - when) * 2.5f)) * Mathf.Clamp((Gone - (_now - when)) / (Gone - Hangs), 0f, 1f) * Mathf.Min(1f, 2f * (1f - off / (4.2f * size)));
            foreach (var smoke in _smokes.Values) thick += smoke.Thick(p, soon);
            foreach (var smoke in _smokesGoing) thick += smoke.Thick(p);
            depth += thick * far / steps;
        }
        return 1f - Mathf.Exp(-depth);
    }
}
