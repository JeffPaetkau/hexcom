using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Motion;

/// <summary>The shape of a natural drift: how its power falls with frequency. Fitted to people standing still (art/.../scripts/anim/stand_stats.json).</summary>
/// <param name="Slope">Power falls as frequency to minus this, below the knee.</param>
/// <param name="KneeHz">Where the fall steepens.</param>
/// <param name="Steep">Power falls as frequency to minus this, above the knee.</param>
public readonly record struct Spectrum(float Slope, float KneeHz, float Steep)
{
    public static readonly Spectrum Sway = new(1.5f, 0.5f, 5f);
}

/// <summary>
/// A movement that never repeats and never stops: many slow waves at unrelated frequencies, with the spectrum measured on people
/// told to stand still.
/// </summary>
/// <remarks>
/// A pure function of time, so it is the same at any frame rate and can be asked about any moment. The measurements say this is all
/// quiet standing is: step-like changes are no more common in 200 real people than in random-phase copies of their own recordings.
/// The waves run from three minutes to a third of a second, spaced evenly on a log scale and jittered, so no two share a period.
/// </remarks>
public sealed class Drift
{
    private const float Lowest = 0.0055f, Highest = 3f;
    private const int PerOctave = 7;

    private readonly double[] _turn, _phase;
    private readonly float[] _size;

    /// <param name="random">Where the phases come from; one generator per man keeps men apart.</param>
    /// <param name="rms">The size over any <paramref name="window"/> seconds, in whatever unit the caller wants back.</param>
    /// <param name="spectrum">How the size is shared between slow and fast.</param>
    /// <param name="window">Seconds over which <paramref name="rms"/> was measured. Slower waves are there too, and are felt as wander.</param>
    public Drift(Random random, float rms, Spectrum spectrum, float window = 60f)
    {
        var count = (int)(MathF.Log2(Highest / Lowest) * PerOctave);
        _turn = new double[count];
        _phase = new double[count];
        _size = new float[count];
        var seen = 0f;
        for (var i = 0; i < count; i++)
        {
            var f = Lowest * MathF.Pow(2f, (i + random.NextSingle()) / PerOctave);
            var x = f / spectrum.KneeHz;
            var power = MathF.Pow(x, -spectrum.Slope) / (1f + MathF.Pow(x, spectrum.Steep - spectrum.Slope)) * f;
            // What a window of that length would see of this wave once its own mean is taken off.
            var y = MathF.PI * f * window;
            seen += power * (1f - MathF.Pow(MathF.Sin(y) / y, 2f));
            _size[i] = MathF.Sqrt(power);
            _turn[i] = Math.Tau * f;
            _phase[i] = Math.Tau * random.NextDouble();
        }
        // A wave of size s has a mean square of s squared over two.
        var scale = rms / MathF.Sqrt(seen / 2f);
        for (var i = 0; i < count; i++) _size[i] *= scale;
    }

    public float At(double t)
    {
        var sum = 0f;
        for (var i = 0; i < _size.Length; i++) sum += _size[i] * (float)Math.Sin(_turn[i] * t + _phase[i]);
        return sum;
    }
}

/// <summary>Three drifts, one to an axis.</summary>
public sealed class Drift3(Random random, Vector3 rms, Spectrum spectrum)
{
    private readonly Drift _x = new(random, rms.X, spectrum), _y = new(random, rms.Y, spectrum), _z = new(random, rms.Z, spectrum);

    public Vector3 At(double t) => new(_x.At(t), _y.At(t), _z.At(t));
}

/// <summary>
/// A value that is sent to new places and glides there the way a limb does: minimum jerk, no overshoot. A new order may arrive while
/// an old one is still running; the two are added, so there is never a kink.
/// </summary>
public sealed class Glide
{
    private readonly List<(double Start, double Seconds, Vector3 By)> _moves = [];
    private Vector3 _settled;

    public Glide(Vector3 at = default) => _settled = Target = at;

    /// <summary>Where it will be once every move is finished.</summary>
    public Vector3 Target { get; private set; }

    public void MoveTo(Vector3 target, double start, double seconds)
    {
        _moves.Add((start, Math.Max(seconds, 1e-3), target - Target));
        Target = target;
    }

    /// <summary>Where it is now. Ask in order of time: finished moves are folded away.</summary>
    public Vector3 At(double t)
    {
        for (var i = _moves.Count - 1; i >= 0; i--)
        {
            if (t < _moves[i].Start + _moves[i].Seconds) continue;
            _settled += _moves[i].By;
            _moves.RemoveAt(i);
        }
        var at = _settled;
        foreach (var (start, seconds, by) in _moves) at += by * Ease.Reach((float)((t - start) / seconds));
        return at;
    }
}

/// <summary>The few curves everything here moves along, and the chances that say when.</summary>
public static class Ease
{
    /// <summary>Minimum jerk from 0 to 1.</summary>
    public static float Reach(float u) => u <= 0f ? 0f : u >= 1f ? 1f : u * u * u * (10f + u * (-15f + 6f * u));

    /// <summary>There and back: 0 at both ends, 1 in the middle, no jerk anywhere.</summary>
    public static float Bump(float u) => u is <= 0f or >= 1f ? 0f : 64f * MathF.Pow(u * (1f - u), 3f);

    /// <summary>There, a hold, and back: out over the first share, home over the last.</summary>
    public static float Visit(float u, float there, float back) => Reach(u / there) * (1f - Reach((u - 1f + back) / back));

    public static float Range(this Random random, float low, float high) => low + (high - low) * random.NextSingle();

    public static float Range(this Random random, float[] span) => random.Range(span[0], span[1]);

    /// <summary>A wait with the given mean, spread as real intervals between movements are (gamma, shape 1.5) but never under <paramref name="least"/>.</summary>
    public static float Wait(this Random random, float mean, float least)
    {
        // Gamma of shape 1.5: one exponential plus half a squared normal.
        var normal = MathF.Sqrt(-2f * MathF.Log(1f - random.NextSingle())) * MathF.Cos(MathF.Tau * random.NextSingle());
        var draw = -MathF.Log(1f - random.NextSingle()) + normal * normal / 2f;
        return least + (mean - least) * MathF.Min(draw / 1.5f, 3f);
    }

    public static float LogNormal(this Random random, float median, float sigma)
        => median * MathF.Exp(sigma * MathF.Sqrt(-2f * MathF.Log(1f - random.NextSingle())) * MathF.Cos(MathF.Tau * random.NextSingle()));
}
