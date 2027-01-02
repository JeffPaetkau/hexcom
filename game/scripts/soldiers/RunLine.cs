using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// The line a man runs for a path over hexes: straight where the hexes go to and fro, round where they bend, never further from the middle of a hex than
/// <c>off</c> and never nearer to anything than his shoulders are wide. Asked by hexes, so that he is at each of them when the rules have him there.
/// </summary>
public sealed class RunLine
{
    private const int Fine = 4;
    private readonly Vector3[] _at;

    /// <param name="hexes">The middles of the hexes, from the one he stands on to the one he stops at.</param>
    /// <param name="barrier">How deep a place is in anything, below zero how far off: <c>Solids.Depth</c> of the barriers.</param>
    /// <param name="away">What to add to a place on the ground for this much room: <c>Solids.Away</c>.</param>
    /// <param name="pinned">Those he has to pass over exactly, by their number: both ends of a vault or a ladder, a door.</param>
    public RunLine(IReadOnlyList<Vector3> hexes, Func<Vector3, float>? barrier = null, Func<Vector3, float, Vector3>? away = null, Func<int, bool>? pinned = null, float off = 0.45f)
    {
        int last = hexes.Count - 1, n = last * Fine;
        Hexes = last;
        _at = new Vector3[n + 1];
        var own = new Vector3[n + 1];
        for (int i = 0; i <= n; i++) own[i] = _at[i] = i == n ? hexes[last] : hexes[i / Fine].Lerp(hexes[i / Fine + 1], i % Fine / (float)Fine);
        if (last < 2) return;
        var next = new Vector3[n + 1];
        bool Fixed(int i) => i == 0 || i == n || pinned != null && (i % Fine == 0 ? pinned(i / Fine) : pinned(i / Fine) && pinned(i / Fine + 1));
        // A band pulled straight, and bent no more sharply than it has to be.
        const int rounds = 180;
        for (int round = 0; round < rounds; round++)
        {
            // What stands about is asked for now and then, and at the end every time: that is what takes the time.
            bool asks = round % 6 == 0 || round > rounds - 8;
            for (int i = 0; i <= n; i++)
            {
                if (Fixed(i)) { next[i] = _at[i]; continue; }
                Vector3 to = (_at[i - 1] + _at[i + 1]) / 2;
                if (i > 1 && i < n - 1) to = to * 0.6f + ((_at[i - 1] + _at[i + 1]) * 4 - _at[i - 2] - _at[i + 2]) / 6 * 0.4f;
                // Half the way each time, or the points swing past each other.
                to = (to + _at[i]) / 2;
                Vector3 by = (to - own[i]) with { Y = 0 };
                to = own[i] + by.LimitLength(off);
                // The room he wants, and at the least what the middle of the hexes has.
                if (asks && away != null && barrier != null && barrier(to + Vector3.Up * 0.9f) > -0.5f) to += away(to, 0.42f);
                if (asks && barrier != null && Cuts(to, barrier) > Mathf.Max(-0.28f, Cuts(own[i], barrier))) to = _at[i];
                next[i] = to with { Y = own[i].Y };
            }

            Array.Copy(next, _at, n + 1);
        }
    }

    private static float Cuts(Vector3 at, Func<Vector3, float> barrier) => Mathf.Max(barrier(at + Vector3.Up * 0.45f), barrier(at + Vector3.Up * 1.2f));

    /// <summary>How many steps from hex to hex it has.</summary>
    public int Hexes { get; }

    /// <summary>Where he is after so many hexes, and the way he goes there, a compass bearing.</summary>
    public (Vector3 At, float Bearing) At(float hexes)
    {
        if (_at.Length < 2) return (_at[0], 0);
        float s = Mathf.Clamp(hexes, 0, Hexes) * Fine;
        int i = Mathf.Clamp((int)s, 0, _at.Length - 2);
        float t = s - i;
        Vector3 a = _at[Math.Max(i - 1, 0)], b = _at[i], c = _at[i + 1], d = _at[Math.Min(i + 2, _at.Length - 1)];
        // Through the points and round between them.
        Vector3 at = b + 0.5f * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a)));
        Vector3 way = (c - a).Lerp(d - b, t);
        return (at, Mathf.PosMod(Mathf.RadToDeg(Mathf.Atan2(way.X, -way.Z)), 360));
    }
}
