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

    /// <summary>It is about a throw from another place than where he stands, and the walk there costs so much; no walk if he cannot get there.</summary>
    public bool Elsewhere { get; init; }
    public int? Walk { get; init; }

    /// <summary>He has to lean out for it.</summary>
    public bool Leaning { get; init; }

    /// <summary>What it gives away, as for a shot.</summary>
    public IReadOnlyList<GivesAway> GivesAway { get; init; } = Array.Empty<GivesAway>();

    /// <summary>Set when it goes in at a shut door.</summary>
    public DoorThrow? In { get; init; }

    /// <summary>Why it cannot be thrown there. The panel then shows this instead.</summary>
    public string? Refusal { get; init; }
}

/// <param name="Radius">Of what hurts there, or of the cloud.</param>
/// <param name="Goes">It gets there.</param>
/// <param name="Unseen">From where he stands he cannot see it come down.</param>
public sealed record LandView(Vector3 From, Vector3 At, float Radius, bool Goes, bool Unseen);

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
    private const float Row = 23f, Under = 15f;
    private const int Rows = 6;
    private BlastView? _shown;

    protected override bool Wants(HudState s)
    {
        if (s.Blast is not null) _shown = s.Blast; // keeps what it said while it slides away
        return s.Blast is not null && Asked(s) && s.Target is null && s.Phase == HudPhase.Orders;
    }

    private static bool Short(BlastView b) => b.FallsShort >= WorthSaying;

    /// <summary>The warning, unless all it can be about is falling short: that has its own line below, with the figure.</summary>
    private static string? Warned(BlastView b) => b.In is not null || Short(b) && !b.Caught.Any(c => c.Ours) ? null : b.Warning;

    private static IEnumerable<BlastCatch> Sorted(BlastView b) => b.Caught.OrderByDescending(c => c.Ours).ThenByDescending(c => c.Chance * c.Most).Take(Rows);

    protected override float HeightOf()
    {
        if (_shown is not { } b) return 100;
        var height = 38f;
        if (b.Refusal is not null) return RefusedTall;
        if (Warned(b) is not null) height += 24;
        height += b.Caught.Count == 0 ? 30 : 22 + Math.Min(b.Caught.Count, Rows) * Row + Sorted(b).Count(c => c.SeenAgo > 0) * Under + (b.Caught.Count > Rows ? 20 : 0);
        var lines = b.GivesAway.Count + (Short(b) ? 1 : 0) + (b.Leaning ? 1 : 0);
        return height + (lines > 0 ? lines * 19 + 14 : 4) + TallOf(b.In) + Foot;
    }

    protected override void Paint()
    {
        if (_shown is not { } b) return;
        this.Words(new Vector2(Pad, 9), Titled(b.Name, b.Elsewhere, b.In), Strong, 18, Ink);
        var y = 38f;
        if (b.Refusal is { } no) { PaintRefusal(no, b.Elsewhere, b.In); return; }

        var ours = b.Caught.Any(c => c.Ours);
        if (Warned(b) is { } warning)
        {
            this.Words(new Vector2(Pad, y), Fit(warning, Strong, 15, W - 2 * Pad), Strong, 15, ours ? Red : Amber);
            y += 24;
        }

        if (b.Caught.Count == 0)
        {
            this.Words(new Vector2(Pad, y + 3), "Nobody we know of is that close", Body, 15, Soft);
            y += 30;
        }
        else
        {
            const float hurt = 164f, down = 212f;
            this.WordsRight(new Vector2(hurt, y), "hurt", Body, 13, Faint);
            this.WordsRight(new Vector2(down, y), "down", Body, 13, Faint);
            this.WordsRight(new Vector2(W - Pad, y), "damage", Body, 13, Faint);
            y += 22;
            foreach (var c in Sorted(b))
            {
                var old = c.SeenAgo > 0;
                var quiet = c.Possible || old ? 0.6f : 1f;
                // What is good news of one of theirs is bad news of one of ours, so the colour goes by whose he is.
                if (c.Ours) DrawRect(new Rect2(8, y - 4, W - 16, Row), Red.Fade(0.14f));
                var name = Fit(c.Name, Strong, 15, c.Possible && !old ? 74 : 118);
                var x = Pad + this.Words(new Vector2(Pad, y), name, Strong, 15, (c.Ours ? Ours : Theirs).Fade(quiet));
                if (c.Possible && !old) this.Words(new Vector2(x + 5, y + 2), "maybe", Body, 14, Faint);
                this.WordsRight(new Vector2(hurt, y), Percent(c.Chance), Strong, 15, (c.Ours ? Red : Ink).Fade(quiet));
                this.WordsRight(new Vector2(down, y), Percent(c.DownChance), Strong, 15, (c.DownChance < 0.005f ? Faint : c.Ours ? Red : Good).Fade(quiet));
                this.WordsRight(new Vector2(W - Pad, y), c.Least == c.Most ? $"{c.Most}" : $"{c.Least}–{c.Most}", Strong, 15, Ink.Fade(quiet));
                if (old) { this.Words(new Vector2(Pad, y + 16), $"last seen {Ago(c.SeenAgo!.Value)}", Body, 14, Faint.Lerp(Soft, 0.4f)); y += Under; }
                y += Row;
            }
            if (b.Caught.Count > Rows) { this.Words(new Vector2(Pad, y - 1), $"and {b.Caught.Count - Rows} more", Body, 14, Soft); y += 20; }
        }

        if (Short(b) || b.Leaning || b.GivesAway.Count > 0) PaintRule(ref y);
        if (b.Leaning) PaintLeaning(ref y);
        if (Short(b)) PaintLine(ref y, $"{Percent(b.FallsShort)} to catch on something first", Amber);
        foreach (var away in b.GivesAway) PaintAway(ref y, away);
        PaintThrow(b.Cost, ours ? Red : Ink, b.Elsewhere, b.Walk, b.In);
    }
}
