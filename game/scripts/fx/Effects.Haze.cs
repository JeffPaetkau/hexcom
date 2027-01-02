using System;
using Godot;

namespace Hexcom.Game.Fx;

// How much one sees through what hangs in the air: for a lens that is to be put where something can be seen.
public sealed partial class Effects
{
    /// <summary>How much of what is at the other end is lost in smoke, gas and the dust of bangs: 0 nothing, 1 all of it.</summary>
    /// <param name="soon">As it is about to be: what has just gone off is still rising.</param>
    public float Haze(Vector3 from, Vector3 to, bool soon = false)
    {
        if (_clouds.Busy == 0 && _smokes.Count == 0 && _smokesGoing.Count == 0) return 0;
        var far = from.DistanceTo(to);
        var steps = Math.Clamp(Mathf.CeilToInt(far / 0.4f), 1, 120);
        var depth = 0f;
        for (var i = 0; i < steps; i++)
        {
            var p = from.Lerp(to, (i + 0.5f) / steps);
            var thick = 0f;
            foreach (var cloud in _clouds.Out) thick += cloud.Thick(p, soon);
            foreach (var smoke in _smokes.Values) thick += smoke.Thick(p, soon);
            foreach (var smoke in _smokesGoing) thick += smoke.Thick(p);
            depth += thick * far / steps;
        }
        return 1f - Mathf.Exp(-depth);
    }
}
