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

    /// <summary>What it gives away, as for a shot.</summary>
    public IReadOnlyList<GivesAway> GivesAway { get; init; } = Array.Empty<GivesAway>();

    /// <summary>Why it cannot be thrown there. The panel then shows this instead.</summary>
    public string? Refusal { get; init; }
}

/// <param name="Least">The least it does him, 0 when it may miss him.</param>
/// <param name="Chance">That it hurts him at all, 0 to 1.</param>
/// <param name="DownChance">That it puts him down, 0 to 1.</param>
/// <param name="Possible">He was there once and may have gone: said so, and drawn quieter.</param>
public sealed record BlastCatch(string Name, bool Ours, int Least, int Most, float Chance, float DownChance, bool Possible = false);

/// <summary>Right, while a grenade is in hand: who would be caught, how surely and how badly.</summary>
public partial class BlastPanel : HudPart
{
    private const float W = 300f, Pad = 18f, Row = 27f;
    private const int Rows = 6;
    private BlastView? _shown;

    public BlastPanel() => Slide = new Vector2(26, 0);

    protected override bool Wants(HudState s)
    {
        if (s.Blast is not null) _shown = s.Blast; // keeps what it said while it slides away
        return s.Blast is not null && s.Target is null && s.Phase == HudPhase.Orders;
    }

    private static bool Short(BlastView b) => b.FallsShort >= 0.1f;

    /// <summary>The warning, unless all it can be about is falling short: that has its own line below, with the figure.</summary>
    private static string? Warned(BlastView b) => Short(b) && !b.Caught.Any(c => c.Ours) ? null : b.Warning;

    private float HeightOf()
    {
        if (_shown is not { } b) return 100;
        var height = 48f;
        if (b.Refusal is not null) return height + 54 + 38;
        if (Warned(b) is not null) height += 38;
        height += b.Caught.Count == 0 ? 30 : 22 + Math.Min(b.Caught.Count, Rows) * Row + (b.Caught.Count > Rows ? 20 : 0);
        height += (b.GivesAway.Count + (Short(b) ? 1 : 0)) * 22 + (b.GivesAway.Count > 0 || Short(b) ? 14 : 4);
        return height + 66;
    }

    public override void Arrange(Vector2 screen)
    {
        var height = HeightOf();
        Home = new Rect2(screen.X - 20 - W, screen.Y - 20 - 62 - 14 - height, W, height);
        Glass.Place(new Rect2(0, 0, W, height));
        Glass.Cut = new Vector4(16, 0, 16, 0);
        Glass.Bar = new Vector4(0, 0, 2, 0);
        Glass.Accent = (_shown?.Caught.Any(c => c.Ours) == true ? Red : Amber).Fade(0.8f);
    }

    protected override void Paint()
    {
        if (_shown is not { } b) return;
        this.Words(new Vector2(Pad, 13), Fit(b.Name, Strong, 21, W - 2 * Pad), Strong, 21, Ink);
        var y = 48f;
        if (b.Refusal is { } no)
        {
            this.Icon("warning", new Vector2(Pad + 10, y + 18), 20, Amber);
            this.Words(new Vector2(Pad + 28, y + 9), Fit(no, Strong, 18, 236), Strong, 18, Amber);
            this.Words(new Vector2(Pad + this.Key(new Vector2(Pad, y + 57), "ESC", Soft) + 8, y + 58), "Back", Body, 16, Soft);
            return;
        }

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
            foreach (var c in b.Caught.OrderByDescending(c => c.Ours).ThenByDescending(c => c.Chance * c.Most).Take(Rows))
            {
                var quiet = c.Possible ? 0.6f : 1f;
                // What is good news of one of theirs is bad news of one of ours, so the colour goes by whose he is.
                if (c.Ours) DrawRect(new Rect2(10, y - 4, W - 20, Row - 2), Red.Fade(0.16f));
                var name = Fit(c.Name, Strong, 17, c.Possible ? 74 : 118);
                var x = Pad + this.Words(new Vector2(Pad, y), name, Strong, 17, (c.Ours ? Cyan : new Color(1f, 0.62f, 0.55f)).Fade(quiet));
                if (c.Possible) this.Words(new Vector2(x + 5, y + 2), "maybe", Body, 14, Faint);
                this.WordsRight(new Vector2(hurt, y), Percent(c.Chance), Strong, 17, (c.Ours ? Red : Ink).Fade(quiet));
                this.WordsRight(new Vector2(down, y), Percent(c.DownChance), Strong, 17, (c.DownChance < 0.005f ? Faint : c.Ours ? Red : Good).Fade(quiet));
                this.WordsRight(new Vector2(W - Pad, y), c.Least == c.Most ? $"{c.Most}" : $"{c.Least}–{c.Most}", Strong, 17, Ink.Fade(quiet));
                y += Row;
            }
            if (b.Caught.Count > Rows) { this.Words(new Vector2(Pad, y - 1), $"and {b.Caught.Count - Rows} more", Body, 14, Soft); y += 20; }
        }

        if (Short(b) || b.GivesAway.Count > 0)
        {
            DrawRect(new Rect2(Pad, y, W - 2 * Pad, 1), Hair);
            y += 8;
        }
        if (Short(b)) Line("warning", $"{Percent(b.FallsShort)} to catch on something first", true);
        foreach (var away in b.GivesAway) Line(away.Kind switch { GiveawayKind.Noise => "noise", GiveawayKind.Light => "light", _ => "quiet" }, away.Text, away.Bad);

        y = Home.Size.Y - 60;
        var box = new Rect2(10, y, W - 20, 28);
        var hot = Hot == "throw";
        var edge = ours ? Red : Cyan;
        this.Fill(Cut(box, 7, 0, 7, 0), edge.Fade(hot ? 0.32f : 0.16f));
        this.Outline(Cut(box, 7, 0, 7, 0), edge.Fade(hot ? 1f : 0.55f));
        this.Words(new Vector2(Pad + 11 + this.Key(new Vector2(Pad + 2, y + 5), "SPACE", edge), y + 6), "Throw", Strong, 17, Ink);
        this.WordsRight(new Vector2(W - Pad - 4, y + 6), $"{b.Cost} AP", Strong, 17, edge);
        Zone(box, "throw", () => Hud.RaiseConfirm());
        this.Words(new Vector2(Pad + 6 + this.Key(new Vector2(Pad, y + 36), "ESC", Faint, 16), y + 37), "back out", Body, 14, Soft);

        void Line(string icon, string words, bool bad)
        {
            this.Icon(icon, new Vector2(Pad + 8, y + 8), 17, bad ? Amber : Good);
            this.Words(new Vector2(Pad + 25, y), Fit(words, Body, 16, 236), Body, 16, bad ? Ink : Soft);
            y += 22;
        }
    }

    /// <summary>Small chances are said to be small, not to be nothing.</summary>
    private static string Percent(float chance) => chance < 0.005f ? "–" : chance < 0.05f ? "<5%" : $"{Mathf.RoundToInt(chance * 100)}%";
}
