using System;
using Godot;

namespace Hexcom.Game.Motion;

/// <summary>
/// How he carries what is in his hands: it rides on the chest with a drift of its own, now and then he hitches it into a better place,
/// and the fingers ease on the grip. The hands are not moved here; they go wherever the weapon's own grips are.
/// </summary>
public sealed class Hold
{
    private readonly HoldTuning _set;
    private readonly Random _random;
    private readonly Turns _turns;
    private readonly Drift3 _drift, _turn;
    private readonly Drift _elbowR, _elbowL;
    private readonly Glide _place = new(), _angle = new(), _shrug = new();
    private readonly (double Start, float Seconds, float Size)[,] _lifts = new (double, float, float)[2, 4];
    private double _nextHitch, _nextFingers;

    public Hold(HoldTuning set, Random random, Turns turns)
    {
        (_set, _random, _turns) = (set, random, turns);
        var slow = new Spectrum(1.3f, 0.45f, 5f);
        _drift = new Drift3(random, new Vector3(set.DriftMm[0], set.DriftMm[1], set.DriftMm[2]) / 1000f, slow);
        _turn = new Drift3(random, new Vector3(set.DriftDeg[0], set.DriftDeg[1], set.DriftDeg[2]), slow);
        _elbowR = new Drift(random, set.ElbowDrift, slow);
        _elbowL = new Drift(random, set.ElbowDrift, slow);
        for (var h = 0; h < 2; h++) for (var f = 0; f < 4; f++) _lifts[h, f] = (double.NegativeInfinity, 1f, 0f);
        Rest(0);
    }

    /// <summary>Puts every wait back to a fresh one, counted from now.</summary>
    public void Rest(double t)
    {
        _nextHitch = t + _random.Range(45f, 90f);
        _nextFingers = t + _random.Range(5f, 12f);
    }

    /// <summary>Does one thing now, by name. Returns whether it knows the name.</summary>
    public bool Do(string what, double t)
    {
        if (what == "hitch") Hitch(t);
        else if (what == "fingers") Fingers(t);
        else return false;
        return true;
    }

    /// <summary>The weapon's move against the chest, metres, and its turn, degrees (pitch, yaw, roll).</summary>
    public Vector3 Move { get; private set; }
    public Vector3 Turn { get; private set; }

    /// <summary>Degrees each elbow swings out or in, right then left; and how far the shoulders help with a hitch.</summary>
    public Vector2 Elbows { get; private set; }
    public float Shoulders { get; private set; }

    /// <summary>Set for the moment a hitch begins.</summary>
    public string Doing { get; private set; } = "";

    public void Advance(double t, bool free)
    {
        Doing = "";
        if (free && _set.Amount > 0f && t >= _nextHitch && _turns.Free(t)) Hitch(t);
        if (free && _set.Amount > 0f && t >= _nextFingers) Fingers(t);
        Move = _set.Amount * _drift.At(t) + _place.At(t);
        Turn = _set.Amount * _turn.At(t) + _angle.At(t);
        Elbows = _set.Amount * new Vector2(_elbowR.At(t), _elbowL.At(t));
        Shoulders = _shrug.At(t).X;
    }

    /// <summary>The weapon is lifted a little, let down somewhere slightly else, and the shoulders go with it.</summary>
    private void Hitch(double t)
    {
        Doing = "hitches the weapon";
        _nextHitch = t + _random.Wait(_set.ResettleEvery, 30f);
        var up = _random.Range(0.5f, 0.7f);
        var down = _random.Range(0.9f, 1.3f);
        _turns.Take(t, up + down);
        var lift = _set.ResettleLiftMm / 1000f * _random.Range(0.7f, 1.2f);
        var range = _set.ResettleRangeMm / 1000f;
        var to = new Vector3(_random.Range(-range, range), _random.Range(-range, range), _random.Range(0f, range));
        var angle = new Vector3(_random.Range(-1.8f, 1.8f), _random.Range(-1.5f, 1.5f), _random.Range(-1.8f, 1.8f));
        _place.MoveTo(_place.Target.Lerp(to, 0.5f) + new Vector3(0f, lift, lift * 0.35f), t, up);
        _place.MoveTo(to, t + up * 0.85f, down);
        _angle.MoveTo(angle + new Vector3(-2.2f, 0f, 0f), t, up);
        _angle.MoveTo(angle, t + up * 0.85f, down);
        _shrug.MoveTo(new Vector3(1.6f, 0f, 0f), t, up);
        _shrug.MoveTo(Vector3.Zero, t + up * 0.8f, down * 1.2f);
        // The support hand takes a fresh grip as the weight comes back on it.
        for (var finger = 0; finger < 4; finger++) Lift(1, finger, t + up + finger * 0.05, 0.6f, _set.FingerLift * 0.8f);
    }

    /// <summary>One hand eases its fingers: a ripple along the fore-end, or the forefinger lying along the receiver lifts and lies back.</summary>
    private void Fingers(double t)
    {
        _nextFingers = t + _random.Wait(_set.FingersEvery, 5f);
        if (_random.NextSingle() < 0.35f)
        {
            Lift(0, 0, t, _random.Range(0.5f, 0.9f), _set.FingerLift * _random.Range(0.4f, 0.8f));
            return;
        }
        var size = _set.FingerLift * _random.Range(0.6f, 1.15f);
        var backwards = _random.NextSingle() < 0.3f;
        var fingers = _random.Next(2, 5);
        for (var i = 0; i < fingers; i++) Lift(1, backwards ? i : 3 - i, t + i * _random.Range(0.06f, 0.1f), _random.Range(0.55f, 0.8f), size * _random.Range(0.8f, 1.1f));
    }

    private void Lift(int hand, int finger, double start, float seconds, float size) => _lifts[hand, finger] = (start, seconds, size);

    /// <summary>Degrees a finger is lifted off its grip: hand right (0) or left (1), index (0) to little (3).</summary>
    public float Lifted(int hand, int finger, double t)
    {
        var (start, seconds, size) = _lifts[hand, finger];
        return size * Ease.Bump((float)((t - start) / seconds));
    }
}
