using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Play;

/// <summary>
/// Where he stood still in the middle of a walk with W held, and what he waited for. The least of all speeds says that it happened, not how long nor why.
/// </summary>
public sealed partial class HandTest
{
    /// <summary>Slower than this share of his usual speed for longer than so many seconds is felt as a halt.</summary>
    private const float Halting = 0.2f, Halted = 0.1f;

    private int _halts;
    private double _stood, _longestWait, _longestWork;

    private void Halts(List<Moment> r, float usual)
    {
        var fast = Enumerable.Range(1, r.Count - 1).Select(i => ((r[i].Stands - r[i - 1].Stands) with { Y = 0 }).Length() / (float)Math.Max(1e-4, r[i].Took)).ToList();
        int first = fast.FindIndex(v => v >= 0.95f * usual), last = fast.FindLastIndex(v => v >= 0.95f * usual);
        for (var i = Math.Max(0, first); i <= last; i++)
        {
            if (fast[i] >= Halting * usual) continue;
            var from = i;
            while (i <= last && fast[i] < Halting * usual) i++;
            var spell = Enumerable.Range(from, i - from).Sum(k => r[k + 1].Took);
            if (spell <= Halted) continue;
            (_halts, _stood) = (_halts + 1, _stood + spell);
            // From a little before it, for what he waits for he has waited for since then.
            var why = Enumerable.Range(Math.Max(0, from - 12), i - Math.Max(0, from - 12)).Select(k => r[k + 1].Waits).Where(w => w is not null).GroupBy(w => w).Select(g => $"{g.Key} x{g.Count()}");
            GD.Print($"halt: {1000 * spell:0} ms at {r.Take(from + 1).Sum(m => m.Took):0.0} s; waited for {string.Join(", ", why)}; {r[Math.Min(i, r.Count - 1)].Lens}");
        }

        var works = r.GroupBy(m => m.Works).Skip(1).Select(g => g.First().Rules).ToList();
        if (works.Count == 0) return;
        (_longestWait, _longestWork) = (Math.Max(_longestWait, works.Max(w => w.Waited)), Math.Max(_longestWork, works.Max(w => w.Worked)));
        GD.Print($"halt: {works.Count} orders: waited for a thread {works.Average(w => w.Waited):0.0} ms, most {works.Max(w => w.Waited):0.0}; at work {works.Average(w => w.Worked):0} ms, most {works.Max(w => w.Worked):0}; "
            + $"so far {_halts} halts, {_stood:0.0} s");
        // His body glides over a short halt of his feet; where they stood at all the next order came too late.
        var feet = Enumerable.Range(first + 1, Math.Max(0, last - first)).Where(i => ((r[i].Feet - r[i - 1].Feet) with { Y = 0 }).Length() / Math.Max(1e-4, r[i].Took) < Halting * usual).ToList();
        GD.Print($"halt: his feet stood for {1000 * feet.Sum(i => r[i].Took):0} ms in {feet.Count(i => !feet.Contains(i - 1))} places: {string.Join("; ", feet.Where(i => !feet.Contains(i - 1)).Select(i => $"{r.Take(i).Sum(m => m.Took):0.0} s {r[i - 1].Waits ?? "nothing"} {r[i].Lens[Math.Max(0, r[i].Lens.Length - 30)..]}"))}");
        var kept = r.Where(m => m.Waits is not (null or "rules" or "not taken")).GroupBy(m => m.Waits!.Split(' ')[0]).Select(g => $"{g.Key} {g.Count()} frames");
        GD.Print($"halt: kept back by {string.Join(", ", kept)}");
    }
}
