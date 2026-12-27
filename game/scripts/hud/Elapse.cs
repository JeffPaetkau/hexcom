using System;

namespace Hexcom.Game.Interface;

/// <summary>
/// How the clock gets over a stretch of time in which the squad noticed nothing: quickly, but it is seen to run. The player is told that time has
/// gone by and how much, and nothing else.
/// </summary>
/// <remarks>
/// How long it takes on the screen depends on how much time went by and on nothing else whatever, not on who used it or how many they were. So
/// one stretch in four pieces, because the battle was worked out in four, takes as long as the same stretch in one.
/// It knows by itself where a stretch begins: when the clock is not where it left it, something was played meanwhile.
/// </remarks>
public sealed class Elapse
{
    /// <summary>How much faster while the player hurries it.</summary>
    private const double Hurry = 5;

    private double _from, _left = double.NaN, _spent;

    /// <summary>Seconds on the screen for so many ticks: up to 0.8 for the first few seconds of the battle's time, and towards 1.8 for minutes of it.</summary>
    public static double Seconds(double ticks) => ticks <= 0 ? 0 : 0.8 * Math.Min(1, ticks / 25) + 1.0 * (1 - Math.Exp(-ticks / 300));

    /// <summary>Where the clock is after this frame, on its way to a moment still ahead. Call it once a frame until it says that moment.</summary>
    /// <param name="brief">While one of ours is acting: there is nothing to wait for, and he should not be slow to do as he is told.</param>
    public double Step(double clock, double to, double delta, bool hurry, bool brief)
    {
        if (clock != _left) (_from, _spent) = (clock, 0);
        var passing = delta * (hurry ? Hurry : 1);
        // What is left of the time the whole stretch should take. A piece that comes late still gets a moment, or it would be a jump again.
        var rest = Math.Max(Seconds(to - _from) * (brief ? 0.3 : 1) - _spent, Seconds(to - clock) * (brief ? 0.1 : 0.25));
        _spent += passing;
        return _left = passing >= rest ? to : clock + (to - clock) * passing / rest;
    }
}
