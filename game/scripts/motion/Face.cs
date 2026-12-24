using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Motion;

/// <summary>Blinks, and a resting face that is never quite still. Works on whichever of a head's blend shapes it is given by name.</summary>
public sealed class Face
{
    private readonly FaceTuning _set;
    private readonly Random _random;
    private readonly Dictionary<string, (float Weight, Drift Drift)> _resting = [];
    private readonly Glide _brow = new(), _lips = new();
    private double _nextBlink, _blinkAt = double.NegativeInfinity, _nextMouth;
    private float _slow = 1f;

    public Face(FaceTuning set, Random random)
    {
        (_set, _random) = (set, random);
        foreach (var (key, weight) in set.Resting) _resting[key] = (weight, new Drift(random, weight * 0.45f, new Spectrum(1.2f, 0.3f, 4f)));
        _nextBlink = random.Range(1f, 3f);
        _nextMouth = random.Range(8f, 20f);
    }

    /// <summary>How shut the lids are, 0 to 1.</summary>
    public float Blink { get; private set; }

    /// <param name="t">Now.</param>
    /// <param name="jumped">Degrees of a gaze shift beginning now, or 0.</param>
    /// <param name="up">How far above level he looks, degrees.</param>
    /// <param name="rolled">How far the eyes are rolled up in the head, degrees: the lids ride on them.</param>
    public void Advance(double t, float jumped, float up, float rolled)
    {
        _droop = Math.Clamp(-rolled / 45f, 0f, 0.4f);
        _wide = Math.Clamp(rolled / 20f, 0f, 1f);
        // Half of the large gaze shifts carry a blink, and it hides the jump; a coming blink is drawn into it.
        if (jumped > 14f && t - _blinkAt > 0.6 && _random.NextSingle() < 0.55f) _nextBlink = t + 0.02;
        if (t >= _nextBlink)
        {
            _blinkAt = t;
            _slow = _random.Range(0.9f, 1.3f);
            _nextBlink = t + (_random.NextSingle() < 0.12f ? 0.45f : 0.5f + _random.LogNormal(60f / _set.BlinksPerMinute * 0.8f, 0.6f));
        }
        // Shut in 63 ms, shut for 50, open in 138: lids fall twice as fast as they rise.
        var b = (float)(t - _blinkAt) / _slow;
        Blink = b < 0.113f ? Ease.Reach(b / 0.063f) : 1f - Ease.Reach((b - 0.113f) / 0.138f);

        if (t >= _nextMouth)
        {
            _nextMouth = t + _random.Wait(24f, 9f);
            var firm = _random.Range(0.12f, 0.3f);
            _lips.MoveTo(new Vector3(firm, 0f, 0f), t, _random.Range(0.4f, 0.8f));
            _lips.MoveTo(Vector3.Zero, t + _random.Range(0.9f, 2f), _random.Range(0.6f, 1.2f));
        }
        if (jumped > 10f) _brow.MoveTo(new Vector3(Math.Clamp(up / 60f, 0f, 0.35f) + _random.Range(0f, 0.08f), 0f, 0f), t, 0.35f);
        _browNow = _brow.At(t).X;
        _lipsNow = _lips.At(t).X;
        _now = t;
    }

    private float _browNow, _lipsNow, _droop, _wide;
    private double _now;

    /// <summary>The weight of one of the head's shapes now.</summary>
    public float Shape(string key)
    {
        var rest = _resting.TryGetValue(key, out var r) ? MathF.Max(0f, r.Weight + r.Drift.At(_now)) : 0f;
        return _set.Amount * Math.Clamp(key switch
        {
            "blink" => Blink + (1f - Blink) * _droop,
            "squint" => rest * (1f - Blink) * (1f - 0.7f * _wide),
            "brow_up" => rest + _browNow,
            "press" => rest + _lipsNow,
            _ => rest,
        }, 0f, 1f);
    }

    public IEnumerable<string> Keys => _resting.Keys.Union(["blink", "brow_up", "press"]);
}
