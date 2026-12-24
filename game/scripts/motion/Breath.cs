using System;

namespace Hexcom.Game.Motion;

/// <summary>Breathing: one breath after another, each its own length and depth, with a sigh now and then.</summary>
public sealed class Breath(BreathTuning set, Random random)
{
    private readonly Glide _sink = new();
    private double _start = -1.2;
    private float _seconds = 4f, _depth = 1f;
    private bool _deepen;

    /// <summary>How full he is: 0 empty, about 1 at the top of an ordinary breath.</summary>
    public float Full { get; private set; }

    /// <summary>How far the shoulders have sunk after a deep breath, degrees below where they were.</summary>
    public float Sunk { get; private set; }

    /// <summary>Makes the next breath a deep one, let go slowly.</summary>
    public void Deepen() => _deepen = true;

    public void Advance(double t)
    {
        while (t >= _start + _seconds)
        {
            _start += _seconds;
            var sigh = _deepen || random.NextSingle() < set.SighsPerHour / 60f / set.PerMinute;
            _depth = sigh ? random.Range(1.6f, 2.2f) : random.LogNormal(1f, set.DepthSpread);
            _seconds = 60f / set.PerMinute * random.LogNormal(1f, set.PeriodSpread) * (sigh ? 1.45f : 1f);
            if (!sigh) continue;
            _deepen = false;
            _sink.MoveTo(new Godot.Vector3(set.ShoulderSink * random.Range(0.8f, 1.2f), 0f, 0f), _start + _seconds * set.InShare, _seconds * 0.6f);
            _sink.MoveTo(Godot.Vector3.Zero, _start + _seconds + 4.0, 9.0);
        }
        var u = (float)((t - _start) / _seconds);
        // In, then out a little slower, then a short rest that a deep breath makes longer.
        var outShare = 0.92f - set.InShare;
        Full = set.Amount * _depth * (u < set.InShare ? Ease.Reach(u / set.InShare) : 1f - Ease.Reach((u - set.InShare) / outShare));
        Sunk = set.Amount * _sink.At(t).X;
    }
}
