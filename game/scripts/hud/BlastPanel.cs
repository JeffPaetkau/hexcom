using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Hexcom.Game.Interface.HudStyle;

namespace Hexcom.Game.Interface;

/// <summary>What a grenade thrown to where the cursor is would do. Shown in the place of the target panel; <see cref="HudState.Blast"/>.</summary>
public sealed record BlastView
{
    public string Name { get; init; } = "Grenade";
    public int Cost { get; init; }

    /// <summary>Everybody it may hurt, ours too. The panel puts ours first.</summary>
    public IReadOnlyList<BlastCatch> Caught { get; init; } = Array.Empty<BlastCatch>();

    /// <summary>"One of ours could be caught", "It may catch on something and fall short".</summary>
    public string? Warning { get; init; }

    /// <summary>The chance that it hits something on the way and bursts early, 0 to 1. Said when it is worth saying.</summary>
    public float FallsShort { get; init; }

    /// <summary>He has to lean out for it.</summary>
    public bool Leaning { get; init; }

    /// <summary>What it gives away, as for a shot.</summary>
    public IReadOnlyList<GivesAway> GivesAway { get; init; } = Array.Empty<GivesAway>();

    /// <summary>Why it cannot be thrown there. The panel then shows this instead.</summary>
    public string? Refusal { get; init; }
}

/// <param name="Least">The least it does him, 0 when it may miss him.</param>
/// <param name="Chance">That it hurts him at all, 0 to 1.</param>
/// <param name="DownChance">That it puts him down, 0 to 1.</param>
/// <param name="Possible">He was there once and may have gone: said so, and drawn quieter.</param>
public sealed record BlastCatch(string Name, bool Ours, int Least, int Most, float Chance, float DownChance, bool Possible = false)
{
    /// <summary>How many rounds ago he was last seen, said instead of "maybe". Null or 0 says nothing of it.</summary>
    public int? SeenAgo { get; init; }
}

/// <summary>Right, while a grenade is in hand: who would be caught, how surely and how badly.</summary>
public partial class BlastPanel : ThrowPanel
{
    private const float Row = 27f, Under = 15f;
    private const int Rows = 6;
    private BlastView? _shown;

    protected override Color Accent => _shown?.Caught.Any(c => c.Ours) == true ? Red : Amber;

    protected override bool Wants(HudState s)
    {
        if (s.Blast is not null) _shown = s.Blast; // keeps what it said while it slides away
        return s.Blast is not null && s.Target is null && s.Phase == HudPhase.Orders;
    }

    private static bool Short(BlastView b) => b.FallsShort >= WorthSaying;

    /// <summary>The warning, unless all it can be about is falling short: that has its own line below, with the figure.</summary>
    private static string? Warned(BlastView b) => Short(b) && !b.Caught.Any(c => c.Ours) ? null : b.Warning;

    private static IEnumerable<BlastCatch> Sorted(BlastView b) => b.Caught.OrderByDescending(c => c.Ours).ThenByDescending(c => c.Chance * c.Most).Take(Rows);

    protected override float HeightOf()
    {
        if (_shown is not { } b) return 100;
        var height = 48f;
        if (b.Refusal is not null) return RefusedTall;
        if (Warned(b) is not null) height += 38;
        height += b.Caught.Count == 0 ? 30 : 22 + Math.Min(b.Caught.Count, Rows) * Row + Sorted(b).Count(c => c.SeenAgo > 0) * Under + (b.Caught.Count > Rows ? 20 : 0);
        var lines = b.GivesAway.Count + (Short(b) ? 1 : 0) + (b.Leaning ? 1 : 0);
        return height + (lines > 0 ? lines * 22 + 14 : 4) + Foot;
    }

    protected override void Paint()
    {
        if (_shown is not { } b) return;
        this.Words(new Vector2(Pad, 13), Fit(b.Name, Strong, 21, W - 2 * Pad), Strong, 21, Ink);
        var y = 48f;
        if (b.Refusal is { } no) { PaintRefusal(no); return; }

        var ours = b.Caught.Any(c => c.Ours);
        if (Warned(b) is { } warning)
        {
            var strip = new Rect2(10, y, W - 20, 29);
            var tint = ours ? Red : Amber;
            this.Fill(Cut(strip, 7, 0, 7, 0), tint.Fade(0.24f));
            this.Outline(Cut(strip, 7, 0, 7, 0), tint.Fade(0.8f));
            this.Icon("warning", new Vector2(Pad + 10, y + 14), 17, tint);
            this.Words(new Vector2(Pad + 26, y + 6), Fit(warning, Strong, 16, W - 2 * Pad - 30), Strong, 16, Ink);
            y += 38;
        }

        if (b.Caught.Count == 0)
        {
            this.Words(new Vector2(Pad, y + 3), "Nobody we know of is that close", Body, 16, Soft);
            y += 30;
        }
        else
        {
            const float hurt = 178f, down = 228f;
            this.WordsRight(new Vector2(hurt, y), "HURT", Caps, 11, Faint);
            this.WordsRight(new Vector2(down, y), "DOWN", Caps, 11, Faint);
            this.WordsRight(new Vector2(W - Pad, y), "DAMAGE", Caps, 11, Faint);
            y += 22;
            foreach (var c in Sorted(b))
            {
                var old = c.SeenAgo > 0;
                var quiet = c.Possible || old ? 0.6f : 1f;
                // What is good news of one of theirs is bad news of one of ours, so the colour goes by whose he is.
                if (c.Ours) DrawRect(new Rect2(10, y - 4, W - 20, Row - 2), Red.Fade(0.16f));
                var name = Fit(c.Name, Strong, 17, c.Possible && !old ? 74 : 118);
                var x = Pad + this.Words(new Vector2(Pad, y), name, Strong, 17, (c.Ours ? Cyan : new Color(1f, 0.62f, 0.55f)).Fade(quiet));
                if (c.Possible && !old) this.Words(new Vector2(x + 5, y + 2), "maybe", Body, 14, Faint);
                this.WordsRight(new Vector2(hurt, y), Percent(c.Chance), Strong, 17, (c.Ours ? Red : Ink).Fade(quiet));
                this.WordsRight(new Vector2(down, y), Percent(c.DownChance), Strong, 17, (c.DownChance < 0.005f ? Faint : c.Ours ? Red : Good).Fade(quiet));
                this.WordsRight(new Vector2(W - Pad, y), c.Least == c.Most ? $"{c.Most}" : $"{c.Least}–{c.Most}", Strong, 17, Ink.Fade(quiet));
                if (old) { this.Words(new Vector2(Pad, y + 18), $"last seen {Ago(c.SeenAgo!.Value)}", Body, 14, Faint.Lerp(Soft, 0.4f)); y += Under; }
                y += Row;
            }
            if (b.Caught.Count > Rows) { this.Words(new Vector2(Pad, y - 1), $"and {b.Caught.Count - Rows} more", Body, 14, Soft); y += 20; }
        }

        if (Short(b) || b.Leaning || b.GivesAway.Count > 0) PaintRule(ref y);
        if (b.Leaning) PaintLeaning(ref y);
        if (Short(b)) PaintLine(ref y, "warning", $"{Percent(b.FallsShort)} to catch on something first", Amber, true);
        foreach (var away in b.GivesAway) PaintAway(ref y, away);
        PaintThrow(b.Cost, ours ? Red : Cyan);
    }
}
