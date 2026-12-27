using System;

namespace Hexcom.Game.Interface;

/// <summary>
/// How the clock gets over a stretch of time in which the squad noticed nothing: quickly, but it is seen to run. The player is told that time has
/// gone by and how much, and nothing else.
/// </summary>
/// <remarks>
/// How long it takes on the screen depends on how much time went by and on nothing else whatever, not on who used it or how many they were. So the
/// clock runs along one curve from where the stretch began, faster the longer it lasts: a stretch in four pieces, because the battle was worked out
/// in four, looks from beginning to end like the same stretch in one.
/// It knows by itself where a stretch begins: when the clock is not where it left it, something was played meanwhile.
/// </remarks>
public sealed class Elapse
{
    /// <summary>How much faster while the player hurries it.</summary>
    private const double Hurry = 5;

    private double _from, _left = double.NaN, _spare;

    /// <summary>Seconds on the screen for so many ticks: up to 0.8 for the first few seconds of the battle's time, and towards 1.8 for minutes of it.</summary>
    public static double Seconds(double ticks) => ticks <= 0 ? 0 : 0.8 * (1 - Math.Exp(-ticks / 12)) + 1.0 * (1 - Math.Exp(-ticks / 300));

    /// <summary>Where the clock is after this frame, on its way to a moment still ahead. Call it once a frame until it says that moment.</summary>
    /// <param name="brief">While one of ours is acting: there is nothing to wait for, and he should not be slow to do as he is told.</param>
    public double Step(double clock, double to, double delta, bool hurry, bool brief)
    {
        if (clock != _left) (_from, _spare) = (clock, 0);
        var reached = Seconds(clock - _from) + _spare + delta * (hurry ? Hurry : 1) / (brief ? 0.3 : 1);
        // What a piece does not use of its last frame goes to the next one, or many pieces would take longer than few.
        _spare = Math.Max(0, reached - Seconds(to - _from));
        if (_spare > 0) return _left = to;
        double low = clock, high = to;
        for (var step = 0; step < 40; step++)
        {
            var middle = (low + high) / 2;
            if (Seconds(middle - _from) < reached) low = middle;
            else high = middle;
        }
        return _left = high;
    }
}
