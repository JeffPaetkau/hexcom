using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>What smoke thrown to where the cursor is would hide. Shown in the place of the target panel; <see cref="HudState.Smoke"/>.</summary>
public sealed record SmokeView
{
    public string Name { get; init; } = "Smoke";
    public int Cost { get; init; }

    /// <summary>Every line it would cut or dim. The panel puts the ones cut first.</summary>
    public IReadOnlyList<SmokeCut> Cuts { get; init; } = Array.Empty<SmokeCut>();

    /// <summary>The rounds at whose start it thins and is gone. Null leaves the line out.</summary>
    public int? ThinsRound { get; init; }
    public int? GoneRound { get; init; }

    /// <summary>The chance that it hits something on the way and bursts early, 0 to 1. Said when it is worth saying.</summary>
    public float FallsShort { get; init; }

    /// <summary>It is about a throw from another place than where he stands, and the walk there costs so much; no walk if he cannot get there.</summary>
    public bool Elsewhere { get; init; }
    public int? Walk { get; init; }

    /// <summary>He has to lean out for it.</summary>
    public bool Leaning { get; init; }
    public IReadOnlyList<GivesAway> GivesAway { get; init; } = Array.Empty<GivesAway>();

    /// <summary>As <see cref="TargetView.Back"/>: who could fire at him for it.</summary>
    public Danger? Back { get; init; }

    /// <summary>Set when it goes in at a shut door.</summary>
    public DoorThrow? In { get; init; }

    /// <summary>Why it cannot be thrown there. The panel then shows this instead.</summary>
    public string? Refusal { get; init; }
}

/// <summary>One of ours, one of theirs, and how much of ours he could see now and through the smoke, 0 to 1.</summary>
/// <param name="Hidden">He would see nothing at all of him.</param>
/// <param name="Possible">He was there once and may have gone.</param>
public sealed record SmokeCut(string Ours, string Theirs, float Before, float After, bool Hidden, bool Possible = false)
{
    /// <summary>How many rounds ago he was last seen, said instead of "maybe". Null or 0 says nothing of it.</summary>
    public int? SeenAgo { get; init; }
}

/// <summary>Right, while smoke is in hand: whom it hides from whom, and for how long.</summary>
public partial class SmokePanel : ThrowPanel
{
    private const float Row = 20f;
    private const int Rows = 7;
    private SmokeView? _shown;

    protected override bool Wants(HudState s)
    {
        if (s.Smoke is not null) _shown = s.Smoke; // keeps what it said while it slides away
        return s.Smoke is not null && s.Target is null && s.Phase == HudPhase.Orders;
    }

    private static List<SmokeCut> Order(SmokeView v) => v.Cuts.OrderByDescending(c => c.Hidden).ThenByDescending(c => c.Before - c.After).Take(Rows).ToList();

    private static int Lines(SmokeView v) => (v.ThinsRound is null ? 0 : 1) + (v.Cuts.Count > 0 ? 1 : 0) + (v.FallsShort >= WorthSaying ? 1 : 0) + (v.Leaning ? 1 : 0) + v.GivesAway.Count;

    protected override float HeightOf()
    {
        if (_shown is not { } v) return 100;
        if (v.Refusal is not null) return RefusedTall;
        var shown = Order(v);
        var height = 38f + TallOf(Worst(v.In, v.Back));
        if (shown.Count == 0) height += 30;
        else
        {
            var kinds = shown.Select(c => c.Hidden).Distinct().Count();
            height += kinds * 20 + shown.Count * Row + (v.Cuts.Count > Rows ? 20 : 0) + 6 * kinds;
        }
        return height + (Lines(v) > 0 ? Lines(v) * 19 + 14 : 4) + TallOf(v.In) + Foot;
    }

    protected override void Paint()
    {
        if (_shown is not { } v) return;
        this.Words(new Vector2(Pad, 9), Titled(v.Name, v.Elsewhere, v.In), Strong, 18, Ink);
        if (v.Refusal is { } no) { PaintRefusal(no, v.Elsewhere, v.In); return; }

        var y = 38f;
        PaintWorst(ref y, Worst(v.In, v.Back));
        var shown = Order(v);
        if (shown.Count == 0)
        {
            this.Words(new Vector2(Pad, y + 3), "Hides nobody from those we know of", Body, 15, Soft);
            y += 30;
        }
        else
        {
            foreach (var group in shown.GroupBy(c => c.Hidden))
            {
                this.Words(new Vector2(Pad, y), group.Key ? "Hides" : "Harder to see", Body, 14, Faint);
                y += 20;
                foreach (var c in group) { PaintCut(c, y); y += Row; }
                y += 6;
            }
            if (v.Cuts.Count > Rows) { this.Words(new Vector2(Pad, y - 4), $"and {v.Cuts.Count - Rows} more", Body, 14, Soft); y += 20; }
        }

        if (Lines(v) > 0) PaintRule(ref y);
        if (v.Leaning) PaintLeaning(ref y);
        if (v.ThinsRound is { } thins)
            PaintLine(ref y, v.GoneRound is { } gone ? $"Thins in round {thins}, gone in round {gone}" : $"Thins in round {thins}", Soft);
        // Easily forgotten, and the whole price of it.
        if (v.Cuts.Count > 0) PaintLine(ref y, "Works both ways: you see less too", Soft);
        if (v.FallsShort >= WorthSaying) PaintLine(ref y, $"{Percent(v.FallsShort)} to catch on something first", Amber);
        foreach (var away in v.GivesAway) PaintAway(ref y, away);
        PaintThrow(v.Cost, Ink, v.Elsewhere, v.Walk, v.In);
    }

    /// <summary>"Reyes from Tower watch", which with the word over it is a sentence.</summary>
    private void PaintCut(SmokeCut c, float y)
    {
        var old = c.SeenAgo > 0;
        var unsure = old || c.Possible;
        var quiet = unsure ? 0.65f : 1f;
        var tail = old ? Ago(c.SeenAgo!.Value) : c.Possible ? "maybe" : c.Hidden ? "" : $"{Mathf.RoundToInt(c.Before * 100)} → {Mathf.RoundToInt(c.After * 100)}%";
        var room = W - 2 * Pad - (tail == "" ? 0 : HudStyle.Width(tail, Strong, 15) + 10);
        var x = Pad;
        x += this.Words(new Vector2(x, y), Fit(c.Ours, Strong, 15, 100), Strong, 15, Ours.Fade(quiet)) + 5;
        x += this.Words(new Vector2(x, y), c.Hidden ? "from" : "for", Body, 15, Soft.Fade(quiet)) + 5;
        this.Words(new Vector2(x, y), Fit(c.Theirs, Strong, 15, Pad + room - x), Strong, 15, Theirs.Fade(quiet));
        if (tail != "") this.WordsRight(new Vector2(W - Pad, y), tail, unsure ? Body : Strong, unsure ? 14 : 15, unsure ? Faint.Lerp(Soft, 0.4f) : Ink);
    }
}
